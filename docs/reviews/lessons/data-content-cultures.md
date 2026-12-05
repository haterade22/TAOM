# Lessons — Data, Content & Cultures

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Data, Content & Cultures lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### Every new main culture needs the 6 stage_2 education templates, or age-8 children CTD
The v1.4.7 engine resolves `child_education_templates_stage_2_page_0_branch_{0-5}_{culture.StringId}` at the Year8 education stage and dereferences the looked-up `CharacterObject` with **no null guard** (`EducationCampaignBehavior.GetSpecialCharacterPropertiesForOption` → `.Equipment`). A `is_main_culture="true"` culture with no templates is a guaranteed CTD the moment any child of that culture turns 8 — invisible until then because ages 2/5 never consult these ids, and the notification itself validates fine (the NRE fires only when the education screen builds its option previews on click). Four cultures shipped with the gap: lothlorien (reported, crash bundle `94c7b795`), umbar, goblin, mistymountainorcs.
- **Why missed:** the education-template requirement lived only in the `kingdom-creation.md` File 8 checklist, which postdates lothlorien/umbar; and #267 fixed the orc cultures' education *equipment* rosters (the cosmetic, null-safe half) without the *character* templates (the crashing half) — a half-fix that made the gap look covered on grep. No validator asserted the culture→template contract, so nothing failed at authoring time. Bonus obfuscation: PatchShield's finalizer unwrapped the `TargetInvocationException` and rethrew the bare inner NRE, resetting its stack to `ViewModel.ExecuteCommand_Patch3` — the crash bundle pointed at UI plumbing, not education data.
- **Prevent:** `tools/validate_moduledata.py` now ERRORs (`MISSING_EDUCATION_TEMPLATES`) for any main culture missing any of the 6 (derives the culture set from `taom_spcultures.xml`, never a hardcoded list — same shape as the PrisonerRecruitment lesson above); pre-commit hook runs it. PatchShield finalizers now rethrow the ORIGINAL exception so the inner chain (and its intact stack) reaches the crash reporter. When fixing a "missing per-culture data" crash, always enumerate ALL cultures against the contract before scoping the fix to the reported one.
- **Source:** docs/reviews/rca-education-crash-fix-2026-07-21.md (issue #354)

### A safety barrier that rests on shipped data needs a test, not a doc paragraph
When you establish that a feature is safe because of a fact about the shipped data ("no troop pairs X with Y", "no bandit culture is classified onto a side", "every id in this map resolves"), you have verified a *coincidence with good hygiene*, not an invariant. It is true until the next content author edits that file, and nothing — no schema, no type, no validator — will say otherwise. Write the assertion as a test that DERIVES its id set from the authoritative data file rather than hardcoding it, so new content is covered automatically. The distinction to apply: "is this true?" (verified once, decays) vs "what enforces this?" (holds).
- **Why missed:** PrisonerRecruitment (2026-07-16). The −2-bandit-cost guarantee rested on three barriers. Barrier 2 (no bandit culture appears in `alignment.json`) got a test *because it was an editable JSON config file*. Barrier 1 (no `occupation="Bandit"` troop carries a mainline culture) got only a doc paragraph — despite being equally editable troop XML. The author held the rule for one file type and not the other. Vanilla keys the −2 on per-troop `Occupation` but gates recruitability on per-culture `Culture.IsBandit`; those are independent, so a troop pairing `occupation="Bandit"` with a mainline culture would be both recruitable AND waivable, silently zeroing a −2. No such troop exists — nothing but the new test stops one being authored. Caught by the data-flow agent, missed by the other 4 and by the author.
- **Prevent:** for every "this is safe because the data says so" claim, ask what edit would falsify it and whether anything fails when someone makes that edit. If the answer is "nothing," that claim is a test you haven't written yet. Derive the id set from the data file (`taom_spcultures.xml` `is_bandit="true"`), never hardcode — a hardcoded list goes stale exactly when new content makes the test matter most. Include a floor assertion (`Assert.IsTrue(scanned >= 8)`) so a regex that silently matches nothing fails loudly instead of vacuously passing. Same shape as the BannerBearers dead-key CRITICAL (2026-07-16): silent at every layer, so only a resolution test defends it.
- **Source:** docs/reviews/rca-prisoner-recruitment-2026-07-16.md findings 1-2

### Porting a classification with a CHANGED lookup key must re-audit the inputs the new key drops
When a port re-keys a classification (donor keyed on culture, port keys on kingdom StringId via a data table; or any A→B key swap), the new key is usually correct for the SHIPPED set but silently loses every input the old key covered that isn't in the new table. Audit the inverse: enumerate what resolves to the DEFAULT / catch-all bucket under the new key, and confirm that set matches the donor's. A table keyed on shipped ids does not cover dynamically-created entities (player-founded kingdoms, revolt kingdoms, runtime-spawned objects).
- **Why missed:** WotR-momentum (#327, 2026-07-03). Enrollment swapped LOTRAOM's culture-based siding (`IsGoodCulture`) for kingdom-StringId siding via `alignment.json`. Correct for all shipped kingdoms (the table covers them), but a player-founded kingdom (`new_kingdom*`) isn't in the table → resolves Neutral → never enrolls → the player's own war contributions aren't credited and their kingdom never appears on the meter. All 5 deep-review agents + the author checked the shipped-kingdom set (which the table covers fully) and never asked "what ids are NOT in the table." Codex caught it by tracing `KingdomManager.new_kingdom` id creation.
- **Prevent:** when a port changes what a classification is keyed on, add a fallback for the default bucket that reproduces the donor's key (here: `GetKingdomSide(id)` Neutral → fall back to `GetCultureSide(kingdom.Culture.StringId)`), and add a test for a dynamically-created entity (`SweepEnrollment_PlayerFoundedKingdom_EnrollsByCulture`). Distinct from the faithful-port *behavior* gap (donor code inherited verbatim) — this is a deliberately CHANGED mechanism whose new blind spot went un-audited.
- **Source:** docs/reviews/rca-wotr-momentum-2026-07-03.md finding C1
- **Recurred 2026-10-14 (#765 M8 E01, HIGH):** the Eye of Sauron hunt sided the player's kingdom with `GetKingdomSide`, so a player-founded `new_kingdom` was never hunted; fixed in `ac0a3e0c0` with `ResolveSide`. Source: `docs/reviews/rca-eye-of-sauron-2026-10-14.md` E01.

### A code-side filter on an engine enum must be proven against TAOM's shipped data, not vanilla's
The mirror of the lesson below. When code filters entities by an engine enum (`Occupation.Bandit`, `Occupation.Mercenary`, an item category, a `DefaultGroup`), the value's *meaning* comes from the engine but its *population* comes from TAOM's XML — and TAOM routinely diverges from vanilla there. `DeliverPersonnelLotrIssueQuest` counted prisoners with `Occupation.Bandit`, exactly as its vanilla ancestor does. TAOM declares that occupation on **8 troops in the whole mod**, all hideout bosses: `spclans.xslt` deletes five vanilla bandit clans (`sea_raiders` included), and the eight `is_bandit="true"` LOTR cultures that replace them point `bandit_bandit`/`bandit_raider`/`bandit_chief` at ordinary faction troops (`dunland_peasant` is `occupation="Soldier"`, `culture="Culture.empire"`) because those are the same entries Dunland/Rhûn/Harad recruit from. Only vanilla `looter`s ever matched, so both `DeliverPersonnel` quests were uncompletable for anyone not farming looters. Neither side was wrong alone: the content decision was correct, the predicate was correct for vanilla, and they were authored months apart in different features.
- **Why missed:** the assumption was **inherited, not authored** — the feature doc's design survey recorded the *vanilla* issue's dependency ("Player bandit-occupation troops", row 33) and the port preserved it as a requirement instead of re-validating it. Compounding it, the predicate sat in the quest shell, which ADR-008 exempts from test coverage, so no test could have failed. A wrong rule in a tested layer fails a test; a right rule in an untested layer still works; the two together shipped past 4500 tests, five review agents and a Codex pass. Deep-review's Data Flow agent traces XML→C# in the forward direction (config nothing reads) — this is the reverse direction (a C# constant whose data almost never exists) and was not in its brief.
- **Prevent:** before shipping any predicate that filters on an engine enum, run the grep that proves the population — `grep -ro 'occupation="Bandit"' Main/_Module/ModuleData/` would have returned 8 and ended the discussion in one command. If the predicate decides whether a quest/feature can COMPLETE, it does not belong in an entry point: move it to the service and test it, or it is untested by policy. When porting a vanilla mechanic, treat every dependency the design survey records as a **question to re-ask against TAOM data**, not as a specification.
- **Source:** docs/reviews/rca-lotr-issues-deliver-personnel-2026-07-30.md (#368)

### An authored data value that names a code-side enum needs a consumer gate
When content (XML, JSON) carries a value whose meaning is a code-side enum (`PassiveEffectType`, an effect kind, a mechanic id) and a service silently *caches/parses* it, an enum value with **no runtime consumer** ships as an invisible no-op: no crash, no warning, no failing test — indistinguishable from "the player didn't pick it." TAOM shipped six `PassiveEffectType` values across ~211 career pips (~16% of all pip-passives) that nothing read; the 2026-05-29 wrapper-schema fix made it *worse* by activating more dead pips into the cache without surfacing that they went nowhere.
- **Why missed:** content and consumers evolved on separate tracks with no cross-check. A parsed-and-cached value *feels* wired; only a player noticing a weak build surfaced it. A feature-doc note even listed five of the six as a "known limitation" — known but un-gated.
- **Prevent:** maintain a compiled source-of-truth set of consumed enum values (`PassiveEffectConsumers`), warn at config load for any authored value not in it (`CareerConfigProvider.ValidatePassiveConsumers`), and add a regression test that loads the REAL shipped data and asserts every used value has a consumer (`CareerChoicesIntegrationTests`). A "known limitation" in a doc is not a gate — encode it as a test or a load warning or it ships a third time.
- **Source:** docs/reviews/rca-career-phantom-passives-2026-06-26.md

### A data re-tune that changes a displayed value must also update the displayed text
A magnitude/value-only data migration leaves any player-facing description that *embeds* that value stating the old number — and if the consumer's semantics also changed (flat count → multiplicative %), the text is now wrong on units, not just magnitude. The career re-tune changed ~186 pip magnitudes to a uniform 10–15% band but left descriptions reading "+5% stealth" (now 10%) and "+3 ammo" (now +10% multiplicative). `CareerChoiceObjectVM.Description` renders the string verbatim, so the lie is shown in-screen.
- **Why missed:** the re-tune was scoped to "change the number that's *applied*"; it didn't model that the same number is *also displayed* from a second source (the `description=` string + its `{=key}` loc entry). One value, two surfaces.
- **Prevent:** when a re-tune script edits a value that appears in a description, edit the description in the same pass — type-phrase-anchored so ability-mutation numbers aren't touched (`retune_phantom_descriptions.py`) — across BOTH the inline default and the loc-source strings, and flag the per-language re-translation. Better still, author descriptions WITHOUT the embedded number when a value is expected to be re-tuned. A localized string has N+1 surfaces (inline default + N language files); state the deferred ones explicitly.
- **Source:** docs/reviews/rca-career-phantom-passives-2026-06-26.md

### A downward rebaseline delta often means the culture MODIFIER is wrong, not the troops
When normalizing troops onto a baseline + per-culture-modifier curve, troops that move DOWN (actual > formula) are not automatically "over-tuned troops to be nerfed." They can equally mean the culture's *modifier* is too weak for its intended identity, and the author expressed that identity by hand-authoring individual troops above the curve. The 2026-06-24 rebaseline found Dol Guldur's `dg_uruk_*` line authored at 935 (L26) — above even Isengard's 800 — while the `dolguldur` modifier was near-neutral (net −5). Blindly normalizing would have nerfed Sauron's lore-elite uruks below Isengard. The fix was to bump the dolguldur modifier to elite (~Isengard tier), keeping the uruks strong VIA the modifier (the correct mechanism) rather than as off-curve individual troops.
- **Why missed:** "apply the existing curve to everything" frames the curve as ground truth, so the instinct is to pull off-curve troops onto it. But the curve is baseline + modifier, and a faction whose troops are systematically above its modifier line is evidence the *modifier* understates the faction — surfaced only by inspecting the downward deltas per-culture before applying.
- **Prevent:** before an `--apply`, review the downward changes grouped by culture (not just the headline outlier count). A whole faction's elite line dropping together → interrogate that culture's modifier against its lore/role before normalizing. Upward corrections (trash-tier elites → curve) are almost always right; downward corrections of a *coherent faction tier* deserve a "is the modifier wrong?" check. Surface it to the owner as a design decision, don't silently nerf.
- **Source:** docs/features/troop-skill-balance.md (2026-06-24 rebaseline — Dol Guldur modifier bump)

### An elite sub-line inside a culture's troop file needs id-based modifier routing
`rebalance_troops.py` assigns the culture modifier by FILENAME, so every troop in `troops_mordor.xml` gets the (weak) `mordor` modifier — including the elite Black Uruks (`mordor_uruk_*`), which are far better than the orc rabble and got dragged onto the orc floor. The fix is the existing `iron_hills` pattern: an id-prefix rule in `detect_culture` routes the sub-line to its own modifier (`mordor_uruk_*`→`mordor_uruk`, a +52 elite tier between Gundabad and Dol Guldur). A flat per-file modifier cannot express "weak rabble + elite line" in one file — only id-routing can.
- **Why missed:** the first rebaseline treated one file = one culture = one modifier, which is true for most files but not for any file that mixes a rabble tier and an elite tier (mordor: orcs + Black Uruks; erebor: dwarves + iron_hills nobles). The Black Uruks were normalized down silently because the weak `mordor` modifier applied to them with no error.
- **Prevent:** when a culture's file contains a clearly-elite named sub-line (Black Uruks, Iron Hills nobles, a noble/guard branch), check whether it needs its own `detect_culture` id-route + `CULTURAL_MODS` entry rather than inheriting the file's base modifier. Symptom to watch in the balance overview: a sub-line whose names read "elite" sitting at the same parity-matrix cell as the culture's rabble.
- **Source:** docs/features/troop-skill-balance.md (2026-06-25 — Black Uruk `mordor_uruk` routing)

### Partial troop skill-blocks are intentional + the mixed-BOM repo is correctly handled — don't "fix" either
Two `rebalance_troops.py` behaviors LOOK like bugs to a mechanical-tooling review but are correct; a deep review will re-flag them unless told otherwise. (1) Many troops have PARTIAL `<skills>` blocks (an archer has Athletics/OneHanded/Bow/Throwing but no Polearm/TwoHanded) — this is role-appropriate authoring. `apply_skills_via_regex` updates only the *present* skills onto the curve and leaves role-irrelevant skills absent. Adding all 8 skills would be a DESIGN CHANGE (giving archers melee stats), not a fix. (2) The `troops_*.xml` set is MIXED-BOM (some files have a UTF-8 BOM, most don't). The tool's plain `encoding='utf-8'` read+write preserves each file's BOM state correctly (BOM→U+FEFF-as-data→BOM; no-BOM→no-BOM). Switching to `utf-8-sig` write (the usual "fix") would ADD BOMs to the non-BOM files — a regression.
- **Why missed:** a mechanical-tooling agent reasons about what the code does ("missing skills are never added", "BOM survives only by accident") and flags both as data-loss/fragility. The domain meaning (archers don't need polearms) and the repo's mixed-BOM reality make both correct. Deep review 2026-06-25 flagged partial-block HIGH + BOM MED; the balance agent + direct verification refuted both.
- **Prevent:** when reviewing `rebalance_troops.py`, treat partial skill-blocks and the utf-8 (not utf-8-sig) read/write as INTENDED — verify the present skills are on-curve rather than demanding all-8. A genuinely more robust BOM fix is the bytes-mode `had_bom` round-trip (`tools/README.md`), which preserves per-file state AND is string-preprocessing-safe — but it must NOT force a BOM, and it carries a CRLF-in-empty-block-insertion caveat. Not urgent; the current behavior ships correct data.
- **Source:** docs/reviews/rca-troop-skill-balance-2026-06-25.md (refuted partial-block HIGH + BOM MED)
- **SUPERSEDED 2026-08-31 (#522), both halves.** Half (1) was wrong about the engine.
  `CharacterObject.GetSkillValue` returns **0** for a skill the block never declares, so a partial
  block is not "leave this role-irrelevant skill alone", it is an explicit zero. On an upgrade
  target that reads as a stat wipe: `mordor_uruk_skirmisher -> mordor_uruk_crossbow` showed Bow
  130 -> 0 purely because the target omitted the element. The 2026-06-25 review was right that the
  tool could not repair them and wrong that it should not; all 8 are now declared in `troops/`, and
  the omission is gated. Half (2) was right that the plain utf-8 path happened to preserve the four
  BOM files, and is now moot: the writer uses the bytes round-trip this very lesson recommended,
  which also stops an LF-only file being rewritten wholesale as CRLF.

### Level monotonicity excludes militia by design — don't "fix" intentional toughness
A balance pass must keep stats monotonic by level (no lower-level troop out-stats a higher-level one), checked by `analyze_troop_balance.py` across upgrade paths and within culture+group. But TAOM militia deliberately take the **L21 baseline regardless of level** so they make sieges and village defense costly — so a L6/L11 militia out-statting mid-level regulars is intentional, and the monotonicity check **excludes militia** (`is_militia`). When a check surfaces a class of "violations" that are all one intentional design category, exclude the category and report the count — do not normalize it away.
- **Why missed:** the monotonicity request ("no lower level stronger than a higher level") reads as an absolute rule; applied literally it would have nerfed every culture's militia. The owner clarified militia are a deliberate defensive lever, not part of the clean progression.
- **Prevent:** before "fixing" a wholesale inversion class, split the violations by category (militia vs professional). 79/79 here were militia; 0 were professional. A monotonicity/parity checker should carry a documented exclusion list (militia, creatures, off-grid) so intentional outliers don't generate noise or get auto-corrected. Also use TOTAL-skill (not per-skill primary) for the comparison — weapon-spec swaps preserve total, so a melee→archer upgrade isn't a false "primary skill dropped" inversion.
- **Source:** docs/features/troop-skill-balance.md (2026-06-25 — monotonicity check + militia carve-out)
- **AMENDED 2026-08-31 (#522).** The category was right; the exclusion was drawn one level too
  wide. Excluding militia TROOPS also excluded every edge that leaves a militia, and the worst
  upgrade edge in the game was sitting inside that blind spot for two months while the check
  printed "0 inversions". The exemption is now per-EDGE: militia-to-militia is flat by design and
  exempt, a militia feeding a real line is checked like anything else. The within-culture level
  sweep still excludes militia entirely, which is correct and is now disclosed in the report
  instead of implied. Generalisation worth carrying: **exempt the edge, not the entity**, and when
  you add an exemption ask what a bug hiding inside it would look like.

### Enumerate new-attribute rows from the upstream source-of-truth, not the existing config
When extending a config file with a new attribute, enumerate the expected rows from the **upstream source-of-truth** (e.g. `Main/_Module/ModuleData/charactercreation/cultures.json` for CC-selectable cultures, `taom_spkingdoms.xml` for kingdoms, `Languages/` for translation files), not from the config's own existing row list — the existing rows reflect what someone happened to add before, so copying them inherits the gaps.
- **Why missed:** Issue #110 (LOTRAOM `StartingEquipmentGold` port, 2026-05-06): added a `playerGold` attribute to the 15 existing `<Culture>` rows of `startup_resources_config.xml`; `empire` (Dunland) was missing — caught by Claude `/deep-review`; `shaghana`/`abanissa` were missing — caught by Codex. Players picking those cultures and the 17 Shaghana/Abanissa NPC lords silently started with 0 gold. `cultures.json` was available but not grepped.
- **Prevent:** Identify the upstream source-of-truth first, enumerate from it, verify every entry has a row, add missing rows. Cross-reference checklist for any culture-keyed config: `cultures.json`, `taom_spkingdoms.xml`, `taom_spcultures.xml`, `clans.xml` + `lords.xml`. Don't rely on "missing means default" unless loader semantics explicitly handle it. Build-time prevention candidate: a test cross-referencing `cultures.json` cultures against the config's rows.
- **Source:** memory/feedback_enumerate_from_source_of_truth.md

### Classify unfamiliar TAOM IDs by exhaustive grep, not by assumption — and load relevant memory FIRST
When you encounter an unfamiliar TAOM ID and need to classify it (culture? kingdom? clan? settlement? troop?), grep exhaustively across kingdom/clan/lord/culture XML AND the project memory directory before concluding. A single source can show an ID exists for one purpose without ruling out others.
- **Why missed:** Issue #110 (2026-05-06): read that `shaghana`/`abanissa` were declared in `cultures.json` with starting settlements `town_A6`/`town_A14`, concluded "Aserai-region custom cultures, no NPC clans, player-only," set `gold="0" influence="0"`. All wrong — they are full independent kingdoms in `taom_spkingdoms.xml` (rulers Taskral/Châjaphân) with 17 NPC lords combined (Shaghana 9 + Abanissa 8) in `lords.xml`, so every NPC lord started broke. `kingdom-culture-mapping.md` already stated they were independent kingdoms (line 58), but it wasn't loaded before classifying.
- **Prevent:** Mandatory grep checklist for any unfamiliar ID — (1) memory dir FIRST, (2) `taom_spkingdoms.xml`, (3) `taom_spcultures.xml`+`spcultures.xslt`, (4) `clans.xml`, (5) `lords.xml` lord count, (6) `cultures.json`, (7) `cat kingdom-culture-mapping.md`. Anti-pattern signals to stop and grep on: "plausibly an X," "settlement prefix is Y so Y-region," "looks like no NPC clans," "may be intentional," "probably a sub-culture of Z" — each is a guess phrased as a conclusion. Note: Gondor kingdom = `empire_w`, Gondor culture = `gondor` (kingdom ID ≠ culture ID).
- **Source:** memory/feedback_classify_by_grep_not_by_assumption.md + kingdom-culture-mapping.md

### Verify every referenced troop/item/clan ID against the canonical XML before commit — sibling-naming-symmetry is a false signal
When converting a user's prose spec into a config (recruitment pool, party-template, any troop reference), bridge the gap with grep, not pattern-matching. If `wain_youngblood` and `wain_glaiveman` exist, that does NOT imply `wain_cavalry` exists.
- **Why missed:** RCA `docs/reviews/rca-rhun-gondor-recruitment-2026-05-23.md` — authored `("wain_cavalry", 2)` from the user's "Wain Cavalry - 2" because siblings looked symmetric. The actual troops are `wainrider_horseman`/`wainrider_cavalry` (different prefix). The bogus ID silently returned null from `MBObjectManager.GetObject<CharacterObject>(...)`, dropping 20% of recruitment rolls at 4 settlements. The test passed because it asserted the service's return value, not troop existence. Caught by `/deep-review` Agent 5 (Data Flow).
- **Prevent:** Before committing any C#/XML/JSON referencing a troop/item/settlement/clan/kingdom/culture/character ID, grep the canonical source-of-truth for the EXACT id (troops → `troops/troops_<culture>.xml`; items → `LOTRLOME_items/<culture>/` or `LOTRAOM_weapons.xml`; clans/kingdoms → `taom_spclans.xml`/`taom_spkingdoms.xml`). Zero matches = wrong, fix before commit (don't intuit — read the surrounding context to find the right name). Multiple plausible IDs = state the ambiguity to the user. Service-return-value tests don't validate cross-file ID existence — that's the job of `/deep-review` Agent 5, `tools/validate_all_troop_refs.py`, or pre-commit greps.
- **Source:** memory/feedback_verify_troop_ids_against_canonical_xml.md + docs/reviews/rca-rhun-gondor-recruitment-2026-05-23.md

### LOTRLOME armor items: multiple subfolders per culture — grep ALL subfolders for the prefix before choosing a generator output folder
When LOTRLOME_Armory has multiple subfolders for one culture (e.g. `erebor/` + `iron_hills/`), every generator script MUST grep ALL `LOTRLOME_items/*/` subfolders for the item prefix before defaulting the output folder. The first folder already containing items with that prefix is the canonical home; adding the same id to a different folder causes silent engine shadowing (one entry overrides the other, warning logged, no crash).
- **Why missed:** RCA `docs/reviews/rca-multi-culture-armor-revamp-2026-05-22.md` (issue #211, deep-review Agent 5): `generate_erebor_armor.py` authored 123 `sk_dwarf_iron_*` items to `erebor/`, but 118 of those IDs already existed in `iron_hills/`. The KEYforce spec was named `erebor_armors_and_troops.txt` but defined Iron Hills items whose canonical home is `iron_hills/`. Caught by the data-flow agent tracing mesh → item → troop; fixed by rolling back `erebor/` and re-running with `DEFAULT_ARMORY_BASE` set to `iron_hills/`.
- **Prevent:** Before authoring a generator, `grep -l 'id="<prefix>'` across `LOTRLOME_items/*/*.xml`. If any folder has the prefix, default there. `tools/validate_all_troop_refs.py` now uses recursive glob over `LOTRLOME_items/**/*.xml` and catches `ar_*` refs; a future cross-file duplicate-id check would catch this at validation time. CLAUDE.md "Equipment & Armory" has a per-prefix canonical-folder table — consult it.
- **Source:** memory/feedback_multi_folder_id_uniqueness.md + docs/reviews/rca-multi-culture-armor-revamp-2026-05-22.md

### LOTRLOME armor needs `covers_*` attributes or the mesh equips invisibly
When authoring or duplicating LOTRLOME_Armory items, the `<Armor>` element's `covers_*` attribute is required for the mesh to render: leg items need `covers_legs="true"`, glove/arm items need `covers_hands="true"`, body items need `covers_body="true"` (plus optional `covers_legs`/`covers_hands` for long robes / full gauntlets), head items need `hair_cover_type`+`beard_cover_type`. Without them the engine equips the item but renders bare legs/hands.
- **Why missed:** RCA `docs/reviews/rca-career-starting-equipment-2026-05-19.md` — authored 15 starter armor items, preserved `covers_body="true"` but missed `covers_legs`/`covers_hands`. In-game the player wore head+body+cape correctly but appeared bare-legged and bare-handed despite the items being equipped per the inventory UI. The attributes are universal in the source data; they just weren't copied. The 2026-05-19 review caught a missing-IDs case but not the missing-attribute case because no agent's prompt cross-referenced attribute completeness against the source schema.
- **Prevent:** Copy the FULL `<Armor>` element verbatim when duplicating; don't strip "optional"-looking attributes. Sanity check: `grep -E '<Armor leg_armor=' <culture>/leg_armors.xml | grep -cv 'covers_legs="true"'` should return 0 (same for arm items + `covers_hands`). Extend `/deep-review` Agent 2 to verify per-slot cover attributes against the source schema. Same trap class applies to weapons (`weapon_class`/`thrust_speed`/`swing_damage`).
- **Correction (2026-12-03, #1730):** a `covers_*` attribute does not decide whether the mesh renders. `ArmorComponent.Deserialize` reads it into the item's skin mask, and `MBEquipmentMissionExtensions.GetSkinMeshesMask` ANDs the masks of the Head, Body, Leg, Gloves and Cape items, so `covers_legs="true"` on any worn item hides the body's leg skin, feet included. A sandal or shoe that shows the feet is `covers_legs="false"`, so the grep above must leave out the bare-shin meshes that `tools/audit_leg_cover_flags.py` lists.
- **Source:** memory/feedback_lotrlome_armor_cover_attributes.md + docs/reviews/rca-career-starting-equipment-2026-05-19.md

### Custom-skeleton-race NPCs need race-rigged armor — the race attribute and equipment meshes are independent knobs
Declaring `race="dwarf"` (or any custom-skeleton race) on an NPCCharacter gives it the custom monster skeleton but does NOT change its equipment. Vanilla Bannerlord cloth/armor is rigged to the human skeleton and clips/floats on a custom skeleton. Only LOTRLOME_Armory items authored for that skeleton fit (`sk_dwarf_erebor_*`/`sk_dwarf_iron_*` armor, `sm_dwarf_erebor_*` weapons). Same applies to elf, orc, goblin, etc.
- **Why missed:** Issue #261, 2026-06-01 — the 12 Erebor wanderers shipped in vanilla green `tunic_with_shoulder_pads` that clipped the dwarf skeleton in Encyclopedia, town walk-about, and battle. The shared roster was never updated to dwarf items when the wanderers were authored, even though notables/companions/troops already had been.
- **Prevent:** Wanderer equipment lives in the shared roster `npc_companion_equipment_template_<culture>` in `equipmentsets/taom_wanderer_equipment.xml` (NOT inline in `taom_wanderers.xml`) — one roster edit fixes all wanderers of that culture. Fast audit: negative-lookahead grep `id="Item\.(?!sk_dwarf_|sm_dwarf_)` over the file — zero matches = clean (swap prefixes per race). Match template structure against `npc_companion_equipment_template_<vanillaculture>` in `SandBoxCore/ModuleData/sandboxcore_equipment_sets.xml` before assuming it's broken. Run `tools/validate_moduledata.py` after edits.
- **Source:** memory/feedback_dwarf_race_npc_needs_dwarf_skeleton_armor.md

### Townsfolk/notables need a battle `<EquipmentRoster>` or arena spectators spawn naked
Arena stand spectators are the settlement culture's own townsfolk/notables, spawned engine/scene-side with BATTLE equipment. Every TAOM culture shipped a civilian-only inline roster (`<EquipmentRoster civilian="true">`, no plain `<EquipmentRoster>`), so `FirstBattleEquipment` was empty → naked in every arena, every culture. The town walk uses civilian equipment → clothed (the asymmetry that makes it arena-only).
- **Why missed:** The arena audience spawn is engine/scene-driven with no TAOM behavior to patch, so the symptom only surfaced in-game; the `[MissionDiag][NakedSuspect]` dump showed `char='townsman_erebor' Body=empty Leg=empty`. Fixed by `tools/add_townsfolk_battle_rosters.py` (battle twin of each civilian roster; 1089 NPCs / 20 cultures, #295). Two dead-ends: `CharacterSpawner.InitWithCharacter` is the UI **tableau** spawner (encyclopedia/clan/CC previews), NOT the arena crowd (spectators are real `Mission.Agent`s); and the `as_human_warrior` action set on spectators is a red herring (their skeleton is the monster's, so race-rigged clothing binds once equipment is present — a prototyped `FaceMorphCompat`/`Patch52` GPU-morph guard was removed as unnecessary for the naked symptom).
- **Prevent:** When authoring a new townsfolk/notable NPCCharacter, add a plain `<EquipmentRoster>` mirroring the `civilian="true"` one, or re-run `tools/add_townsfolk_battle_rosters.py`. Rule note in `.claude/rules/xml-data.md`.
- **Source:** memory/feedback_townsfolk_need_battle_roster_for_arena_spectators.md

### A NEW item XML file only loads at process launch — validators/build/tests pass but the item is null in-game until a full restart
The transient/restart variant of the underwear bug: the item ref is CORRECT and `validate_moduledata.py` PASSES, yet the character is naked in-game because the item's NEW `*.xml` was authored AFTER the last game launch. Bannerlord loads managed item XML in two one-shot phases — **registration** at process launch (standard boot `Module.cs:246`→`267 LoadSubModules(loadNewModules:false)`→`1032 GetXmlListAndApply`, which stores each `<XmlName id="Items" path="...">` directory PATH STRING, `XmlResource.cs:142-182`, NOT a file list) and **glob+load** at campaign start (`Campaign.cs:1466 InitializeDefaultCampaignObjects`→`1471 LoadXML("Items")` → `MBObjectManager.cs:894` file-exists-else-`900/901/903` `new DirectoryInfo(path).GetFiles("*.xml")`, loads every `*.xml`). A directory registration loads even individually-unregistered files (why `gondor/starter_armors.xml` loaded from a directory-only registration) — but only files present at the campaign-start glob whose directory was registered at launch. Single `LoadXML("Items")` call site, no `FileSystemWatcher` in the campaign/object-system/mission trees → **nothing re-reads item XML mid-session; a full process RESTART is required for a new (or edited) item file to take effect.**
- **Why missed:** 2026-06-30 starter-equipment tuning (`tools/generate_starter_armor.py`) authored 12 new `starter_armors.xml` into already-registered `LOTRLOME_items/<culture>/` dirs. `validate_moduledata.py` (reads files off disk) PASSED, build + unit tests were green, and the work was reported "verified" — but none of those instantiate `MBObjectManager` or start a campaign, so all three are blind to engine load timing. Every non-Gondor character was naked after selecting a career; Gondor was fine only because its `starter_armors.xml` pre-existed the last launch (the file-existed-at-launch fact is the user's observed symptom; the decompile proves the load mechanism that makes it inevitable). A full restart fixed it. Mechanism decompile-verified + adversarially re-checked (workflow `naked-regression-prevention`, 2026-07-02).
- **Prevent:** A green validator/build/test run is necessary but NOT sufficient for ANY change that adds or edits item/equipment XML — the only proof is a full game **RESTART** + in-game visual check (new campaign, spawn/select the affected char, confirm clothed). Applies to the whole `generate_*_armor.py` family, `/new-culture`, `/author-armor`, and any new file dropped into a folder-registered `LOTRLOME_items/<culture>/` dir. The `generate_starter_armor.py`/`wire_career_starter_armor.py` scripts now print a RESTART-REQUIRED reminder after `--apply`, and `.claude/rules/moduledata-validation.md` carries the blind-spot caveat. Corollary trap: the glob is `GetFiles("*.xml")`, so a backup ending in `.xml` (e.g. `foo_backup.xml`) WOULD be globbed → duplicate item ids (engine silently shadows one); keep backups on a non-`.xml` extension (`.bak-*`).
- **Source:** docs/features/starting-equipment-tuning.md + workflow `naked-regression-prevention` (2026-07-02). Cites: Module.cs:246/267/1032, Campaign.cs:1466/1471/1520, MBObjectManager.cs:894/900/901/903, ModuleHelper.cs:232-234, XmlResource.cs:142-182.

### Notable NPCs need two-layer registration — the engine pools from the culture file, not the NPC file
A new notable lives in TWO coordinated files: the `<NPCCharacter id="spc_notable_{culture}_{N}" is_template="true" occupation="X">` element in `characters/npcs_{culture}.xml`, AND a `<template name="NPCCharacter.<id>" />` line in that culture's `<notable_templates>` block in `taom_spcultures.xml`. The engine's `HeroCreator.CreateNotable` pools ONLY from `<notable_templates>`; an NPC defined in (1) but not registered in (2) is unreachable — the engine reuses an existing template (producing clone notables with identical names/traits).
- **Why missed:** 2026-05-31 cultural-feats 3-pack (RCA `docs/reviews/rca-cultural-feats-3pack-2026-05-31.md`): added `spc_notable_{isengard,mordor,dolguldur,gundabad}_23` RuralNotable NPCs to feed new village-notable-count feats (target ceils 2 → 3) but didn't register them in `<notable_templates>`. The engine would have reused `_21`/`_22` for the 3rd slot — exactly the clone-notable bug the new templates were meant to prevent. Caught by deep-review Agent 5 (Data Flow). `validate_moduledata.py` flags `<template>` refs that don't resolve to an NPC, but NOT the opposite (an unreferenced NPC).
- **Prevent:** Add both the NPCCharacter and the `<template>` line in the same PR. Verify: `grep -c '<template name="NPCCharacter.spc_notable_{culture}_'` should equal the number of reachable `is_template="true"` notable NPCs for that culture. Same rule applies to Preachers and Headmen. `.claude/rules/xml-data.md` "Culture NPC Naming Convention" calls out the two-layer requirement.
- **Source:** memory/feedback_notable_template_two_layer_registration.md + docs/reviews/rca-cultural-feats-3pack-2026-05-31.md

### Hero skills come from `skill_template` (SkillSet), not from the `<skills>` block — editing `<skills>` is dead-code work
When a hero NPCCharacter (`is_hero="true"`) has both `skill_template="SkillSet.X"` AND an explicit `<skills>` block, the engine uses the SkillSet at hero generation and silently ignores the `<skills>` block. To change a hero's initial skills, edit the SkillSet the template points at, or swap the `skill_template` attribute. (NON-hero NPCs DO use their explicit `<skills>` block — the SkillSet mechanism is hero-specific.)
- **Why missed:** RCA TAOM lord-skills 2026-05-27 — wrote populated `<skills>` blocks into 738 adult lord NPCs across 17 cultures (commit `8665ca6`), but in-game Boromir showed OneHanded=145 not the explicit 295. Root cause: Boromir's vanilla `skill_template="SkillSet.spc_dandy_skills"` (OneHanded=140 in `SandBox/ModuleData/sandbox_skill_sets.xml`) survived all the XSLT/lords.xml edits because `apply_culture_skills_traits.py` only touched `<skills>`/`<Traits>`, not `skill_template`. Hero stats bake from the named SkillSet at creation. Fixed (commit `c5dc168`) by creating `Main/_Module/ModuleData/taom_lord_skill_sets.xml` with 120 TAOM SkillSets and repointing every adult lord's `skill_template` (Boromir → `SkillSet.taom_canonical_lord_1_75_skills`, OneHanded=295 → verified in-game at 302 with growth).
- **Prevent:** To change skill X of hero Y: find the current `skill_template`, edit that TAOM SkillSet's entry in `tools/apply_culture_skills_traits.py` (BASE_ARCHETYPES or per-NPC canonical), re-run `--all-cultures --apply`. Never hand-edit `<skill value=...>` inside a hero `<skills>` block expecting effect. Save-compat caveat: hero skills bake at creation — existing campaigns keep old values, only new campaigns + un-spawned heroes use updates. Architecture: `docs/ai-includes/lord-skills-authoring.md`, `docs/features/lord-skills.md`.
- **Source:** memory/feedback_skill_template_overrides_explicit_skills.md

### Hideout bandit-boss NPCs must be dedicated troops with `occupation="Bandit"` + the bandit culture
A bandit culture's `bandit_boss` must point at a dedicated `{culture}_boss` NPCCharacter mirroring the vanilla template (`SandBox/ModuleData/bandits.xml` `sea_raiders_boss`): `occupation="Bandit"` (value 15) + `culture="Culture.{bandit_culture}"`. Repoint BOTH the culture's `bandit_boss` (taom_spcultures.xml) AND the `{culture}_boss_party_template` 1× stack (taom_partyTemplates.xml). Never reuse a shared regular-roster troop.
- **Why missed:** RCA TAOM hideout boss "all friendly" fix, 2026-05-31 (CHANGELOG + `docs/features/bandit-management.md`). The vanilla hideout fight sets player/bandit teams non-enemy for the boss walk-up (`HideoutMissionController.OnInitialFadeOutOver` → `SetIsEnemyOf(..., false)`), restoring enmity only via the `bandit_hideout_start_defender` taunt dialog's consequence. But `GuardsCampaignBehavior.conversation_guard_start_on_condition` matches ANY conversation NPC with `Occupation == Soldier` (value 7) inside a settlement and shows "Can't talk right now. Got to keep my eye on things..." — so a boss with `occupation="Soldier"` had its conversation hijacked by the guard dialog, the taunt/fight options never appeared, enmity was never restored, all bandits stayed friendly, and the player was forced to retreat. The bandit culture is also required for `HideoutMissionController.SelectBossAgent` (`Culture.IsBandit && Culture.BanditBoss == character`).
- **Prevent:** When adding/revamping a bandit culture, CREATE a dedicated `{culture}_boss` troop — regular troops are shared (mid-upgrade-chain, regular party templates) and editing them in place corrupts the normal roster. Symptom signature: "boss fight, all units friendly" + the boss saying the guard's "keep my eye on things" line.
- **Source:** memory/feedback_bandit_boss_occupation_bandit.md

### A new PLAYABLE culture needs the 4 culture-keyed CC narrative menus + a cc_body_properties body
Making a culture playable (`charactercreation/cultures.json` entry) is not enough. It also needs entries in the 4 culture-keyed CC narrative menus — `charactercreation/{parents,youth,adulthood,education}_menu.json` — because `NarrativeMenuBuilder` shows an entry only when `entry.culture_id == selectedCulture.StringId` (or empty `culture_id`). A playable culture with zero entries renders the Family/Youth/Adulthood/Education stages BLANK. It also needs a `cc_body_properties.xml` `<Culture>` body (128-hex key) or the CC preview falls back to a default body (e.g. a human body on an orc culture). `childhood_menu.json` is culture-INDEPENDENT — needs no per-culture entries.
- **Why missed:** RCA issue #269 (2026-06-02) — goblin/mistymountainorcs were made playable but had no CC menu entries and no cc_body bodies, so the Family stage was blank; the clone pipeline (`insert_new_factions.py`) produced troops/equipment/wanderers but not CC narrative/body content. Fixed by `tools/insert_new_faction_cc_menus.py` (clones gundabad's 6 entries per menu with id/culture rename + Gundabad→culture display remap, textual append to preserve existing entries byte-for-byte) + manual cc_body `<Culture>` additions. Lindon (Culture.rivendell) + bluecraig (Culture.goblin) inherit their culture's CC content.
- **Prevent:** For a new playable culture, clone a sibling's entries in the 4 culture-keyed menus (rename `string_id`+`culture_id`, remap flavor text) + add a `<Culture>` to `cc_body_properties.xml`. CC menu `text`/`description` are plain inline English (not `{=key}`-localized) so no loc-key registration, but the source flavor must be remapped. Guarded by `ConfigIdValidationTests.NewCultures_HaveCharacterCreationMenuEntries`.
- **Source:** memory/feedback_new_culture_cc_narrative_and_body.md + docs/reviews/rca-new-factions-2026-06-02.md

### Cloning a faction/culture leaves player-facing DISPLAY text that a lowercase id-rename never touches
When a generator clones a TAOM faction/culture from an existing one (the new-factions scripts clone `goblin`/`mistymountainorcs` from `gundabad`), the clone copies two kinds of "gundabad": (a) lowercase technical ids (`Item.wm_gundabad_*`, `BodyProperty.fighter_gundabad`, `Culture.gundabad_raiders`, `SkillSet.spc_wanderer_gundabad`) preserved on purpose, and (b) capital-G / free-text player-facing DISPLAY words in `name=` attrs, culture `text=` descriptions, `<clan_names>` pools, notable names, and harvested `taom_module_strings.xml` strings. A case-sensitive lowercase `text.replace("gundabad", culture)` silently leaves every display string saying "Gundabad"/"Pale Uruk"/"pale orc".
- **Why missed:** RCA `docs/reviews/rca-new-factions-2026-06-02.md` (P0/C2/W2) — the goblin culture shipped named "Gundabad Orcs" with notables called "Gundabad Caravan Master"/"Cautious pale orc trader." Full extent: 2 culture names + 2 descriptions + 2 clan-pool names + ~24 loc strings + 36 notable names + 14×2 "pale orc" + 6 wrong-race-word ("orc" on a goblin). `/deep-review` (7 agents) checked structure/refs not free-text wording; Codex confirmed the fix; a completeness workflow still found the "pale orc"+"orc" siblings. This is a CLASS — every clone reintroduces it.
- **Prevent:** In the clone transform, after the id-rename, remap display WORDS culture-aware (bracketed tag `[Gundabad]`→`[Tag]`, race word, faction word) + BESPOKE phrase subs for lore-specific text (descriptions must be REWRITTEN — a blanket `Gundabad`→`Goblin` yields "Mount Goblin"); order longest-phrase-first, bare-word catch-all last. Add a post-generation assertion that RAISES (fails the build) on any surviving source phrase in player-facing fields. Use word-boundary `' orc '` (space-delimited), not `orc`, or you mangle armor ids like `sk_md_orc_*`.
- **Source:** memory/feedback_clone_leftover_display_text.md + docs/reviews/rca-new-factions-2026-06-02.md

### Every settlement in settlements.xml needs a matching worldmap scene entity or campaign-map load crashes for everyone
A settlement defined in `settlements.xml` (the external `TAOM_Map` module) MUST have a corresponding entity in the worldmap scene `<game>/Modules/TAOM_Map/SceneObj/Main_map/scene.xscene` whose `name="<settlement id>"` (e.g. `name="town_GT1"`, `name="village_GBC1_3"`). If a settlement exists in data with no matching scene entity, `SandBox.View.Map.Visuals.SettlementVisual.OnStartup()` NREs at campaign-map load and crashes the game for ALL players, not just the settlement's faction.
- **Why missed:** RCA issue #269 (2026-06-02). `OnStartup` does `StrategicEntity = MapScene.GetCampaignEntityWithName(settlement.Id)`; if null it tries a runtime fallback `AddNewEntityToMapScene(...)` then re-gets, but for an orphan that fallback does NOT reliably yield a usable entity, leaving `StrategicEntity` null — then unconditional `StrategicEntity.SetVisibilityExcludeParents(...)`/`GetChildrenRecursive(...)` → NRE. `village_GBC1_4` was added to `settlements.xml` as a placeholder during an earlier deep-review fix, but its scene entity was never placed in the editor (the .xscene had GBC1_1/2/3 but not GBC1_4 — verified by grepping each id: every other new settlement had exactly 1 ref, GBC1_4 had 0). The fix that ADDED the placeholder data created the crash.
- **Prevent:** Diagnosing a `SettlementVisual.OnStartup` NRE — grep the .xscene (readable text) for each settlement id; the one with 0 scene refs is the culprit. When authoring a new settlement, place its scene entity in the worldmap editor in the SAME change as the data, or don't add the data yet — never ship a settlement that's data-only. To stop the crash without the editor, remove the orphan block from `settlements.xml` (UTF-8 BOM + CRLF, back up first) + from `tools/taom_new_factions_layout.json`.
- **Source:** memory/feedback_settlement_needs_worldmap_scene_entity.md + docs/reviews/rca-new-factions-2026-06-02.md

### VillageType ids are code-registered, not XML — verify against the engine (cattle is `cattle_farm`, NOT `cattle_range`)
When authoring `village_type="VillageType.X"` in settlements.xml, X must be a stringId registered by the engine's `DefaultVillageTypes.RegisterAll()` (code, NOT XML — there's no `id="X"` row in SandBoxCore). A plausible-but-unregistered name makes `Village.Deserialize` store a null VillageType; `Village.UpdateTotalProduction()` then dereferences `VillageType.Productions` without a null guard → NRE at the first village production tick.
- **Why missed:** Deep-review HIGH 2026-06-02 (new factions, RCA `docs/reviews/rca-new-factions-2026-06-02.md`) — 7 new villages used `VillageType.cattle_range`, which does not exist; the registered id is `cattle_farm`. Caught by the `/deep-review` API agent decompiling `DefaultVillageTypes` from the installed v1.4.5 DLL, NOT by `validate_moduledata.py` (which neither validates `village_type` ids nor reads the external TAOM_Map settlements).
- **Prevent:** Verify any new `village_type` against the engine registry, or reuse an id already in vanilla/existing settlements (`grep VillageType. settlements.xml`). Valid v1.4.5 ids: swine_farm, cattle_farm, sheep_farm, wheat_farm, vineyard, fisherman, lumberjack, iron_mine, silver_mine, clay_mine, salt_mine, flax_plant, date_farm, olive_trees, silk_plant, trapper. `tools/assign_orc_village_types.py` now has a `VALID_VILLAGE_TYPES` guard that raises at generation time.
- **Source:** memory/feedback_villagetype_stringid_verification.md + docs/reviews/rca-new-factions-2026-06-02.md

### Cross-module XML references require an explicit `<DependedModule>` declaration — the launcher does not infer load-order from XML
When one TAOM-managed module's XML references entities defined in another TAOM-managed module (cultures, factions, troop IDs, party templates, settlement IDs, item IDs), the consumer's `SubModule.xml` MUST declare `<DependedModule Id="<Producer>"/>` + `<DependedModuleMetadata id="<Producer>" order="LoadBeforeThis"/>`. Without it, load-order is accidental — it may work in your launcher profile and break in another player's. Symptoms: deserializer logs "unknown reference X" then silently NULLs the field, or the engine crashes at campaign init when a hideout's `MapFaction` can't resolve.
- **Why missed:** Bandit Management, 2026-05-27 — TAOM Main defined 5 new bandit cultures (`Culture.dunland_raiders` etc.) in `taom_spcultures.xml`; the hideout migration rewrote 99 settlements in `TAOM_Map/ModuleData/settlements.xml` to reference them, but `TAOM_Map/SubModule.xml` declared deps on Native/SandBoxCore/Sandbox/CustomBattle/StoryMode — NOT TAOM. Codex review caught it as HIGH after `/deep-review` missed it. Fixed by adding `<DependedModule Id="TAOM"/>` + the metadata (backup `SubModule.xml.bak`).
- **Prevent:** At authoring time, when writing an XML attribute in module A referencing an entity in module B (both TAOM-controlled), check `B/SubModule.xml` and add A to B's `<DependedModules>`. The launcher sees the explicit declaration, not the logical relationship — applies even when the dependency direction is "obvious." Pre-commit grep gate when editing TAOM_Map ModuleData. External modules (Native, SandBoxCore) have stable well-known load-order and are exempt. Deep-review Agent 5 should trace cross-module XML refs. **Note the LOTRLOME_Armory exception below — that producer is deliberately NOT declared.**
- **Source:** memory/feedback_cross_module_data_dependency_declaration.md

### LOTRLOME_Armory is deliberately NOT declared as a DependedModule — don't flag the gap
`Main/_Module/SubModule.xml` intentionally omits `LOTRLOME_Armory` (and other LOTR asset-only modules) from `<DependedModules>`, even though every TAOM troop XML references `sk_*` items defined there (1,124 refs in `troops_gondor.xml`, 506 in `troops_mordor.xml`, 324 in `troops_dale.xml`). Declaring it breaks the Bannerlord editor (`Win64_Shipping_wEditor`), which enforces module-set constraints the Armory modules don't satisfy. The setup relies on player load-order to ensure Armory loads first at runtime while keeping TAOM editable.
- **Why missed:** Live direction 2026-06-08 during deep-review of the Morannon troop tree — the data-flow agent flagged the missing dependency as a CRITICAL gap; the user confirmed the omission is intentional design, not a bug.
- **Prevent:** When a reviewer/data-flow agent flags `LOTRLOME_Armory` (or any other editor-incompatible asset-only Armory module) missing from `<DependedModules>` as CRITICAL, DROP the finding. Do NOT propose adding the declaration or opening a GitHub issue. This is a documented TAOM-specific exception to the general cross-module-dependency rule above and in `.claude/rules/harness-facts.md`.
- **Source:** memory/feedback_no_depended_module_for_lotrlome_armory.md

### Touching cultural identity means also updating the CC faction-map page (and every kingdom-enumerating config)
Any work touching cultural identity — `Main/Features/CulturalFeats/*`, the `<cultural_feats>` block of `taom_spcultures.xml`/`spcultures.xslt`, party-size/volunteer-respawn/notable-count/terrain-speed/garrison/militia/smithing/raid/morale/loyalty per-culture variants — MUST also update the matching faction in `Main/_Module/ModuleData/factionmap/factions.json`. The CC faction-map sidebar (Perks/Bonuses/Special Units/Strengths/Weaknesses) is the player's primary input when choosing a starting culture; if the in-game effect ships without a matching CC update, the UI lies. Broader: adding a NEW kingdom/culture means updating EVERY kingdom/culture-enumerating config — `taom_spkingdoms.xml`, `taom_spcultures.xml`, `characters/{clans,lords,heroes}.xml`, `diplomacy/diplomacy.json`, `factionmap/factions.json`, `charactercreation/cultures.json`, `execution/alignment.json`, recruitment pools (`VolunteerRecruitmentService` CultureMap), and the C# cultural-feat wiring.
- **Why missed:** Standing instruction 2026-06-01 — the user saw the Gondor CC page still reading the pre-feats "Dunedain Blood: Lords gain experience 10% faster." Separately, `alignment.json` was missed for all 4 new factions (2026-06-02, RCA `docs/reviews/rca-new-factions-2026-06-02.md` Phase 2/3 W1) and caught only by an independent completeness-audit asking "which kingdom-enumerating config has no row for the new factions?" — NOT by `/deep-review` (7 agents) nor Codex (xhigh), both of which reviewed the data that EXISTED rather than enumerating configs that SHOULD have entries. A missing `alignment.json` entry silently falls back to `Neutral`, breaking `TaomExecutionRelationModel` penalties and the `DiplomacyService.IsWarAllowed` same-alignment war-block.
- **Prevent:** When authoring/revising a cultural feat: land it, add to `docs/features/cultural-feats.md`, update the faction's `factions.json` entry (perks/bonuses/weaknesses with correct `positive:` flags), ship the JSON edit in the same/back-to-back commit. For XSLT-wrapped cultures (vlandia/Rohan, empire/Dunland, sturgia/Dale, battania/Khand, aserai/Harad, khuzait/Rhûn): trace whether `spcultures.xslt` OVERRIDES or PASS-THROUGH+APPENDS `<cultural_feats>`, and for each inherited feat decompile vanilla `DefaultCulturalFeats.Initialize` for the CONCRETE text + `EffectBonus` number rather than paraphrasing (Codex caught HIGH 1/2/3 in #260 Phase 2 — `battanian_forest_speed` is "50% less speed penalty + 15% sight range in forests" not "+15% party speed"; `battanian_slower_construction` is -10% not -15%; Sturgia has no forest-speed feat). Add "which kingdom-enumerating config has no row for the new factions?" to every new-faction review.
- **Source:** memory/feedback_faction_map_update_with_cultural_feats.md + docs/reviews/rca-new-factions-2026-06-02.md
- **Gated since 2026-10-18 (#818):** the rule above failed twice more for party size: Mordor's card kept
  "+10%" after its feat moved to 20% (`4f72e160e`, 2026-08-14), and the 10% cap left 13 cards at
  +40/+30/+20%. A shipped-data test beside `FactionMapDataTests` now compares every "party size"
  percentage on a faction card with the production `EffectBonus` parsed from `TaomCulturalFeats.cs`.
  Other feat kinds on the cards are still unguarded. Source: `docs/reviews/rca-wotr-war-rule-2026-10-18.md`
  "Second change".

### Ported data inherits upstream bugs — pair the fidelity diff with a vanilla-baseline parity audit
A "verbatim" 1-for-1 port of external mod data inherits the upstream's OWN defects: asset-name typos and coverage trims vs vanilla. A fidelity review diffs against the source, so it can NEVER catch what the source itself got wrong — and the 1.4.6 engine crashes on missing action/clip lookups that 1.2 tolerated. Always run BOTH reviews: fidelity diff (catches transcription drift) AND vanilla-baseline parity audit (catches inherited defects).
- **Why missed:** Chariot port 2026-06-12, RCA `docs/reviews/rca-chariot-2026-06-12.md` — ROT's `horse_jump_forwards` was a clip only ROT's packs carried (1.4.6 strict lookup = CTD class), and ROT flattened `base_set` inheritance and dropped 2 fall rows + 5 fall-chain mappings + 1 riderless idle row that vanilla horse carries.
- **Prevent:** When porting external data referencing vanilla assets, ENUMERATE and verify EVERY referenced asset name against vanilla (sampling ships typos). Pick the right baseline: ridden no-BT mounts (chariot) compare against the vanilla HORSE; BT predators compare against the warg (warg-parity law). Applying the spider's 45-row jump-table requirement to a ridden mount produced a false-positive HIGH that even adversarial verification confirmed — verifiers inherit the finder's baseline, so make them challenge the reference class, not just the evidence. A ported asset's OWN doc claiming a property holds for ALL elements is a CLAIM to re-verify against the artifacts (2 of N chariot gait clips were untagged despite `chariot.md` saying all carry `quad_movement`).
- **Source:** memory/feedback_ported_data_upstream_bugs_vanilla_baseline.md + docs/reviews/rca-chariot-2026-06-12.md

---

### A culture block cloned from vanilla ships vanilla CONTENT in every element nobody re-authored
`taom_spcultures.xml` is ~350 lines per culture, and the authoring effort goes to the elements a new
culture obviously needs (troops, party templates, notables, names). Elements that are *valid* with
vanilla values survive the clone untouched: all 14 town-owning cultures shipped
`<basic_mercenary_troops>` pointing at `eastern_mercenary`/`western_mercenary`/`sword_sisters_sister_t3`
(`Culture.neutral_culture`), so Minas Morgul's tavern sold "Hired Pike" for the life of the mod.
Refs that *resolve* are invisible to every validator — `validate_moduledata` checks that
`NPCCharacter.X` exists, not that X belongs to this world.
- **Why missed:** no crash, no log line, no validator, and the sibling element right above it
  (`caravan_guard`) *was* re-authored per culture — which made the tavern look correct on the 30% of
  daily rerolls that use it, hiding the other 70%. It surfaced only as a player screenshot. The
  identical-block signature was the tell: 14 byte-identical copies of a per-culture element is a clone
  artifact, never a decision.
- **Prevent:** when auditing a cloned data block, **diff the cultures against each other, not against
  the schema** — any element whose value is identical across every culture AND equal to vanilla's is
  unfinished until proven deliberate (`git grep -A3 '<element>' | sort | uniq -c`). Second trap in the
  same file: `RecruitmentCampaignBehavior` does not use the id you name — it **randomly walks
  `UpgradeTargets` from it** (each tier 1/1.5×), which is why a T2 root surfaced as its T4 upgrade. Any
  culture element the engine treats as a *root* rather than a *value* needs its whole reachable set
  audited, not just the named entry.
- **Source:** [tavern-mercenaries.md](../../features/tavern-mercenaries.md) (player report, 2026-07-26)

---

### A new custom culture with lords needs child/teen/lord/education equipment templates or new-game NREs
A new TAOM **custom** culture whose clans have lords MUST have entries in the four equipment-template files vanilla's `EquipmentSelectionModel` + childhood-education search by culture, or `InitialChildGeneration` → `HeroCreator.CreateChild` → `GetEquipmentForInitialChildrenGeneration` returns null from an empty culture-match list and NREs in `EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, null)`. Custom cultures inherit NONE of these for free; only XSLT/vanilla cultures do.
- **Why missed:** RCA issue #267 (2026-06-02) — the goblin/mistymountainorcs clone produced troops/npcs/equipment-sets/wanderers but missed all four template categories, so every new game crashed creating a goblin lord's child. `validate_moduledata` does NOT model culture→template-flag coverage and no review agent enumerated it. A "missing Armory item" hypothesis was refuted (a missing item yields an empty slot, not a null `Equipment`).
- **Prevent:** Author (or clone via `tools/insert_new_factions.py`) all four categories in `Main/_Module/ModuleData/equipmentsets/`: `taom_child_equipment_templates.xml` (`IsChildEquipmentTemplate`+`IsLordTemplate`), `taom_lord_template_equipment.xml` (adult `IsLordTemplate` + teen `IsTeenagerEquipmentTemplate`), `taom_education_equipment_templates.xml` (`child_education_equipments_stage_*_<culture>`). Regression-guarded by `ConfigIdValidationTests.ChildGenerationCultures_HaveChildTeenAndLordEquipmentTemplates`. Same "add a faction → update EVERY culture-keyed system" family as [[feedback_faction_map_update_with_cultural_feats]] and [[feedback_clone_leftover_display_text]].
- **Source:** memory/feedback_new_culture_equipment_templates_for_child_gen.md

### Re-themed vanilla cultures: purge the old mapping from EVERY tool, or reports and rebalances lie
TAOM re-themed vanilla `battania` to Khand (Variags, evil), but `rebalance_lords.CULTURE_MAP` still said battania→mirkwood from an earlier era. Every lord report folded 41 Variags into "mirkwood" (71 = 30 elves + 41 Variags), a rebalance would have handed them ELVEN cultural modifiers, and the real Woodland Realm (`Culture.mirkwood`) fell through the map to NO modifiers. Balance decisions were made off the polluted rows for two turns before the generator's `khand: culture_id=battania` entry exposed the conflict.
- **Why missed:** the map lived in a different tool from the one that re-themed the culture; nothing cross-checks `CULTURE_MAP` against `CULTURES[*]['culture_id']` or `taom_spcultures` renames. The polluted "mirkwood" row looked plausible (71 lords, mid-pack stats).
- **Prevent:** when a vanilla culture is re-themed, grep ALL of tools/ for the vanilla id and re-map every hit (fixed in 12b06e47 with the full mapping table in a comment: empire=dunland, sturgia=dale, vlandia=rohan, khuzait=rhun, battania=khand). When two tools disagree on a culture mapping, the generator's `culture_id` + `taom_spcultures.xml` rename are authoritative.
- **Source:** commit 12b06e47; #323 session 2026-07-02.
- **Recurrence (2026-10-23, Under the Eaves):** the design credited vanilla's `battanian_forest_speed` (+15 % sight in
  forest) to Dunland only; `battania` is Khand, which keeps the feat through `spcultures.xslt`. Read the feat holder from
  vanilla `spcultures.xml` and the xslt, not from the culture's theme. Source:
  `docs/reviews/rca-under-the-eaves-2026-10-23.md` finding 5.

### Balance passes on shared SkillSets: fork per-culture variants; average targets are pooled-exact only
Lord SkillSets are shared aggressively (the orc trio feeds 6 cultures; `taom_knight_skills` feeds 8). Editing a shared set in place bleeds the change into cultures outside the pass — so a per-culture balance change forks a variant (copy with only the balance skills changed) + `archetype_alias` + a repoint, leaving the base set untouched (verified byte-identical averages for the 6 bystander cultures in #326). Corollary: when several cultures SHARE their sets (3 elf realms, 4 north-orc cultures), a target average lands exactly only POOLED — per-culture results spread ±10 by set-mix composition, and forcing per-culture exactness would need absurd per-canonical residuals (Thranduil at Led ~500).
- **Why missed (near-miss class):** the first nerf draft planned in-place cuts to the orc trio before the usage scan showed mordor + isengard on the same sets; the elf boost would have hit 2 mirkwood lords still parked on `taom_dunland_raider_skills`.
- **Prevent:** every lord balance pass starts with the set-usage scan (culture × set × count, shared-outside flag), forks where shared, bumps culture-exclusive canonicals uniformly (preserves hand-tuned hierarchy order), and ends with the non-target-culture byte-identity check. Codified in `docs/ai-includes/lord-skills-authoring.md` "Per-culture balance variants".
- **Source:** #322/#323/#326 sessions 2026-07-02/03.

### Hand-curating a tiered data set: reserve the top of the RATIONED axis for named exemplars, and let an independent pass check the gradient
When assigning per-fief building levels (221 towns/castles onto lore+role tiers), fortifications is the "rationed" axis: `fort3` must be reserved for capitals + named legendary fortresses only, and culture-flavor deltas must NOT touch it (military flavor lifts siege/barracks, never walls). Two Mordor "major" castles (Barad Wath/Nûrn) got a manual `fort=3` override "because the name means tower" — giving ordinary keeps siege-parity with the four legendary Mordor fortresses and flattening the very tier gradient the standard exists to protect; simultaneously the flagship Rhûn city was under-walled (`fort2`) below the poorer Khand sub-capital (`fort3`).
- **Why missed:** the author sees each fief in isolation — a per-fief "tower → tall walls" call is locally defensible but globally flattens the top of the scale. The inconsistency is only visible when the whole axis is compared across tier-peers and factions at once.
- **Prevent:** pick ONE rationed axis per tiered data set and hard-reserve its max value for named exemplars + capitals; forbid auto-flavor from modifying it. Run an independent adversarial pass (the 7-bloc review workflow judging each value against its tier + cross-faction peers) — it caught all 3 deviations pre-apply. Same "single author can't self-see the seam" class as [[feedback_parallel_builder_shared_subproblems]].
- **Source:** settlement building-levels curation 2026-07-08; docs/features/settlement-building-levels.md; docs/reviews/settlement-buildings-audit-2026-07-08.md.

### Generated troop data: derive weapon identity from EQUIPMENT, never from name keywords — and never let the auditor share the generator's assumption
`rebalance_troops.py` decided weapon specialization from name keywords (`crossbow`/`arbalest` → Bow↔Crossbow swap; `axe`/`spear`/`sword` → melee shifts). Every crossbowman named Sharpshooter/Marksman/Scout/Sniper shipped Bow-top (12 troops, player-visible in the encyclopedia), every two-hander troop named Knight/Berserker/Champion inherited the polearm-biased baselines untouched (59 troops), the `naffatun` keyword swapped two javelin throwers who carry neither bow nor crossbow, and 6 troop names promised weapons the equipment lacked entirely (#344). `analyze_troop_balance.py` imported the same name-derived curve, so ideal == actual by construction — the auditor was structurally blind to the whole class.
- **Why missed:** the 2026-06-25 balance RCA verified curve consistency and refuted findings by name/role reasoning ("an archer shouldn't have Polearm") — the same name-based assumption that produced the bug also hid it. Nothing ever cross-referenced a troop's skills against its equipped items' weapon classes.
- **Prevent:** any generator inferring identity from display names must be driven by the authoritative data instead (`taom_schema.build_item_class_registry`: item id → skill class, reading BOTH vanilla `<Item Type>` and Armory `<CraftedItem crafting_template>` — zero `Type="TwoHandedWeapon"` items exist anywhere, all two-handers are crafted). Writers hard-fail when the authoritative source is unavailable; only read-only tools may degrade, loudly. When fixing generated data, permute in place against a frozen expected id set (abort on divergence / non-permutation) rather than re-running `--apply` over hand-tuned residuals. An auditor must not derive its "ideal" from the generator's own heuristic — give it an independent signal (here: equipment).
- **Source:** #340/#341/#344 session 2026-07-13; docs/features/troop-skill-balance.md "Equipment-driven weapon specialization".
### TAOM's six re-skinned cultures keep their VANILLA StringIds -- key configs on the id, never the display name
`Main/_Module/ModuleData/spcultures.xslt` re-skins the six vanilla cultures by overriding `<name>`, `<text>`, colors and troop refs -- it **never** overrides `id` (grep `attribute name="id"` returns 0 matches). So the real StringIds are: **Rohirrim = `vlandia`, Dunlendings = `empire`, Haradrim = `aserai`, Easterlings/Rhun = `khuzait`, Barding/Dale = `sturgia`, Variag/Khand = `battania`.** There is no culture with id `rohan`, `dunland`, `harad`, `rhun`, `dale` or `khand` -- `taom_spcultures.xml` declares 22 cultures and none of them are these. BannerBearers (2026-07-16) keyed its culture-to-banner map on the LOTR names; all six keys were dead, and six of the mod's highest-volume factions silently flew the generic Gondor standard.
- **Why missed:** the coverage audit regexed `taom_spcultures.xml` only, found 22 ids, *noticed Rohan was absent*, hypothesised "XSLT-transformed" -- and then wrote the config from the LOTR names without confirming what id the XSLT actually emits. A dead key in a `Dictionary<string,string>` is silent at every layer: not a type error, not a parse error, no engine warning; the lookup just misses and returns the fallback. `vanilla-data-comparison.md` documents this rename trap but is `paths:`-scoped to `settlements.xml` / `spcultures.xml` / `*.xslt`, so authoring a JSON config in a new feature folder never loaded it. The knowledge existed; the trigger did not fire.
- **Prevent:** any config that maps culture ids must key on the StringId, and must ship a test asserting **every key** resolves against the real culture set (`taom_spcultures.xml` ids plus the six vanilla re-skinned ids). Validate the KEY side, not just the value side -- validating ids/values is the reflex, and it passes while every key is dead. Generalises to any config keyed on ModuleData entity ids.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (finding 1, CRITICAL).
### A config's default/fallback value applies to the WHOLE set -- enumerate the set before choosing it
BannerBearers (2026-07-16) shipped `DefaultBannerItemId = "standard_of_duty_t1"` so unmapped cultures would still get a banner. 38 cultures are registered at runtime; the config mapped 28. The unmapped 10 -- `looters`, `sea_raiders`, `forest_bandits`, `desert_bandits`, `mountain_bandits`, `steppe_bandits`, `nord`, `vakken`, `darshi`, `neutral_culture` -- are vanilla leftovers still carrying ~99 live references in TAOM's own ModuleData. The "sensible default" therefore handed the **Gondorian Standard of Duty to every vanilla-culture bandit warband in the game.** Fixed by shipping `""` (fail closed): only explicitly-mapped cultures field standards.
- **Why missed:** the default was chosen for coverage ("everything gets a banner, nothing looks empty") without ever asking *what is in the set that isn't mapped*. The coverage audit asked "are my keys right?" -- a question about the 28 -- and never "how many are there?", a question about the 38. Note the sibling culture-id bug in the same feature was ALSO in this file: fixing six wrong keys says nothing about the cultures that were never keyed at all. All 5 deep-review agents missed it; it surfaced only when the orchestrator counted the registry while writing a Codex prompt.
- **Prevent:** for any config with a default/fallback that applies to unmatched entities, **enumerate the full entity set and read the unmatched remainder out loud** before choosing the default. Prefer fail-closed (empty/none) over fail-open (a plausible-looking value): a forgotten entity with NO value is a cosmetic absence; a forgotten entity with the WRONG value is a live bug wearing a correct-looking mask. Ship a test pinning the default AND asserting the known-leftover entities stay unmapped. TAOM-specific: the culture registry is ~38, NOT the 22 in `taom_spcultures.xml` -- vanilla's `SandBoxCore/ModuleData/spcultures.xml` contributes the rest and many are still referenced by live TAOM data.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (finding 7, HIGH).
### Swapping a mesh in `skins.xml` means swapping its MATERIALS too -- meshes are `sk_*`, materials are `m_*`
LOTRLOME mesh ids carry an `sk_` prefix (`sk_elf_basemesh_a1_head`) while the matching materials carry `m_` (`m_elf_basemesh_a1_head`), and the two live at different depths: meshes in the `<skin>` element's own attributes (`body_meta_mesh`, `face_meta_mesh`, `legs_mesh`, `hands_mesh`, `underwear_*`), materials in child elements hundreds of lines below (`<face_textures>`, `<mouth_textures>`, `<eyebrow_meshes>`, `<tattoo_materials>`). Re-pointing `face_meta_mesh` to `head_female_a` while `<face_textures>` still names `m_elf_basemesh_a1_head` renders a **garbled face** -- the elf material's UVs don't map onto the vanilla head mesh -- on a correct-looking body, with no error, no log line, and a perfectly well-formed file.
- **Why missed:** 2026-07-23 female-elf basemesh swap. Verification grepped the edited blocks for `sk_elf_` (the MESH prefix), got zero hits and reported "clean"; the surviving `m_elf_` material refs were never in the search space, and the broken face reached the user's screen. The search string was derived from the strings that had been EDITED rather than from the strings that could still be WRONG -- so it could only ever confirm the edit, never the result. Well-formedness checks were silent because every defect was semantically wrong and syntactically valid.
- **Prevent:** after any `skins.xml` mesh swap, search the block for the RACE TOKEN rather than a prefixed id -- `grep -oE '(sk_|m_)[a-z_]*(elf|dwarf|uruk|orc|goblin)[a-z0-9_]*'` over the block's line range must return empty. Better: parse both files and diff the whole `<skin>` subtree against the equivalent skin in `Native/ModuleData/skins.xml`; that single check surfaced the material mismatch, a dwarf mouth material and missing eyebrows in one pass, all of which the grep missed. Note no automated gate covers `skins.xml` -- `tools/Audit-MeshRefs.ps1` reads only `mesh=` attributes and never sees `body_meta_mesh=`/`face_meta_mesh=`.
- **Source:** docs/reviews/rca-elf-female-skins-2026-07-23.md

### Prefab folders have a hard entity budget — 131,072 `<game_entity>` across all loaded `Prefabs\` XML
The editor (and game) enqueues every `<game_entity>` from every loaded module's `Prefabs\*.xml` into a native parallel-load queue hard-capped at 131,072 items (chunk 4096 × 32 — EXACT, disassembled from the wEditor `TaleWorlds.Native.dll` queue push at RVA `0x7708F0`). Crossing it fires the `rglConcurrentQueue.h:882`/`:969` assert dialog at startup; **Ignore corrupts the queue** (loader hangs forever), Abort crashes at a *secondary* site (`0xf5e7b5`, null-global deref) that is what WER records — so the Event-Log offset does NOT name the real problem. TAOM_Map hit 132,378 entities on 2026-07-24 after ~40.7K entities of imported prefab packs landed in one batch.
- **Why missed:** the folder grew organically (49→80 MB over months) with no gate; the assert fires before engine logging initializes when it triggers during the early module scan (0-byte watchdog log, no rgl_log), so nothing searchable ever recorded it; and the assert text isn't documented anywhere public. The near-miss state (just under cap) was indistinguishable from healthy.
- **Prevent:** `python tools/check_prefab_budget.py` (warn >120K, error ≥cap) before adding prefab packs; scene-usage classification (`references.txt` `prefab` records + `scene.xscene prefab=` union + transitive closure) parks anything no scene uses in `Prefabs_Unused\` — see the re-enable workflow + inventory in the investigation doc. On any engine assert dialog: it's a paused pre-crash state — dump the process and copy the rgl logs BEFORE clicking anything, and never Ignore a queue/invariant assert.
- **Source:** docs/investigations/editor-rglconcurrentqueue-assert-2026-07.md

### When TAOM data feeds an engine consumer that validates nothing, diff the whole vanilla corpus for the implicit invariant — then pin it with a build-time test
`<banner_bearer_replacement_weapons>` is consumed by `SandboxBattleBannerBearersModel.GetBannerBearerReplacementWeapon` with a tier-match and **no weapon-class filter**; the engine equips the result alongside a `HeldInOffHand + DropOnWeaponChange` banner. Every vanilla culture ships only 1H swords there — an invariant that exists nowhere in schemas, docs, or code, only in the uniformity of vanilla's data. TAOM gave Mirkwood three `TwoHandedPolearm` CraftedItems (and Isengard two pikes); the first reinforcement banner-bearer spawn ~6 minutes into a siege hit the engine's unguarded native slot-4 read as a `0xC0000005` CTD (#360).
- **Why missed:** the culture data validated clean (`validate_moduledata` checks refs exist, not weapon-class semantics), the feature's own review checked that replacement weapons were *declared*, and the invariant is invisible per-file — it only appears when you ask "what do ALL vanilla cultures have in common here that TAOM broke?" No agent prompt asked that question.
- **Prevent:** when authoring data an engine model consumes without validation, enumerate the vanilla corpus for the same element and treat any uniform property (all 1H, all non-crafted, all a given Type) as a load-bearing invariant until the decompiled consumer proves otherwise; pin it with a build-time test classifying against the **installed** modules (`BannerBearerReplacementWeaponDataTests` is the template — game-dir resolution via `GameAssemblies`, `Assert.Inconclusive` off-machine). Sibling rule: "broadening an engine call re-opens every precondition its vanilla callers relied on" (adapters-taleworlds-api.md) — this is its data-side form, and the precondition scope is mission-lifetime, not just deployment-time.
- **Source:** docs/reviews/rca-banner-bearers-reinforcement-av-2026-07-25.md
### When one data layer overwrites another at runtime but tests only exercise the overwritten one, passing tests describe a configuration the game never runs
Gondor recruitment pools exist twice: `ModuleData/recruitment_pools/gondor.json` and the hand-written `InitializeGondorSettlements` C# fallback. The JSON overwrites `SettlementMap` at runtime, so the C# layer is live only in degraded mode — **and in the unit tests**, because the auto-loader resolves a game-relative path that does not exist in the test bin. The two silently diverged: the C# side stranded the whole 7-troop Ithil Guard line, pooled three ids the JSON never offered, and assigned `castle_EW10` the wrong region's troops. The drift was not merely undetected; it was encoded into passing `[DataRow]` roll expectations. A 2026-06-24 instance of the identical inversion (the Ithilien Ranger live at 0% while fallback tests stayed green) was fixed pointwise for that one troop instead of structurally.
- **Why missed:** the test-bin inversion is counter-intuitive — the harness exercises the *fallback* precisely because the production path needs a game install. Every per-file review sees two internally-consistent files; only a cross-layer comparison sees that they disagree. Completeness review cannot catch it either, since "tests exist and are green" is true and is the problem.
- **Prevent:** whenever a runtime loader OVERWRITES a compiled-in data layer, ship a lockstep test asserting the two encode the same distribution, comparing **normalised shares** rather than raw values (the layers legitimately use different scales). Treat a pointwise fix to one drifted entry as a signal to add the structural gate, not as the fix. Sibling rule: "a doc-vs-config consistency check cannot catch a defect present in both" (testing-qa.md) — same shape, different pair.
- **Source:** docs/reviews/rca-gondor-recruitment-2026-07-27.md (F3).

---

### Rarity is a tier signal, not an underuse signal

An equipment-variety sweep over the Erebor/Iron Hills rosters optimised for "spread the least-used items" and reached straight for end-tier exclusives — they are rare precisely BECAUSE only one level-46 troop wears them. 25 items dropped ten or more wearer levels; the royal warden's cuirass landed on a level-11 recruit (−35), and the strongest 1H axe in the culture spread from level-46-only down to level 21.
- **Why missed:** the objective function was inverted for exactly the items it most wanted to place, and every automated gate passed on the broken file — `validate_moduledata.py` PASS, `validate_all_troop_refs.py` PASS, build clean, 4,529 tests green. Referential integrity and tier sanity are orthogonal, and TAOM validates only the first.
- **Prevent:** when redistributing game content by usage frequency, derive a tier floor per item from the lowest-level entity already using it and never place below it. In an armoury with no tier field, the existing assignments ARE the tier data. Assert afterwards that no item's minimum wearer level decreased.
- **Source:** docs/reviews/rca-erebor-equipment-sweep-2026-07-30.md (F1–F4).

### A stat you cannot find on the item may live one indirection away

Dwarf melee weapons are `<CraftedItem>` elements with no `<Weapon>` child; reach and damage come from the referenced `CraftingPiece` `BladeData`. A stat comparison read `<Weapon>`, found nothing for the whole class, and silently compared nothing — so a 20-unit stub blade and a 44-unit greataxe scored identical, and a level-36 specialist was handed the stub while a level-21 crossbowman's sidearm got the greataxe.
- **Why missed:** the gap was noticed mid-implementation and guessed past — "stats derive from crafting pieces, likely comparable" — rather than looked up. `.claude/rules/troops.md` already mandates grepping weapon stats before tier-ordered picks; the rule was loaded, quoted, applied to ranged weapons, then not applied to melee because the stats were one indirection away instead of on the item.
- **Prevent:** treat an empty stat lookup across a whole item class as an unfinished lookup, never as "no constraint." Extend the grep-the-stats habit to piece tables for crafted items.
- **Source:** docs/reviews/rca-erebor-equipment-sweep-2026-07-30.md (F3).

### A ref that looks like a typo may be the asset's real name — check the TOC before correcting it

`wm_isengard_shield_a04` names `body_name="bo_capwm_isengard_shield_a02_clean"`, missing the underscore that all 224 sibling shields have. #352 makes a malformed `body_name` a hang, so the reflex is to correct it. The packaged PhysicsShape TOC says otherwise: `bo_capwm_isengard_shield_a02_clean` exists, and the corrected `bo_cap_wm_isengard_shield_a02_clean` exists in no `.tpac`. "Fixing" the XML would have created the exact infinite mission-load hang #352 documents. The same audit found `gond_shld4` using its full body as its own capsule — also unfixable, because no `bo_cap_wm_gondor_shield_a` was ever built.
- **Why missed:** #352's lesson is stated one-directionally — "the assets shipped fine, the refs were a suffix off" — which trains the reflex "malformed ref ⇒ fix the ref." A ref and its asset are a pair, and either half can be the odd one. `validate_mesh_refs.py` reported PASS on the misspelled name, which reads like a tool gap and is actually the answer.
- **Prevent:** before rewriting any `body_name` / `mesh` that looks wrong, query the TOC for BOTH spellings (`build_present_set(...).physicsshapes`). A PASS from `validate_mesh_refs.py` on a suspicious name is positive evidence the name is correct. Only names it flags `MISSING_BODY` are safe to rewrite — and when neither spelling resolves, the fix is to build the asset, not to guess a sibling's.
- **Source:** docs/reference/armory-shield-audit.md (shield `item_usage` audit, 2026-08-03).

### A ModuleData file the CLIENT engine tolerates can still be FATAL to the DEDICATED-SERVER engine

`LOTRLOME_Armory/ModuleData/action_sets.xml` carried 168 `<action>` elements parented by
`<action_sets>` instead of by an `<action_set>`. Twelve `as_<race>_female_villager_in_aserai_tavern`
sets — dwarf, uruk, uruk_hai, berserker, orc, nazghul, hill_troll, pale_uruk, cave_troll, dg_uruk,
goblin, saruman — were authored SELF-CLOSING, which orphaned the 14 female-conversation overrides
that belong nested inside each (vanilla's own `as_human_female_villager_in_aserai_tavern` nests
exactly those 14, in that order; all twelve TAOM groups matched it). Build **1.4.7.117484**, the
game client, tolerates the file in silence. Build **117131**, which TaleWorlds' dedicated-server
engine ships, throws `KeyNotFoundException` in `MBObjectManager.MergeElements` at schema path
`/action_sets/action` and dies on boot — which is why server operators had to fall back to the
single-player module order (Alliance.Wargs before LOTRLOME_Armory) or crash.
- **Why missed:** malformed structure that produces no symptom in play is not validated by playing,
  and every hour this file had ever received was on the client build. `audit_action_set_parity.py`
  asked whether each humanoid set carries the full `as_human_warrior` surface — a COVERAGE question —
  and had no opinion about parentage, so a file 168 elements structurally wrong passed it clean.
  Note the generator did **not** produce these: the broken sets sit outside
  `tools/generate_race_civilian_action_sets.py`'s `TAOM-CIVILIAN-COVERAGE:START/END` marker block and
  were hand-authored. Grepping for a generator is the obvious first move and it accuses the wrong
  component — sibling entry "A review finding's stated CAUSE can be wrong even when the finding is
  right" in [build-tooling-workflow.md](build-tooling-workflow.md).
- **Prevent:** a structural validator must assert the schema SHAPE, not merely that the file parses,
  and must exit non-zero so a gate can consume it — `audit_action_set_parity.py` now reports
  root-level `<action>` elements and exits 1 on them as well as on humanoid gaps. Repair with a fixer
  that is idempotent and updates the LIVE file and the tracked snapshot together
  (`tools/oneoff/fix_orphaned_tavern_conversation_actions.py` →
  `docs/reference/lotrlome-armory-snapshot/action_sets.xml`); 34,247 action elements and 1,226
  action_sets survived unchanged, only parentage moved. Generalise: when a data file feeds more than
  one engine BUILD, "it works in game" is evidence about one of them. A dedicated-server boot
  verifying this fix is still owed.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit c9455ec8

### A per-entity validity check cannot see a set-relative defect — a settlement entrance can be VALID and unreachable

`PathFaceRecord.IsValid()` returns **true** for all three settlement destinations reported wedging AI
parties in 2026-08-03 field testing: town_MM2's gate (676.8127, 994.5818, face 17541),
hideout_desert_7 (1072.412, 374.593, face 3928), castle_village_MM1_2 (725.024, 1032.055, face
17014) — all three byte-exact against the live `TAOM_Map/ModuleData/settlements.xml`. Nothing is
off-mesh. Each face simply belongs to a navmesh ISLAND the rest of the map has no path to, so every
AI tick targeting one fails its path query and the engine's only report is a repeating "Path finding
target is not valid" assert that names no settlement. This is the quiet cousin of the orphan-scene-
entity entry above: that one is an ABSENT entity producing a hard NRE for everyone, this one is a
PRESENT, well-formed entity producing a silent AI wedge.
- **Why missed:** every check available operates on one face at a time, and each of the three faces
  passes. Reachability is not a property of a face — it is a property of a face RELATIVE to the rest
  of the mesh — so no per-entity validator can express it, and the failure signal (an engine assert
  with no id in it) never reaches a log anyone reads.
- **Prevent:** compare against the SET. `PathFaceRecord.FaceIslandIndex` is the engine's own
  connected-component id — two faces with different indices have no path between them at any cost —
  so the main landmass is the island index the most settlements agree on, and any settlement
  disagreeing is unreachable. `taom.audit_settlement_entrances`
  (`Main/Features/DevConsole/Cheats/SettlementEntranceCheats.cs`) walks every settlement's entrance
  (`GatePosition` for towns/castles, else `Position`), flags the disagreements, and emits an
  engine-computed replacement from `IMapScene.GetAccessiblePointNearPosition` at widening radii
  1/2/4/8/16/32. **Status: the auditor ships, the corrected coordinates do not exist yet** — one
  in-game campaign run is needed to produce them, and they then go into the LIVE
  `TAOM_Map/ModuleData/settlements.xml`, never the repo's stale shadow at
  `Main/_Module/ModuleData/settlements.xml`.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 31405eb1

### A culture that owns no settlement is a latent CTD, not a cosmetic gap

`HeroSpawnCampaignBehavior.SpawnLordParty` (v1.4.7, lines 252-260) ends its spawn-settlement fallback
chain on `Settlement.All.First(x => x.Culture == hero.Culture)` — an unguarded `First`, not
`FirstOrDefault`. Reaching it needs two independent faults at once: the hero's map faction has no
`InitialHomeSettlement` (`GetBestSettlementToSpawnAround` weights own-faction settlements 10,000×
higher, so the mismatch branch above only fires for a landless faction), **and** the hero's culture
owns zero settlements. TAOM supplies the second fault at scale: `TAOM_Map/ModuleData/settlements.xslt`
deletes all 494 vanilla settlements and TAOM_Map's 988 replacements cover 27 of the 38 defined
cultures. Of the 11 landless cultures, five can sit on an `Occupation.Lord` hero — `battania` (TAOM's
Variag), `darshi`, `nord`, `vakken`, `neutral_culture`; the six bandit cultures are landless but
unreachable, because `GetBestAvailableCommander` filters on `Occupation.Lord` and bandit heroes are
`Occupation.Bandit`.
- **Why missed:** nothing fails at load, at validation, or for weeks of play — crash bundle
  `099f650c` is Summer 2 / 1084, past 90 in-game days. When it does fire it arrives from
  `CampaignEvents.DailyTickClan` with **no TAOM frame in the stack** (the bundle's own Harmony
  correlation shows no patch, TAOM's or any other mod's, on frames 0-11), so it reads as an engine or
  third-party bug rather than a TAOM data defect. The landless culture is not the whole cause either
  — it is one of two halves, and the other half (a faction with no `InitialHomeSettlement`) is
  contributed by a runtime clan-creating mod, which is why the same data sat harmless in every
  campaign that did not run one.
- **Prevent:** `tools/taom_schema.py` `_landless_cultures()` (pass 4b) now ERRORs `LANDLESS_CULTURE`
  for any culture used by an `occupation="Lord"` NPCCharacter, a `<Faction>` or a `<Kingdom>` in
  TAOM's ModuleData that owns no settlement. Treat "which settlements carry `culture="Culture.X"`?"
  as an authoring gate for every culture with lords, not a cosmetic question. The engine-side
  backstop is `Patch65_LandlessCultureSpawnGuard`, which repairs the *other* half of the
  precondition — data validation cannot cover a faction that a third-party mod creates at runtime.
- **Source:** #374 + [lord-spawn-guard.md](../../features/lord-spawn-guard.md) (crash bundle
  `099f650c`, 2026-08-04)

### A culture can be fully authored and still own nothing — "it validates" is not "it is usable"

TAOM's `battania` is the Variag/Khand culture: `{=TAOM_battania_culture}Variag`, a 7,297-char template
in `spcultures.xslt`, 26 `notable_templates`, 68 `NPCCharacter.*_khand` bindings that ALL resolve
against the full `NPCCharacter` registry, a kingdom, `clan_battania_1`..`_8`, `wolfskins`, plus 41 surviving
vanilla `Lord` characters and 18 TAOM-authored ones. It owned **zero settlements**: all 27 K-series
settlements carried `Culture.khuzait` (Easterlings) while Variag clans held ten of them, so Khand
produced Easterling notables, volunteer pools, guards and marketplace stock. Retagging 26 of them to
`Culture.battania` then activated bindings that had been dormant precisely *because* nothing carried
the culture — `basic_troop` was still vanilla `battanian_volunteer`, an id TAOM redefines nowhere, so
Sturlurtsa Khand would have garrisoned Calradian Battanian militia (fixed by repointing the five
militia/basic bindings + `default_party_template` at the Rhun roster those settlements already
produced).
- **Why missed:** every per-file check passes. `validate_moduledata` proves the 68 refs resolve; no
  check asks whether the culture is ever instantiated. `CultureConversion` could not repair it either
  — `CultureConversionService.RunDailyChecks` drains only records already in the store, and the store
  is seeded exclusively by `OnSettlementConquered`, so a settlement whose culture never matched its
  owner *from day 1* is never enqueued (the crash log confirms it: 90+ days, zero conversion lines).
  A `[CultureMarketplace] town_K1 (battania)` debug line read as proof conversion had already run;
  `TownRosterAdapter.GetCurrentCultureId` returns `settlement?.OwnerClan?.Culture?.StringId` — the
  OWNER's culture, not the settlement's. The diagnostic's label names a different field than its name
  implies.
- **Prevent:** the acceptance question for an authored culture is which settlements carry it, not
  whether its refs resolve. When a culture goes from 0 settlements to N, re-audit every element the
  clone left at vanilla values BEFORE shipping the retag — this is the deferred-detonation form of
  "A culture block cloned from vanilla ships vanilla CONTENT in every element nobody re-authored"
  above, where the vanilla leftovers stayed invisible for years because no settlement ever asked for
  them. Retag with an explicit id allowlist, never a prefix sweep: `castle_K4` is a genuine Easterling
  holding inside the K-series and a `town_K*`/`castle_K*` sweep would have taken it
  (`tools/oneoff/retag_khand_to_variag.py` — dry-run default, asserts the current culture before
  writing, idempotent).
- **Source:** #374 + [lord-spawn-guard.md](../../features/lord-spawn-guard.md)

---

---

### Derive a settlement id set from the relationship graph, never from an id-prefix convention
Migrating or retagging a settlement cluster (culture change, rebellion, map expansion) must enumerate its members from `<Village bound="Settlement.X">` / `owner=` — the actual graph — not from a naming convention like `village_K*`. TAOM's map uses TWO village naming schemes: `village_KN_M` hangs off town `town_KN`, and `castle_village_KN_M` hangs off castle `castle_KN`. A prefix-derived set silently drops the second family.
- **Why missed:** the Khand retag (#374, 2026-08-04) enumerated 26 ids from the `village_K*` convention and missed 18 `castle_village_K*`, splitting every Khand fief group across two cultures — a Variag castle whose villages spawn Easterling headmen (`NotablesCampaignBehavior` -> `settlement.Culture.NotableTemplates`) and draw the Easterling villager party template. Nothing enforced the village-culture ↔ bound-parent-culture relationship, so nothing complained. This is the shape the "you have verified a coincidence with good hygiene, not an invariant" entry above warns about: the property held 607/607 across the whole map purely by authoring discipline.
- **Prevent:** parse the settlement graph (`./Components/Village[@bound]` — it is nested under `<Components>`, NOT a direct child of `<Settlement>`, which is its own trap) and derive the id set from it. Then run a pre/post audit asserting village culture == bound-parent culture across ALL 607 bound villages; it takes ten lines and it is what proved both the break and the fix. Land the invariant as a `validate_moduledata.py` check in the same PR so the next retag cannot reintroduce it.
- **Source:** `docs/reviews/rca-landless-culture-spawn-2026-08-04.md` (deep-review M1, 2026-08-04)

### The troop roster is already a controlled experiment — read it as one before theorising

A visual defect reported as "all the X troops look wrong" arrives described in whatever vocabulary the
reporter had. That vocabulary silently becomes the investigation's scope. Before forming hypotheses,
tabulate the affected and unaffected troops against **every** factor that varies independently —
race, `face_key_template`, armour family, per-slot items — and look for a row that breaks the reported
correlation.

- **Why missed:** #389 was reported as "Uruk-Hai and berserkers", which maps cleanly onto two
  `skins.xml` race entries, so a 21-agent sweep with adversarial verification spent a day scoped to
  the race. The roster already contained the disproof: `urukhai_recruit` is race `uruk_hai`, uses
  `BodyProperty.fighter_uruk_hai`, wears an `sk_uruk_hai_*` body mesh — and renders correctly. It is
  the only Uruk-Hai troop with **no Head item**. One observation exonerated the race, the
  body-property template, the base-body meshes and the whole body-armour family at once.
- **Prevent:** build the factor matrix FIRST and name the troop that isolates each factor
  (in Isengard: `orc_warg_scout` = uruk race + orc body-property + non-uruk armour;
  `isengard_militia_*` = uruk race + human body-property; `isengard_orc_berserker` = orc race +
  berserker body-property; `urukhai_recruit` = uruk race, no helmet). Ask the reporter to open those
  specific troops rather than accepting the reported set as the true set.
- **Source:** #389 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

### `shader_compile_report.log` is a free mesh → material map (and one mesh has many rows)

`LOTRLOME_Armory/Shaders/D3D11/shader_compile_report.log` is plain text listing every compiled asset as
`mesh  material  shader  variantCount`. It answers "what material does this mesh actually use" without
a `.tpac` parser, and a **variant count far above the norm** (888 vs the usual 120) marks a *skin*
material, because skin materials compile the morph/skin permutations.

- **Why missed:** every prior asset sweep in #389 checked base-body meshes and never the equipment,
  and reached for binary tpac scans when a grep of this file would have answered it.
- **Prevent:** grep this file before decompiling or byte-scanning packages. **Never use `grep -m1`** —
  one mesh legitimately carries several material rows (a bracer includes hand geometry), and the first
  row alone is actively misleading. It is what exposed that every `sk_uruk_hai_helmet_*` bundles
  `m_uruk_hai_gloves_a1` + `m_uruk_hai_hands_a1` (888) alongside its helmet material, where the
  working `sk_gn_orc_mrd_helmet_light_a` control carries exactly one.
- **Source:** #389 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

### A bracketing constraint must be shown non-empty before you design to it

"Above the uruk blade, below hero kit" is worthless as a target if hero kit is already below the uruk
blade, which it is: `sm_uruk_sword_blade_a3` cuts at 3.74 and `wm_witch_king_sword_blade` at 3.50. A
whole weapon family shipped at 3.8 to 4.0 cut, beating every hero blade in the game, because the
bracket was adopted from two looked-up examples rather than from the sorted population.

- **Why missed:** anchoring on the two or three comparators already in hand, and treating "I checked
  some real examples" as "I checked the population". The blade that invalidated the premise was in a
  file already read that session.
- **Prevent:** before designing to a bracket, sort the actual population on the axis in question and
  confirm the bracket is non-empty. It is one script over data already on disk.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` finding 1.

### Item-tier correct and wearer-level correct are two different checks

Mapping mesh tier names one-to-one onto curve tiers is right for the ITEMS and says nothing about the
WEARER. A light-tier hood is perfectly statted and still wrong on a level-26 troop: the Black
Numenorean Initiate shipped at 50 total personal armour against a level-26 cohort median of 157, the
lowest of 157 troops at that level.

- **Why missed:** curve conformance was verified exactly (78/78 items matched `calculate_stats`) and
  read as "the armour is balanced". `derive_armor_tiers.py` cannot adjudicate it either, because
  `derive()` applies the id keyword before consulting the roster anchor, so a `_light_` id always
  reports `delta: 0`.
- **Prevent:** for every new troop, compare total personal armour against the other troops at the
  same `level=`. Compare across cultures too, not only within one: the same pass shipped shields
  above Gondor's ceiling while looking correct against Mordor's own ladder.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` findings 2 and 7.

### Never select a game item by what its name implies

`charger` sounds like a knight's warhorse and is slower and weaker-charging than `t2_empire_horse`
(speed 48 / charge 22 against 50 / 26). A tier-8 "promotion" therefore downgraded the mount.

- **Why missed:** mounts were picked by name semantics; the stat block was never opened.
- **Prevent:** read the stat block. The same rule retires invented values: six `merchant_cost`
  entries were authored without checking the field is only consumed for troops listed in
  `elite_emissary_config.xml` `<CultureOffers>`.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` findings 6 and 12.

### A new line whose display name contains a tier keyword is mis-tiered by the shared balance tooling

`rebalance_armor.detect_tier` keyed on an `elite_keywords` list containing the literal string
`'black numenorean'`. Every item in the new set is named `[Mordor] Black Numenorean <something>`, so a
**light** hood classified as elite: 45 of 78 mis-tiered, and `rebalance_armor.py --apply --cultures
mordor` would have flattened the whole set onto the elite row.

- **Why missed:** the question "what will the shared balance tooling make of this id prefix and this
  display-name convention?" was never asked.
- **Prevent:** when adding a culture or line, grep the keyword lists in `rebalance_armor.py`
  (`elite_keywords`, the lord/hero lists) for any word in the new display-name convention before
  authoring. A line name sitting in a tier-keyword list is the defect.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` finding 3.

### An authoring generator can emit three of four weapon descriptions and look complete
`sm_md_num_lance_a` shipped on 2026-08-18 (`2fcbef10`) registered under `TwoHandedPolearm`, `TwoHandedPolearm_Bracing` and `TwoHandedPolearm_Couchable`, and **not** under `OneHandedPolearm`. That is the one description whose usage set permits a shield, and `OneHandedPolearm` is listed first in Native's `TwoHandedPolearm` template, so it is also the one that decides the PRIMARY usage. The lance therefore resolved to `polearm_block_long_shield_thrust`, flagged `requires_no_shield`, on 8 cavalry rosters that all carry a shield. Nothing errors and nothing logs: the troop holds the lance through the pre-battle phase, because spawn wield is plain slot order, then draws its sidearm the instant the fight starts and never touches the lance again. This is the identical defect the four Dale spears had (#449), authored by hand; the point of this entry is that it arrived the second time out of a **generator**, three weeks later, in a culture nobody associated with Dale.
- **Why missed:** three of four is the shape that defeats review. A reviewer greps the new item's piece ids, finds them present in `weapon_descriptions.xslt`, and stops, because the registration plainly exists. Only counting which descriptions are missing surfaces it, and there is no natural prompt to do that. The bracing and couch registrations actively mislead here: they are the ones a lance obviously needs, so their presence reads as "the polearm wiring was done". The couch usage cannot rescue it either, since `polearm_couch` is `passive_usage` and only engages once the weapon is already wielded. And `ItemUsageSetFlags.RequiresNoShield` has exactly one managed consumer, a UI tooltip in `CampaignUIHelper.cs`; the AI behaviour that refuses the weapon is native, so no decompile search for the flag leads to the code that acts on it.
- **Prevent:** `python tools/audit_polearm_shield_parity.py` resolves each crafted weapon's primary usage the way `Crafting.cs:566-608` does and fails on any roster pairing a shield with a `requires_no_shield` polearm. Run it after **any** weapon-authoring generator, not only after hand edits, and treat the generator itself as the thing under test. When a new crafted weapon lands, enumerate the descriptions it is *absent* from rather than confirming the ones it is present in. The registration itself belongs in `tools/register_one_handed_polearms.py`: add the item id to `ONE_HANDED_ITEMS`, never hand-edit the Armory XSLT, since that file is not in this repo and a module refresh reverts it silently.
- **Sibling entries:** same family as "The lance must exclude `swing`" in [black-numenorean.md](../../features/black-numenorean.md) and `rca-crafting-usage-features-2026-07-26.md` (20 mace heads). All three are one root cause: a crafted weapon's behaviour is assembled from description membership and usage-feature tokens, never declared on the item, so an incomplete assembly is silent by construction.
- **Source:** 2026-08-20, merging PR #447. The gate the PR added found this on its first run against trunk.

### Reusing a vanilla lord id silently inherits its sex, and the beard block is what renders
TAOM reuses vanilla NPCCharacter ids for entirely different characters. `lord_WE8_c` is vanilla's
Icratia, a woman, reused for Pelendur son of Golasgil. `lord_1_46_1` is vanilla's Seorgys, a man,
reused for Thorwen, Malrior's wife. `lord_4_6` is Countess Calatild, reused for Grimbold of
Grimslade. In all three the rename landed and `is_female` did not, so the roster shipped a man
rendered as a woman and two women rendered as men. Two Lothlorien elf-ladies (`lord_L2_5`
Nimlothiel, `lord_L3_3` Silivren) had the same shape from a different route: `is_female="true"` on
`taom_elf_lady_skills`, and a `<beard_tags>` block left in the face.

- **Why missed:** `is_female` is one attribute in a 200-line block, and every OTHER layer had already
  been updated, which is what makes this class invisible. The registry, all 12 language files, the
  encyclopedia bio and the `father`/`mother` wiring in `heroes.xslt` all described Pelendur as
  Golasgil's son while the character data said woman. Reviewing any one of those layers confirms the
  intent and never reaches the defect. The second trap is that `is_female` alone does not undress a
  character: `<beard_tags>` is what actually renders facial hair, so flipping the attribute without
  deleting the block leaves a bearded woman, and deleting the block without the attribute leaves a
  clean-shaven man the engine still treats as female.
- **Prevent:** `TAOM.Tests/Core/LordNameAndSexConsistencyTests.cs` asserts no `is_female="true"` lord
  carries `<beard_tags>` (it accepts the six `is_female="True"` entries too, since the engine's bool
  parse tolerates either casing). Nothing else can see this: `validate_moduledata.py` has no rule
  touching sex, and the body-properties key is authored inline rather than as a `BodyProperty.*`
  reference, so `BROKEN_BODY_PROPERTY_REF` never fires on a female key worn by a man. When you reuse
  a vanilla id, treat `is_female`, `<beard_tags>` and the `<BodyProperties key=>` as one unit and
  change all three or none. The prose is the spec: the bio in `heroes.xslt` and
  `taom_xslt_strings.xml` says son / daughter / wife, and it is the cheapest thing to check against.
- **Source:** 2026-08-28, `a00086da`; the same class shipped three weeks earlier as `3c7f4e25`
  (Grimbold) with no lesson recorded, which is why it recurred.

### A live Armory edit that names something a TAOM build defines goes on at deploy, not when it is written (elf voice, 2026-11-23)

- **Why missed:** the plan listed "bind the live Armory and the snapshot" as one step of the data work, and its risk
  section named only KAOE as a module without the new voice definition. Nobody asked what the game folder itself
  held: the deployed TAOM was a trunk build, so for one hour the live `skins.xml` named `elf_01` and no loaded
  module defined it. Native logs `Voice def can not be found` and stores a null entry in the pool; what an agent
  does with it is not established. The XML lens of the review found it; no game session ran in that hour.
- **Prevent:** an Armory or `TAOM_Map` edit that refers to an id, a voice, an action or an item that only the
  change's own build defines is written to the repo snapshot in the change and to the live file after that build
  is deployed. Before a live write, list every module set that loads the live file (the deployed TAOM, KAOE, each
  worktree build that can be deployed over it) and check that each defines what the edit names. The gate that
  compares live with the snapshot then fails on the checkout until the edit is on, and its message gives the order.
- **Source:** `/deep-review` of #1568, 2026-11-23; `docs/reference/lotrlome-armory-snapshot/README.md`, the elf
  combat voice section; `docs/features/kingdom-voices.md`, "Known defects".

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../../ai-includes/orientation.md)
- [docs/features/faction-map.md](../../features/faction-map.md)
- [docs/INDEX.md](../../INDEX.md)
- [docs/modding/clans.md](../../modding/clans.md)
- [docs/modding/editing-safely.md](../../modding/editing-safely.md)
- [docs/modding/troubleshooting.md](../../modding/troubleshooting.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/xslt-moduledata.md](./xslt-moduledata.md)
- [docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md](../rca-custom-battle-bannerless-factions-2026-10-02.md)
- [docs/reviews/rca-townsfolk-sex-2026-09-06.md](../rca-townsfolk-sex-2026-09-06.md)

<!-- backlinks-end -->
### A mesh validator that resolves against cooked packs cannot see art deleted after the last cook

`validate_mesh_refs.py` builds its present-set from `AssetPackages/pack0-9.tpac`. Those are
rebuilt only on an explicit re-cook, so art deleted from `Assets/` or `AssetSources/` keeps
shipping from a stale pack. On 2026-08-28 four asset-repo commits deleted 755 files and the
validator still returned `PASS: no mesh-reference issues found`, sitting on top of 179
already-deleted meshes that 149 item references still named. The breakage was one re-cook away
and invisible until then.
- **Why missed:** the tool was trusted as "the mesh check" without asking which tree it reads. A
  `PASS` is a strong signal and nothing distinguished it from a `PASS` on genuinely clean data.
- **Prevent:** treat the two trees as separate sources of truth and diff them. `AssetPackages`
  minus `Assets` is art that is gone but still shipping (breaks at the next cook); `Assets` minus
  `AssetPackages` is art imported but not cooked (renders naked NOW). Both are real defects and
  they are opposite, so a tool reporting one must not be read as covering the other. The two
  questions also give different counts on purpose: "imported but not cooked" is wider than
  "referenced by an item and not cooked", because the latter only walks item XML.
- **Source:** docs/features/armoury-mesh-cleanup.md; tools/audit_deleted_mesh_impact.py.

### Regional armour sets have uneven slot coverage, so "their own region's gear" is not always possible

Re-dressing the five named Gondor lords from their own regions looked like a lookup and was not.
Measured 2026-08-28: **Dol Amroth is the only Gondor region shipping all five slots.** Lamedon and
Anfalas ship no gloves, greaves or cape at all; Lossarnach and Pinnath Gelin ship no greaves.
Anfalas ships only infantry gear, so its own top tier is heavy rather than lord.
- **Why missed:** the culture reads as complete because body and head armour are well covered in
  every region, and those are the slots checked first. Gloves, greaves and capes are authored far
  more sparsely, and nothing surfaces the gap until a specific slot has to be filled.
- **Prevent:** before promising region-faithful equipment, enumerate surviving items per region
  AND per slot, with armour values, and decide the fallback explicitly (here the generic lord-tier
  Serelond bracer and greaves). Also compare tiers before swapping: the bespoke lord pieces were
  85 body / 50 head / 35 gloves and nothing any region ships exceeds 70 / 41 / 27, so the swap was
  a real nerf that had to be stated rather than discovered later.
- **Source:** docs/features/armoury-mesh-cleanup.md; docs/reference/armory-guide.md.
### A many-to-few remap silently destroys variety wherever one entity referenced two of the folded ids

Collapsing 5 Rohan crafted spears into 2 left `rohan_edoras_golden_hall_supreme_rider` with three
equipment rosters that previously offered two different spears and now offer the same one. Nothing
caught it: `validate_moduledata` passes because every `Item.X` still resolves, the polearm/shield
gate passes because the troop can still draw the weapon, and the data-flow trace passes because the
piece-to-item-to-troop chain genuinely is intact. The defect is not a broken reference, it is a
degenerate one.
- **Why missed:** every existing gate asks a RESOLUTION question ("does this id resolve", "can this
  troop use it"). None asks a COMPOSITION question ("does this entity now hold the same item
  twice"). Reference-level validation is structurally blind to it, so five of six review agents
  passed the change; only the agent that diffed per-troop instead of per-reference saw it.
- **Prevent:** for any migration that folds N ids into M < N, enumerate the affected entities and
  diff their id MULTISET before and after, not just the set of live references. Report any entity
  whose distinct-item count dropped. Do this before applying, because after the fact the
  pre-change composition only survives in a backup. And do not "fix" it by re-diversifying on the
  fly: substituting a different item to restore variety changes that entity's stats, which is a
  balance decision, not a data repair.
- **Source:** docs/reviews/rca-rohan-spear-reforge-2026-08-28.md finding 4.

### Read the mesh names out of the tpac; the FBX filename is not the id

Rohan's new spear art ships as `SM_Ro_Rohan_Spear_A.fbx`, and the tpac stores
`sm_ro_rohan_spear_blade_a`. Authoring the CamelCase form the artist hands you resolves to nothing,
silently: no error, no log line, the crafting piece simply never loads.
- **Why missed:** it wasn't, this time, but only because the workflow doc's Step C says to extract
  the authoritative strings from the `.tpac` and the extraction was actually run. The trap is that
  every human-facing artifact (the FBX, the asset folder, the artist's message) carries the
  CamelCase form, so the wrong string is the one in front of you.
- **Prevent:** `grep -aoE` the `_geo.tpac` for the mesh and `bo_` names and author from that output,
  every time. Related: TAOM crafting-piece ids use BOTH `wm_` (36) and `sm_` (22) prefixes and no
  tooling keys off either, so matching the tpac's prefix is safe.
- **Source:** docs/reviews/rca-rohan-spear-reforge-2026-08-28.md; docs/ai-includes/weapon-creation-workflow.md Step C.

### Before changing a reward threshold, enumerate what is attainable WITHOUT earning it
Lowering the band that pays a reward is a one-integer edit whose consequence lives in the scoring
function, not in the diff. Paying enlistment trust from the `solid` merit band (minScore 40) silently
started paying two populations that never fought: a player who quits the battle with a full kill
count banks 45, because the left-field penalty cancels only the survival term and kills, cohesion,
proximity, engagement and role fit all survive the exit; and a soldier who merely stands inside his
own line banks survival 25 + cohesion 15 = 40 with no kills and no engagement at all. Both reachable
in ordinary play, neither visible in a diff that changed one character.
- **Why missed:** the change was costed as "one integer, one band". The author verified the mechanism (does the reward now flow?) and not the population (who else does it now flow to?). Nothing in the reviewable artifact showed the attainable-score distribution.
- **Prevent:** for any threshold that gates a reward, write down the maximum score attainable by each way of NOT doing the thing the reward is for (quitting, standing still, dying early, auto-resolving) and assert the threshold sits above all of them. Pin it as a test that reads the SHIPPED config, and pin the positive side too (someone who does the thing must still clear it), or "no free reward" is satisfiable by paying nobody. Config comments recording such a ceiling are claims: re-derive the sum before trusting one, since the comment here reached its number by leaving kills out.
- **Source:** docs/reviews/rca-enlistment-standing-2026-08-28.md finding H1 (#520). Reproduced in play within three campaign hours of shipping: a zero-kill battle scored 46 with cohesion saturated and engagement near 0.2, landing inside the band that the reverted change would have had pay standing.

### A skill-check row that names only a specialist skill is unwinnable, not hard
Ten of thirteen enlistment field duties gated on Scouting, Charm, Steward or Tactics, which a warrior
hero carries at 0 for an entire campaign. Against a d51 roll, eight rows needed more than a natural
maximum: not punishing, impossible, and each attempt charged standing. The suite stayed green for
months because the reachability test assumed `UntrainedSkill = 10`, a number described in its own
comment as "roughly a fresh hero's untrained value" and which no log has ever produced.
- **Why missed:** the floor's assumption was authored alongside the rows it protects, so it flattered them. A constant that decides whether a test can fail is part of the test's claim and needs the same evidence as any other.
- **Prevent:** model the WEAKEST player a row's own gates admit, and for an untrained skill that is 0. Where a check should get easier with service, name a second skill the player provably accrues (in TAOM, `RunDailyTick` grants Leadership 10 XP/day to every enlisted player regardless of assignment) rather than lowering difficulty alone. Also assert a minimum pass probability: "passable at all" admits a 1-in-51 row, which in play is indistinguishable from a broken one.
- **Source:** docs/reviews/rca-enlistment-standing-2026-08-28.md findings M4 and the #438 root cause (#520).

### Cloning a culture's troop tree to promote it ships a duplicate faction, and reachability hides it
Promoting a kingdom out of a borrowed culture gave Blue Craig and the Misty Mountain Orcs a full
copy of the goblin tree each. Neither copy ever diverged. Blue Craig's differed from the source in
the `culture=` attribute and one display name; the Orc-host's added a race tag and different skill
numbers but kept the same 23 troops, the same upgrade graph and a byte-identical equipment list. In
play that is two kingdoms called "Goblins" fielding units a player cannot tell apart, and an
encyclopedia listing 69 near-identical goblin entries.
- **Why missed:** every gate that could have caught it measures reachability, not distinctness. `validate_moduledata.py` proved each ref resolved, `CulturePartyTemplateTests` proved each culture bound a TAOM template, and the volunteer-pool test proved every troop was recruitable. All three pass perfectly on a duplicate, because a duplicate is fully wired by construction. The one player-facing surface that would have shown it, the encyclopedia, walks `CharacterObject.All` and never asks whether two rows are the same unit twice.
- **Prevent:** when a clone script copies a troop tree, treat the copy as a debt with a due date, not as content. Before it ships, either author the divergence or point the new culture at the source tree, which is a supported and test-blessed pattern (Lothlorien fields Rivendell's whole, Umbar fields Harad's and keeps `umbar_elite`). A cheap standing check is to normalise the id prefix away and diff the troop files: 112 differing lines out of 2455 is not a second faction. Note that orphaning a duplicate is NOT enough to hide it, since the encyclopedia ignores reachability; the attribute for that is `is_hidden_encyclopedia`, not `hidden_in_encyclopedia`.
- **Source:** the 2026-08-29 goblin tree merge. Origin recorded in `tools/promote_borrowed_cultures.py`, which states plainly that both kingdoms previously ran on their host culture.

### A data rule derived from the cases in front of you is calibrated, not proven
One pass produced four instances of the same shape. A registry sync compared a trimmed value
against an untrimmed one, which is safe only if no value carries stray whitespace: six did, and
twelve languages lost real translations. "The translations already carry the accents, so an
accent-only English change needs no re-translation" was verified against Théoden and Éomer and
applied to Rhûn, Khand and Harad, where 23 of 28 keys were left permanently misspelled. A merge
model was inferred from a load-order fact rather than read out of the engine. A parse floor of
"> 1000" was picked against 1400 rows without asking which source contributes which rows, leaving
an entire stylesheet able to stop matching while the gate stayed green.
- **Why missed:** each rule was true of every case its author had looked at. Nothing prompted a
  check of the complement, and a passing result looks the same whether the rule holds everywhere or
  only on the sample.
- **Prevent:** when you derive a data rule from examples, write down the population you checked and
  then check the complement before generalising. If the rule encodes engine behaviour, decompile the
  engine instead of inferring from an adjacent fact. If it is a threshold, derive it per source so
  it cannot be satisfied by the wrong half of the data. Normalise both sides of any comparison, or
  neither.
- **Source:** the 2026-08-29 lord identity reconciliation, `docs/reviews/rca-lord-identity-2026-08-29.md`.

### A translation row that merely RESEMBLES the English is invisible to the pipeline forever
Four biographies were written into the twelve language files before a later step added diacritics
to the English, leaving `Grima Grimmoding` against a registry that had moved to `Gríma Grimmóding`.
The translator's discovery gate is `cur_text == eng_text`, so a near-miss is never staged again;
`--sync-ids` does not help because the key is present rather than missing; and the cache is keyed on
`string_id` alone, so a rebuild re-emits the same near-miss. The rows would have shipped as mangled
English in all twelve languages permanently, with no diagnostic anywhere and
`LanguageFileCoverageTests` green throughout, because presence is all it checks.
- **Why missed:** the rows were correct when written. They went stale because a later edit touched
  only the English and the registry. No gate looked for the near-miss, and the exact-match one
  cannot: an untranslated row is legitimately identical to its English.
- **Prevent:** when a reset writes English into a language file, copy the registry's BYTES rather
  than retyping the sentence, and do it after any pass that edits the English. `AccentStrippedTranslationTests`
  now fails on any row that is a diacritic-fold of its English, which a real translation never is.
- **Source:** the same pass. Related: RCA #388, the cache serving old wording back.

### An XSLT template that does not strip an attribute inherits vanilla's, and no repo test can see it
`heroes.xslt` overlays vanilla `heroes.xml` with `<xsl:copy>` plus an `@*[local-name() != ...]`
filter. Every attribute the filter does not name is copied from vanilla, and where TAOM has reused
a vanilla id for a different character, vanilla's value describes somebody else. Shipped result:
Gríma Wormtongue married to Éowyn with three children by her, Erkenbrand married to his own bearded
son, Duilin married to the woman the same template calls his mother, and three of Grimbold's
children with a female father and a male mother.
- **Why missed:** the inherited value exists nowhere in the repo, so a test that reads the markup is
  looking at a file that does not contain the bug. A first pass of gates built exactly that way went
  green on all six family invariants while eight of these were still live.
- **Prevent:** for data that reaches the game through a transform, assert on the transform's OUTPUT.
  `LordFamilyTransformTests` runs both stylesheets over the real vanilla documents with
  `XslCompiledTransform` and checks the graph the engine computes, skipping where the game is not
  installed. The authoring rule that goes with it: a template that assigns `spouse`, `father` or
  `mother` to a reused vanilla id must strip every family attribute it does not itself set.
- **Source:** the 2026-08-29 lord identity reconciliation. `docs/features/lord-identity-reconciliation.md`.

### A regex that pins attribute order silently halves a data gate's reach
`LordNameAndSexConsistencyTests` matched `<NPCCharacter id="..." name="{=...}..."`, which requires
`id` first and `name` second. Of 1184 entries in `characters/lords.xml`, 584 matched. The 600 it
skipped are the ones written `id="..." race="..." name="..."`, which is the entire Dol Guldur,
Isengard and Mordor roster: every orc and uruk in the mod. The gate had been reporting zero drift
across a population it was not reading.
- **Why missed:** a passing data gate looks identical whether it read everything or half of
  everything. Nothing prints the denominator.
- **Prevent:** parse attributes order-independently, and assert the population size the parse found
  (`Assert.IsTrue(lords.Count > 1000)`) so a shape change fails loudly instead of quietly shrinking
  the sample. Worth auditing any other data test whose regex bakes in attribute order.
- **Source:** the 2026-08-29 lord identity reconciliation.

### The same character authored twice, once with a name and once with a biography
Five Rohirrim (Théodwyn, Éowyn, Elfgrim, Herubrand, Siegeberht) existed as correctly named
`<NPCCharacter>` entries AND as biographies attached to entirely different vanilla ids. Three of the
correctly named ones had no `<Hero>` entry, so they never entered a campaign at all: Éowyn Eoforing
is fully authored, fully equipped, and has never once existed in play. The same shape turned up in
Isengard (Zorlag, Rukthar, Drûgash) and for a second lord named Duilin.
- **Why missed:** the two halves are separate files with separate authors and no cross-check, and a
  lord with no `<Hero>` entry produces no error, no warning and no encyclopedia row. It is invisible
  rather than wrong.
- **Prevent:** gate that every lord either has a `<Hero>` entry or is on a named exclusion list, and
  make the list self-expiring (a second assertion fails when an exclusion stops being needed). When
  a biography names somebody the data does not, search the roster for that name before renaming
  anything: the character usually already exists, and reattaching the prose keeps the twelve
  translations as a key rename instead of throwing them away.
- **Source:** the 2026-08-29 lord identity reconciliation, which added 36 missing `<Hero>` entries
  and left 23 excluded for want of a derivable clan.

### A pool-composition tool that never filtered mercenaries was hidden by pool ordering
`tools/build_clan_specs.py` excluded `_boss` troops from the roster pool but not `_merc` ones, so
tavern mercenaries were always eligible for a lord's party template. No shipped spec contained one,
which read as evidence the filter was unnecessary. It was luck: the composer draws by group and
band, and the merc leaf simply never won a slot. Pointing one culture at another culture's pool
shifted the ordering and two clan rosters immediately picked up `goblin_fighter_merc`.
- **Why missed:** absence of the bug in output was mistaken for absence of the bug. A latent filter gap in a seeded, order-sensitive generator produces clean output until an unrelated input change perturbs the order.
- **Prevent:** when a generator has an exclusion list, check it against the definitive list of things that should be excluded rather than against its current output. Here the authoritative list already existed in a test: `VolunteerRecruitmentServiceTests.IsIntentionallyUnrecruited` names `_militia_`, `_boss` and `_merc`, and the tool knew about only one of the three.
- **Source:** the 2026-08-29 goblin tree merge, caught by `generate_clan_heraldry.py`'s own drift gate refusing to regenerate.
- **Second instance (#628, 2026-09-19):** `initial_child_generation.json` `excluded_cultures` listed the four orc cultures that existed when it was written; `goblin`, `mistymountainorcs` and `bluecraig` came later and were never added, so every one of their clans started the campaign topped up with children. Now gated both ways by `ShippedFertilityConfigTests`: the orc cultures are derived from `cultures.json` and must all be excluded, and every excluded id must name a real culture. `docs/reviews/rca-race-fertility-2026-09-19.md` item B.

### A name substring stood in for a binding, and the one false positive was the worst troop in the game
`rebalance_troops.is_militia` decided militia by name (`militia` plus spearman/archer/veteran).
Militia deliberately take the level-21 baseline whatever their real level, so a false positive does
not produce a small error, it produces a level-11 troop wearing level-21 stats.
`gondor_ano_archer_militia` was that troop: a plain Anorien line unit, never bound as a culture
militia troop, which then out-statted its own level-16 upgrade target on seven of its eight skills, -145 total
(Riding was already equal on both).
One false positive across 871 troops, and it was the single worst upgrade edge in the mod.
- **Why missed:** the heuristic was right 60 times out of 61, which is exactly the hit rate that
  stops anyone re-examining it. The authoritative list already existed one file away, as the
  `militia_troop` / `melee_militia_troop` / `ranged_militia_troop` bindings in `taom_spcultures.xml`
  and `spcultures.xslt`.
- **Prevent:** when a rule keys off a category, read the file that DEFINES the category. A name is a
  label an author types; a binding is a fact the engine consumes. This is the third time (#340, #341,
  #522): crossbowmen named "Sharpshooter", two-handers named "Knight", and now a line troop named
  "Militia". Assert the derived set's size so a rename fails loudly instead of widening the match.
- **Source:** #522, the 2026-08-30 troop upgrade regression fix.

### A gate that excludes the category the bug lives in reports zero forever
`analyze_troop_balance.check_monotonicity` excluded every militia troop, because militia
out-statting their level is intentional. That exclusion is also where the mis-detected militia sat,
so the check printed "0 inversions" for two months with a -145 upgrade edge inside its own blind
spot. Running the fixed check against the unchanged pre-fix data names the bug on the first run.
- **Why missed:** the exclusion was written for a real reason and documented as intentional, so
  every later reader accepted it. Nothing distinguishes "excluded because it is fine" from
  "excluded, and therefore never examined".
- **Prevent:** exempt the EDGE, not the entity. Militia-to-militia is genuinely flat by design;
  a militia that feeds a real line is an ordinary upgrade and must be checked. Whenever an exemption
  is added, ask what a bug hiding inside it would look like, and whether anything else would catch it.
- **Source:** #522.

### default_group is data the curve trusts, and nothing checked it against the equipment
`dg_warg_red_fang` was tagged `HorseArcher` while carrying sword, halberd and shield and no ranged
weapon at all, so the skill curve handed it Bow 240. Its parent and its child are both `Cavalry`
with Bow 25 and 40, which is where the -200 drop came from. It was the only HorseArcher in the mod
carrying nothing ranged.
- **Why missed:** `default_group` drives the battlefield formation AND the skill curve, but the two
  consumers never compare notes, and the troop looked correct in play because the engine picks the
  formation from equipment for the cases that matter. The wrong number was only visible in the
  encyclopedia.
- **Prevent:** the registry that answers this already exists. `taom_schema.build_item_class_registry`
  plus `rebalance_troops.troop_weapon_classes` will tell you what a troop actually carries in one
  call; a Ranged or HorseArcher troop carrying no Bow, Crossbow or Throwing item is worth a look
  (five javelin skirmishers are legitimate, so it is a review prompt, not an error).
- **Source:** #522.

### A missing dictionary key rebaselines a whole faction and raises no error
Lindon was the only culture file with no `CULTURAL_MODS` entry, so the formula ran against it with a
zero modifier. 27 of its 30 troops have a Rivendell twin carrying identical skill values, so the first
`--apply` after that gap opened would have stripped the high-elf tuning off the entire faction, in a
commit whose stated purpose was something else entirely. It surfaced only because a diff that should
have been 30 lines came out at 478.
- **Why missed:** `dict.get(key, {})` is the normal way to write an optional modifier, and it makes
  "this culture has no identity" and "somebody forgot to add this culture" the same value.
- **Prevent:** assert that every culture file resolves to a key that exists. Read the diff size per
  file before accepting a data-tool run: a file that moves an order of magnitude more than the tool
  said it would is the tool doing something you did not ask for.
- **Source:** #522, caught mid-apply and reverted before it shipped.

### A rebaseline tool with no clamp-only mode turns a bug fix into a roster-wide rebalance
The fix for the upgrade regressions needed one thing from `rebalance_troops.py`: raise a target to
its source. The only write mode was `--apply`, which recomputes the whole curve first, so the run
also rebaselined about 40 deliberately off-curve troops that had nothing to do with the bug: the
`gondor_loss_noble` line the doc explicitly says not to apply over (#343), the hand-authored Black
Numenoreans, the dwarf ram riders, and `mistymountainorcs_bolgs_ironfang`. All of it would have
shipped inside a commit titled "fix upgrade regressions".
- **Why missed:** the tool did exactly what it documents. Nothing was broken; the mode was simply
  wider than the task, and "run the tool" felt like the whole job.
- **Prevent:** before accepting a data-tool run, count the troops whose values went DOWN and name
  every one of them. A fix that only ever raises should have a lowered-set you can list on one line
  (here: the two deliberately reclassified troops). Split the mode when the tool cannot express
  the narrower intent: `--fix-monotonicity` now clamps from what is on disk, `--apply` still
  rebaselines, and `--restat <id>` handles the specific troops that genuinely need the curve.
- **Source:** #522, caught during self-review by diffing troop-by-troop against `HEAD` rather than
  trusting the tool's own change counter.

### On 1.4.8 skill_template makes a character's inline <skills> block unreachable, and every TAOM tool read the dead half
`BasicCharacterObject.Deserialize` (v1.4.8, `BasicCharacterObject.cs:337-358`) resolves
`skill_template` first and only calls `DefaultCharacterSkills.Init(childNode)` when that reference
came back **null**. So a character declaring both is asserting two different skill sets and the
engine silently takes the template. 44 militia troops shipped that way, pointing at vanilla
Calradian SkillSets: `rivendell_militia_spearman` was authored at 850 total and delivered 215. The
whole "militia take the level-21 baseline so sieges stay costly" doctrine was inert for every one
of them, and 17 prison guards had the same shape.
- **Why missed:** nothing in the pipeline knows the attribute exists. `rebalance_troops.py` writes
  the inline block, `analyze_troop_balance.py` reports it as the troop's actual skills, the feature
  doc documents it as live behaviour, and the schema has no rule that the two fields conflict. An
  earlier exploration did notice the pairing and recorded it as "vestigial `skill_template`
  attributes... worth confirming which wins". It wins.
- **Prevent:** `SKILL_TEMPLATE_SHADOWS_SKILLS` errored on any character declaring both, in the
  validator and in `TroopUpgradeSkillMonotonicityTests` (the 1.4.8 rule). Since #626 (1.5.2+ lays the
  rows over the template) the gate is `SKILL_TEMPLATE_MISMATCH`: both may be declared, and every row
  must equal the template's (`LordInlineSkillParityTests` in the C# suite). Generalisation: when two fields can both
  supply the same value, find the engine's precedence rule and gate the contradiction, because a
  silent winner means every tool downstream can be reading the loser. "Vestigial" is a hypothesis,
  not a finding.
- **Source:** #523, found while widening the #522 gate to cover upgrade sources outside `troops/`.

### A gate scoped to where the bug was found inherits the bug's blind spot
The #522 gates were globbed to `troops/troops_*.xml`, because that is where the reported regression
was. 16 upgrade edges start outside it, in `characters/npcs_*.xml`, where each `villager_<culture>`
upgrades into its culture's tier-1 troop. Six of those edges regressed, and `validate_moduledata.py`
reported PASS the whole time. The engine treats any character with a non-empty `UpgradeTargets`
array as upgradeable, so they are real edges, not a technicality.
- **Why missed:** the scope was chosen from the symptom rather than from the definition. "Where do
  upgrade edges live?" and "where did this bug happen?" have different answers, and only the first
  one bounds a gate correctly.
- **Prevent:** derive a gate's scope from the invariant it enforces, then verify the scope by
  counting the thing being gated (698 edges across two directories, not 682 across one). A bare
  filename glob with no floor assertion is the shape to distrust: it silently covers nothing when
  a file is renamed.
- **Source:** #522 Codex review, confirmed by re-deriving the edge count from both directories.

### A gate written FOR a defect must state that defect's negation as a positive requirement (#525, 2026-09-01)

The enlistment kit shipped with no weapons. The fix rebuilt it and rewrote the coverage gate with
six new rules, every one of them a prohibition: slot allowlist, no mounts, no Item4, no duplicate
id, no empty roster, no shield on a support kit. It also gained per-assignment content rules, which
look like requirements but are conditional ("an `_archer_` roster must carry a bow") and so are
vacuous on a roster carrying no weapon at all. The fix then shipped 15 rosters with armour and zero
weapons, and the suite, both gates and `validate_moduledata.py` all passed on them.
- **Why missed:** the census run during implementation asked whether forbidden slots were present
  (Horse, Item4: zero, correct) and never asked whether required ones were. Prohibitions cannot
  express a feature's purpose, so a gate made only of them cannot fail on the absence of the thing
  it exists to guarantee.
- **Prevent:** the FIRST rule in a gate written for a defect is that defect's negation, stated
  positively, before any refinement. Here: "every roster carries at least one weapon-classed item".
  Pin it where `dotnet test` runs as well as in the tool, because nothing runs the Python gates
  automatically and this repo's CI compiles no C# either (the build job is gated on an unset var).
- **Sharper still:** a present-but-empty record can be WORSE than a missing one when a consumer
  probes existence. `EnlistmentRosterResolver` returns the first id that exists, so a weaponless
  roster ended the fallback walk and shadowed the armed kit the player would have descended to.
  Suppressing the cell was a one-line change and made the whole class unreachable.
- **Source:** #525; RCA `docs/reviews/rca-enlistment-weapons-2026-09-01.md`.

### Per-roster checks cannot see a progression that does not progress (#525, 2026-09-01)

Every enlistment gate and test examined one roster at a time. Nothing compared two. So 18
(culture, assignment) chains emitted a byte-identical kit at two or more ranks (bluecraig and
mistymountainorcs at all four), and 17 chains issued strictly WORSE armour on promotion, Erebor
infantry dropping 176 to 99 at the very first one. The ledger spends one draw per rank, so each of
those is a wasted promotion that hands the player duplicates of what he is already wearing.
- **Why missed:** the artefact is per-roster, the schema is per-roster, and so every check written
  against it was per-roster. A chain that does not progress is indistinguishable from one that does
  unless something holds two cells side by side.
- **Prevent:** when generated data encodes a SEQUENCE (ranks, tiers, levels), at least one gate must
  be cross-cell. Assert the sequence's defining property directly: distinct at each step, and
  monotonic in whatever the steps are supposed to improve. Donor trees are not monotonic in armour,
  so the generator cannot inherit the property from its inputs.
- **Source:** #525; same RCA.

### `_slim` is the slim-BUILD suffix, not the female one, and the engine appends it for you (2026-09-01)

`BasicCharacterTableau.cs:531-537` on v1.4.8 resolves an armour mesh like this:

```csharp
bool flag3 = flag && _equipmentHasGenderVariations[i];        // isFemale && has_gender_variations
MetaMesh val4 = MetaMesh.GetCopy(flag3 ? (text + "_female") : (text + "_male"), false, true);
if (val4 == null) {
    text2 = ((!flag3) ? (text2 + (flag2 ? "_slim" : ""))      // flag2 = slim BUILD
                      : (text2 + (flag2 ? "_converted_slim" : "_converted")));
```

Two consequences that are easy to get backwards, and both were got backwards on 2026-09-01:

1. **`_slim` is on the NON-female branch.** It is the body-build variant. The female suffixes are
   `_female`, `_converted` and `_converted_slim`, and only those are gated on
   `has_gender_variations`. "This mesh ships a `_slim`, so the gender flag should be on" is a false
   inference; acting on it set a flag that made a female fall through to the bare mesh instead of
   the slim one, which is strictly worse.
2. **The engine appends `_slim` itself**, so a hand-authored second item whose mesh is literally
   `<base>_slim` duplicates what you get for free. Thirteen such items existed in the Armory and
   were deleted; all had zero consumers, because nothing needs to equip them.

Measured across all 2,938 Armory armour items: **zero** have a `_female`, `_converted` or
`_converted_slim` mesh. TAOM has no female armour art and females are meant to wear the male art.
That makes `has_gender_variations="true"` strictly WORSE than `"false"` here, because `true`
sends a female down a branch with no art and she falls through to the bare mesh, while `false`
puts her on the branch that can still find `_slim`. Males are unaffected either way.

**The engine default is `true`** (`ArmorComponent.cs:159` sets it before checking for the
attribute), so an item that merely OMITS the flag also takes the dead female path. 28 items
declared `true` explicitly and 1,209 relied on the default. Only the 28 were changed: all 1,209
omitted items have no `_slim` to reach, so both settings end at the same bare mesh and adding the
attribute would be 1,209 edits for no behavioural difference. 22 of the 28 did have an
unreachable `_slim`, which is the whole of what the flip bought. Gate:
`tools/audit_gender_variation_flags.py`, which exits 1 while any item skips a reachable `_slim`.

- **Why missed:** the mechanism was inferred from the attribute's NAME plus a neighbouring item that
  set the flag the same way. Three plausible facts assembled into a conclusion nobody had read the
  consuming code for, and a review agent independently made the same inference, which felt like
  corroboration and was not.
- **Prevent:** before trusting an attribute to carry a mesh re-point, read the engine code that
  consumes it. A sibling row agreeing with you is not evidence; it may be repeating the same guess.
  The `Verify Before Reference` rule already covers this, and it is easy to apply it to mesh NAMES
  while skipping it for mesh SEMANTICS.
- **Source:** `docs/reviews/rca-armoury-dead-mesh-wave2-2026-09-01.md`.

### Re-pointing a `<CraftingPiece>` mesh without its `length` changes the weapon's REACH (2026-09-01)

Six `easterling_*` crafting pieces were re-pointed at surviving meshes and kept `length` and
`<BuildData>` tuned to the old geometry (spear handle declared 138 against a mesh whose canonical
piece declares 203). This was first recorded as cosmetic joint-misalignment, which understated it:
`WeaponDesign.CalculatePivotDistances` turns `length` into `CraftedWeaponLength`, and
`CraftingStats.FillWeapon` rounds that into the weapon's live combat reach. The visible mesh extent
and the hitbox are the same quantity, so a stale `length` produces a weapon that looks longer than
it hits, and attacks that appear to land can whiff.

No crash risk: the pivot maths is float arithmetic over a fixed-size array keyed on the piece-type
enum, so a stale length cannot throw or index out of range.

- **Why missed:** confirming the new mesh EXISTS felt like completing the re-point. It is only the
  first half; the attributes describing the old geometry are still there afterwards.
- **Prevent:** on a `<CraftingPiece>` re-point, treat `length` and `<BuildData>` as part of the
  change and decide explicitly. They are simultaneously art positioning and a gameplay stat, so it
  is a trade rather than a correction, and it belongs to whoever owns the balance.
- **Source:** `docs/reviews/rca-armoury-dead-mesh-wave2-2026-09-01.md`.

### An ORPHAN verdict is only as wide as the reference shapes the auditor knows (2026-09-01)

`audit_deleted_mesh_impact.py` classified all six `easterling_*` crafting pieces as ORPHAN, meaning
safe to delete. They are referenced by `<UsablePiece piece_id="x"/>` in `crafting_templates.xslt`
and by `<Piece id="x"/>` inside `<CraftedItem>`, and they build `easterling_sword` and
`easterling_spear`. `easterling_spear` is player career starting equipment, so acting on the verdict
would have deleted a Rhun start's weapon while every validator stayed green.

- **Why missed:** the matcher is documented as "attribute-agnostic by design", which reads as
  complete. It is agnostic about the ATTRIBUTE but not about the NAMESPACE: its pattern is
  `="Item\.(...)"`, and a crafting piece id is not an `Item.`. A tool that reports a clean negative
  for a shape it cannot express is more dangerous than one that reports nothing.
- **Prevent:** before trusting any "nothing references this" verdict, enumerate the reference shapes
  the tool actually matches and confirm the entity you are deleting can even be expressed in one of
  them. Both shapes are now a first-class `crafting_piece` ref kind with tests stating why they
  exist. Note the consumers live in the ARMORY tree, not the consumer root, so the sweep has to
  cover both roots.
- **Source:** `docs/reviews/rca-armoury-dead-mesh-wave2-2026-09-01.md`.

### Two agents agreeing is not corroboration when they read the same source (2026-09-01)

Two independent review agents concluded that deleting item definitions silently corrupts existing
saves, because `EquipmentElement`/`ItemRosterElement` implement `ISerializableObject.DeserializeFrom`,
which reads a raw `MBGUID` whose `SubId` is a sequential counter assigned in XML document order.
The reasoning was internally sound and the code they quoted is real. It is not the campaign save
path: `TaleWorlds.SaveSystem` references `ISerializableObject` zero times and the `Saveable*`
machinery 271 times, and `ItemObject` is registered as `AddClassDefinition(typeof(ItemObject), 32)`
and serialised through the save's own object graph.

- **Why missed:** agreement between agents was treated as evidence. It is not, when the agents read
  the same file. `evidence-over-claims.md` §A tells you to re-run the decompiler when agents
  DISAGREE; the mirror case, where they agree and are both wrong, has the same remedy and no rule
  pointing at it.
- **Prevent:** for any finding severe enough to change a decision, check whether the agents' evidence
  is actually independent, not just their reasoning. The tell here was that both quoted the same
  method. Independence has to be in the evidence.
- **Source:** `docs/reviews/rca-armoury-dead-mesh-wave2-2026-09-01.md`.

### A troop's equipment sets are a per-slot menu, not a set of alternatives (2026-09-01)

Players reported Lindon and Noldor recruits carrying a bow with no arrows, or arrows with no bow.
Every equipment set on those troops was individually valid. `Equipment.GetRandomEquipmentElements`
fills each of the 12 slots from an independently chosen set, so 3 ranged sets among 13 produced a
working archer 5% of the time and a useless half-kit 36% of the time. There is no set-count
threshold in the method; the widely believed "more than 3 sets" trigger does not exist, and mixing
begins at two sets.

- **Why missed:** every validator TAOM owns asks "is this set valid?" and the answer was yes for all
  13. The engine never asks that question. It asks "what is in slot 0?" thirteen times. No gate, and
  no reviewer, was framing the invariant per slot across sets. The defect is also invisible in game
  by construction: encyclopedia, party screen, troop tree and tournament all use whole-set selection
  and render set #1, so the only surface that shows it is a live mission agent.
- **Prevent:** validate a troop's battle sets as a **column-wise** family, not row by row. For each
  slot index, the classes appearing across sets must be compatible: if any set can put a launcher in
  a slot, all must, and the ammo needs one fixed index present in every set. At least one index must
  hold a weapon in every set, or a draw can produce a troop with nothing. Recorded as an authoring
  rule in `.claude/rules/troops.md`, which is path-scoped to the troop XMLs and so loads for exactly
  the edit that would reintroduce this. Corollary caught the same day: the identical cross-set shape
  defeats `audit_polearm_shield_parity.py`, which is per-set, so 14 troops can draw a shield against
  a `requires_no_shield` weapon with neither set malformed and the gate exits 0 (#531).
- **Source:** `docs/reviews/rca-troop-equipment-slot-mixing-2026-09-01.md`, #529, #531.

### A "CLEAN" result describes the predicate, not the data (2026-09-01)

The sweep written to prove the fix above reported CLEAN. It was checking four predicates over five
weapon slots, and the review found it could not see Horse/harness pairing, cross-set shield
conflicts, armour, or any roster outside its own glob. Worse, it called
`build_item_class_registry`, which silently returns an empty dict when the game install is absent:
with no items classified, every check finds nothing and the tool prints CLEAN and exits 0.
Reproduced with one environment variable.

- **Why missed:** the tool printed no evidence of its own reach. It reported findings but never the
  size of the registry it classified with, so "1,463 items, genuinely clean" and "0 items, saw
  nothing" produced identical output. `_gamedir.ensure_exists` exists precisely for this and was not
  called.
- **Prevent:** a gate must print what it examined, not only what it found, and must refuse to report
  when its inputs are empty. Any tool resolving the install goes through `ensure_exists`, and any
  registry-backed check asserts the registry is non-empty before drawing a conclusion. State a clean
  result as "no instances of these N predicates", never as "the data is clean".
- **Source:** `docs/reviews/rca-troop-equipment-slot-mixing-2026-09-01.md`.

### Two validators see disjoint halves of an art incident, and each looks clean alone (2026-09-01)

An artist reorganisation deleted both art that XML named and item definitions that troops equipped.
`validate_mesh_refs.py` reported 63 errors. `validate_moduledata.py` reported 212. Neither number
was the damage; the damage was 275, and the two tools cannot see each other's half by construction:
one resolves mesh names against the asset tree, the other resolves item ids against the registry.
An item whose ART vanished is invisible to the second; an item that vanished ENTIRELY is invisible
to the first, because there is no longer an item to walk.

- **Why missed:** the mesh gate was the one that had just been fixed and was front of mind, so its
  63 read as the incident. The 212 were found only because a review agent ran the other tool
  unprompted. Nothing in the repo said to run both after an art drop.
- **Prevent:** after any change to the Armoury, run BOTH. A clean mesh gate says nothing about
  dangling item references and vice versa. Better, run `generate_armory_catalogue.py --diff`, which
  is the only artifact that sees the change as a change rather than as a symptom.
- **Source:** `docs/reviews/rca-armoury-keyforce-cleanup-2026-09-01.md`.

### Prove when art went missing before calling it a deletion (2026-09-01)

24 Gondor sword meshes were missing and two independent review agents both attributed them to the
artist cleanup that had just landed, one calling them a deletion and the other implicitly excluding
them. Scanning all 4,287 tpacs at the base commit settled it: the only Gondor sword art that has
EVER been in the assets repo is one tpac holding four variants. The cleanup moved that file and lost
nothing. The XML had named ten variants while four shipped, for as long as the repo has existed.

This matters because the remedy differs completely. Art the cleanup deleted is recoverable with
`git cat-file --filters <base>:<path>`, one command. Art that never existed cannot be restored at
all, and the only options are to re-author it or to rebuild the items from what survives.

- **Why missed:** a mesh missing today and a commit landing today is a compelling coincidence, and
  both agents took it. Neither checked the base commit.
- **Prevent:** before attributing missing art to a commit, confirm it existed at that commit's
  parent. For an LFS repo that means `git cat-file --filters`, never `git show`, which returns a
  ~130-byte pointer that scans to zero meshes and is indistinguishable from a genuinely empty
  result.
- **Source:** same RCA.

### Rebuild a crafted item from surviving PIECES, never by re-meshing a piece (2026-09-01)

Six crafted swords had no art. They were rebuilt by changing which `<Piece>` each `<CraftedItem>`
names, drawing from the four surviving variants: 16 parts give 256 combinations, so each rebuilt
sword is genuinely distinct rather than a duplicate.

This is the safe direction of a defect made earlier the same day, and the distinction is worth
holding onto. Changing a PIECE's `mesh=` leaves that piece's `length` and `<BuildData>` describing
the old geometry, and `length` becomes the weapon's live combat reach, so the weapon ends up looking
longer than it hits. Changing which piece an ITEM names keeps every piece internally consistent and
lets the engine recompute reach from the parts chosen. A collision body also comes from the blade
piece, so choosing a surviving blade fixes the body for free.

- **Prevent:** when art is missing under a crafted item, re-point at the item level. Re-mesh a piece
  only when you are also willing to re-derive its geometry, and treat that as a balance decision
  rather than a repair.
- **Source:** same RCA.

### Rebuilding a crafted weapon from surviving parts is a balance change, not just a repair

Verified by decompile on 2026-09-01. Six Gondor swords were rebuilt from mixed surviving pieces
after their art turned out never to have shipped. The repair was correct and the reach numbers were
never stated, so a 31 cm loss on a weapon with 53 references would have shipped as a silent nerf.

Three engine facts decide what mixing costs, and none is guessable from the XML:

- **The pommel contributes nothing to reach.** `OneHandedSword` gives it build order `-1`, so
  `CalculatePivotDistances` never accumulates it into the length. Reach is
  `hilt/2 + (guard - prev_offset - next_offset) + blade`.
- **The blade alone decides collision body and swing damage.** `InitCraftedItemObject` reads
  `UsedPieces[0].CraftingPiece.BladeData`, and `_swingDamageFactor` comes from the same place. So a
  hotter surviving blade raises damage whether or not you intended it, and choosing any surviving
  blade fixes a missing collision body for free.
- **Only the guard carries non-zero `BuildData`.** Hilts and pommels are all zeroes here, so mixing
  is free at those seams and never free at the guard-to-blade one: each guard's `next_piece_offset`
  was authored for its own blade, and swapping moves where the blade seats by up to 6 cm.

- **Prevent:** when re-pointing an item's pieces, compute the before-and-after reach and swing
  damage and put them in the CHANGELOG. The arithmetic is short and the alternative is a stat change
  nobody can find later. The guard-to-blade seam is the one thing the arithmetic cannot answer;
  check it in the model viewer.
- **Source:** `docs/reviews/rca-armoury-keyforce-cleanup-2026-09-01.md`, engine detail in
  `docs/features/weapon-xml-pipeline.md`.

### A `<UsablePiece>` deletion unregisters the item; an `<AvailablePiece>` deletion does nothing

The two crafting stylesheets look like a matched pair and behave nothing alike, which matters
because a cleanup naturally edits one and forgets the other.

`crafting_templates.xslt` feeds `CraftingTemplate.Pieces`, and `GenerateCraftedItem` returns null
for any `<CraftedItem>` naming a piece that is not in it. `ItemObject.Deserialize` then calls
`MBObjectManager.UnregisterObject` and **the item ceases to exist**, so every troop and roster
naming it holds a broken reference. `weapon_descriptions.xslt` feeds `WeaponDescription.Deserialize`,
which resolves each id through `MBObjectManager.GetObject` and skips a null. Vanilla shows the
tolerance is real and rarely used: of 1,233 `<AvailablePiece>` ids in its `weapon_descriptions.xml`,
all 429 `mp_*` ones resolve and exactly one id dangles.

CLAUDE.md's shield trap row describes a third case, a weapon matching the *wrong* description, which
is the only one of the three where the item survives and misbehaves. For a template declaring a
single `<WeaponDescription>`, as `OneHandedSword` does, there is no wrong description to match: a
no-match is unregistration.

- **Prevent:** delete a piece from `crafting_templates.xslt` only together with every
  `<CraftedItem>` naming it, and run `validate_moduledata.py` afterwards, since the failure surfaces
  as `BROKEN_ITEM_REF` rather than anything weapon-shaped. Clean the sibling stylesheet in the same
  pass for hygiene, not for correctness.
- **Source:** same RCA.

### Reverting a balance knob does not revert the data that was tuned to it

The AI Party Size feature's multiplier was walked back 10.0 to 5.0 to 2.5 to 1.0 (neutral) over one day. The party TEMPLATES raised alongside it in the 2026-08-14 pass were never walked back with it: goblin lord templates still sum to 4500, orc and uruk 3500, men 1500. Vanilla spawn never consults `PartySizeLimit`, so at the neutral default an AI lord still spawns hundreds to thousands of men and is still shed to the vanilla 40-203 cap on the first daily tick, reproducing in full the exact symptom (#461) the feature was built to remove. Every doc, registry row and issue comment still described the raised behaviour as shipped.
- **Why missed:** the knob and the data live in different files, different formats and different features, and only the knob was in the changeset. A code review of the changeset cannot see data that did not change, and nothing links a template max to the cap model that trims it. The staleness was found only by asking "what does this feature now DO by default", not by reviewing the diff.
- **Prevent:** when a tuning knob moves far enough to change a feature's default posture (on to off, scaled to neutral), grep for the DATA that was authored against the old value and either move it too or write down why it stays. Then re-read the feature doc's own Overview as a stranger would: if it describes a capability the shipped defaults no longer deliver, the doc is wrong, not merely dated. Extend that sweep to registry rows (`feature-map.md`, `gamemodel-registry.md`), derived config (`startup_resources_config.xml`'s K), and any GitHub issue whose resolution comment asserted the old default.
- **RESOLVED the same day.** The templates were retargeted to 320/260/220/200/150 within hours of this being written (`151b6f56`, v2.0.27), matching the neutral cap. Doing it surfaced a second defect: the retarget's proportional scaling had no floor and zeroed 45 Mordor stacks, deleting six troop types, fixed in `bb01b9a4` (v2.0.28). See the entry below on proportional rescales. The lesson stands regardless of the fix, because the gap was found by asking what the feature does at its shipped defaults, not by reviewing the diff.
- **Source:** docs/reviews/rca-ai-party-size-player-clan-2026-09-01.md, tailored second pass (#530, #532).

### An `_a` / `_b` suffix pair is an art variant, not a tier

Measured 2026-09-01 while dressing Umbar from Mordor's Black Numenorean set.
`sm_md_num_inf_chest_heavy_b` is 85 total armour against `sm_md_num_inf_chest_heavy_a`'s
89 (`arm_armor` 26 vs 30). Promoting `_a` to `_b` across a tier boundary therefore
LOWERED armour on five upgrade edges, and a sixth was flat because `_med_a` and
`_med_b` are both 69. The tree looked like a clean ladder and cost the player armour
for a promotion.

The same set has three more plateaus that defeat name-based tiering: every hood and
helmet from `med` upward is 47, greaves are 41 at med, heavy AND elite alike, and
pauldrons are 45 at heavy and elite alike. Only Body and Cape actually climb.

- **Prevent:** sum the `<Armor>` attributes before assigning an item to a tier, and
  walk `<upgrade_targets>` asserting the total strictly increases. Never infer rank
  from a trailing letter or from `light/med/heavy/elite/lord` in the id. This is the
  existing "never select a game item by what its name implies" lesson recurring on
  a suffix rather than a display name.
- **Source:** `docs/reviews/lessons/data-content-cultures.md` sibling entries;
  tool `tools/apply_umbar_equipment.py`.

### A donor set has a floor, and the floor decides which tiers it can dress

A full five-slot Black Numenorean kit is **160 armour minimum**, because the lightest
piece in each slot is already elite-line art (Mordor fields it at levels 26 to 46). It
cannot dress a level-6 troop at cohort weight no matter which "light" variants are
chosen: the first Umbar pass put a level-6 bandit at 168 against a level-6 cohort
maximum of **71**, and landed the whole tree at the **100th percentile of its level
cohort at every single tier**.

The fix was not retuning within the set but splitting donors: Harad for the rank and
file, Black Numenorean for the level-31 capstone, the boss and the lords. That also
fixed a faction-identity problem for free, since 36 of 39 items had been shared with
Mordor's own line.

- **Prevent:** before adopting a donor set for a tree, sum its lightest legal kit and
  compare against the target's LOWEST tier, not its highest. If the floor exceeds the
  low-tier cohort median, the set cannot serve that tree alone. Check the percentile
  against same-level troops in other cultures both ways: too high is as much a defect
  as too low, and the too-high direction produces an early-game difficulty spike that
  no validator can see.
- **Source:** same session; the prior "item-tier correct and wearer-level correct are
  two different checks" lesson is the same failure pointing the other way.

### An index-keyed variant rotation is unstable and collapses variety

`idx % 4` over file order dressed 26 Umbar notables from 4 kits, replacing 18
distinct pre-existing looks with 4. Worse, the key was position, so inserting one
`<NPCCharacter>` at the top of the file re-dressed every notable below it.

- **Prevent:** key a variant rotation on a stable property of the entity, usually a
  hash of its own id (`zlib.crc32`, not `hash()`, which is salted per process and
  re-rolls every run). Count the DISTINCT looks before and after any bulk re-dress;
  a pass meant to add variety that reduces it is a regression the diff will not show.
- **Source:** same session.

### A proportional rescale deletes the thinnest rows, silently and permanently

`rebalance_party_template_maxes.py` scales each party-template stack's spread proportionally to hit an absolute per-culture target. Retargeting Mordor from 3500 to 260 rounded 45 stacks to `min 0 / max 0`, removing six Black Numenorean troop types from 14 of Mordor's 16 lord templates. A 0/0 stack is unreachable from both spawn paths: the initial fill draws `min + (max - min) * r`, and vanilla's new-game top-up weights each stack by `(min + max) / 2`. It is also unrecoverable by the tool, because the next retarget scales from a spread that is now zero and `0 * anything` stays 0 at any future target.
- **Why missed:** every gate passed. The tool reported success, the XML parsed, `validate_moduledata.py` returned 0 errors, and 8000 unit tests passed, because nothing anywhere asserts that a stack which could previously spawn a troop still can. The exposure was invisible from the target number alone: Mordor carries 52 stacks against the same budget every other culture spends on 12 to 27, so only Mordor's thinnest stacks (5 of 3500) crossed the rounding floor.
- **Prevent:** any proportional rescale of a distribution must floor every non-zero row at 1, and the tool must refuse to write a row that goes from "can occur" to "cannot occur". Then diff the SET of live entries before and after, not just the sums. A sum that lands exactly on target says nothing about what stopped existing to get there. Pinned by `tools/tests/test_rebalance_party_template_maxes.py`, whose first test fails against the pre-fix formula.
- **Source:** deep review of `151b6f56`, fixed in the follow-up; see CHANGELOG 2026-09-04.

### A level shift is a restat

`f9942d84` moved the ten `dg_uruk_*` troops up five levels and left their skills where they were, so every one of them carried the previous level's curve: an L36 Black Guard tied an L31 Khamul infantryman, and a L31 Khamul archer out-totalled the L36 Uruk sharpshooter by 145. Nothing on the edges went backwards, so the per-skill upgrade gate was clean, and the analyzer's within-culture sweep has a 25-point tolerance that the exact ties slipped under.
- **Why missed:** the gates guard EDGES, and a whole line shifting together keeps every edge monotone. The line was wrong relative to the curve, not relative to itself.
- **Prevent:** any change to a `level=` attribute is followed by `rebalance_troops.py --fix-monotonicity --restat <ids> --dry-run`, and the analyzer's outlier list (troops more than 50 off the formula) is read after a level move, not only the inversion list.
- **Source:** #541, CHANGELOG 2026-09-04.

### Equipment is a ladder the same way skills are

62 upgrade edges lowered the troop's armour total when first measured, up to 74 points, and no tool said so: the skill clamp and `UPGRADE_SKILL_REGRESSION` read `<skills>` only. Three shapes produced them: a line re-dressed by name into a lighter family (`plate_light` under `hplate_heavy`), a slot simply never filled (the uruk skirmisher had no gloves or cape), and the parent being the anomaly (a recruit in a lord's torso, two "medium" helmets carrying the lord row's value).
- **Why missed:** rosters were reviewed for looks and for broken refs, never for the number the engine adds up, and the pieces that hid longest were capes, whose body armour the primary-stat view never shows.
- **Prevent:** `UPGRADE_ARMOUR_REGRESSION` warns on any such edge; `fix_upgrade_armour_regressions.py` repairs it by stepping the target up its own item family. When the parent is the anomaly, demote the parent (the script's `DEMOTE`) or fix the item value; raising a whole tree to hero kit is the wrong fix.
- **Source:** #541, CHANGELOG 2026-09-04.

### A generator's variant axis must match the roster generator's

`generate_dale_armor.py` reads `a01..a04, b01..b04` as one eight-step tier ladder; `generate_dale_troops.py` uses `a`/`b` as the bronze/silver lines and `01..04` as the tiers. The two agreed on nothing, so the L21 Guardsman wore stats identical to the L16 Footman's and the Longbowman lost 21 armour on promotion, and a roster-anchored restat could not repair it while an L11 troop wore the mid variant.
- **Why missed:** each generator was internally consistent and validated against its own manifest; the seam between them was never stated in either.
- **Prevent:** when a culture's armour and troops come from two generators, write the suffix contract (which token is the line, which is the tier) once in the feature doc and point both generators at it. Before a roster-tiered restat, check who the LOWEST wearer of each mid item is: one low troop pins the whole item.
- **Source:** #541, CHANGELOG 2026-09-04.

### Retuning shared ModuleData: enumerate its CONSUMERS before you enumerate its values
A party template, equipment roster or culture list is a shared surface. Before changing the numbers
in one, grep every reader of the binding it hangs off (here `CultureObject.CaravanPartyTemplates`),
not just the reader the change is about. A size change is invisible to every existing gate: no
reference breaks, no file fails to parse, `validate_moduledata.py` stays clean, and the second
consumer simply starts behaving differently.
- **Why missed:** the changeset's own framing was "two halves of one change", the XML template maxima
  plus a paired C# member-cap raise. That phrasing asserts a closed system, and it was wrong.
  `SupplyLines` builds its player supply caravans from `culture.CaravanPartyTemplates[0]` but its
  `SupplyCaravanComponent` derives from `PartyComponent`, not `CaravanPartyComponent`, so
  `MobileParty.IsCaravan` is false and the paired cap raise could not reach it. Its escort went from
  20-29 to 60-70 troops and its provisioning cost, which is linear in headcount, went up with it.
  Five of the six review agents saw only correct files; the three files involved sit in two unrelated
  features. It surfaced only because the data-flow agent's prompt named SupplyLines as a suspicion.
- **Prevent:** for any `ModuleData` retune, list the entity's binding attribute, grep the whole repo
  for readers of that binding, and state what each one does with the value. Two readers is the normal
  case, not the exception. Also check the inverse: a consumer that is *not* the party type you think
  it is. `IsCaravan` is `_partyComponent is CaravanPartyComponent`, so a lookalike component built on
  the base class silently fails every `IsCaravan` gate, including the ones you are relying on to
  reach it.
- **Source:** docs/reviews/rca-caravan-bandit-parity-2026-09-06.md finding 1; issue #549.

### An ABSENT element has no reference to break, so every reference-based gate is blind to it
`validate_moduledata.py` is a cross-reference validator: it proves that `Item.x`, `NPCCharacter.y`,
`BodyProperty.z` resolve. That model can only see a reference that is present and wrong. An element
that was never written has no id to fail, so it passes every sweep, and if the engine's own XSD
declares that element optional, the editor passes it too. Whenever a required-in-practice child
element carries meaning, the gate has to be a test that asserts PRESENCE, not a validator rule that
asserts resolution.
- **Why missed:** 46 `NPCCharacter` entries across ten cultures shipped with no `<face>` block, the
  whole arena practice set. `BasicCharacterObject.Deserialize` then builds their `MBBodyProperty`
  from `default(BodyProperties)`, whose age is 0, and `skins.xml` maps age 0 to the toddler skin, so
  arena fighters spawned waist-high. `BROKEN_BODY_PROPERTY_REF` would have caught a typo'd
  `face_key_template` and had nothing to say about a missing one. `NPCCharacters.xsd` makes `<face>`
  optional, correctly, because vanilla has characters without one. And the engine's two age guards in
  `Mission.SpawnAgent` (force 29 at age 0, force 27 for a sub-teenager in a battle-like mission) read
  `CharacterObject.Age`, a different property clamped at deserialisation to `max(20f, ...)`, so a
  faceless character reports 20 and passes both while its visual age stays 0. Three guards, all
  keyed on something other than presence.
- **Prevent:** `TAOM.Tests/Core/CharacterFaceCoverageTests.cs` asserts every `NPCCharacter` under
  `Main/_Module/ModuleData` declares a `<face>`, with a floor assertion so a changed layout fails
  loudly rather than vacuously. More generally: when an authoring recipe produces the omission, fix
  the recipe in the same pass. All three "add a culture's practice dummy" recipes listed the id, the
  equipment roster and the item-id check and none listed the face, so ten cultures were authored
  correctly against an incomplete recipe while nine later ones happened to copy a good sibling.
- **Source:** docs/reviews/rca-arena-toddler-fighters-2026-09-06.md

### A documented gate limitation is a backlog item, not a disclaimer
`docs/features/moduledata-validation.md` carried the sentence "`is_female` has no rule at all" from
the 2026-08-29 lord RCA onward. It was accurate, it was prominent, and it was read as a description
of where the validator stops rather than as a list of what to go and check by hand. Nine days later
the same gap surfaced again, one directory over: 166 female-role entries across 17 cultures had no
`is_female="true"` at all and rendered as men, and all 596 notable templates were male. When you
write down that a gate cannot see something, you have just written a to-do; either close it or say
which unchecked files it leaves exposed.
- **Why missed:** the lord pass fixed `characters/lords.xml` and built
  `LordNameAndSexConsistencyTests` scoped to that one file. Nobody re-ran the question against the
  sibling `npcs_*.xml`, where the same class was present in the opposite direction: lords carried
  the wrong sex, townsfolk carried none. Nothing could catch it automatically, because
  `tools/schemas/taom_npccharacter.json` enumerates `default_group` and nothing else, and a missing
  `is_female` is a semantic defect: it needs a gate that knows the id `townswoman_gondor` implies a
  woman. Three things also made it look deliberate rather than broken. It fails silently with no
  log line; the clothing had already been made female by an earlier pass, so outfits said "woman"
  while bodies said "man"; and the culture wiring in `taom_spcultures.xml` was correct throughout,
  so auditing that layer found nothing.
- **Prevent:** `TAOM.Tests/Core/TownsfolkAndNotableSexConsistencyTests.cs`. More generally, when you
  fix a defect class in one file, enumerate that file's siblings and re-run the same question before
  closing the issue. One culture behaving correctly, as Rohan did here, reads as "the others need
  art" and hides the fact that one file got an attribute the other seventeen never did.
- **Source:** docs/reviews/rca-townsfolk-sex-2026-09-06.md
- **Recurred 2026-10-16, the clothing half (Erebor dwarf dresses):** the sweep above settled sex by
  role id and notable template and left the earlier clothing pass alone. That pass, #56
  (`d44b72886`, 2026-04-02), gave female-coded Erebor roles `sk_dwarf_dress_normal_e` to `_i`, male
  roles tunics, and "neutral" roles one dress and one tunic; NPCs it did not touch kept the dresses
  the March imports handed out (`244f5922f`, `9fd786050`). The engine has no neutral: a character
  without `is_female` is a man, and each spawn draws its Body from a random set. So 24 male NPCs
  (four of them notables #56 had coded female and the sweep kept male), the civilian sets of 29
  troops and 3 male child templates still wore dresses, and "the clothing had already been made
  female" above held only for the women. Mike's rule: `is_female` decides, and every other dwarf
  wears a tunic. Prevent: when a sweep settles who is female, re-run every layer that encodes sex
  (clothing, `IsFemaleTemplate`) against its result, not only the sibling files.
  `TAOM.Tests/Core/DwarfDressWearerTests.cs` gates the dwarf clothing, and fails closed, because a
  check that starts from known men misses runtime rosters no character names
  ([rca-erebor-dwarf-dresses-2026-10-16](../rca-erebor-dwarf-dresses-2026-10-16.md)).
### Deleting a false positive is not the same as meeting the need it was faking
`rebalance_troops.py` once fired its Bow/Crossbow swap on the name keyword `naffatun`. That was wrong,
so #340 removed it, and the removal is recorded two entries above as part of a clean fix. Nothing
replaced it. The two Rhûn troops the keyword had been mis-serving carry two javelins and an axe, no bow
and no crossbow, and they spent the next two months with Bow 195 / Crossbow 160 / Throwing 55: every
ranged point on weapons they do not own, and almost none on the one they throw. Three Gondor Harondor
skirmishers sat in the same shape, and all five were additionally tagged `default_group="Ranged"`, so
the engine also fought them as backline archers while they held a javelin and a sword (#554).
- **Why missed:** three independent silencers, and it takes all three to hide something this visible on
  a troop card. `default_group` fails soft: `FetchDefaultFormationGroup` returns -1 rather than throwing,
  so a wrong value produces no log line. The wrong skill values were **inert**, which reads as harmless,
  and `docs/features/troop-skill-balance.md` had written the Rhûn case down as an accepted cost, which
  converts a defect into documentation and stops anyone re-asking. And `analyze_troop_balance.py`
  imports the same curve it audits, so a troop that is on-curve but wrong is invisible to it by
  construction, which is the SAME blindness the entry two above this one already recorded and fixed for
  a different symptom.
- **Prevent:** when you delete a heuristic for firing on the wrong rows, name the rows it was firing on
  correctly and say what now serves them. If the answer is "nothing", that is a backlog item, not a
  completed fix, exactly as "A documented gate limitation is a backlog item, not a disclaimer" says for
  gates. Second, treat "inert" as a description of a value, never as a verdict on a defect: a skill on a
  weapon the troop does not carry is only harmless if the weapon it DOES carry is served, and here the
  same sentence that called it inert was the evidence it was not. Third, a `default_group` that
  contradicts the carried equipment now has a written convention in `docs/modding/troops.md` and a
  planned gate (`THROWN_MELEE_MISGROUPED`, #555), because a soft-failing enum needs an explicit check or
  it has none at all.
- **Source:** #554; docs/reviews/rca-javelin-troop-misclassification-2026-09-06.md; #555 for the blocked
  systematic half.

### A per-faction target multiplied by the faction count is not a hideout count; enumerate the map
"14 initial hideouts x 8 bandit factions = 112" and "vanilla 7 x 6 = 42" both shipped in a hint, a doc
and a CHANGELOG. Three TAOM bandit factions own only 10 hideout locations (the doc's own wave-2 section
says so), and `FillANewHideoutWithBandits` no-ops when a faction has no candidate left, so the real
ceiling was 5 x 14 + 3 x 10 = 100. Vanilla has five settlement-capable bandit factions (looters have
none), so 35. The live map holds 159 locations in all.
- **Why missed:** the target was read off the model property and multiplied; the bound lives in the
  map data and in a no-op branch of the engine method, neither of which the multiplication consulted.
  Vanilla's 6 came from counting `is_bandit` rows instead of `can_have_settlement`.
- **Prevent:** before multiplying a per-faction number, count the physical rows: hideout
  `<Settlement>`s per culture in the live `TAOM_Map/ModuleData/settlements.xml` and bandit cultures
  with `can_have_settlement="true"` in `spcultures.xml`. Report the smaller of target and supply.
- **Source:** #559 Codex pass, 2026-09-11, `docs/reviews/rca-bandit-scaling-mcm-2026-09-11.md` finding 9.

### `_replaceWhileMerging` belongs on the element the schema keys, never on a keyless child
A later module's same-id element is MERGED into the earlier one (`MBObjectManager.MergeElements`, 1.4.8 lines 799-875): children are matched by the XSD's unique attributes, and a child with no key (an `EquipmentSet`) makes every sibling resolve to the LAST one. So `_replaceWhileMerging="true"` on a set replaces vanilla's last set with each of ours in turn and leaves vanilla's first battle set in place, which is the one the adapter reads; on the `EquipmentRoster` (keyed by `@id`) the engine drops every vanilla attribute and child and takes ours whole.
- **Why missed:** the plan for the vanilla-six player-start override (#569) put the attribute on the sets, following the shape the handbook shows for party templates. Reading `EquipmentRosters.xsd` (its only `xs:unique` is `EquipmentRoster/@id`) and the merge loop before writing the tool caught it; nothing at file level could have, since both shapes validate and both look identical in the merged XML until the engine picks a set.
- **Prevent:** before overriding a vanilla element from a later module, read the XSD's `xs:unique`/`xs:key` rows for that file and put the attribute on the keyed level. `StarterKitCoverageTests.EveryVanillaOverrideRoster_CarriesReplaceWhileMerging` pins the roster-level placement.
- **Source:** #569, 2026-09-12; `docs/features/starting-equipment-tuning.md`.

### A crafted weapon's price is 40% its fittings, so flooring the blade does not make it cheap
`DefaultItemValueModel` prices a crafted weapon at 100 x 2.75^Tierf with Tierf = 0.6 x a stats tier + 0.4 x a crafted tier, and the crafted tier is the mean of the fitted pieces' tiers plus their iron grades (`DefaultItemValueModel.cs:41-49, 171-215`). A starter twin that reuses the donor's tier-5 elven guard, handle and pommel therefore still prices in the thousands after its blade is floored. `<CraftedItem>` honours an explicit `value=` (`ItemObject.cs:476-482`), which is the only lever short of cloning all four pieces.
- **Why missed:** the earlier tuning pass had removed hand-set `value=` from three starter weapons so they would "compute from tier", which reads as the cheap option until the formula is read.
- **Prevent:** when cloning a crafted item for a lower tier, print the resulting weapon tier (`generate_starter_kit.py` does) and pin `value=` on the clone; do not expect a stats change alone to move the price.
- **Source:** #569, 2026-09-12.

### The assets-repo mirror of TAOM's own ModuleData drifts; port artist commits per file, three-way, from the revision he edited
`E:/repos/lotraom-assets/v1.x/TAOM/ModuleData` is a copy of `Main/_Module/ModuleData` the artist works from. On 2026-09-12 six of the ten files his commit d7d5f75b touched sat on a base identical to HEAD and four were older (skill_template and face edits, a comment), so a blind copy of the four would have reverted repo work; `git merge-file` on `git show` extracts merged all four without conflict. His commit was also the repair for the 238 references the 2026-09-01 sword rebuild broke, which the validator had been reporting since. **It happened again on 2026-09-25 (#669) with the check followed to the letter:** KEYforce's commit `429746b2` sat on Mike's "Full Update of TAOM" sync, whose files equal HEAD, but his `troops_gondor.xml` and `troops_umbar.xml` were edited from the mirror's 2026-09-15 revision, so "parent equals HEAD" passed and the copy reverted #609, #617 and #631.
- **Why missed:** nothing syncs the mirror from the repo, and the artist's mapping was context dependent (one dead sword id became three different ids across rosters), so no swap script could reproduce it. The second time, "base" was read as the commit's parent; the parent is only the base if the artist pulled it before editing.
- **Prevent:** the base of an artist file is the mirror revision of that file with the SMALLEST diff to his version (`git log -- <file>` in the mirror, then diff each revision's blob against his), not his commit's parent. Copy verbatim only where that base equals HEAD; otherwise merge three-way from that base. For troop files, merge per slot and match his fanned-out rosters to their source by content (he lays copies out as `[r0, r0, r1, r1]` as often as `[r0, r1, r0, r1]`). Re-sync the mirror from the repo after landing so his next base is current.
- **Source:** #568, 2026-09-12; #669 and `docs/reviews/rca-keyforce-lamedon-port-2026-09-25.md` findings 1 and 2.

### A balance rule is verified by measuring the property it promises, never by the case that motivated it
Mike's rule on 2026-09-25 was "nobles wear better armour than regular troops of their level". The first implementation exempted the noble troops from the ladder, which fixed the Ringlo militia (a level-11 noble in a `_med_` chest priced as light) and was applied to the live Armory. Measured afterwards, it priced most noble kit below a regular of the same level (Ithil Guard armour 57 to 36 on a level-31 noble), because the Ringlo case was the only one where the item's id tier sat above the wearer's band. The replacement (anchor a band up) then dragged a regular heavy helmet a level-11 noble wore down to the medium band for every regular wearer, found by the same measurement.
- **Why missed:** the motivating example was the test; nobody computed noble against regular medians per tier before writing live stats.
- **Prevent:** before a live restat, compute the rule's promised property on the dry-run numbers (here: per-level noble median above the regular median, and no regular item moving down); a restat that fails it does not ship. Put the rule in the tools (`_NOBLE_LINE_TROOPS`, `rebalance_armor.noble_anchor_level`), not in an exemption list that also blinds the gates.
- **Source:** #669; `docs/reviews/rca-keyforce-lamedon-port-2026-09-25.md` findings 3 and 5.

### An archer's reach is the bow's `missile_speed`; the skill number is not range, and a ladder no gate holds drifts
Bow skill feeds accuracy, cadence, lead error and (mounted only) how far out the AI opens fire; the arc a troop draws is the launcher's `missile_speed`, verified in `Mission.cs:4943` and `SandboxAgentStatCalculateModel.cs:978`. Rosters were authored tier by tier on skill and armour while the bows came from whatever the culture folder had, so 227 ranged troops shipped with 1,741 pairs where a lower tier or a worse-ranked kingdom outranged a better one, militia on vanilla `noble_long_bow` above their own regulars (#582).
- **Why missed:** no surface shows range. The party screen shows skill, the item tooltip shows speed, and no tool put the two side by side; every ladder gate in the validator judged skills or armour.
- **Prevent:** the order lives in ONE spec (`tools/ranged_ladders.json`: bands by engine tier, kingdom lines in rank order, `speed = band_base + rank_step * (n - rank)`), every cell is a generated item, and the `RANGED_LADDER_INVERSION` gate, the report and the roster writer share one pure function. Author a new ranged troop with a `ladder_*` item, never a raw bow; move a kingdom by moving its line, never by hand-picking a bow.
- **Source:** `docs/features/ranged-ladders.md`, issue #582

### A rider cannot draw a `long_bow`; a tool that hands an item to a troop checks the item's usage flags against the troop's spawn state
Native's `item_usage_sets.xml` defines `long_bow` as `base_set="bow"` plus two flags, `requires_no_mount` and `requires_no_shield`, and nothing else; the inventory tooltip says "Can't use on horseback" from the first (`CampaignUIHelper`, `ItemUsageSetFlags.RequiresNoMount`) and a mounted AI archer holding one spawns with it on its back. The ranged-ladder rewrite (#582) cloned each kingdom's donor bow verbatim and rostered the clone onto every troop in the band by class and speed alone, so seven horse archers (Harad R and V, Rohan E, Dunland R and V) whose old bows were vanilla `bow`-usage steppe bows received a `long_bow` clone. The Armory's own answer exists beside the problem: `wm_mirkwood_bow_a02` "LongBow II - Horse" is the a01 mesh with `item_usage="bow"`.
- **Why missed:** the tool compared launchers by `weapon_class` and `missile_speed`; every other attribute rode along from the donor unread, including the one that decides whether the troop can use the item at all. The before/after diff looked clean because the OLD bows were fine. Six review agents were briefed on classes and speeds and checked those; Codex tabulated every mounted troop's usage.
- **Prevent:** `ranged_ladder.mount_barred_usages()` reads the `requires_no_mount` set from the install (None when unreadable, and the caller says it skipped); `planned_edits(barred=)` refuses to roster a mounted troop into a cell whose effective usage is barred; the validator's `RANGED_MOUNT_USAGE` names any that exists; the spec's per-line `"usage": {"Bow": "bow"}` override is the fix that keeps the kingdom's mesh, and `--verify` checks it. General form: when a tool assigns an existing item to a troop, enumerate the item's usage constraints (mount, shield, race) against the troop's spawn state, not only its class.
- **Source:** Codex pass on #582, 2026-09-13, `docs/reviews/rca-ranged-ladders-codex-2026-09-13.md` finding 1.

### A `notes` array in a data file is a claim about that file; grep the groups for exceptions before writing the rule
`recruitment_pools/gondor.json` carries its weighting rules as prose in `notes` that the loader never reads. The 2026-09-13 retune wrote "Every other village keeps its regional line" from the design being implemented while `village_EW7_1..3` had shared Bar Melui's mixed town group since before July, so the file contradicted itself on the line after it was written, and a pre-existing note ("only that town/castle receives the specific pool, not its bound villages") had already been wrong for two months without anyone noticing. Nothing at runtime pays for a wrong note, so nothing checks it. The clan fallback pools drifted the same way in the same file family: no live settlement reaches them, so no test observes them.
- **Why missed:** the rule was written from intent, not derived from the data; none of the five deep-review agents compares a file's own notes to its groups, they trace data outward. A self-check after the agents returned found it.
- **Prevent:** before writing a rule sentence into a data file or its doc, run the one grep that would falsify it (here: every village id listed in a group that also names a town). When a layer has no live consumer (fallback pools, notes), either give it an observer (a validator gate, a lockstep test) or say in the file that it is unobserved.
- **Source:** `docs/reviews/rca-gondor-recruitment-vales-2026-09-13.md` F3 and F4.

### A block the engine ignores is one engine bump away from being read: gate the mirror, not the comment
TAOM's lord generators emit an inline `<skills>` block beside every `skill_template`, kept as a documentation mirror of the SkillSet because through v1.4.8 `BasicCharacterObject.Deserialize` read the block only when the template did not resolve. v1.5.2 copies the template into a fresh `MBCharacterSkills` under the character's own id and applies the block on top, so a mirror that had drifted from its set (64 lords in `characters/lords.xml`, 1,138 values, and 19 vanilla-id lords written by `lords.xslt`, 329 values, Sauron and the Witch-king among them; both directions) would have changed those lords' stats with no error anywhere. The stylesheet was the second miss: the first draft of the gate read `*.xml` only.
- **Why missed:** the contract lived in a comment (`analyze_lord_balance.py`: "the engine ignores the inline block, that's documentation only") and in `lord-skills.md`, and the analyzer's mismatch check was advisory. The loader diff had been read at the compile commit for the risk it created (a `SkillSet` registered under a character id) and cleared; nobody asked what the block being applied meant for the mirrors that were already wrong.
- **Prevent:** when data carries a value the engine does not read, either delete it or gate its parity with the value the engine does read; a comment is not a gate. `LordInlineSkillParityTests` (BindingVerification) fails on any drift and `tools/sync_lord_inline_skills.py --apply` restores it; run the sync after every SkillSet change. On an engine bump, ask of every changed `Deserialize` body both questions: what new object does it create, and what previously inert input does it now consume.
- **Source:** `docs/reviews/rca-v1.5.2-bodydiff-2026-09-14.md` finding 4; the v1.5.2 body diff, batch F (2026-09-14).

### An artist's mesh tier is not a troop tier; a fan-out that reaches for every mesh in the folder anchors the lord line to the recruit
The Armory names its meshes by tier (`_light_`, `_med_`, `_heavy_`, `_elite_`, `_lord_`) and the 2026-05-19 roster fan-out (`b88a25e7`) padded the level-11 Gundabad snaga and hunter with all six `_lord_` chests as extra battle sets. Under the kingdom-cap curve (#583) an item takes the band of its LOWEST wearer, so the whole lord line restatted to 20 body armour under a 25 kg plate mesh while the medium line, worn from level 16, sat at 31, and the level-41 rider fought in the gutted chest. The curve did what it was told; the roster was the defect, and 251 (troop, item) pairs across 9 cultures had the same shape (#609).
- **Why missed:** nothing tied a mesh tier to a troop level, so the fan-out was "more variety" and the #583 overview listed such kit as observations for a roster pass that never ran. The inventory tooltip was the first surface to put the two items side by side.
- **Prevent:** the ladder is data (`rebalance_armor.MESH_TIER_LADDER`, lord kit for level 41+ or lords) and `ARMOUR_MESH_TIER_LADDER` warns on both directions. A demotion must pick its target with the anchor in mind: the tier at or below the troop's stat band first (a level-11 troop in `_med_a` anchors that variant to the light band, the same bug one notch down), and among variants the one already priced at the troop's band (two `_med_` chests can sit two bands apart, and the first apply regressed nine upgrade edges by ignoring that), and a picker that ranks by an anchor must update the anchor as it places, lowest troop first, or the second troop is placed against a world the first already changed (the deep review found a level-16 and six level-21 troops stacked on one variant). Re-derive and restat after any roster swap, because the anchors move.
- **Source:** #609, `docs/features/armor-balance.md` "Mesh-tier ladder", `docs/reviews/rca-armour-mesh-ladder-2026-09-16.md`, 2026-09-16.

### A player-facing allow-list is checked against what a player can BE, and a fail-closed gate on editable data says when nothing can match
Field Commission shipped `allowedRaceNames` as `human`/`dwarf`/`elf` on the #376 premise of a Free Peoples player. `charactercreation/cultures.json` offers seven evil races across six cultures, so for every one of those campaigns the feature was inert from the day it shipped: merit banked, `CanPromote` failed every troop, nothing logged (#612, found by a player). The same quiet outcome follows a typo in the list, because an unknown name never matches a troop.
- **Why missed:** the design brief recorded the intent (creatures unpromotable) and the mechanism (a race allow-list) but not the enumeration the list had to be checked against, so it encoded the author's campaign. Fail-closed is right for an unknown race id, and it means a short list, a misspelt list and a working list are indistinguishable from outside; no test asserted the default's relation to anything, only its value.
- **Prevent:** before shipping an allow-list a player can hit, diff it against the set of things the player can be or field (here the union of `cultures.json` races), and pin the copies of the default to each other and to the engine's enumeration (`ShippedJson_AllowedRaceNames_*`). Where the gate fails closed on user-editable data, have the consumer warn once when an entry can match nothing (`FieldCommissionMeritService.WarnUnknownRaceNamesOnce`); the config-validation rule's "string the consumer branches on" case includes list membership, not only switch-with-default.
- **Source:** `docs/reviews/rca-field-commission-races-2026-09-17.md`, issue #612.

### A mount item's speed has consumers outside the item: the charge formula squares it and creature configs threshold it

A retune of `speed` and `charge_damage` on the ten creature mounts (#615) was planned as "data only,
no C# moves", which was true, and the plan stopped there. The review's consumer trace then found
that the engine's charge blow is `(closing speed x dot)^2 x dot x MountChargeDamage`
(`MissionCombatMechanicsHelper.cs:711`), so raising both on one item compounds (a brown warg about
3.2x its old magnitude at the same angle), and that `WargConfig.SpeedForMaxDamage`,
`SpiderConfig.SpeedForMaxDamage` and `SpiderConfig.ChargeVelocityThreshold` read the mount's live
velocity against fixed m/s caps (the spider now sits at its cap).

**Why missed:** the plan priced the change by the two attributes it edited and never opened the
formula or grepped the creature configs; nothing in the item file points at either.

**Prevent:** before retuning a mount item's `speed` or `charge_damage`, quote the charge formula,
grep `Main/Features/<Creature>/*Config.cs` for `SpeedForMaxDamage` / `*VelocityThreshold`, and
state the compounded charge effect in the plan. `MountSpeed = env x 0.22 x (speed + 2)` m/s is the
conversion (`SandboxAgentStatCalculateModel.UpdateHorseStats`).

**Source:** `docs/reviews/rca-creature-mount-retune-2026-09-17.md` (#615, 2026-09-17).

### A clone that sets one stat inherits every other stat of its donor, at every tier

The #582 ranged ladder generated one item per (kingdom, band) by cloning the kingdom's donor bow and
setting only `missile_speed`, because that ladder was about reach. Everything else came along: the
Noldor longbow's 105 damage and accuracy 100 landed on Rivendell's T2 militia, the Iron Hills'
130-damage crossbow on its T4 recruits, and the ladder ordered reach perfectly while every archer in
a kingdom hit like its lord (#617, "most archers nearly one-shot"). The gate checked only the stat the
ladder set, so it stayed green.

**Why missed:** the design was scoped to the question asked (range), and the clone was described as
"only id, name and speed change" as if that were a property, when it meant every other stat was
silently the donor's. No check compared the inherited stats to anything.

**Prevent:** when a generator clones a donor, list every gameplay stat the engine reads from the item
(for a launcher: `missile_speed`, `thrust_damage`, `accuracy`; the damage and spread formulas are in
`tools/ranged_ladder.py`) and either set each one per cell or assert why the donor's value is right at
every tier. Gate every stat the clone carries, not only the one the change was about
(`RANGED_LADDER_INVERSION` now runs per stat).

**Source:** issue #617, `docs/features/ranged-ladders.md` (2026-09-18).

### Two writers of one value need one definition of every input they classify on

#617 made the ranged skill a second writer's value: `rebalance_ranged_ladders.py` writes a ladder
troop's Bow or Crossbow, and `rebalance_troops.py` must agree in a full rebaseline, with
`UPGRADE_SKILL_REGRESSION` in `taom_schema.py` judging both. The deep review found four inputs each
tool classified its own way: "carries a bow" (one read civilian rosters, where `imladris_recruit`
holds `highelf_longbowd`), "is militia" (one regex took single quotes, one did not), "are these the
skills the engine reads" (the gate skipped `skill_template` characters, both writers did not), and
"may the clamp raise this" (the ladder refused to lift a cell, the rebaseline clamp would have). All
four agreed on the shipped data by coincidence.

**Why missed:** the new writer was built against the gate's definitions and the old writer's were
assumed to match; nobody diffed the three implementations of each predicate.

**Prevent:** when a second tool starts writing a value another tool or gate already touches, list
every predicate each one uses to decide who gets what (which sets count, who is exempt, which skills
are real, which values are fixed) and make them one function or one shared test. A constraint one
writer enforces (a cell the clamp may not lift) must be enforced by the other, not left as a value
it happens to write.

**Source:** issue #617 deep review, `docs/reviews/rca-ranged-rebalance-2026-09-18.md` items 4 to 7
(2026-09-18).

**The second review found the next one:** the protection list. `rebalance_troops.SKIP_TROOP_IDS`
guarded the Iron Hills noble crossbow hand-tune (#366), and #617's roster tool, a new writer of the
same skill, never read it: it flattened the three troops to the ladder cells while the list and two
feature docs still claimed the hand-tune. A second writer inherits the first writer's exemptions and
hand-tunes; list them with the predicates and decide each one (Mike kept the ladder here).
`docs/reviews/rca-ranged-rebalance-second-review-2026-09-18.md` finding 4.

### An item handed to the player must pass the engine's equip gate, not just its stats

#629 moved the career kits onto real troop items and compared them on level, mesh, damage, hit points and
armour. The Bow skill a ladder bow demands (`difficulty`, up to 100) was never looked at: troops ignore it,
but `CharacterHelper.CanUseItem` refuses a player whose skill is lower, so a new character could shoot the
bow it started with and never put it back on once removed. The twins it replaced asked 0.

**Why missed:** the rule was written in the terms of the question (vanilla or not, lowest tier); the
engine's per-hero requirements live in a different place from the stats being compared.

**Prevent:** before handing the player any item, read `difficulty` (and the gender flags) against what a
new character holds. `tools/generate_career_kits.py` picks bows by lowest requirement first.

**Source:** issue #629 deep review, `docs/reviews/rca-career-kits-2026-09-19.md` finding 1 (2026-09-19).

### When the governing rule changes mid-task, re-derive every decision made under the old one

#629's rule changed twice in one session ("replace vanilla", then "never better than regular gear", then
"the lowest troops' own equipment, nothing new"). The orc careers' borrowed Isengard arrows were the right
answer to the first rule and wrong under the last (40 x 3 against the orcs' own 20 to 27 at 0 to 2), and
the retention design was built for a scan that the later rules made fragile. Neither was revisited.

**Why missed:** each new directive was applied to the next piece of work, not replayed over the earlier
answers and code.

**Prevent:** when the user restates the principle, list the decisions already taken and re-check each
against the new wording before building further.

**Source:** `docs/reviews/rca-career-kits-2026-09-19.md` findings 2 and 4 (2026-09-19).

### A change that supersedes a generator deletes or disarms every writer of that file

After #629 two scripts could still rewrite `taom_career_starting_equipment.xml` with the pre-#629 kits,
and every validator would have stayed green. One was marked "do not run" in the README; the other, a
one-off, was listed nowhere but a generator-ref registry.

**Why missed:** the sweep searched the docs for descriptions of the old behaviour instead of the code for
anything that can still write the file.

**Prevent:** `grep -rn <file name> tools/` for every writer of a file the change takes over, and delete it
(or make `main()` refuse, never a module-level exit, because `check_generator_item_refs.py` imports these
modules) in the same change.

**Source:** `docs/reviews/rca-career-kits-2026-09-19.md` finding 3 (2026-09-19).

### Cloning a sibling clones its unverified claims: re-verify every engine statement in the copied text

The great elk (#636) was built by copying the war ram, and three statements arrived word for word that the ram's
own files make without evidence: that the engine derives `as_war_ram_town_and_village` by suffix (only `_map` is
looked up, by the party icon), that the behavior's `: MissionLogic` base is pinned by a test (the test pinned only
`BehaviorTreeMissionLogic`), and a translation step that cannot work until the names are registered in the
Armory's English `Languages/loc_*.xml`. An older test idiom (a four-level path climb) came along too.

**Why missed:** a clone's CODE is proven by the donor's tests, which made the whole copy feel proven. Its prose,
comments and ledger steps are proven by nothing, and copying them reads as agreement.

**Prevent:** when cloning a feature, treat every engine claim, "pinned by" line and redo or owed step in the copied
comments and docs as new text you are asserting: verify each against the installed DLLs (`taom-src`) or the named
test, or drop it. Fix the donor's copy too, or file it.

**Source:** `docs/reviews/rca-elk-2026-09-22.md` findings F4, F5, F6 and F11 (2026-09-22).

**Recurred again 2026-09-23 night (#646 final review):** the first #646 review corrected "the horse rig has no attack
animation" in the Animalia doc but not in `/new-creature-mount`, `creature-mount-authoring.md` or five other copies, so
the next creature would have learned it again; and "a reskin has no clips" survived in the skill beside the paragraph
that sends a bought pack WITH its clips down the reskin path. Fix the template first (the skill, the authoring doc),
then grep the claim repo-wide.

**Recurred 2026-09-23 (`docs/reviews/rca-elk-delta-2026-09-23.md` F4), from the template itself:** four statements
said a mount agent's Character is its rider: `creature-mount-authoring.md`'s Phase 7 table and the elk, ram and
mumakil mission behaviors cloned from it. The engine builds a mount agent with a null character (v1.5.3
`Mission.cs:4611`), which #610 had recorded in `TaomAgentStatCalculateModel` on 2026-09-17. A fact established later
does not flow back by itself: when you establish an engine fact, grep for the claim it contradicts (here
`Character is the`) and fix the template first, since every clone copies it.

**Recurred again 2026-09-23 evening (`docs/reviews/rca-animalia-2026-09-23.md` row 13), from memory rather than a
copy:** the Animalia workflow doc, its ledger, the apply script's comment and the live `action_sets.xml` comment all
said the engine requires or derives both twins, hours after this lesson recorded that only `_map` is looked up. A
lesson in a category file does not reach text written without opening that file. The fact now sits in
`/new-creature-mount` Phase 4, the place creature work starts.

**Recurred 2026-10-15 (#794), inside an edit:** widening the dwarf-mount allowlist rewrote its comment and its rule
row, and both kept their old claims: the ram is "built for the dwarf skeleton so the rider bone lines up" (every one
of the five Monsters inherits the horse's `rider_sit_bone`, `Monster.cs:228-236`) and `Patch46` "enforces the same
invariant at runtime" (it strips every dwarf's horse in tournaments only). A sentence you edit is a sentence you
assert: re-verify what it still claims, not only the part you changed
([rca](../rca-wildmesh-mounts-2026-10-15.md) row 16).

### A new reference into the unversioned Armory lands with a gate that reads the live file (#644, 2026-09-23)

`race="nazghul"` names a race only the live `LOTRLOME_Armory/ModuleData/skins.xml` registers, and
`FaceGen.GetRaceOrDefault` is a plain dictionary index despite its name (v1.5.3
`TaleWorlds.MountAndBlade.FaceGen.cs:115-118`), so an install without the race throws out of the
NPCCharacters load on every campaign start. The #644 plan checked the Armory by reading it once; a
reinstall or a rename there would have left every repo gate green.

- **Why missed:** the "Unversioned modules" trap is phrased for a FIX landed in the Armory. A new
  REFERENCE into it reads as ordinary repo data.
- **Prevent:** `CultureRaceConsistencyTests.EveryCharacterRaceIsARealRegisteredRace` checks every
  `race` in ModuleData XML and XSLT against the installed skins, Inconclusive without the install.
  Give any new kind of reference into the Armory the same shape of gate in the same change: it reads
  the live file and skips, never fails, when the file is absent.
- **Source:** `docs/reviews/rca-nazgul-race-2026-09-23.md` finding 2 (2026-09-23).

### A CustomGame-only troop is not hidden: the Custom Battle picker lists every Soldier of a culture (#646, 2026-09-23)
The two `taom_test_*` riders were registered for CustomGame only and read as private test data, but
`ArmyCompositionGroupVM` lists every `IsSoldier && !IsObsolete` character, and TAOM offers every settled culture, so
both appeared in every player's Mirkwood cavalry picker, in English in every language.
- **Why missed:** "CustomGame only" answers where a troop loads, not who sees it.
- **Prevent:** a test troop is either `is_obsolete="true"` (hidden from the picker, still spawnable by
  `taom.spawn_troops`) or on the release checklist to delete; say which in the file's header.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` row 3.
- **Recurred 2026-10-15 (#794):** the WildMesh riders' header said "no campaign, save or culture roster ever sees
  them" while the workflow's own stage 11 said the picker lists them; the header was written from intent. The header
  text now sits in stage 11 of the quadruped workflow to copy, and test riders live in `ModuleData/test_riders/`
  ([rca](../rca-wildmesh-mounts-2026-10-15.md) row 6).

### Trace an availability claim through TAOM's own market, and quote Mike before calling it his decision (#646, 2026-09-23)
Six texts said "the moose is not sold" because the item is `is_merchandise="false"`. TAOM's CultureMarketplace never
reads that flag: `ItemPoolAdapter.GetAllItems` takes every item, `CultureItemPoolService.BuildPools` groups them by
culture, and the daily draw put the `Culture.mirkwood` moose in a Mirkwood town about once a fortnight. The review
scope then recorded "the moose is not sold" as Mike's standing decision; he had asked only that the starting elk be
sold. Asked, he chose to let the moose appear.
- **Why missed:** a vanilla flag was read as the whole story, and a session's own wording was promoted to a decision.
- **Prevent:** before writing that an item is or is not sold, dropped or looted, follow it through TAOM's systems (the
  CultureMarketplace pool and routing, loot and reward models), not only the vanilla flag. A decision attributed to
  Mike carries his words or the question he answered; anything else is the session's wording, and says so.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F2.

### When a feature moves where a value lives, grep every doc that tells a reader where to change it (#646, 2026-09-23)
The size moved from the Horse item onto the Monster, and the feature docs followed, but the modding handbook's
"Resize a mount" recipe still said to edit the item's `body_length`, "the only scale knob a mount has". For the three
sized mounts that edit is undone at every game init and fails the data tests; and the handbook is the no-C#
audience's only guide.
- **Why missed:** the doc sweep followed links from the feature, and the handbook recipe does not link to it.
- **Prevent:** when the place a value lives changes, grep the repo for the old place's name (the attribute, the file,
  "resize") and fix every how-to, the handbook and doc-lookup included, in the same change.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F6.

### A troop in a culture's hero party template reaches no lord whose clan binds its own (2026-09-25)
Both trolls sit only in `kingdom_hero_party_mordor_template`, the Mordor culture's default. A lord's roster comes from
`Clan.DefaultPartyTemplate`, which falls back to the culture's template only when the clan names none, and all 15 Mordor
clans name their own (9 in `spclans.xslt`, 6 in `characters/clans.xml`). So no AI lord fields a troll, and a comment
saying the troll "spawns via the Mordor hero party template" had carried the error since the cave troll's return.
- **Why missed:** the hill troll copied the cave troll's placement and comment without tracing `LordPartyComponent`.
- **Prevent:** before writing "spawns via template X", grep which clans and lords reference X; a culture template is a
  fallback, not a roster.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 6.

### A culture's lord template is not unused because every shipped clan binds its own (2026-09-25)
The review called Mordor's culture template unused because all 15 Mordor clans bind a template. A companion
made a lord gets a clan with the settlement's culture and no template (`Clan.CreateCompanionToLordClan`), so
`Clan.DefaultPartyTemplate` falls back to the culture's, and `Campaign.CalculateAverageWage` reads every main
culture's template too.
- **Why missed:** the claim was built from the shipped data, not from the callers of `DefaultPartyTemplate`.
- **Prevent:** before calling a template, list or setting unused, list every engine caller that can reach it.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 46.

### A cloned crafting piece does not keep the damage: the engine simulates damage and speed from piece geometry (2026-09-26)
The hill troll hammer copied the cave troll mace's two crafting pieces and changed only ids, names, meshes, body and
lengths, and its tool said "flags, materials and damage stay the proven ones" (`tools/oneoff/add_hill_troll_hammer_items.py`).
They did not. A crafted weapon stores no damage or speed; `Crafting` simulates both from each piece's weight, length and
centre of mass. The longer haft (3.51 m against the mace's 2.59 m) moved the centre of mass from 2.41 to 2.90 and the
inertia around the shoulder from 12.19 to 16.81, and that crossed a threshold in `CalculateSwingSpeed` (v1.5.3
`Crafting.cs:298-325`). For a two-handed weapon without `WideGrip` the second and third torque layers are
max(1, 19.5 - (inertia + 1.9)) and max(1, 16.8 - (inertia + 1.9)): 5.41 and 2.71 for the mace, both floored at 1 for
the hammer. The repo's port (`tools/melee_catalogue.py` over `melee_damage.py`) priced the hammer's swing at 23 Blunt
and speed 12, against the mace's 86 and 28. Setting the
head `weight` from 1.23 to 0.875 (live Armory, 2026-09-26 14:07) brings the shoulder inertia to 12.04 and the price
back to 86 Blunt and speed 28, at 3.40 m reach against the mace's 3.08 m. In-game numbers are still owed.
- **Why missed:** the copy read as a mesh swap with no balance effect, so nobody priced it, and the gate that prices
  every troop's melee kit was blind: `tools/melee_ladders.json` exempts `hill_troll` from `MELEE_LADDER_INVERSION`
  because it "carries the cave troll's two-handed mace", which stopped being true when the roster took the hammer. An
  exemption whose reason names the troop's weapon outlives the weapon silently.
- **Prevent:** after cloning or editing a crafting piece, price the item before and after
  (`python tools/analyze_melee_ladder.py --stdout`, or `melee_catalogue.price`) and put swing damage, swing speed and
  reach in the commit body; a cloned piece keeps its numbers only if the assembled weight, length and centre of mass
  are unchanged. When a troop's weapon changes, re-read its ladder exemption. "Rebuilding a crafted weapon from
  surviving parts is a balance change, not just a repair", above, is the same rule for re-pointed pieces.
- **Source:** 2026-09-26 review, lens 7 H1 and lens 4; live `LOTRLOME_crafting_pieces.xml`
  `wm_hill_troll_2h_hammer_head` (backup `.bak-hammerweight-20260926-140745`); `tools/melee_ladders.json` `exempt_troops`.

### A race added to character creation for a session must come out again (2026-09-28)
`sauron` went into Mordor's `cultures.json` races so Mike could build Sauron's face in character creation. A player
of that race would take every system keyed on the race name (dread aura, signature strikes, combat modifiers,
immortality with no heirs), the race has no `_facegen` action sets (the human fallback renders contorted
parents), and its female skins carry the male body. The line was removed once the face was captured.
- **Why missed:** the edit was treated as a test convenience; nothing gates which races a culture may offer, and
  the snapshot README's rule that `sauron` stays NPC-only was not read before the edit.
- **Prevent:** a race added to `cultures.json` for authoring is reverted in the same session; a permanent entry
  needs `as_<race>_facegen` sets, correct female skins and a decision on every race-keyed system.
- **Source:** `docs/reviews/rca-saruman-lord-and-faces-2026-09-28.md`.

### A culture-keyed armour feature needs a donor map, and a new global rule needs a check against other features' decisions
Nine lord cultures (Lindon, Lórien, Umbar, Abanissa, Shaghana, Khand and the three orc cultures) own no Armory armour.
Keyed by culture, their lord kit fell back to any culture's (vanilla pieces included) and their 22 towns could never
sell heavy or elite once the NotMerchandise flag closed the workshops' any-culture fallback. The fix is one map,
`armour_from` in `culture_marketplace_config.xml`, read by both the pools and the lord kit. In the same feature a new
global rule (the market draw refuses every XML non-merchandise item) silently reversed Mike's recorded decision that
the Animalia moose may be sold.
- **Why missed:** the culture id was assumed to be a kit id; the new rule was checked against the feature's own items.
- **Prevent:** before keying armour on a culture, count each culture's pieces and map the empty ones to a donor. When a
  rule newly excludes a class of items, list the ids it newly catches and grep the docs for decisions about them.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` rows 5 and 9 (Data flow A and B, Design).

### A new source of pool items must be recognised by every pass that prunes the same roster
`armour_from` merged a donor culture's armour into a receiving culture's CultureMarketplace pool, and its tests passed
at the pool. In game the daily `FilterForeignCultureItems` pass, which keeps a town's own culture and its routed items
only, stripped each donated piece the day after the draw put it there: a Rivendell helm in a Lindon town is "foreign".
- **Why missed:** the fix was tested at the seam it changed (the pool build); the second pass over the same roster,
  with its own notion of what belongs there, was never run against a donated piece.
- **Prevent:** when you add a way for items to reach a roster (a merge, a route, a guaranteed floor), list every pass
  that removes from that roster (filters, sweeps, caps) and test one of each against the new item. The filter now
  keeps anything the town culture's own pool carries.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` row 18 (the Step 4.6 convergence reviewer).

### A reward that only one culture can use is offered on the recipient's culture, not the giver's
"The Deep Seam" rows paid the giver's culture's lord's material, because LotrIssues offers on the giver's culture
only; the ladder spends only the player's own. A Gondor hero at a Rohan village earned metal no rung of theirs took.
- **Why missed:** the rows copied the Armourer's Commission, whose chest of the giver's people is useful to anyone.
- **Prevent:** before reusing a culture filter, ask whose culture the reward must match; a culture-bound reward
  filters on the player's culture as well (`for_player_culture`).
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` row 4 (Data flow B).

### Check a unique reward against every kit that already carries it
The lord's weapon rung, a top-of-ladder reward, offered Dale's own starting sword, which six career kits, ten
character-creation kits, three enlistment kits and five Dale troops carry, and its description called the picks
weapons that are "never sold" though every one was merchandise.
- **Why missed:** the picks were chosen by culture tag and weapon class; nobody searched the kits for them.
- **Prevent:** before naming an item a reward, count its `Item.<id>` references across the repo's ModuleData and
  both live modules (troops, lords, equipment sets, player and enlistment kits); prefer one no kit carries, and
  say in the data which picks break that rule and why (a later comment claimed it for a pick one troop carries).
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` rows 22 and 24 (XML lens; the doc correction).

### Enumerate hero items from the data's own markers, then have Mike rule on the whole list
The armour acquisition named-weapon list was completed once from the heroes people knew to search for, and
still missed ten: Tuor's two `[Heirloom]` axes, Galadriel's sword (named "Galadriel Sword", no possessive) and
the seven `[Noldor]` First Age swords. One of Tuor's axes turned up for sale in play.
- **Why missed:** the search started from names in mind, not from how the Armory marks a hero item.
- **Prevent:** list every crafted weapon and shield whose name carries a tag like `[Heirloom]`, a possessive
  of a proper name, or a character's name, across every `LOTRLOME_items` file, and put the full candidate list
  to Mike; a name-based search alone misses items named without a possessive.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` row 20 (found in play, 2026-09-28).

### A texture's canvas shape is not evidence, and the kit copy on disk may be a year stale
Mike read `t_rohan_ws_set1_n` showing 1024x512 in the Kit as a downsizing bug. A full header audit of both
texture passes (2,360 Armoury files, 487 TAOM_Map) found zero aspect changes, zero alpha drops and zero
bit-depth changes, so the shape was faithful. Chasing it further found a 2025-07-28 copy of the artist kit at
`E:\LOTRAOMAssets\Solus\wm_rohan_ws_1` whose 2048x2048 sheet contained the integrated 2048x1024 file as a
pixel-exact bottom-half crop, which read as proof the Armoury copy had been cropped at integration. Restoring
from it was wrong: the artist's delivery that morning scored RMSE 0.018 against the integrated file stretched
to square and 0.187 against the 2025 sheet downscaled. The 2025 layout sat in half its canvas with the rest as
padding, so it would have mapped every Rohan blade wrong on the shipped mesh.
- **Why missed:** UVs are normalized, so canvas aspect carries no information either way, and an audit that
  compares shapes cannot see a layout change. The older kit folder looked authoritative because it was larger
  and square, and nothing on disk dates a delivery against the integrated file.
- **Prevent:** never treat a non-square texture as a defect on its own, and never restore one from a copy found
  on disk without first running
  `magick compare -metric RMSE "(" integrated.png -resize "WxH!" ")" "(" candidate.png -alpha off ")" null:`
  against what is already in `AssetSources/`. Near zero is the same layout on a different canvas and is safe;
  a large value means the mesh moved with it, so ask the artist which delivery is current rather than taking
  the larger file. Sweeping all 64 `wm_*` kits this way matched 151 textures and found one discrepancy.
- **Source:** `docs/modding/module-armory.md` "A texture's canvas shape proves nothing" (Rohan set1, 2026-09-29)

### A troop joining a tree is read by every consumer that selects troops by role, not only by its recruiters (2026-09-29)
The goblin tree's two mountain spider riders were planned through their recruitment and their upgrade from the Lurker.
They were also the first Cavalry troops in the tree Goblin-town, the Misty Mountain Orcs and Blue Craig share, and
five consumers picked them up with no code change: the AI upgrade weighting (a lord commits each branch at 9999:1),
notable slot growth, the garrison culture swap (captured cavalry started mapping onto spiders), the enlistment roster
generator (goblin "cavalry" kits from spider-rider gear, on foot) and the skill rebaseliner (+94 and +244 points).
- **Why missed:** the plan traced the new ids inward (who recruits them) and never outward (who selects troops by
  `default_group`, formation or upgrade graph).
- **Prevent:** when a troop joins a tree, grep `DefaultFormationClass`, `default_group`, `UpgradeTargets`,
  `GetCulturePoolTroopIds` and every `troops_*.xml` reader under `tools/`, and decide for each consumer whether the new
  troop belongs. A creature-mount rider is now kept out of the garrison swap's replacement cells
  (`CreatureMountRiders`) and the enlistment generator's donors (`drop_creature_riders`), both keyed on the mount's
  Monster: a new spider rider needs no registration, a fourth creature Monster needs adding in both places.
- **Source:** `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` F1 to F4.

### A copy that writes every skill zeroes the ones a template omits (2026-10-01)
Kysaro's faction screen copies a picked character onto the player with `HeroDeveloper.SetInitialSkillLevel` for every skill. The eight picker-only legends were authored with three to five skills each, as his ask listed them, so a legend pick ended character creation with 13 to 15 skills at zero, wiping the backstory's gains. In the same change the new archer kits for Arwen, Haldir and Tauriel dropped the sidearm the replaced template carried, and a hair-tag trial for Denethor had no engine reader (a hero's face comes from his fixed key; tags are read only for characters without one).
- **Why missed:** the asks were applied as written, without reading the consumer: what the copy does with an omitted skill, what the replaced kit carried, which code reads hair tags for a hero.
- **Prevent:** before authoring data for a runtime copier, read the copier and author for it (here a full 18-skill sheet per character); diff a replacement kit against the one it replaces, slot by slot; and confirm an attribute has a reader for that character type before trialling it.
- **Source:** `docs/reviews/rca-faction-ui-2026-10-01.md` class E.

### A gate that flips an item's flag hides it from every reader of that flag, the ones you wanted included (2026-10-02)
Mike asked for tournament prizes of light, medium or heavy armour and below. Reading the code showed heavy had never been a prize since the armour gate shipped: `ApplyGating` sets `NotMerchandise` on heavy and above to keep them out of markets and loot, and TAOM's prize pool skipped every `NotMerchandise` item. That one flag also hid the real leaks. Troll Mace I and the troll shield were `is_merchandise="true"` in the Armory, the bracers had no flag at all (absent reads as merchandise), and all 12 troll crafting pieces could be researched, because nothing checked creature gear at all.
- **Why missed:** the gate reused the engine's flag as its switch, so every consumer of the flag inherited the gate's policy whether or not it shared it, and the prize pool's doc still described a tier band.
- **Prevent:** a consumer that needs the item's own merchandise status reads the gate's pre-flip record (`IArmourGateService.GetRecord(id).IsMerchandise`), never the live flag, and decides class from `GetClass`. For data that must never reach a player, gate the XML flags themselves (`CREATURE_GEAR_OBTAINABLE`), not the runtime paths one by one.
- **Source:** `docs/features/arena.md` "Prize pools", `docs/features/troll-race.md` (2026-10-02).

### A live Armory edit is not shipped until a release channel carries it (2026-10-02)
The troll-gear lockout edited the dev install's Armory and called it done; the XML lens ran the new gate against `E:\LOTRAOM_Releases\testing\Modules` and got the same 15 findings as before the edit. Players get the Armory from the releases folder after Mike's next editor package, and the gate and commit hook read only `BANNERLORD_GAME_DIR`.
- **Why missed:** "live" was read as "what players run"; the three-part guard for a live edit (a replay script in `tools/`, a gate, a snapshot README "APPLIED EDIT" block) was applied one part in three, with the script left in the scratchpad.
- **Prevent:** every live Armory or TAOM_Map edit ships with a `tools/` replay script that takes a `--modules` root, its "APPLIED EDIT" block, and a gate run with `--game-modules` against each release channel; the doc says which channels carry it.
- **Source:** `docs/reviews/rca-troll-gear-tournament-prizes-2026-10-02.md` finding 1.

### A live A/B test edit left applied becomes the shipped data (2026-10-02)
The 09-29 brow investigation ran two separating tests on the adult female dwarf in the live Armory `skins.xml`. The first (`brow_swap.py`) was restored and written up. The second (`head_swap.py`) swapped her head to vanilla `head_female_a` and her brows to `female_eyebrow_2`, was never restored and never mentioned in the handoff, and reached all three release channels. Three days later Mike saw every adult female dwarf with a blank human head floating above her helmet.
- **Why missed:** the handoff doc listed only the test that was restored; a test script with a `--restore` flag reads as safe, but nothing tracks whether anyone ran it.
- **Prevent:** a live-module test edit is restored in the same session, or the handoff doc names it under "applied, not restored" with its backup path until someone restores it. Before a release package, diff the live `skins.xml` against the repo snapshot.
- **Source:** `docs/investigations/upper-mesh-mapping-2026-09-29.md` "The head swap test".

### A filter that replaces a vanilla hard-coded list admits every culture vanilla never listed, and `nord`, `vakken`, `darshi` are in the registry (2026-10-02)
Vanilla's Custom Battle `Factions` getter is a fixed list whose every culture has a banner (`nord` only with NavalDLC, which supplies its key). TAOM's Patch19 swapped it for a predicate over the whole registry (`CanHaveSettlement && !IsBandit`), which also admitted vanilla's minor cultures `nord`, `vakken` and `darshi`. They have no `faction_banner_key`, and vanilla's Start recolours layer 0 of each side's banner unguarded, so picking one crashed (f9a7181d). `docs/modding/cultures.md` meanwhile told modders a missing key "gives a blank banner rather than a crash". This is the third leak of these three ids into a TAOM-wide culture set, after the BannerBearers default and the landless-culture CTD above.
- **Why missed:** the filter was written for the cultures TAOM authors, and nobody listed what it returned against the full registry (42 cultures, of which it kept 25 where 22 were meant). The doc row was written from the deserializer alone.
- **Prevent:** when a TAOM predicate replaces a vanilla hard-coded list, print what the predicate returns over the full registry and check each survivor against what the vanilla list guaranteed (here a banner layer). Name `nord`, `vakken`, `darshi` and `neutral_culture` explicitly in that check. A doc claim that an omission is safe must name the consumers it read.
- **Source:** `docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md`.

### An id "exists" only in the game types whose XML defines it; an XSLT template proves nothing on its own (2026-10-02)
The curated Custom Battle commander list named 24 lords (Sauron, Boromir, Théoden...) that `lords.xslt` builds from vanilla SandBox lords. The shipped-data test and a Codex cross-check accepted each id because a `lords.xslt` template matched it, but SandBox loads `lords.xml` for campaigns only, so in a Custom Battle the template rebuilt nothing and all twelve Mordor ids resolved to no one. Gondor and Rohan each kept one or two working ids, which made their lists look short rather than broken.
- **Why missed:** "defined" was checked against files, not against the `SubModule.xml` game types that load them; an XSLT only reshapes what some module already loaded for that game type.
- **Prevent:** a test that checks an id exists names the game type, and accepts only XML registered for it (`IncludedGameTypes`). To make a vanilla-derived character exist in a game type vanilla skips, register a stub file for that game type BEFORE the node whose XSLT rebuilds it (`characters/custom_battle_lords.xml`).
- **Source:** `docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md` "Two older Custom Battle defects", A.

### Map cells come from the measured settlement table, never a range or memory (2026-10-03)
The battle-scene grid's cells were attributed by sampling the grid PNG at every live settlement, and that table was right. The generator's Mordor row was then typed as `rng(161, 179)` from the numbered picture, which put Mordor scenes on 176-178: Harad and Khand castles, no Mordor settlement. The doc table, written from the sampling, already said otherwise. The lists it replaced had the same defect: the old Rohan scene on Minas Tirith's cells, the old Mordor lists on Gondor, Harad and Khand cells.
- **Why missed:** the evidence was measured once and the code, the doc table and the counts were each written separately from it; a cell holding two realms' settlements was given to one region by eye.
- **Prevent:** write each region's cells from the measured table; a cell with settlements of two realms is shared (the generator unions it) and named in the table; "(visual)" is only for a cell with no settlement. Read the generator's dry-run "shared cell" lines before committing a table change, and pin any cross-realm mistake in `RegionTableTests` (`tools/tests/test_build_battle_scenes.py`).
- **Source:** `docs/reviews/rca-battle-scene-regions-2026-10-03.md` findings 1 and 3.

### A data change carries the allowlist reasons and docs that describe it (2026-10-04)
The Uruk-hai Champion and Berserker kept the Berserker Skirt in the cape slot for four and a half months,
and the validator's bare-chested allowlist, two fixers and two feature docs explained their exemption by
that placement ("the skirt sits in the Cape slot as the chest stand-in"). When the skirt moved to the body
slot (#729), seven sentences became false at once, and three of four review lenses read the allowlist
entry as dead data.
- **Why missed:** each reason restated a data fact (which slot an item sits in) instead of the rule it
  serves, so nothing tied it to the data it described.
- **Prevent:** write an allowlist reason or a doc sentence as the rule (why the troop is exempt), not as
  the current placement; when a data change touches a troop or an item, grep the allowlists
  (`_BODYLESS_BY_DESIGN`, `_ARMOUR_LADDER_EXEMPT` and the fixers' copies) and the docs for its id in the
  same commit, and check the counts they state as well as the phrases.
- **Source:** `docs/reviews/rca-uruk-hai-skirt-body-2026-10-04.md` S1, S2 and C3.

### An empty body slot draws the race's underwear mesh: read skins.xml before describing a look change (2026-10-04)
The planned release note for the skirt fix said the skirt had never shown on the Berserker. It had: his
race's skin in the Armory's `skins.xml` names `sk_uruk_hai_skirt_a1` as its `underwear_bottom_mesh`, which
the engine draws while no body item is worn (`Equipment.GetUnderwearType`). Only the Champion, of the
Uruk-hai race, changes look.
- **Why missed:** the look was judged from the item's flags (`covers_body`) and the slot, not from the
  troop's race.
- **Prevent:** before a release note or an in-game check describes how a troop's look changes, read its
  race's skin in `skins.xml` (`underwear_top_mesh`, `underwear_bottom_mesh`) for what an empty slot
  shows, and aim the check at the troop whose look actually changes.
- **Source:** `docs/reviews/rca-uruk-hai-skirt-body-2026-10-04.md` S3.

### Check a culture-keyed config against the cultures the troops carry, after roster sharing (Race Abilities, 2026-10-04)
Race Abilities keyed its men's profiles on culture ids and proved each id exists. Khand's `spcultures.xslt` block binds Rhun's roster (`:1348-1355`), and those troops carry `Culture.khuzait`, so the `battania` profile reached only Khand's lords and town guard while Khand's soldiers fired Rhun's ability; Umbar likewise binds Harad's militia, patrols and starting garrisons. The commit body promised "Khand's Variags fight savage".
- **Why missed:** existence was checked, reach was not. A culture's definition says nothing about which troops carry it once the XSLT shares rosters between kingdoms.
- **Prevent:** for every culture key, list the troops whose own `culture=` is that id (the troop files, and the XSLT bindings that feed recruitment and garrisons). A key whose culture fields no soldiers is a design question to raise, not a row to ship.
- **Second pass (2026-10-04):** the first answer was itself incomplete. Variag Ferocity also reaches Khand's caravan
  masters, the `caravan_guard_khand` mercenaries its taverns hire out (vanilla picks a town's mercenary from
  `town.Culture.CaravanGuard`), and the Variag Ravagers (vanilla's Wolfskins minor faction, its culture passed
  through `spclans.xslt`); Umbar's volunteer pool and lord templates are its own `umbar` troops. Carriers come from
  minor-faction clans, caravans, tavern mercenaries and TAOM's volunteer pools as well, and the culture block shows
  none of them.
- **Source:** `docs/reviews/rca-race-abilities-2026-10-04.md` R17 (lens 7).

### A culture group in a config is listed from the culture data, never from memory (Tournament Rewards, 2026-10-04)
`tournament_rewards.json` gives the orc factors to Mordor, Isengard, Gundabad, Goblin-town, the Misty Mountain Orcs
and Dol Guldur, and not to Blue Craig, the third goblin kingdom, which falls to the neutral default. The
shipped-config test pinned the same six, so the data and its test came from one list.
- **Why missed:** the group "the orc hosts" was typed from memory, and the test was written from the data it
  checks.
- **Prevent:** derive a culture group from what defines it (the cultures' playable race, alignment and shared
  rosters in `taom_spcultures.xml`, `charactercreation/cultures.json`, `execution/alignment.json`), and make the test
  derive its expected set the same way. Sibling: "Check a culture-keyed config against the cultures the troops
  carry" above.
- **Source:** `docs/reviews/rca-tournament-rewards-2026-10-04.md` T2 (lens 7).

### Check a generated kit against the career it dresses, not only against its own rule (Career kits, 2026-10-06)
The #629 career-kit rule picked each culture's lowest non-vanilla troop gear. It handed Isengard and Mordor
careers the Mordor orc armour of their level-1 orcs, and three ranged careers named for a crossbow or javelins
a bow; the rule's own table showed both and the review approved it.
- **Why missed:** every pick was judged by level, vanilla-ness and re-equip skill. None was read against the
  career's name, its description or the race the player wears it on.
- **Prevent:** when a generator dresses a character, review its output against the character: the career's
  weapon, the culture's playable races (`charactercreation/cultures.json`), the line a kingdom's own troops
  wear. Encode each answer as a table the generator reads (`RANGED`, `ARMOUR_LINE`) with a literal-culture
  test, never a loop over the table.
- **Source:** `docs/reviews/rca-career-kits-uruk-2026-10-06.md` findings 1 and 2.

### A generated file whose pin runs only by hand drifts with its input (Career kits, 2026-10-06)
`998f054c` re-kitted Gondor's low troops without re-running `generate_career_kits.py`, and the career file sat
off its rule from v2.0.31 to v2.0.34: the install-gated `--verify` pin never ran.
- **Why missed:** the gate existed, but nothing ran it when its input (the troop files) changed in another
  commit.
- **Prevent:** a generator's `--verify` runs in the commit hook that fires on its INPUT files, not only in a
  test someone has to remember.
- **Source:** `docs/reviews/rca-career-kits-uruk-2026-10-06.md` finding 3.

### XSLT cultures no longer inherit vanilla's lord, teen and ruler templates (generated lord kits, 2026-10-06)
- **Why missed:** the entry above says custom cultures inherit none of the templates and XSLT cultures get them for free. Since `lord_template_rosters.xslt`, the six renamed cultures' adult lord, teen and ruler pools hold only TAOM's `taom_*` rosters; only child templates still come from vanilla. A generated Dunland lord had drawn vanilla Empire gear 26 times in 27.
- **Prevent:** treat `taom_lord_template_equipment.xml` as the only lord, teen and ruler pool for all twenty-two TAOM cultures (sixteen custom, six renamed vanilla). A roster it loses empties a pool (null equipment, NRE in four engine callers). Never rerun its generator whole (#637); hand-port. `LordTemplateRosterTests` checks every pool the engine requests.
- **Source:** `docs/reviews/rca-generated-lord-kits-2026-10-06.md`, [generated-lord-kits.md](../../features/generated-lord-kits.md).

### Hand `ResolveSide` an id and the culture of that same entity, and read what each id is from the data (Tournament Alignment, 2026-10-06)
`IAlignmentService.ResolveSide(id, culture)` falls back to the culture when the id is unlisted OR listed Neutral.
The tournament filter sided a town by its owner kingdom and the conquered TOWN's culture, so a town held by Khand,
Umbar, Shaghana, Abanissa, a player-founded kingdom or a kingdomless clan took the town's old side: Khand-held Minas
Tirith barred orcs, and a Gondor player's captured Minas Morgul seated them. The same change called `battania`
Dunland (it is Khand; `empire` is Dunland, and Evil), and exempted "the town's own troops" by the town's culture id
although seven cultures recruit another culture's troops, Umbar only for its basic troop.
- **Why missed:** the table was reasoned about from memory: what `ResolveSide`'s fallback receives, what an id
  names (TAOM reuses vanilla ids), and that a culture's troops share its culture. The two lessons above (troop
  cultures after roster sharing; culture groups from data) already covered two of the three, two days earlier: the
  author read `harmony-il.md` before coding and not this file, because the code under change was Arena C#, not
  culture data.
- **Prevent:** pair an id with its own entity's culture (`Settlement.MapFaction` and `MapFaction.Culture` for a
  town's owner, the CaravanTrade pairing), and test an unlisted id, a Neutral-listed id and a kingdomless owner.
  Before naming a realm's side or a culture's troops in code, a doc or a question to Mike, read `alignment.json`,
  `spkingdoms.xslt` and the culture's `basic_troop`/`elite_basic_troop` cultures. Any change that sides, groups or
  exempts by culture reads this file first, whatever folder the code lives in. When two lenses propose fixes for
  one finding, apply the one with the wider coverage.
- **Repeat:** repeated in Tokens of Esteem (#957, 2026-10-20), then found in Lord Courtesies, Hard Questions, the two execution seams, tournament hero entrants, Wanderer Allegiance and Prisoner Recruitment. Fixed in #957 part 2 by carrying the pair as one `SideIds` built only in `FactionSides`, with `SidePairScanTests` (an IL scan) failing on any new two-argument `ResolveSide` call, or a `SideIds` built or copied elsewhere (the `ExecutionParticipant` struct is gone), and four minor clan rows in `alignment.json` plus two clan-culture retags guarded by `ShippedClanSideCoverageTests`.
- **Source:** `docs/reviews/rca-tournament-alignment-filter-2026-10-06.md` findings 1 to 4.

### A culture promotion drops every table keyed on the host culture or its troop ids (#749, 2026-10-06)
`cc1713eb3` (2026-08-11) moved Lindon off `Culture.rivendell` onto its own culture with a cloned `lindon_*` tree. Nothing re-keyed the balance tables, so for two months Lindon troops weighed 1.0 against their Rivendell twins' 2.0 and 3.0, and Lindon parties had no survival bonus. A player found it.
- **Why missed:** `tools/promote_borrowed_cultures.py` writes the culture and the tree, `tools/retag_promoted_cultures.py` the retag, and neither writes or lists a keyed balance table. The #585 level-band test checks only troops that already have a weight row, so a tree with no rows passed it.
- **Prevent:** after a promotion, grep ModuleData and `Main/Features` for the host culture id and for the host tree's troop ids, and decide each hit (mirror, or exempt with a reason). Pin a cloned tree with a parity test against its source, like `EveryLindonTroop_WeighsTheSameAsItsRivendellTwin`. Still open for Lindon on 2026-10-06: clan party templates, Elven Wine, troop resource costs, Elite Emissary, banner bearers.
- **Source:** `docs/reviews/rca-lindon-balance-tables-2026-10-06.md`.

### A new kingdom's generators drift from their output, and the map save can duplicate a name (Arthedain, 2026-10-07)
Building Arthedain surfaced four traps no gate named in advance. `generate_new_faction_kingdoms.py`
and `promote_borrowed_cultures.py` regenerate every table entry by default, and Lindon's entries had
been retagged and re-templated after generation, so a plain run would have reverted Lindon.
`harvest_factionmap_strings.py` rebuilds every faction's strings from `factions.json`, whose Lindon card
is older than its corrected registered rows ("The Last Homely House", "Noldor"), so a re-harvest
reverted five Lindon rows. The Arnor armour pack is tagged `Culture.gondor`, so Arthedain owns no
armour by item culture: markets, lord's materials and armour acquisition all read it as Gondor's.
And a scene save after an entity rename left two entities named `castle_AN8` and none named
`castle_AN4`; the editor then wrote one castle's position into the other's row.
- **Why missed:** each tool was written for one batch and its table was never reconciled with the
  shipped output; the drift is invisible until the tool runs again.
- **Prevent:** run those generators with `--only <culture>` (now required by the kingdom generator);
  diff `taom_module_strings.xml` after any `harvest_factionmap_strings.py` run and restore every row
  that is not yours; read the `culture=` of a pack's items before keying a table on "the culture's
  armour"; after every scene save run `add_map_fortifications.py --check` and
  `add_map_villages.py --check` before any campaign load. Still open: Lindon's `factions.json` card
  text disagrees with its registered strings, and English reads the inline default.
- **Source:** [arthedain.md](../../features/arthedain.md).

### Hold a new culture's coverage with tests that read the data, not with a sweep (Arthedain, 2026-10-07)
The #749 lesson asked for a grep sweep of every table keyed on the scaffold culture. Arthedain's sweep covered ModuleData and still missed a C# map keyed on career ids (`CareerSystemIoC`, so all three careers' abilities were no-ops), a compound JSON key (`"gondor,gondor_soldiers"` in `race_abilities.json`), and both armour quests, excluded on a misread test. Each is now a test that reads the data: every career has an archetype, every character-creation culture has a commission row and a Deep Seam row, compiled defaults equal the shipped JSON, and the custom-battle culture set equals the playable cultures (`CultureDataFixture.MainCultureIds()`).
- **Why missed:** a grep for a culture id cannot see a table keyed on something else, and a hand list that "mirrors" another is checked by nobody.
- **Prevent:** when a table must cover every culture, write the test that reads the cultures from the data and fails on a missing one; a named known-gap set is allowed only with a reason and a test that it only shrinks. The recipe's "C# a kingdom touches" table lists every compiled list and its guard.
- **Source:** `docs/reviews/rca-arthedain-2026-10-07.md` findings 2 to 4, 9 and 10.

### A cloned wanderer block brings no backstory strings (wanderer ERROR text, 2026-10-08)
Five cultures (goblin, mistymountainorcs, bluecraig, lindon, arthedain; 53 wanderers) copied a donor's `NPCCharacter` blocks into `taom_wanderers.xml` but never added rows to `taom_wanderer_strings.xml`, so their conversations printed "ERROR: Text with id backstory_c doesn't exist!". The 2026-09-05 handbook measured the gap at 40 and recorded it as a gotcha, and Arthedain still added 13 more, because a measured gap with no gate does not stop the next culture.
- **Why missed:** the engine reads those rows with `GameTexts.FindText`, which renders a missing id as text rather than failing load, and no test read the strings file against the wanderer list. #257 had fixed the same gap for Âbanissa and Shaghâna by hand on 2026-05-31 with no test, and it came back three times: goblin and mistymountainorcs (2026-06-02), bluecraig and lindon (2026-08-11), arthedain (2026-10-08). `tools/promote_borrowed_cultures.py` copies wanderer blocks and never touches the strings file.
- **Prevent:** `WandererBackstoryCoverageTests` reads both files and fails on any wanderer missing one of the seven required rows; the culture and kingdom recipes now name the strings file. This is the rule of "A safety barrier that rests on shipped data needs a test, not a doc paragraph" above, applied late.
- **Source:** #757, #257; `docs/reviews/rca-wanderer-backstory-strings-2026-10-08.md`; [wanderers-and-named-companions.md](../../modding/wanderers-and-named-companions.md) "Gotchas".

### Give a culture whose gear carries another culture's tag market rows, and gate every id the engine drops in silence (#755, #756, 2026-10-08)
Arthedain's Arnor armour is tagged Gondor and its Númenórean blades untagged, and Lindon's gear is Rivendell's, so neither culture's towns stocked its own weapons and non-armour gear (`armour_from` brought only the donor's armour, all of it, Lindon's gold included) and the daily filter stripped what arrived. Separately, 15 kingdoms listed two policy ids the engine does not define, which `Kingdom.Deserialize` drops without a message, and vanilla's own misspelt Gondor id had the same fate.
- **Why missed:** both failures are silent at load. The culture checklist had no market row, and no test compared policy ids with the engine's list.
- **Prevent:** a culture that owns no items of its own gets `<Stock>` rows in `culture_marketplace_config.xml` (checklist row 15 in `culture-playability-wiring.md`; the validator fails a row that names nothing). For any engine id kept as data (policies, metals), keep a test that fails on an id the engine does not define, and list its hand copy in `/engine-bump`.
- **Source:** `docs/reviews/rca-market-stock-and-policies-2026-10-08.md`.

### The engine spawns every module's wanderer templates: a total conversion must retag vanilla's, and check which cultures had only vanilla ones (#758, 2026-10-08)
`CompanionsCampaignBehavior.InitializeCompanionTemplateList` pools every `CharacterObject` with `IsTemplate` and `Occupation.Wanderer` from every loaded module; per-culture `notable_templates` lists only feed the Faction screen. SandBox's 67 Calradian wanderers therefore made up about a quarter of every TAOM campaign's wanderers. `lords.xslt` now retags them to `NotAssigned` (retag, not delete: a saved hero references its template). The retag also removed the only wanderers Dale (`sturgia`) and Khand (`battania`) had, and the only female wanderers in the game, so Dale and Khand got ten each in the same change and #761 tracks the women.
- **Why missed:** `FactionRosterAdapter` documented `NotableTemplates` as the spawn pool, so the vanilla templates looked unreachable; and the vanilla templates silently filled gaps (two cultures, all women) that no test measured.
- **Prevent:** `VanillaWandererTemplateTransformTests` pins the retag and that `lords` registers ahead of every TAOM wanderer file; the retag is a hand block in `lords.xslt` that `complete_lords_xslt.py --apply` never rewrites; `RenamedCultureWandererListTests` checks the XSLT cultures list their wanderers. Before removing vanilla content from a pool, count what each culture keeps without it.
- **Source:** #758, #761, #762; `docs/reviews/rca-vanilla-wanderers-2026-10-08.md`.

### A TAOM roster that reuses a vanilla id appends to vanilla's unless it carries `_replaceWhileMerging` (#795, 2026-10-14)
`08b30bfc4` (2026-10-10) gave aserai (Harad) its own 37 culture-default rosters in `taom_char_creation_equipment.xml`, under the ids SandBox and SandBoxCore already define, with no `_replaceWhileMerging`. `EquipmentSet` has no unique key, so `MBObjectManager.MergeElements` appended each TAOM set after vanilla's, and `PlayerEquipmentAdapter` takes the first battle set and the first civilian set: vanilla's. The vanilla override hid this until the 2026-10-14 starter-kit fix removed its 12 duplicate aserai rosters; then every Harad start, careers included, would have worn Calradian gear. Three review lenses caught it before the commit.
- **Why missed:** the wiring tool and `StarterKitCoverageTests` counted a culture as covered when the culture-default file defined its rosters, without asking whether those rosters win the merge. The entry above ("belongs on the element the schema keys") covers where the flag goes, not that a new same-id roster needs it.
- **Prevent:** `wire_starter_kit_rosters.py` gives the flag to every culture-default roster whose id vanilla defines and refuses it on any roster vanilla lacks (that one would merge into the first roster of the document). `StarterKitCoverageTests` counts a vanilla culture with its own rosters only when each youth roster carries the flag, and the wiring tests check the committed file against vanilla's ids. Before adding a roster under a vanilla id anywhere, read which roster the consumer takes first.
- **Source:** `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` finding W1-1; #795.

### A player kit copied from a troop inherits its launcher's difficulty: cap it (Harad enlistment, 2026-10-15)
The enlistment generator gave the new Shaghana and Abanissa archer kits, and a hand copy gave the Aserai archer
sergeant, the Harad ladder bows their donor troops carry. Every Harad ladder bow is `difficulty="100"`, inherited from
the donor bow, and the quartermaster puts the kit in the inventory, so `CharacterHelper.CanUseItem` refused it to any
enlistee under Bow 100. An NPC troop never meets that check; a player does.
- **Why missed:** `generate_career_kits.py` keeps the lowest-difficulty launcher and `generate_starter_kit.py` forces 0,
  but `generate_enlistment_rosters.py` has no rule, and no gate reads launcher difficulty (`RANGED_DAMAGE_CEILING`
  reads damage). The validator, the career check and the full suite passed with the bug present.
- **Prevent:** a kit a player equips by hand takes a launcher he can equip at that rank: check `difficulty` against
  what the rank can have, never only the donor's kit. `EnlistmentArcherLauncherDataTests` pins the Harad-sphere
  chains; a generator cap and a validator check over every player-applied roster are owed (18 older kits).
- **Source:** [rca-harad-repair-2026-10-15.md](../rca-harad-repair-2026-10-15.md) findings 1 and 2.

### A port that touches troop files diffs the whole warning set against HEAD, not only the errors (#805, 2026-10-15)
Porting KEYforce's Harad weapons, the first bow fix put six regular archers on their tier's ladder cell. The validator
reported 0 errors and the port moved on, while its warnings showed the Serpent archers one tier up now out-shot by the
regulars, and the in-line Harad inversions rose. The same port left the 29 Shaghana and Abanissa enlistment kits on
their old donors' weapons, because the enlistment generator has no `--verify` and the commit hook never runs it.
- **Why missed:** the commit hook surfaces only errors, every ladder rule is a warning, and the property ("no lower
  tier beats a higher one in the line") was not measured; the previous port's lesson above says the same.
- **Prevent:** before committing any troop change, run `python tools/validate_moduledata.py` on HEAD and on the
  working tree and diff the warning lists for every troop file touched; a new warning is the change's to fix or to
  record. Then dry-run every generator that derives from troops, the ones without `--verify` included
  (`generate_enlistment_rosters.py --culture <c>`), and read what it would change.
- **Source:** [rca-keyforce-harad-port-2026-10-15.md](../rca-keyforce-harad-port-2026-10-15.md) findings 1 and 5.

### A baseline run proves it read the baseline; check one value you know changed (03320a65, 2026-10-16)
Porting KEYforce's javelins and maces, the "before" warning set came from `validate_moduledata.py --moduledata` on an
export of the commit before his. The melee pass ignores that flag and reads the repo's troops, so the "before" was the
new troops priced on the old Armory; the reported delta was wrong and hid two horsemen that flipped to over-armed.
- **Why missed:** the #805 lesson above says to diff the warning set, and the diff was run; nothing checked that each
  pass read the tree it was given. The scratch diff cut paths down to file names, which erased the only clue: the melee
  rows alone carried absolute repo paths.
- **Prevent:** before trusting a baseline, find one troop the change is known to alter and confirm its warning differs
  between the two runs; when a tool takes a data-root flag, read where each pass loads its input. Since `a9f2d7eda`
  the melee pass reads the given `--moduledata` troops and `--game-modules`; another pass that ignores the flag needs
  the same proof.
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) finding 2.

### Read the decision record before calling data hand-authored, generated or stale (03320a65, 2026-10-16)
The port's doc called the ten Aserai enlistment kits "hand-authored, not generated" from how they looked. Git says the
generator wrote them on 2026-09-01 and Erkam rewrote them on 2026-10-10; two reviewers then proposed reseeding them,
missing that Mike had kept them by decision D3 the day before.
- **Why missed:** the builder skipped `git log` (`evidence-over-claims.md` C1); the reviewers read the issue that
  cited the decision, not the RCA decision table that holds it.
- **Prevent:** before writing who made a data block or whether it should be regenerated, run `git log -S'<id>' --
  <file>` and grep `docs/reviews/rca-*.md` decision tables for the file; cite the decision in the doc and in the file.
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) finding 3.

### Open a scene before choosing its cells or its name (Gondor scenes, 2026-10-17)
A scene whose horizon shows Minas Tirith and Osgiliath went on five cells, one holding a Rohan castle near Edoras,
and a dark scene of cliffs, caves and ruins was named "Gondor Plains" after its id pattern.
- **Why missed:** the cell options came from region names and the grid table, and the name from the
  `<region>_battle_001` to "<Region> Plains" habit; nobody read `scene.xscene` or `atmosphere.xml` first.
- **Prevent:** before offering cells or a picker name, list the scene's landmark meshes and what lies inside its
  `border_soft` area. A scene that shows a named place gets its own region row on that place's cell (Fords of Isen,
  the Morannon, the Pelennor); only a generic scene takes a whole region. Settle the English name before the paid
  translation run.
- **Source:** [rca-gondor-field-scenes-2026-10-17.md](../rca-gondor-field-scenes-2026-10-17.md) finding 3 and 4.

### Audit a delivered scene's contents before wiring it to a settlement (Kysaro's drop, 2026-10-17)
Five Mordor towns, the start town among them, were pointed at a town scene with no `sp_player`, and four settlements
at scenes placing prefabs no loaded module defines; both passed every gate, because the gates check only that a
scene's folder exists and that a siege row declares its levels.
- **Why missed:** the scenes were wired from their names, their folders and the artist's "siege and civilian
  working", which was true on his install, whose Kit loads prefabs the shipped `Prefabs/` folder parked.
- **Prevent:** before wiring a delivered scene into `settlements.xml`, expand its prefabs against the loaded
  `Prefabs/` folders (`tools/audit_map_scene_memory.py --scene <dir> --loose-assets` lists the unresolved ones) and,
  for a town center, confirm an `sp_player`; then land an in-repo pin for the live edit
  (`SettlementSceneLiveDataTests`). State odds per cell from the dry run's shared-cell lines, never from a region's size.
- **Source:** [rca-kysaro-scene-drop-2026-10-17.md](../rca-kysaro-scene-drop-2026-10-17.md) findings 1, 2, 5 and 6.

### An art drop that adds a shader asset must bring its generated sources (#916, 2026-10-19)
lotraom-assets `db981663` moved 12 bow materials (on the shipped shader report) to new `taom_deformer_*` shader assets. The engine compiles a
shader only from `<Bannerlord>\Shaders\Sources`, and the Kit's "Generate Shader" had written the 18 `.rs` files on the
author's machine only, so every bow on those materials made its holder invisible everywhere else. The review of that
commit had flagged it HIGH; the materials went live anyway.
- **Why missed:** a shader asset looks complete inside the module; its real code lives in the game folder, which no
  module, mirror or gate covered.
- **Prevent:** a new TAOM shader is named `taom_<what>`, and its six generated `.rs` files (and any own `.rsh`) go into
  `Main/_Module/Shaders/Sources` in the same change that switches a material to it. `ShaderSourceInstall` copies them
  at startup, and `tools/package_release.py` refuses a package whose shader report names a `taom_` shader it does not
  ship. Never change a shipped `taom_` shader in place: ship a changed shader under a new name.
- **Source:** [rca-bow-shader-invisible-2026-10-19.md](../rca-bow-shader-invisible-2026-10-19.md) finding 0.

### A vanilla pick of another settlement of my culture can come back empty (Bard Town Guard, 2026-10-19)
The tavern musician's condition (`TavernEmployeesCampaignBehavior.conversation_talk_bard_on_condition`, v1.5.5
`:420-421`) picks a random town of the current town's culture other than the current one and reads its `.Name`.
Six TAOM cultures own one town, so the pick is null and the conversation throws, and culture conversion can make
more such towns at runtime. It is the same family as the landless-culture CTD above: vanilla code written for six
big cultures assumes "another settlement of my culture" exists.
- **Why missed:** nobody had swept vanilla for culture-filtered settlement picks; the landless fix covered one site.
- **Prevent:** when a TAOM culture owns one town (or none), or a feature moves settlements between cultures, sweep
  the engine for picks that filter `Settlement.All` (or `Town.AllTowns`) by culture and dereference the result. The
  2026-10-19 sweep of v1.5.5 found seven `GetRandomElementWithPredicate` sites; only the musician's was live (the
  RCA lists the other six). Fix the one live site by keeping the engine's pick and adding a fallback, never by skipping vanilla.
- **Source:** `docs/reviews/rca-bard-town-guard-2026-10-19.md`.

### A catalog keyed by item category must be counted against the shipped items, not the vanilla names (#863, 2026-10-19)
Tokens of Esteem gave Rohirrim a taste for `war_horse`. In TAOM's live Armory all 22 mounts are creatures (wargs, war
rams, elk, boars, spiders, mumakil) tagged `item_category="war_horse"`, seven of them sold in markets, so a warg became
a Rohirrim's prized gift. The orc taste named `orc` and `uruk` and missed five other orc races, two thirds of the
orc-race lords.
- **Why missed:** the catalog was seeded from vanilla category names and two race names.
- **Prevent:** before shipping a category or race list, count the live items per category and the lords per race in the
  data (`LOTRLOME_Armory` items and `skins.xml`, `characters/lords.xml`), and test the shipped list against the live
  data where it is present.
- **Source:** `docs/reviews/rca-tokens-of-esteem-2026-10-19.md` finding 2.

### Lord count is not party count (Dale expansion, 2026-10-20)
Party slots follow clan tier (`DefaultClanTierModel.GetPartyLimitForTier`: tier 0-2 one party, 3-4 two, 5-6 three, plus
one for a clan leader with the Talent Magnet perk), so adding lords to existing clans raises no limit. Spare fighting
lords only keep a clan's slots filled when lords are captured. Dale had 48 adult lords against a major-kingdom median of
75, and padding its nine clans would have left about 18 parties.
- **Why missed:** lord count reads as a proxy for army count, and nothing in the data shows the tier rule.
- **Prevent:** to grow a kingdom's armies, add clans or raise tiers; count party slots, not lords. Dale went to 14 clans
  and 30 party slots.
- **Source:** [dale-lord-expansion.md](../../features/dale-lord-expansion.md), `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

### Donor faces must be faces no loaded character wears (Dale expansion, 2026-10-20)
The 27 new Dale lords took the face of the nearest-age, same-sex lord from the same kingdom as a donor. Those donors were
still loaded, so the new lords were twins of existing ones at one court.
- **Why missed:** "nearest match" was chosen for look, and nobody checked whether the donor character still exists in the
  merged data.
- **Prevent:** take donor faces from vanilla lords whose faces TAOM's `lords.xslt` replaces, so no campaign character wears
  them, and gate the uniqueness of face keys in a test (`tools/tests/test_dale_lord_expansion.py`).
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

### Give a lord the kit of its role (Dale expansion, 2026-10-20)
The authoring tool rotated equipment rosters `a` to `h` across lords. Only rosters `a` and `b` carry a bow, so 5 of the 7
bowman lords had none.
- **Why missed:** the rotation was blind to roster contents, and the skill set (`dale_bowman`) was never compared with
  what the roster holds.
- **Prevent:** when a role is chosen by skill set, check the roster's contents against that role (a bow for an archer, a
  shield for a shield troop) and pin it in a shipped-data test.
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

### A donated banner key must use icon ids the banner_icons files define (Dale expansion, 2026-10-20)
`clan_mirkwood_5`'s banner key, donated to a new clan, draws a blank emblem because an icon id in it is not defined in
the `banner_icons` files. `ShippedHeraldryBannerKeyTests` checks only the key's shape, so it passed.
- **Why missed:** the gate validates syntax, not that each icon id resolves.
- **Prevent:** before donating a key, look each icon id up in the `banner_icons` files; prefer a key already used by
  clans that render correctly (Dale uses clans 2 to 9's).
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

### A culture cloned from a template inherits its banner: read the sigil, not only the key (Lindon, 2026-10-28)
`generate_new_faction_kingdoms.py` clones every new-faction clan from `clan_gundabad_1`, banner key included,
unless the realm names a `banner`; Lindon's entry named none, so its clans flew the Gundabad orc crest (icons 22000
and 22001), and its kingdom, cloned from Rivendell's, flew Rivendell's exact banner. The #1039 one-off then copied
`clan_lindon_1`'s key into four new clans, and every gate passed: the key parsed and each icon id resolved. Mike
saw the dark crest over Harlond and Forlond on the map.
- **Why missed:** the shape gate and the icon lookup above answer "does it render", not "is it this culture's
  emblem"; nobody looked at the sigil.
- **Prevent:** when cloning a culture or donating a key, look the icon ids up in `banner_icons.xml` and check the
  `material_name` sheet belongs to the new culture (the per-emblem PNGs in
  `GUI/SpriteParts/ui_taom_bannericons/<id>.png` show the sigil, white on transparent: view them on a dark
  background), and that the key is not another realm's word for word. A realm's shipped-data test pins its
  sheets (`test_every_lindon_clan_flies_its_own_elven_banner`), and `test_generate_new_faction_kingdoms.py`
  requires every regeneratable realm to name a banner and one icon per clan.
- **Source:** #1039, Mike's report of 2026-10-28; [rca-lindon-banners-2026-10-28.md](../rca-lindon-banners-2026-10-28.md).

### A default_group fix is a retag and a restat, and its gate must check both directions (#953, 2026-10-20)
The bow-only Dunland Hunter was tagged `Infantry` and three Falcon horse archers `Cavalry`, so they
fought as melee troops, and the Falcons fought sieges as infantry. Retagging them left their skills on
the old curves (Falcon Polearm 250 with no polearm), because `rebalance_troops.py` picks the curve from
the same attribute.
- **Why missed:** `default_group` fails soft and has many readers: the engine, TAOM features and two
  offline generators. The gate planned after #522 and #554 (#555 item 3) checked only Ranged troops that
  carry no launcher, the opposite direction of this bug.
- **Prevent:** when you change a troop's group, run `rebalance_troops.py --fix-monotonicity --restat <ids>`
  in the same change. A group gate uses the engine's hero rule (horse crossed with launcher) in both
  directions, and it reads troop-level `<equipment>`, where the Falcons carry their horse.
- **Source:** `docs/reviews/rca-dunland-formation-groups-2026-10-20.md`; #555 item 3.

### A template that other cultures also list must be cloned, not retagged (#957, 2026-10-20)
The four minor clans' leader templates (`spc_legion_of_the_betrayed_leader_*` and the rest) looked like clan-private data, so the first fix retagged their culture to the clan's side. `spcultures.xslt` passes the same 16 templates through as the `lord_templates` and `rebellion_hero_templates` of the `empire` (Dunland) and `vlandia` (Rohan) cultures, and a hero keeps its template's culture, so the retag would have spawned Arthedain, Umbar, Dunland or Beorning heroes for Dunland and Rohan companion clans and rebellions.
- **Why missed:** the clan files name the templates and nothing in the clan files names who else uses them; the user of a template is found in the culture files.
- **Prevent:** before retagging a shared `NPCCharacter`, grep every module's culture XML for its id (`lord_templates`, `rebellion_hero_templates`, `notable_templates`). A template with a second user is cloned under a new id (`taom_` plus the original), the owner is pointed at the clone, and the original stays vanilla. Pin it: the clone equals the original except id and culture, and the original is unchanged (`LeaderClones_AreTheOriginalsWithOnlyTheIdAndCultureChanged`). Never rename or remove the clone: a save holds it by id in the clan's list and in each leader's origin character.
- **Source:** `docs/reviews/rca-tokens-of-esteem-sides-2026-10-20.md`, wave 1, minor-clan cultures.
### Check a settlement id against the live map before a feature pins anything to it (Oaths of Service, 2026-10-19)
Aragorn's named-companion spawn `town_EN2` was documented as Bree for months; the live `TAOM_Map` names it
Carreglyn in Dunland. It only mattered as a starting point until a new `stay_at_home` flag returned him there
every day.
- **Why missed:** the repo's `settlements.xml` is a stale shadow that names the town differently again, so no
  in-repo read could disagree, and the builder reused an existing id without re-reading what it is.
- **Prevent:** when a change gives an existing settlement id a new, stronger role (a home, a daily target, a
  spawn), read its row in the live `TAOM_Map/ModuleData/settlements.xml` and land a `LiveInstall` test that the
  config's ids resolve (`NamedCompanionShippedDataTests`).
- **Source:** [rca-oaths-of-service-2026-10-19.md](../rca-oaths-of-service-2026-10-19.md) finding 1.

### Taking a mechanic away from a cloned culture strands the career passives it cloned with it (#963, 2026-10-21)
Arthedain was cloned from Gondor, and its troops were then exempted from special-resource costs. The Knight of Arthedain pick `knight_of_arthedain_t3_a_p4` (-10% special-resource upgrade cost) is a verbatim clone of Gondor's `knight_of_belfalas_t3_a_p4`, so after the exemption it discounts no troop of its own tree.
- **Why missed:** the plan traced every reader of the cost rows (`GetTroopCost` and its callers) and stopped there. A career passive does not read the row; it modifies the mechanic the row feeds, so a search for readers cannot find it.
- **Prevent:** when a change removes or exempts a culture from a mechanic, grep that culture's choices in `career_system/taom_career_choices.xml` for every `PassiveEffect type` that modifies the mechanic (`SpecialResourceUpgradeCostModifier` and its siblings), and put each hit to Mike: keep it and say what it still does, or replace it. `tools/insert_new_faction_careers.py` skips a culture that already exists, so the fix is a hand edit.
- **Source:** [rca-arthedain-special-resource-costs-2026-10-21.md](../rca-arthedain-special-resource-costs-2026-10-21.md) finding 3.
### Place and side an outlaw clan from TAOM's own data, and move every text with it (#870, 2026-10-21)
Fire and Tribute first put the `erebor_warriors` host on the Free side and anchored it at Erebor's halls, because of the
clan's id. TAOM renamed that clan the Blacklocks, "fallen into shadow", and all ten of its hideouts sit beside Rhûn
fiefs. The side was then moved in the JSON while the MCM hints still named it under the Free switch. The Gondor
outlaws were anchored on the west coast while their camps are on the Ithilien front.
- **Why missed:** a clan id read as a lore fact, and a side change made in one file.
- **Prevent:** read a clan's name, description and hideout positions before giving it a side or an anchor, and grep
  every text that names that side when it moves. Fire and Tribute now has a LiveInstall test that each host's anchors
  belong to realms of its own side.
- **Source:** `docs/reviews/rca-fire-and-tribute-slice1-2026-10-21.md` findings 1, 2 and 5.

### A lady on a face template carries her own hair tags (#978, 2026-10-23)
Cardolan's and Rhudaur's 14 ladies moved from copied face keys to the `fighter_gondor` template so each lord rolls a fresh face. The template's hair tags are men's styles that match no adult female hair in vanilla `skins.xml`, and with no match the native roll falls back to the template keys' hair indices, where a woman's index 0 is the Bald mesh: about half would have started bald, for the whole campaign. A copied key had carried its hair, so nothing was missing before the swap.
- **Why missed:** the template replaced the keys to pass the face-variety ceiling, and nobody listed what the keys had supplied; `HeroFaceVarietyDataTests` models faces, not hair.
- **Prevent:** a human lady on a face template carries `<hair_tags>` in her `<face>` (`empire` matches 10 of 22 adult female hairs, none bald), as the Harad ladies carry `aserai`. `FemaleLordHairDataTests` gates it. When you replace one data mechanism with another, list what the old one supplied implicitly before you trust the new one.
- **Source:** [rca-cardolan-rhudaur-2026-10-23.md](../rca-cardolan-rhudaur-2026-10-23.md) finding 1.

### Read what a reused binding contains, not only that it exists (#1039, 2026-10-27)
The four new Lindon clans reused `clan_lindon_2`'s `default_party_template`, as the Dale expansion reused its own culture's templates. That template's 14 stacks were all Rivendell troops, left from the era when Lindon borrowed the `rivendell` culture, so every new lord would have led "[Rivendell]" units while the castles' garrisons held Lindon ones. `Clan.DefaultPartyTemplate` returns the clan's binding before the culture's.
- **Why missed:** the plan checked that the template id exists, which is what the Dale one-off asserts, and never read its stacks.
- **Prevent:** before reusing a template, roster or binding for a culture, read one entry of it and confirm its culture. A borrowed-era leftover keeps its old troops after the culture is promoted.
- **Source:** [rca-lindon-expansion-2026-10-27.md](../rca-lindon-expansion-2026-10-27.md) finding 2.

### A realm that borrows another kingdom's armour wears it at or above that kingdom's band (Ered Luin, 2026-10-27)
Ered Luin's first troop tree put 50 Erebor and Iron Hills pieces on troops below the level Erebor wears them at. The armour class table and the restat band a piece by its lowest battle wearer, so 26 Erebor pieces fell from elite to heavy and 14 left the armoury gate, an economy change to Erebor that nobody asked for. Erebor dresses above its id tiers (its "heavy" pieces from level 31), so any level-26 borrower lands below it.
- **Why missed:** the tree was dressed by the id tier word, which `ARMOUR_MESH_TIER_LADDER` checks; no gate compares a piece's wearers across kingdoms. The same thing happened once with Cardolan (#978 finding 2) and was accepted as data.
- **Prevent:** a generated realm wears a borrowed piece only at or above the band of its lowest wearer elsewhere; `BorrowedArmourAnchorTests` in `tools/tests/test_realm_troops.py` gates Ered Luin. Also check that a borrowed weapon is not in `<NamedWeapons>` (Dáin's hammer was).
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) findings 1 and 5.

### Re-derive a precedent's mechanism before you copy its reason (Ered Luin, 2026-10-27)
Ered Luin's ladies got a hair tag "because an unmatched tag falls back to Bald", the reason the Cardolan ladies got theirs. That holds for `fighter_gondor` and not for `fighter_erebor`, whose keys carry hair indices 1 and 10, so no dwarf lady could start bald.
- **Why missed:** the reason was copied with the fix, for a different race and template.
- **Prevent:** when a precedent's fix rests on a mechanism (a fallback, an index, a default), check the mechanism against the new data before writing the same reason down.
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) finding 6.

### A kingdom's name is the bare realm name; a renamed text needs its cache entry changed too (#1050, 2026-10-28)
Arthedain, Cardolan, Rhudaur and Ered Luin shipped as "Kingdom of X" in the kingdom list, where every other realm shows a bare name. The generator table had copied the faction card's wording into `name`. Arthedain's translations followed it ("Königreich Arthedain"), and the translation cache, which maps an id straight to its text, would have served that text back over any row corrected by hand.
- **Why missed:** each realm was built from the previous one's table row, and no check compared one kingdom's `name` with the others.
- **Prevent:** `KingdomNameTests` (`tools/tests/test_generate_new_faction_kingdoms.py`) fails a "Kingdom of" `name` in the generator table and the shipped XML or XSLT, and a language row of a bare name that adds its language's word for kingdom. Rename through the generator, then change each language row and its `translation_cache` entry together ([recipe-add-a-kingdom.md](../../modding/recipe-add-a-kingdom.md) "Gotchas").
- **Source:** #1050.

### A realm's look has five owners: change them together (banner packing, 2026-10-28)
Cardolan's banner went green and white while its clans kept brown `color`/`color2`, so Patch23 dressed its troops brown; `factions.json` and the culture colours kept the old Lindon and Cardolan colours, and two tool tables would have written them back.
- **Why missed:** the change was made and reviewed where banners are defined.
- **Prevent:** when a realm's banner or colours change, update in one change the kingdom banner key and colours, the clans' `color`/`color2` (Patch23 tint), the culture `color`/`color2`, the `factionmap/factions.json` colour, and every tool table that writes them (`generate_new_faction_kingdoms.py`, `promote_borrowed_cultures.py`, `make_new_factions_playable.py`).
- **Source:** [rca-banner-packing-2026-10-28.md](../rca-banner-packing-2026-10-28.md) findings 4 and 5.

### Apply a new kingdom's live map rows in its merge sitting, not mid-build (#1053, 2026-10-28)
Anduin Vale's and Angáladh's 41 settlement rows went into the live, unversioned TAOM_Map while only the unmerged branch defined their cultures and clans. Every other checkout's validator then failed with 52 errors and its ModuleData commit hook blocked, and a campaign started with another build would have loaded those settlements on placeholder objects. Rolling the rows back reversed it: the branch's own validator then reported `LANDLESS_CULTURE`. One shared file can satisfy only one checkout at a time.
- **Why missed:** the recipe orders the map step early, and the hazard was written down only as a Known gap of the previous realm (Ered Luin, recorded as a MEDIUM with no issue), which the next builder does not read.
- **Prevent:** during a kingdom build, run the map tools as dry runs; apply the rows, then the BR/IT tags, in the merge sitting, and deploy right after ([recipe-add-a-kingdom.md](../../modding/recipe-add-a-kingdom.md) step 9). If rows must go in early for an in-game test, take them out again before other work resumes. #1055 is the gate.
- **Source:** [rca-anduin-vale-angaladh-2026-10-28.md](../rca-anduin-vale-angaladh-2026-10-28.md) findings 1, 2, 8 and 9.

### Check who else uses a reused id, not only that it exists (#1053, 2026-10-28)
Angáladh's banners took Silvan icons the generator comment called unused; Mirkwood's Nos Galengrim flies three of them. The six new careers took Dale's portrait sprites, which no sprite sheet registers.
- **Why missed:** existence was checked, and the banner check used a layer parser that does not match the key format.
- **Prevent:** count a reused icon, sprite or template id with a plain token search over every file that can name it, and read the result before calling it unused.
- **Source:** [rca-anduin-vale-angaladh-2026-10-28.md](../rca-anduin-vale-angaladh-2026-10-28.md) findings 12 and 13.
### A generated option's text is checked against its consumer, not only its numbers (#769 C2, 2026-10-15)
The career forks generator prices every option and validates its types, but the text a player reads came
from the plan's drafting language. In the Gondor pilot one option promised knockdown resistance against
charges that Combat Mechanics decides before any resistance is read, two named Castar where the resource
follows the player's kingdom, and one said "shields" where weapon parries count too.
- **Why missed:** the balance gate checks magnitudes and types; nothing reads the words.
- **Prevent:** before a kingdom's review table is approved, read each option's description against its
  effect type's line in `CareerPerkConsumerMap.Describe` and the traps in `docs/features/career-system.md`
  (forced and heavy-charge knockdowns, the kingdom-first resource, influence outside a kingdom).
- **Source:** `docs/reviews/rca-career-gondor-pilot-2026-10-15.md` pattern.

### When a culture gains a system, search the prose as well as the code (dire wolves, 2026-11-04)

Three goblin cultures joined War Spoils. The kingdom recipe, the Elite Emissary config and test, and the garrison swap comments still said they had no resource or no swap cavalry, and three paid riders had no `recruit_cost`, so a notable sold them free.

- **Why missed:** the search covered code that branches on the resource, and the cost model was read from the upgrade path only.
- **Prevent:** grep the culture ids across `docs/`, config comments and test comments in the same change. A paid troop's cost row covers each route that adds it: upgrade, recruit and merchant.
- **Source:** [rca-dire-wolf-2026-11-04.md](../rca-dire-wolf-2026-11-04.md).

### Pin the promise of a new troop tree, not only its files (Lothlorien, 2026-11-05)

Lothlorien got its own tree, and the tree loaded, validated and passed every test. Its seven military party templates, its enlistment kits, its troop weights and its career kits still belonged to Rivendell, so joining Lothlorien paid out Rivendell troops.

- **Why missed:** every gate checks that a reference resolves or a file is well formed. None checks who owns it, and the party-template test allows sharing another culture's templates on purpose.
- **Prevent:** a culture that gets its own troops file gets a data test that its culture block, its templates and its weights name no other culture's troops (`LothlorienOwnTreeDataTests` is the shape). Walk the consumer list in `.claude/rules/troops.md` and `docs/ai-includes/new-culture-authoring.md` for each one.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) findings F2, F3, F8 and F9.

### Check the art cache entries before saying new Armory art works (Lothlorien, 2026-11-05)

The Lorien armour pack arrived in the live Armory with every item, mesh name and collision reference correct and no `RuntimeDataCache` entry for any of its 23 packages. The client skips a mesh package that has no entry and logs nothing (observed; the native code that decides it is not traced, and material packages load without one).

- **Why missed:** the armory audit and the validator check names and references, which pass without the entry. The contributor's notes said the check could not run on his machine.
- **Prevent:** after any art drop, run `python tools/check_rdc_entries.py --under <the new folder>` and read `without-rdc`. The lotraom-assets mirror tracks the entries; copy the missing ones, or open the Armory in the Kit and save. See also `docs/reviews/lessons/animation-skeleton.md`.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) finding F1.

### Adding an upgrade edge changes more than the troop tree (Arnor elite troops, 2026-11-06)

Three troops were added as upgrade targets and kept out of every party template and recruitment pool, on the reasoning that nothing else in the game would change. The engine's AI upgrader and the notables' volunteer growth both read `upgrade_targets`: every AI Lancer, Warden and Ranger Captain with the XP now upgrades into them, a former leaf now grows volunteers, and a second target on one troop sends about half of the AI lords' upgrades to whichever target the party leader's hash picks (`DefaultPartyTroopUpgradeModel.GetUpgradeChanceForTroopUpgrade`).

- **Why missed:** the scope claim came from "in no template and no pool", not from a list of the readers of `UpgradeTargets`. The generator's self-check proves the tree is well formed, not what the engine does with an edge.
- **Prevent:** before adding a troop to a tree, list the readers of the edge (AI upgrader, volunteer growth below `MaxVolunteerTier`, garrison conversion, field commission, and any "highest troop of a culture" selector such as `FactionRoster.EliteInfantry`) and write what each does with the new id. Never give a mid-tree troop a second target unless both targets lead somewhere of equal standing: put a branch at the top of a line, where the split falls between two end points.
- **Source:** [rca-arnor-elite-troops-2026-11-06.md](../rca-arnor-elite-troops-2026-11-06.md) findings F2, F3 and F4.

### A role curve must match the engine skill of the weapon in Item0 (Arnor elite troops, 2026-11-06)

The Evendim Warden carried a poleaxe in Item0 on the generator's `twohand` curve (TwoHanded 270, Polearm 220). The engine scores a `TwoHandedPolearm` with Polearm, and the AI's block and parry scale with the skill of the weapon in hand, which at spawn is Item0. The tier 7 troop fought below its tier 6 source. The King's Guard uses the same curve without a problem because its Item0 is a greatsword.

- **Why missed:** a role name describes a weapon family ("two-handed"), and a poleaxe is two-handed by name. No gate compares the relevant skill of Item0 with the curve; two older troops (`arthedain_squire`, `rhudaur_squire`) have the same shape.
- **Prevent:** for every new troop read the crafting template of Item0 and map it with `WeaponComponentData.GetRelevantSkillFromWeaponClass`: polearms (and pikes) take the `spear` role, two-handed swords and axes `twohand`, one-handed blades `sword`. Pin it in the generator's test (`test_the_evendim_warden_fights_its_opening_poleaxe_at_its_best_melee_skill` is the shape).
- **Source:** [rca-arnor-elite-troops-2026-11-06.md](../rca-arnor-elite-troops-2026-11-06.md) finding F1.

### Compare every attribute of a generated item family with a sibling's same-slot items (Lorien leg armour, 2026-11-06)

The Lorien armour generator wrote `covers_legs="false"` on all eight leg pieces, so the leg skin mesh was drawn under every greave (whether the shin showed depends on each mesh, and no in-game sighting is cited). The deep review of 2026-11-05 had read the same generator and fixed `has_gender_variations` and the lord-only flag, because those were the attributes it already suspected. It never listed the others.

- **Why missed:** the review checked the attributes it expected to be wrong. No gate reads `covers_legs` ([moduledata-validation.md](../../features/moduledata-validation.md) lists it as a coverage gap), and [items-armor.md](../../modding/items-armor.md) rule 5 states the convention but nothing enforces it.
- **Prevent:** before the first `--apply` of an item generator, list the attributes it writes for each slot and diff that set against a sibling culture's items of the same slot. `tools/tests/test_generate_lothlorien_armor.py` pins `covers_legs` for Lorien. Shoes that leave the shin bare stay `false` on purpose (Mike, 2026-11-06).
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) round 2, R6.

### Look for where an asset lives before calling it unversioned (Lorien armour, 2026-11-05)

The first review report said the Lorien armour was in no repo and would break a clean checkout. The items and art are in the lotraom-assets repo (`E:\repos\lotraom-assets`), which the maintainer syncs into the live Armory by hand.

- **Why missed:** the trap index says the Armory is unversioned, and the report stopped there instead of looking for the source repo.
- **Prevent:** before reporting a risk about an unversioned module, check lotraom-assets (`git log -- <path>`) and the mirror's `RuntimeDataCache` folder. A session never edits the mirror: it is the maintainer's to sync. The same assumption came back for the Snow Orc armour on 2026-11-06 ("exists only in the live Armory"; the mirror held it, byte-equal, since commit `274f7c18f`): check each file, not the folder.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) round 2, R1.

### Run dependent generators in order, and scope each to one culture (Lorien enlistment, 2026-11-05)

The Lorien enlistment rosters were seeded before the militia troops existed, so 9 of 14 cells were seeded and an archer recruit got a spear and shield with no bow. A later unscoped `generate_enlistment_rosters.py --apply` rewrote about 6,700 lines across other cultures, which had to be reverted.

- **Why missed:** the order troops, then skills, then enlistment was kept in the session's head. The enlistment generator has no `--check`, so no command compared its output with the shipped file.
- **Prevent:** follow the order in [new-culture-authoring.md](../../ai-includes/new-culture-authoring.md) 3d, always pass `--culture`, and diff a generator without `--check` against a scratch copy. Adding `--check` to the troop and enlistment generators is a standing follow-up.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) finding F3 and round 2, R3.

### A file generated from a hand-edited source is a consumer: regenerate it or hand-port it in the same change (Lorien lord templates, 2026-11-06)

Five Lorien lord battle templates were rewritten into Lorien armour and the lords were declared done. `taom_lord_template_equipment.xml` is generated from the first battle set of each culture's equipment file, and its Lorien lord and ruler battle rosters kept Rivendell gold. The engine picks those rosters for a new ruler, for a rebel lord and for a woman who comes of age as a lord. Regenerating is not safe either: the generator's dry run renders 186 rosters against the 306 shipped, so `--apply` deletes 120 and re-equips 78 (issue #637).

- **Why missed:** the consumer checklist was written from the troop side and named no file derived from a hand-edited source. The generator has no `--check`, and the file is in neither commit, so a review scoped by the diff could not list it. Codex, the Data flow lens and the Engine lens found it by reading the generator and following the file forward.
- **Prevent:** when you change a source file, grep the repo for the tools that read it (`grep -rn "taom_equipment_sets_" tools/`) and list every derived file before you call the change done. A derived file that cannot be regenerated safely is hand-ported, and a data test pins the result (`LothlorienGeneratedLordAndRulerBattleRosters_WearLorienArmourOnEveryArmourSlot`). The consumer table is in [new-culture-authoring.md](../../ai-includes/new-culture-authoring.md) 3d.
- **Source:** [rca-lothlorien-round2-2026-11-06.md](../rca-lothlorien-round2-2026-11-06.md) finding F1.

### Restore a decision by the property behind it, and assert a guard or delete it (Isengard starter boots, 2026-11-06)

The maintainer decided that the Uruk-hai shoes show the shin. A one-off script flipped every false in the Isengard starter file to true, and a second script restored the two items whose ids said "shoes". Three starter boots that draw the same shoe mesh stayed true. The first script also built a list meant to prove every changed item was a leg piece, and never asserted it.

- **Why missed:** both scripts selected items by id, and the decision was about a mesh. Neither defaulted to a dry run, and an unchecked guard looks like a check.
- **Prevent:** select by the property the decision names (here the mesh), assert the expected count, default to a dry run, and delete a computed guard that nothing asserts. `tools/audit_leg_cover_flags.py` (a `data_gates` row) now enforces the leg rule and reports all three boots on the pre-fix file.
- **Source:** [rca-lothlorien-round2-2026-11-06.md](../rca-lothlorien-round2-2026-11-06.md) finding F2.

### A best-candidate substitution collapses distinct items into one: keep inputs distinct (Black Uruk weapons, 2026-11-07)

A player saw two halberds in one Barad-Dur Guard set and the same Black Numenorean lance on almost every Black Uruk Grunt. `fix_melee_ladder.py` (2026-09-21) picked the single best in-band weapon for each out-of-band one, so a spear and a spare halberd in one troop both became Uruk Halberd IX, and three Orc Polearms became one lance. The per-slot swap and the shield check both passed, because neither looks at what else the troop holds.

- **Why missed:** the fixer's tests checked each swap alone; no test gave it two weapons of one class in one troop. The UI shows set 1 only, so the collapse stayed out of sight for weeks.
- **Prevent:** `pick_substitute` takes the troop's kept and already-chosen ids and skips them (`test_two_weapons_of_one_troop_never_collapse_onto_one_replacement`). Before a hand repair of a Mordor low-tier roster, run `generate_career_kits.py --verify`: the career kit takes the most-carried low-tier polearm, so a rotation can move a player kit.
- **Source:** [rca-black-uruk-weapons-2026-11-07.md](../rca-black-uruk-weapons-2026-11-07.md).
### A tattoo entry names the material the Kit declared, and a miss draws nothing and logs nothing (Harad war paint, #1100)
- **Why missed:** All 15 entries in `skins.xml` named `tattoo_harad_a_mat`, copied from yotthani's package, while the Kit had named its materials `tattoo_harad_a`. The face editor listed the tiles and the head stayed bare, with no line in either log. The load log showed the file opening, so an XSLT was not the fix.
- **Prevent:** read the material name out of each `_mtl.tpac` and compare it with the XML. `tools/tests/test_harad_war_paint.py` now does this.
- **Source:** #1100.
### The Kit picks a texture's type from its name: a name ending in `_h` imports as a height map (Harad war paint, #1100)
- **Why missed:** `tattoo_harad_h` imported as `heightmap` in BC4, one channel, while its 14 siblings imported as `albedo` in DXT5. The design would have lost its colour and coverage channels. Package size gave it away: 507 bytes against 518, and a cache entry half the size.
- **Prevent:** after a batch import, read the type from each `_tex.tpac` rather than from one sample in the inspector. The same test rejects `heightmap`.
- **Source:** #1100.
### A tag paints nothing on a lord with a fixed key, so scan by culture and write the key (Harad war paint, #1100)
- **Why missed:** the plan counted characters on `fighter_haradrim`, and its test iterated the same set. 53 `Culture.aserai` lords have their own key and no preset, 25 of them only in `lords.xslt`, which the `*.xml` scan never read. An original character with equal minimum and maximum keys does not roll, so changing their tag alone would also have done nothing. The first draft of the review decoded KeyPart8 bits 19 to 24 as the tattoo colour; those bits are the height multiplier.
- **Prevent:** derive the target set from the culture, in every file that defines the character, including XSLT. Map a key field through the order of `FaceGenerationParams` and the decoder `FUN_18057b4e0`: the design is KeyPart1 bits 24 to 29 and the colour bits 18 to 23.
- **Source:** #1100, `rca-harad-war-paint-2026-11-08.md`.

### When a change lets a fixed attribute vary, sweep every reader that groups by it (War Pledge, 2026-11-10)
A kingdom's side was fixed for a whole campaign until War Pledge. Three readers assumed it. The join's own eligibility check read the side by id only, so a player-founded realm that momentum, the ledger and the map side by its culture could be pledged to the other side. The ledger analyzer recorded a side's first capital loss only on a kingdom's first loss, so a loss after a pledge was dropped. Its net change per side read a joining realm's lands as a gain, with nothing to say so.
- **Why missed:** the reader table was built for the C# callers of `IAlignmentService` and judged each one "follows the pledge". It did not ask which answer each reader gives for the same realm (the id alone, or the id and then the culture), and it left out the Python analyzer, which reads the side from log lines.
- **Prevent:** when a feature makes a value change over time, list every reader that groups, counts or compares by it, the tools that read its logged form included, and write one test per reader with the value changing in the middle of the run. For a side, choose between `GetKingdomSide` (id) and `ResolveSide` (id, then culture) from what the other readers of the same realm use, and give the test fake a kingdom whose culture is not its id.
- **Source:** [rca-war-pledge-2026-11-10.md](../rca-war-pledge-2026-11-10.md), findings 1, 3 and 10.

### Moving a hero to another culture changes that culture's generated-lord kit pool (Haldir, 2026-11-12)
`LordKitSelector` offers a lord kit to generated lords of a culture once 2 or more donor lords of that culture carry it (`MinimumDonors = 2`, keyed on the donor's own culture). Haldir, Rumil and Orophin moved from Mirkwood to Lothlorien but kept `mirkwood_*` template rosters, which carry `Item.taom_animalia_moose_a`. Each kit has one Lothlorien donor, so nothing leaks yet. If two moved lords share one roster, generated Lothlorien lords roll moose gear. Agent 7 also counted the Mirkwood pool after the move, and the count by roster id showed no loss: 3 lords remain on `medium_a`.
- **Why missed:** the data edit changed `culture=` and `faction=` only. Nothing in the gates reads donor counts, and the kit question was filed as a cosmetic open decision.
- **Prevent:** when a lord changes culture, change the kit in the same edit, or name the roster pair and check that no two moved lords share one. Count donors by the selector's rule, not by roster id.
- **Source:** [rca-lothlorien-marchwardens-2026-11-12.md](../rca-lothlorien-marchwardens-2026-11-12.md), finding 1.

### A scene can crash at load for its XML volume, with RAM to spare (Kysaro's Calembel, 2026-10-17)

- **Why missed:** a full-city Calembel town crashed in a siege on every run while Minas Tirith, with a higher memory peak, passed. Nine theories were tested and falsified (one broken building, mesh-override caps, density, unique asset counts, missing prefabs, a stale navmesh) before a disassembly found a fixed 32 MB scene-load scratch arena that returns NULL when full. TAOM's scene audit counted entities, which this limit does not follow.
- **Prevent:** before wiring a large scene, count the XML elements under `<entities>`; past about 160,000, run its mission type 3 of 3 times before it ships, and cut expanded LOD and material-override lines first. Two shipped TAOM scenes are past that line with no load evidence: see [battle-load-diagnostics.md](../../features/battle-load-diagnostics.md) "Scene size".
- **Source:** Kysaro's notes, `scenes/project_calembel_siege_crash.md`, reviewed in [adopt-kysaro-knowledge-2026-11-12.md](../adopt-kysaro-knowledge-2026-11-12.md).

### Key a price on its data row, not on a lookup that can disagree with it (emissary price multiplier, 2026-11-12)

The Elite Emissary's resource price was first written as `merchant_cost` times the multiplier of the resource the settlement owner resolves to. The owner's resource comes from a kingdom-first lookup, while the offers follow the owner clan's culture. In shipped data the two always agree. A clan that defects, or a player vassal of another culture, makes them differ, and the price then moved by a factor of 20, with the encyclopedia badge (which priced by the troop's own resource) showing another number than the charge.

- **Why missed:** the multiplier sat on the resource because the charge methods already held one. Every test, and every row in shipped data, had the troop's resource and the owner's resource agree, so no check could fail.
- **Prevent:** when a number is derived from a runtime lookup (a resolved faction, culture or resource) and the same number is shown or charged somewhere else, fold it into the data row at load and have every reader use the row. Write one test where the lookup returns something other than the row's own value, and gate the largest value against the smallest limit any lookup result could carry.
- **Source:** [rca-special-resource-pricing-2026-11-12.md](../rca-special-resource-pricing-2026-11-12.md), finding 1.

### Score a troop's weapon per battle set, not by its best set (upgrade paths, #631, 2026-11-13)
The engine draws each equipment slot from its own random battle set (`Equipment.cs:573-578` on v1.5.7), so a troop with a strong sword in set 1 and a weak one in set 2 carries the weak one in about half its spawns. The upgrade-path walker, and the `MELEE_LADDER_INVERSION` gate, scored each troop by its best weapon over all sets. Three roster swaps changed one set only (the Galadhrim Marksman, the Fountain Guard, the Pinnath Gelin footman), and every check the work ran stayed green.
- **Why missed:** the swap planner keyed its change on one `(slot, item)` pair, and the only score the work had was the best set, which a one-set change already raises.
- **Prevent:** a script or gate that compares what troops carry reports the weakest battle set as well as the best one, and a swap changes the slot in every battle set of the troop. After a roster pass, run both scores and quote both.
- **Source:** [rca-starter-cap-upgrade-paths-2026-11-13.md](../rca-starter-cap-upgrade-paths-2026-11-13.md), findings 1 to 3.

### Cap the quantity the bug is about, not a proxy for it (starter cap, #1224, 2026-11-13)
The first starter cap limited the blade `damage_factor` to the weakest sibling's factor. Damage is the donor's geometry magnitude times the factor (`Crafting.cs:374`, `:380`), and a starter keeps its donor's pieces, so 15 of 44 capped starters still out-hit a sibling, and spears lost thrust they did not need to lose. The family was also too wide: unsold items, `_blunt` tournament weapons and lances counted as "what the shops sell".
- **Why missed:** the proxy agreed with the real quantity on the reported case (the Isengard sword), and the tests checked the proxy.
- **Prevent:** when a rule says "must not out-damage" or "must not cost more", compute that quantity with the model the repo already has (`melee_catalogue` for melee DPS) and test the quantity. Define the comparison set by what the player can reach (merchandise, not a tournament or practice weapon), and write one decoy per exclusion.
- **Source:** [rca-starter-cap-upgrade-paths-2026-11-13.md](../rca-starter-cap-upgrade-paths-2026-11-13.md), findings 5, 8 to 10.

### Limit one blow as well as sustained damage (melee ladder, #1271, 2026-11-14)
The melee ladder was one DPS curve for every weapon class, and nothing limited one blow. A slow weapon meets a DPS target with a large blow, so a placeholder one handed sword reached its tier 10 target of 119 DPS with a 140 swing, which kills a 100 health troop outright.
- **Why missed:** DPS ranks weapons of one class against each other well, and every check was a DPS band.
- **Prevent:** a weapon spec holds a limit on the displayed blow as well as on DPS, per class, and the cap that raises a weapon stops at the smaller of the two (`melee_ladder.max_factor`). A gate reports the blow (`MELEE_BLOW_CEILING`) beside the band.
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), finding 1.

### Judge armour on what a troop wears in total (armour curve, #1271, 2026-11-14)
Each armour item was priced against its own slot cap, and a pauldron at 0.6 of the chest put the best troop's body sum at 112 against vanilla's 67. A hit meets the sum of every piece on that body part, so weapons were raised to get through it.
- **Why missed:** the curve and its tests judged one item at a time; no check added the pieces a troop wears.
- **Prevent:** state an armour target as the worn sum per body part, pin the best troop's sum in a test, and gate every troop's worn sum (`WORN_ARMOUR_CEILING`, `WORN_ARMOUR_FLOOR`), with each slot drawn from any battle set as a seeded spawn draws it.
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), finding 2.

### Fit weapons and armour together, with every multiplier the engine applies (#1271, 2026-11-14)
Weapons rose to beat inflated armour, so a fix to either alone would have broken the other. The first fits of one against the other used the displayed blow and left out the wielder's weapon skill, and the first DPS cap read a whole-number damage as exact, so six capped weapons ended over their limit after the engine rounded.
- **Why missed:** each fit used the numbers the tools already priced, and those agreed with the engine on the cases checked.
- **Prevent:** change weapons and armour in one plan and judge the pair (a blow against a worn sum). Before a fit, list every multiplier and rounding the engine applies between the number the tool prices and the damage that lands (skill, head, speed, whole-point rounding), and either model each or state the one left out beside the limit.
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), findings 3 and 21.
### A character that fights needs a weapon in every battle roster, and a role is not an occupation (#1273, 2026-11-14)
Every TAOM villager shipped with battle rosters that held clothes only, so a villager party fought with its fists. Vanilla's villager carries a farm tool in every battle roster. The first fix then missed six village women, because it selected on `occupation="Villager"` and those six are `occupation="Townsfolk"`.
- **Why missed:** the validator checks that references resolve, and an empty weapon slot has none. The earlier lesson asks only for a battle twin of the civilian roster. The fix's own rescan used the same filter as the edit, so it could only agree.
- **Prevent:** when a culture's `villager`, `village_woman` or a party template stack names a character, give every battle roster of that adult a weapon (a vanilla farm tool in `Item0`, `throwing_stone` in `Item1`). Pick characters by the culture field or the id family, never by `occupation`. Check an edit with a rule that does not share its filter.
- **Source:** [rca-villager-weapons-2026-11-14.md](../rca-villager-weapons-2026-11-14.md), finding 1.
### An edit to an unversioned module needs a repo-held spec and a re-apply tool with a check (Armory cover attributes, 2026-11-14)
Mike corrected the hair and beard cover types on Armory helmets by hand several times (47 beards in October, the crowns on 2026-11-14), and each Armory reinstall, mirror sync or art drop put the old values back. The only record was a ledger with a manual redo, which someone had to remember to run. By the time of the latest redo, two of the 47 ids had already left the Armory.
- **Why missed:** the Armory is outside the repo, so no gate read `beard_cover_type`, and a ledger describes an edit without making it reproducible.
- **Prevent:** when a fix lands in an unversioned module, put the intended values in a spec in the repo, write the tool that re-applies them (dry run, backup tag, a no-op second run), and register its `--check` in `tools/data_gates.py` with exit 2 for a missing install. Hold the whole attribute family for every item, not only the items fixed that day, so a reset of a neighbour (gloves, boots, a mane) shows as drift too.
- **Source:** [lotrlome-beard-cover-changes.md](../../reference/lotrlome-beard-cover-changes.md), "Redo"; `tools/armour_cover_flags.json`.
- **Source (repeat, 2026-11-24):** three dwarf chariot items went into the live Armory with no repo record until the review asked; now `tools/apply_dwarf_chariot_armory.py` with `--check` ([RCA](../rca-dwarf-chariot-2026-11-24.md) F6).
- **Source (repeat, 2026-12-01):** the Rhûn chariot's speed 75 went into the same file by hand; the dwarf tool's green `--check` covered only its own rows. Before a live hand edit, grep `tools/` for each edited id, and when nothing holds it add a live test or spec row in the same change ([RCA](../rca-chariot-tuning-2026-12-01.md) F1).
### A tool that fits a troop to a number must hold the troop's weapon category fixed (melee ladder, #1271, 2026-11-14)
The maintainer's rule: every troop was made for one weapon category (sword and shield, two handed sword or axe, spear and shield, couchable lance, polearm, pike, bow). The melee ladder fixer ranks candidates by damage per second and tier band, so its plan of 176 swaps replaced poleaxes with short spears, for example `rhudaur_lord_of_the_angle` from `numenorean_poleaxe_heavy` at 92 DPS to `dunland_caerdh_short_spear_e` at 33. Every swap fitted its number and none fitted the troop.
- **Why missed:** the fixer's own class is the crafting template (step 2 of its candidate order), which is coarser than the category: the plan above passed it. Its other filters are numbers (tier limit, DPS band, culture), so a swap that landed in the band looked correct.
- **Prevent:** a tool that swaps or restats a troop's weapon takes candidates only from the troop's own category (one handed with shield, two handed sword, two handed axe or mace, spear with shield, couchable lance, swinging polearm, pike, bow, crossbow), never moves a troop between a shield kit and a two handed one, and never lowers an under-armed troop's damage. Read the dry run's before and after weapon names for a change of kind, not only the DPS column. Until `fix_melee_ladder.py` does this it is not run with `--apply`.
- **Source:** [melee-damage-model.md](../../features/melee-damage-model.md), "A troop keeps its weapon category".

### Read banner keys with the gate's parser: a rotation can be negative (#1284, 2026-11-14)
The v2.0.40 repack deleted four icon rows as unused (17006 to 17008, 10505) while Nos Galengrim and `clan_shaghana_3` still flew them; both keys hold negative rotations such as `-134`, and a digits-only key parse skips those keys. This is the third miss of one kind: the Angáladh build's ten-field parser (above, "Check who else uses a reused id"), the repack, and a gallery script written while fixing the repack, which first called two used icons unused.
- **Why missed:** each time a side script read the keys with its own regex, and its empty result was taken as proof of "unused".
- **Prevent:** before deleting an `<Icon>` row or calling an icon unused, run `python -m pytest tools/tests/test_banner_icon_ids.py` (its key regex reads negative tokens) and count the id with a plain token search over every banner key; never trust a one-off regex's empty result ([banner-icon-generation.md](../../reference/banner-icon-generation.md), "Sheet names and packing").
- **Source:** [rca-trunk-red-tests-2026-11-14.md](../rca-trunk-red-tests-2026-11-14.md), finding 7.

### A lord wears one whole set, and a curve that prices by the lowest troop wearer reaches him through his template (lord kit, #1271, 2026-11-15)
The 2026-11-14 restat priced every armour piece at the band of its lowest troop wearer and let no hero anchor a price. The generic lord templates named troop chests, so the lords took the troops' prices, and a Harad lord fought in a body 6 chest beside a body 51 elite. The first fix gave every template the strongest elite troop chest and collapsed each culture's lord looks onto one or two pieces (five Rohan templates on one captain's armour); the maintainer asked for different looks instead, with armour points given up for variety. It also judged lords per slot, as troops are judged, though `Hero.SetInitialValuesFromCharacter` hands a hero one whole set.
- **Why missed:** every armour gate judged troops or items, none compared a lord with his culture's troops, and the first fix optimised the number the gate printed instead of the look the maintainer cares about.
- **Prevent:** judge a lord by his worst whole set (`fix_lord_kits.whole_set_extremes`). Pick lord kit from the culture's lord pool so that no two templates share a Body while an unused piece remains, and never trade a soldier piece for a pool piece a lower troop wears. Treat the floor as information, and act only on a part short by more than 10 percent and 3 points. Put a piece on a second template only when the own piece is more than 25 percent under and the reuse gains 3 points, and let a changed Body bring a Cape of its own family. Price a lord-kit piece at the lord band only when a lord wears it (`lordWorn`), never for a companion's piece. Hold a swap to the limit of every culture whose lords wear the template (the Blue Crag lords share the goblin templates), and read a culture's elite pieces from all its troops, not only the reference list (Harad's line kit is worn only by its exempt mumak riders). A promoted culture with an item map needs a map entry for every new source piece (`test_an_item_mapped_clone_lord_wears_no_armour_of_its_source_culture`).
- **Source:** [armor-balance.md](../../features/armor-balance.md), "Lord kit"; [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), deferred list.
### A skill curve keyed by formation group must be re-dealt to the kit (#343, 2026-11-15)
Players saw Lothlorien archers with a two handed sword whose best melee skill was the one handed sword they do not carry, and swordsmen whose best skill was Polearm. The curve gives each formation group one fixed order (the Infantry table puts Polearm at or above OneHanded at most levels), and every troop in the group got that order whatever it held. The name shifts made it worse (a "Spearman" with a sword took +15 on Polearm), and the one fix in place, a Polearm and TwoHanded pair swap, covered a single shape. The first fix also called the javelin in Item0 of eight thrower troops a fault and moved it, which broke the Marshal's Word thrower trial's roster test: those troops are throwers by design, as vanilla's `hidden_hand` and `beni_zilal` troops are.
- **Why missed:** every check compared a troop to the curve, and the curve was the source of the wrong order. No gate read which weapon a troop holds at spawn.
- **Prevent:** a tool that writes troop skills calls `tools/troop_purpose.py` after the curve, so the main class (the Item0 weapon over the battle sets) gets the troop's highest weapon value and the carried classes come before the ones it does not carry. `TROOP_ITEM_ZERO_NOT_MAIN` (error) and `TROOP_SKILL_KIT_MISMATCH` (warning) hold the rule; repair a shield or ammunition in Item0 and a same-kind order with `python tools/rebalance_troops.py --fix-purpose`, dry run first. A message names a repair only where a tool makes it: no tool moves a launcher troop's opening weapon. A special case for one shape of a general fault is a sign the rule is missing. Before a rule declares a slot layout wrong, check the troops that carry it on purpose (a feature that fields them, a vanilla faction built the same way) and run the C# suite, which pins such rosters.
- **Source:** [rca-troop-skill-purpose-2026-11-15.md](../rca-troop-skill-purpose-2026-11-15.md), findings 1 to 3 and 7.

### A fact two tools need comes from one function, and the first reading can be wrong for a whole family (couch, #343, 2026-11-15)
The first "can this polearm be couched" read the installed modules alone and called the Gondor placeholder spears (`taom_ph_gondor_spear_*`) non-couchable: they join `TwoHandedPolearm_Couchable` through `placeholder_weapons/ph_weapon_descriptions.xslt`, which no installed module carries. A patch that applied that sheet to the catalogue fixed the writer and left the validator, which prices the Armory and the placeholders its own way, a second reading. The fix was one source: `taom_schema.couchable_item_ids` over the priced usages (Armory, vanilla, placeholders), read by the writer and the validator alike.
- **Why missed:** the question was answered where it was first asked (the slot writer), and a result that sounded wrong for a whole family (a faction's spears all non-couchable) was not checked against the pricing the validator already had.
- **Prevent:** a property that a writer and a gate both need is a function in the module the gate already uses, called by both, with a test that the two plan the same exchange (`test_the_writer_and_the_validator_plan_the_same_exchange`). A rule that cannot hold until an unversioned file changes (the Dol Guldur spears) is skipped, never faked, before the change and planned after it.
- **Source:** [troop-skill-balance.md](../../features/troop-skill-balance.md), "Main weapon in Item0".
### A gate on a generated sequence must re-run when its inputs move, not only when it is seeded (enlistment kits, #1290, 2026-11-15)
The enlistment generator refuses a promotion kit weaker in armour than the rank below, but only while it picks donors. The #1271 restat repriced the Armory under the shipped kits (the Erebor infantry soldier 67 against the recruit's 81), and nothing had ever compared weapons. On the ModuleData of 12b21d5e3, `python tools/validate_moduledata.py --moduledata <that tree> --code ENLISTMENT_KIT_RANK_REGRESSION` printed 152 kits on 2026-11-15: 16 armour, 91 weapon, 85 dropped-category and 3 lance reasons. After the repair, `python tools/validate_moduledata.py --code ENLISTMENT_KIT_RANK_REGRESSION` printed 82 kits on 2026-11-15: 2 weapon, 85 dropped-category and 2 lance reasons, and no armour reason. A full regeneration was tried and reverted: it rewrote the eight promoted cultures' rosters that `promote_borrowed_cultures.py` owns. A per-culture reseed would have redrawn donors from today's troop trees and changed kit categories.
- **Why missed:** the rule lived inside the seeding step, so the file was checked against it once, against the armour values of that day. The cross-rank lesson of #525 put the check in the generator, and no gate reads the shipped file.
- **Prevent:** when generated data must keep a property that depends on values outside it (the Armory's stats), put the property in one pure function over what the player actually holds (he keeps every kit, so a kit is held against all the kits before it, not only the last), run it as a validator pass over the shipped file, and give the generator a repair mode that applies the same function. When the data states a fact (a kit's own Horse slot says whether its archer rides), read it rather than infer it: the first repair guessed the saddle from what the culture's riders carry and refused a longbow to two foot archers' kits. Before any regeneration of a shared file, list the tool that derives from it (`TAOM-NEWCULTURE` regions) and run that tool second.
- **Source:** [enlistment.md](../../features/enlistment.md#a-ranks-kit-is-never-weaker-than-the-kit-before-it-1290); `ENLISTMENT_KIT_RANK_REGRESSION`.

### A balance curve needs an outside reference, and its writer must be the only one (#343, 2026-11-15)
TAOM's troop skills reached a main weapon median of 390 at tier 10, where vanilla's whole range is 20 to 260. The four group tables were tuned culture against culture over many changes, a missing culture row fell back to no modifier in silence (nine cultures, Harad at about half the others), Riding was keyed by level so a Rohan recruit sat under its own horse, and the realm generators held a second copy of the tables. The fix is one curve on the vanilla range, a role table read from the kit and a percent row per culture ([troop-skill-balance.md](../../features/troop-skill-balance.md)).
- **Why missed:** every gate compared a troop to the curve, to its parent or to another culture, never the curve to the game it extends. A fallback that returns a neutral value hides the missing data it stands for.
- **Prevent:** pin a balance curve to its outside reference in a test (`CurveTests`, `LadderSpecTests`), make a missing per-culture row an error (`MissingCultureRow`), read an engine floor from the data that sets it (the horse's `difficulty`), and give every writer of the same values one function to call (`realm_troops.role_skills` calls `rebalance_troops.calculate_skills`). After a restat, a second `--apply --dry-run` must plan nothing, so a later hand edit shows as a change. The review round added: pin the shipped values as a fixed point of the writer in a test, not as a residual count; bring every upgrade source into the writer (the `villager_*` parents lifted 50 recruit values until they were on the curve); stop only the writing modes on a missing row; pin a culture order as an order, not as numbers; and print worked examples in docs only where the tool reproduces them. Round 4 added: a tool that copies a file from another culture (`promote_borrowed_cultures.py`) owns every value in it, so a second writer must give the copy the source's values, not its own reading; and a troop root outside `troops/` (the Fords of War copies) goes on the curve as its own graph, with no clamp edge to the campaign troops, while a test reads the edges a mode adds at run time (the Long Defeat shop).
- **Source:** [rca-troop-skill-curve-2026-11-15.md](../rca-troop-skill-curve-2026-11-15.md), findings 1 to 3 and 6, "The review round".
### A default id in code is tested against the file the engine reads it from (#1075, 2026-11-15)

**Why missed:** the scenario autorun's default culture `empire_w` came from a plan note, "empire_w (Gondor)". It is the Gondor kingdom id; character creation offers `cultures.json` `culture_id` values, where Gondor is `gondor`. The check moved to run time, and no test tied the constant to the data, so every default run would have ended `creation_failed`.

**Prevent:** a constant that names game data gets a test that reads the file the engine loads it from and finds the id of that kind (`DefaultCulture_IsACharacterCreationCultureId`). Kingdom, culture and clan ids share names in TAOM; name the kind beside the id in plans and docs.

**Source:** `docs/reviews/rca-scenario-autorun-2026-11-15.md`

### A number in a brief is a claim until somebody measures it (shield bash, #343, 2026-11-15)
A reviewer estimated that troop Athletics leads were "about two thirds" of the old ones on the new skill curve. The session lead passed that to the builder as a fact, the builder wrote it into the feature doc and the RCA with the note "not measured", and the lead repeated it to the maintainer as a decision to take. Measured over every pair of foot troops, the lead had grown (one tier apart the median went from 15 to 30), because Athletics now follows the tier curve. The lead's first measure then mixed mounted troops into a table labelled "foot troops", and a review caught that too.
- **Why missed:** the estimate came from the weapon skill ratio 260/390, and Athletics did not move with the weapon skills. The brief gave the figure without its source, so nobody downstream could tell it from a measurement.
- **Prevent:** a brief states where each number comes from (a command, a file and line, or "estimate, measure it first"). A builder's "not measured" in a report stops the claim there: measure it before it reaches a doc or the maintainer. A table's label is part of the measure: read the filter in the script before writing the label.
- **Source:** [rca-troop-skill-curve-2026-11-15.md](../rca-troop-skill-curve-2026-11-15.md), the CORRECTION line.

### A warning nothing can clear is a question about the rule (enlistment kits, #1290, 2026-11-15)
After the rank repair the validator still printed 82 enlistment kits, nearly all for a "dropped category": an earlier kit held a weapon category the kit lacks. No tool may repair that, so the count could only stay. The resolver hands every kit into the party inventory and takes none back, so the player still holds the earlier weapon: the finding described no loss. The last two weapon findings compared a rider's lance with a plain spear's thrust, two categories in the maintainer's own list.
- **Why missed:** the rule was written from "a later kit must not be weaker" without asking what the player holds at that moment, although the same doc said it two paragraphs up.
- **Prevent:** before a new finding ships as a warning, state what the player or the game loses when it fires. If the answer is nothing, it is a line in the tool's report, not a warning.
- **Source:** [enlistment.md](../../features/enlistment.md#a-ranks-kit-is-never-weaker-than-the-kit-before-it-1290), "The lance in a cavalry kit" and "Left after the repair".

### A scope list typed by hand misses the cultures you did not think of (troop weight sweep, PR #1339, 2026-11-15)
The level 31 to 36 sweep and its test named six cultures as "the evil and dwarf trees". Ered Luin (a dwarf culture added on 2026-10-27) and the two goblin cultures Blue Craig and Misty Mountain Orcs were not on the list, so six troops stayed at 1.0 while their twins paid 2.0, and the test passed.
- **Why missed:** the list came from memory of the large factions. A test that checks only the cultures it names cannot report one it does not name.
- **Prevent:** when a rule covers a kind of culture, build the list from the culture table in `docs/modding/id-cheatsheet.md` and name each excluded culture with its reason, so a new culture shows up as a decision.
- **Source:** [rca-pr1339-troop-weight-gaps-2026-11-15.md](../rca-pr1339-troop-weight-gaps-2026-11-15.md), row 1.

### A roster tool that writes troop files must know which files a generator owns, and the upgrade tree (melee roster pass, 2026-11-16)
The first apply of `fix_melee_ladder.py --apply` wrote swaps into seven realm troop files that `generate_new_faction_kingdoms.py` writes whole, so `test_generator_regions_in_sync` failed on all seven. The review of the second apply found three upgrade inversions: a swap gave `dale_footman` a 78 DPS poleaxe while its upgrade `dale_spearman` kept a 60 DPS winged spear, and `goblin_grunt` an axe above `goblin_fighter`'s.
- **Why missed:** the fixer judged each troop alone against its own tier band. It had no table of generated troop files and never read `<upgrade_target>`.
- **Prevent:** a tool that changes troop equipment refuses a file a generator owns (`GENERATED_TROOP_FILES`, with a test that globs `tools/generate_*_troops.py`), plans troops from the highest level down, and holds each pick under what the troop's upgrade targets carry on the same band. Check every apply with a diff script that compares each troop with its upgrades before and after.
- **Source:** [melee-damage-model.md](../../features/melee-damage-model.md#a-troop-keeps-its-weapon-category), the two rules under "The roster pass under this rule".

### A copied troop template carries a vanilla civilian roster with it (dwarf companions, #1431, 2026-11-17)
Promoted dwarf soldiers wore the vanilla Highland Tartan in their civilian slots. 44 dwarf troops in `troops_erebor.xml` and `troops_eredluin.xml` (plus 3 in `fords_troops.xml`) ended with `<EquipmentSet id="battania_troop_civilian_template_t*" equipmentType="Civilian" />`, a line copied from the Gondor troop shape. A reference like that makes `FirstCivilianEquipment` non-null, so the battle-kit fallback in `HeroCommissionAdapter.CreateCompanionFromTroop` never ran and the hero copied the Battanian set. `realm_troops.py` wrote the same line for every realm, Ered Luin included.
- **Why missed:** the 2026-10-16 tunic change and its gate checked dresses only, and a troop with a civilian reference looked complete. The Ered Luin file is generated, so a hand edit would also have been lost.
- **Prevent:** `DwarfCivilianKitTests` fails when a dwarf character names a roster no TAOM file defines for a dwarf culture, and `realm_troops.self_check` fails a realm with a race and no `civilian_kits` (`NONHUMAN_CIVILIAN_TEMPLATE`). A rule that lives only in a lesson is not a gate: the deep review found that first and the self-check followed. The same reference remains on 131 elf, goblin, orc and uruk troop blocks and 519 human ones (#1433).
- **Source:** [rca-dwarf-civilian-kit-2026-11-17.md](../rca-dwarf-civilian-kit-2026-11-17.md); [rca-erebor-dwarf-dresses-2026-10-16.md](../rca-erebor-dwarf-dresses-2026-10-16.md), F4.

### A price set by one wearer must be judged from the best wearer too (armour band clones, 2026-11-17)
The roster-first restat priced each Armory piece at its lowest battle wearer's band, so 101 pieces that a level 36+ troop shares with a level 30 or lower troop carried the low troop's numbers: the level 51 Mirkwood palace guard wore body 8. The gates judged each piece by its own rule and each troop by a floor, and nothing looked at a piece from its best wearer's side.
- **Why missed:** the 2026-11-14 restat was checked per piece against the curve. `WORN_ARMOUR_FLOOR` did list the palace guard, among 183 warnings, with no pointer to the shared piece.
- **Prevent:** `TOP_TIER_ARMOUR_WORN_LOW` warns per shared piece and names the repair (`tools/generate_armour_band_clones.py`). A tool that moves troops to other pieces plans against the whole roster: each troop's other sets, its upgrade targets (`<upgrade_target>`) and the troops a swap ties together, and its plan must read back the same after an apply (`--check` right after `--apply` is the test). A derived item priced from another (a band clone from its source) is priced from the source as the pending apply will leave it, or its `--check` drifts once that apply runs; a check on a copy of the Armory with the apply done is the test.
- **Source:** [rca-armour-band-clones-2026-11-17.md](../rca-armour-band-clones-2026-11-17.md), F1 to F3.

### A repriced item reaches every set that names it, not only the sets that priced it (armour band clones review, 2026-11-17)
The first band clone plan swapped only troop battle sets, because the restat's scope reads only those. The restat raises a source for every set that names it, so 309 other slots (NPCs, enlistment and wanderer kits, character creation, child templates, the civilian sets of low troops) would have worn the elite-priced source: a Mirkwood recruit enlistment kit at body 48. Two whole-file tools would also have put the source back: the enlistment generator read a clone back as its source, and `promote_borrowed_cultures.py` re-clones Gondor's kits into Arthedain and Rhudaur.
- **Why missed:** the plan, its validator rule and its tests all started from `shared_down_pieces`, which reads troop files. Nobody listed the item's wearers before changing its price.
- **Prevent:** before a change moves an item's stats, list every set that names it (`generate_armour_band_clones.scan_wearers`, or a grep of ModuleData for `Item.<id>"`), give each one a rule, and find every tool that writes those sets whole (`--check` of each after the apply). `BAND_CLONE_SOURCE_WORN_LOW` now warns for a low set that still names a source.
- **Source:** [rca-armour-band-clones-2026-11-17.md](../rca-armour-band-clones-2026-11-17.md), R1.

### A rule that fills declared stats misses the stat a piece never declared (armour band clones review 2, 2026-11-17)
The restat gave a chest raised into the elite band its line's arm and leg shares, but only for the stats the chest declared. `mirkwood_body` declares no `leg_armor`, so it rose to 0/48/8/0 while the level 36 recruit's `mkwd_inf3_chest` rose to 0/48/8/19, and the recruit lost 19 armour when he upgraded to a warden (195 to 176). The fix gives a raised chest the line's leg share whether or not it declares the stat, writes the new attribute on its own line, and prices the clones from the same values.
- **Why missed:** the rule iterated `current_values`, the attributes the file has, and the tests' pieces all declared both secondaries. The upgrade gate saw the edge, but it was read as a consequence of the plan, not of the restat.
- **Prevent:** a rule that sets a stat from a share or a curve also covers the piece that lacks the attribute, with a test piece that has none; when an upgrade edge drops, compare the two pieces' attribute lists before blaming the plan.
- **Source:** [rca-armour-band-clones-2026-11-17.md](../rca-armour-band-clones-2026-11-17.md), W1.

### A swap rule that judges values alone can break how a set looks (armour colour families, 2026-11-18)
The band clone upgrade pick (#1440) took a stronger piece of the same line and slot, judged on armour values only. Lines such as Mirkwood's ship one mesh in silver and in bronze under one line prefix, so the pick put silver chests and greaves into bronze sets. The maintainer saw it in game: a silver chest under bronze pauldrons. 107 more sets clashed on trunk than before #1440 (recounted on 2026-11-18).
- **Why missed:** no tool knew an armour piece's colour; the reviews checked values, bands and wearers, and the screenshots came after the merge.
- **Prevent:** a tool that swaps a visible piece judges the look too: the colour family (`tools/data/armour_colour_families.json`) beside the values, with a test of a same-line piece in another colour.
- **Source:** [rca-armour-colour-sets-2026-11-18.md](../rca-armour-colour-sets-2026-11-18.md).

### A rule that undoes its own writes by id must record what it wrote (armour band clone read-back, 2026-11-18)
The clone tool wrote an upgrade's replacement into a top wearer's battle sets, and its next plan read every copy of that replacement back into the source by id. A set that wore the replacement natively was read back with the written ones, so a changed pick rewrote six slots of the Rivendell and Lindon marksmen (`rivendell_torso_infantry_tier2_silver` became `_silvergold` in battle sets 5 and 7). Other wearers held a target natively too and were safe only because their pick had not changed yet.
- **Why missed:** the fixtures held one copy of an item per slot, and no shipped pick had changed since the first apply, so the roster never showed a native copy beside a written one.
- **Prevent:** a rule that reverses its own writes records what it wrote (troop, battle set, slot) in its spec and reverses those positions only; test a wearer that holds the target natively beside a written copy, then change the pick.
- **Source:** [rca-armour-colour-sets-2026-11-18.md](../rca-armour-colour-sets-2026-11-18.md), R13.

### A plan that rebuilds its scope from one kind of wearer drops what other wearers still need (green militia, 2026-11-18)

Moving the Mirkwood militia off the bronze pieces made the band clone tool retire clones that villager, wanderer and Fords kits still wore, and drop two helmet upgrades that still matched in colour. The scope counted battle troops only. Rule: when a tool rebuilds a plan from scratch, a row it shipped stays until no wearer of any kind needs it (`kept_sources`, `held_upgrades`). Evidence: docs/reviews/rca-armour-colour-sets-2026-11-18.md R18, R20.

### A second roster copied by role, not by level, lands on a different difficulty (Minas Tirith waves, 2026-11-22)

The first Mordor wave table for The Long Defeat put "the next stronger troop" in each wave, as the Isengard table does, but Mordor's line jumps from level 21 to 36 and 46 where Isengard's goes 21, 26, 31. Wave 9 came out 15 troop levels above Helm's Deep's wave 9, each level paid less gold, and the commander's summon was weaker than the wave it joined. The XML lens found it by computing the mean troop level per wave of both rosters; no test compared them. Rule: when a roster, shop or kit is authored as the twin of a shipped one, compare the numbers the engine reads (level, bounty, price) wave by wave before the first run, and pin the allowed gap in a test (`ShippedMinasTirith_FollowsTheHelmsDeepCurve_InTroopLevelPerWave_AndInBountyPerLevel`). Evidence: the review of `feat/ld-minas-tirith` on 2026-11-22, recorded in docs/features/long-defeat/phase5-plan.md "State on 2026-11-22".

### A set copied from a culture the engine never asks for carries its gap to one it does ask for (practice weapons, 2026-11-22)

The practice weapon sets of South Rhovanion shipped identical to Rohan's, which hold armour and no weapon. Rohan keeps vanilla's culture id, so the engine never reads Rohan's sets and the gap never showed. South Rhovanion has its own id, so `AddRandomWeapons` did read the copy, and by the source every practice fighter in its two towns entered unarmed. No load error and no validator reports an empty weapon slot. The issue that first described the practice sets (#1534) also proposed a rename without a look at what the sets hold: one vanilla sword each, against several kits in vanilla's sets. Rule: before a set is copied to a new culture, or wired to an id the engine reads, read which slots the engine copies from it (the quoted line, not the set's name) and check those slots in the source set. Gate: `PracticeWeaponSetTests`.

### A new troop is a row in every per-id ledger of its line (dwarven war chariot, 2026-11-24)

Two Ironpass chariot troops were made by copying the Ram Marshal's block, and `validate_moduledata.py` passed. The copy held what the block holds and nothing that other files hold about the Ram Marshal by id. So the new branch paid no Gems where its sibling pays 5 (`special_resources/troop_resource_costs.xml`), counted 1.0 party slots after a 2.0 parent (`TroopWeights/troop_weights.xml`), failed the shield and two-handed axe ratchet (`tools/audit_polearm_shield_parity.py`), and left the colour family table, the armour tier list, the cover flag snapshot and the external localization baseline behind. The two worst were found by the full suites, which ran after the review had started. Rule: before a copied troop goes to review, search the repo for the id it was copied from (`grep -rn "<donor id>" Main/_Module tools --include=*.xml --include=*.json --include=*.py`) and decide each hit; then run `python tools/data_gates.py --all` and both full suites, and only then launch the lenses. A validator pass says the references resolve, not that the ledgers are complete. Gates: `NoUpgrade_LowersTheWeight`, `audit_polearm_shield_parity.py`, `scan_armour_colours.py --check`, `check_external_loc_coverage.py`. No test pins Erebor's Gems rows the way `TroopResourceCostDataTests` pins Gondor's. Source: [RCA](../rca-dwarf-chariot-2026-11-24.md) F3, F4, F5, F7.

### A copied troop is checked with the tool, not with a search you read yourself (mountain troll, 2026-11-29)

The Gundabad mountain troll was made by copying the hill troll's block, five days after the entry above. It shipped to review with no party weight row and no War Spoils cost row, so it took 1 party slot where its donor takes 4 and cost nothing to recruit or keep. The donor id had been searched, but the result list was capped at 20 lines and the translation files filled it. Its party stack also went into the general Gundabad template only, and five clans use templates of their own. Rule: run `python tools/check_troop_copy.py <donor id> <new id>` and decide every file it lists; it matches the id as a whole token and skips the language files. For a party stack, read which clans bind which template in `characters/clans.xml` before choosing where it goes. Gates: `TrollTroopRowsTests`. Source: [RCA](../rca-troop-roles-2026-11-29.md) F1, F2, F4.

### A rule that grants through an item reaches everyone who carries the item (elven arrow bane, 2026-11-29)

The elven arrow bane of #1652 selected arrows by item culture, and Gondor and Umbar troops carry elven arrows, so they got the elven bonus against orcs. The builder had checked which elven troops carry the weapons, never who else does. Before a rule keys on a shared object (an item, a scene, a race row), count its holders in every troop, lord and kit file, not only in the files it was written for. Gate: `tools/tests/test_bane_reach.py`. Record: [RCA](../rca-troop-roles-phase2-2026-11-29.md) F1.

### A role override is chosen by the kit and by what it takes away, never by the name (guard overrides, 2026-11-29)

Ten troops were made guards because their ids say guard or warden. Five carry no shield, so the guard's missile ward could not work, and nine lost every spear trait, because a function override replaces the whole function. Before an override: read the troop's battle sets for what the new function needs, and list the traits of the old function it will lose. The rule for guards is in the `_overrides` note of `troop_roles.json`. Record: [RCA](../rca-troop-roles-phase2-2026-11-29.md) E1.

### When a rule moves from a race to a role, list every character of the race first (beast role, 2026-11-30)

**Why missed:** The spear bonus named two troll races, which reaches every character of those races. It became a bonus against the beast function, which comes from a generated file, and the generator read only `troops/troops_*.xml`. Four troll characters in `characters/` and `fords_of_war/` lost the bonus and got no role. The builder's test named the three troop ids the generated file had gained.
**Prevent:** Before a rule's key changes (race to role, item to troop, culture to kingdom), grep every `NPCCharacter` that the old key reaches across all of ModuleData and check each against the new key. Write the test over the data ("every character of race X resolves as Y"), never over the ids you happened to see.
**Source:** [rca-troop-roles-beasts-2026-11-30.md](../rca-troop-roles-beasts-2026-11-30.md), finding 1.

### A new kind of mount reaches every generator that copies a troop's kit (chariot teams, 2026-11-30)

Khamûl's Black Chariot (level 46, Rhûn) was the first chariot troop whose kit outranked the others in its culture, and the tournament generator copied its spear, shield, chariot team and harness into the Rhûn arena kits. Three Claude lenses and a Gemini pass missed it; the generator's own shipped-file test caught it in `/verify`. The generators that copy kits ban mounts by a list (creature monsters, the dwarf rams), so a mount on a new Monster passes until someone adds it. Before a troop rides a new Monster, run every kit generator's `--check` and read what it would write. Gate: `ChariotMountTests` in `tools/tests/test_generate_tournament_templates.py`. Record: REVIEW-LOG row of 2026-11-30 (re-review of the chariot restructure).

### A list that names roles goes stale when troops move to a new role (conditional filters, 2026-12-01)

**Why missed:** The maintainer's worksheet moved 311 troops into the new functions of #1671. The step that applied it changed the three blocks the worksheet fills (tiers, overrides, the assassin list). A culture's conditional rows carry a `functions` filter that the game matches by exact name, and nobody asked which other lists name functions. 57 troops in 12 cultures fell out of a row of their own culture, the legendary archers of five kingdoms among them. Two filters had been widened by hand in the same change, so the mechanism was known and treated case by case. No tool read the filters and no shipped-data test resolved a troop under a mission condition.

**Prevent:** When a change adds a member to a closed set (a function, a class, a tier) or moves entities between members, grep the data and the code for every list, map and switch that names a member, and for each one say whether the new member belongs. Then compare what each entity resolves to before and after (here: the generated role file on trunk against the tree's, joined with each troop's culture), because a diff of the hand file shows the move and not what the move takes away. `python tools/troop_roles.py --check` now fails for a specialised function left out of a filter (`FUNCTION_SOURCES`); it cannot see a move to another kind of role, so the before and after comparison is still owed for each worksheet.

**Source:** the second deep review of #1671, 2026-12-01 ([RCA](../rca-role-list-2026-12-01.md), "Second review").

### Prove a navmesh id edit with a path test before it reaches a scene (2026-12-02, #1687)

Both breach walls at Helm's Deep use one navmesh id for all their ground and debris fields, and vanilla uses several.
Claude called that a fault, took the faces for ground at the tower feet, and set the debris ids to `-1` in 17 live
scenes. The faces are the breach passage through the wall. An intact wall must switch them off
(`WallSegment.cs:255-266`), so the edit opened a 74 m path from the field to the courtyard through solid stone. It was
undone the same day, before a game run. A gate rule written from the same belief passed vanilla and reported 182
"faults", which looked like confirmation.

**Rule:** a difference from vanilla is a question, not a defect. Before you change a face-group id or a script variable
that holds one, read the navmesh with `tools/scene_bin.py`, block the groups the engine blocks at mission start, and
compare the route from the field to the courtyard before and after. No path must stay no path. Never change data only to
make a new gate pass.

### A known scene fault needs a gate over every scene, not a paragraph (hidden gates, #1687, 2026-12-02)

**Why missed:** Helm's Deep had a hidden inner gate that kept its lane shut, and `castle-gates.md` has explained it since November. Four more scenes held the same fault: Lossarnach and Gondor castles 001, 002 and 003. Two passes over "all scene faults" on 2026-12-02 compared barrier tags and wall ids and did not look at `visible="false"`. The fault came up by chance, when a distance of 92 m between two gates looked wrong.

**Prevent:** When one scene gives a fault, write the rule for it into the scene gate in the same change, and run it on every live scene and on vanilla. `tools/check_siege_scene_contract.py` R4 does it for hidden gates.

**Source:** `docs/reviews/rca-siege-gate-squad-2026-12-02.md` M3.

### A real fault is not the cause until it explains where the soldiers stop (second tower, #1687, 2026-12-02)

**Why missed:** The second siege tower at Helm's Deep named a barrier tag that no entity had. That was wrong, it was repaired, and it was called the cause. The first game run showed the men still standing on the ground in front of the tower. A barrier on the wall cannot stop a man from climbing a ladder. The cause was the tower's pose: the ground dips behind its last place, it leans back, and its entry ramp hangs more than 2 m under the navmesh, where the engine does not join the two.

**Prevent:** For "they stand and do nothing", name the exact place where they stop and the step that fails there, then test each candidate against it. For a siege tower run `python tools/audit_siege_tower_ramps.py "<scene folder>"`. A tower's last place needs level ground, or a last path point with colour x = 0.

**Source:** `docs/reviews/rca-siege-gate-squad-2026-12-02.md` G1; run `20261202-153129`.

### A scene without its prefab files loads with holes and no error (#1699, 2026-12-02)

**Why missed:** The scenes of `TAOM_Map` placed 39 prefab names that no module defined, in 128 places. Such a part loads as an empty entity. Three causes: a part was parked while no scene used it, and a newer scene uses it (8 names); the live file is older than the delivery of its scene (8); the scene came without its prefab files (23). The fault was known: the entry "Audit a delivered scene's contents" above and the RCA of 2026-10-17 describe it, and that RCA asked for this gate in a follow-up line with no owner. Nobody built it, and scenes that came later had the same holes. It came up again through a siege tower at Dol Amroth whose ground was gone.

**Prevent:** `python tools/check_scene_prefabs.py` (data gates `scene-prefabs` and `map-prefabs`) after a scene arrives and after a prefab is parked. Ask for the prefab files with each scene. A gate that an RCA asks for gets an issue on the same day, or it is not built. Before a name is called lost, search every folder of the mod under all of its names (`docs/reference/development-machines.md`, "One mod, several names"), the archives and the archives inside them, and the scenes themselves for `old_prefab_name`: the Dwarf town's eight parts lay beside the scene in its own zip, and three more parts were rebuilt from opened copies. Such a copy is often edited: trust a form only when at least 80 % of the copies share it.

**Source:** #1699; `docs/reviews/rca-missing-map-prefabs-2026-12-02.md`.

### Count what a difference from vanilla costs before you call it minor, or a fault (wall-top ids, #1705, 2026-12-03)

**Why missed:** Helm's Deep has the ids 122 and 222 on its wall tops where vanilla has 251 and 351. On 2026-12-02 this was noted as "minor, 17 faces only". Two outside models were then asked to argue against a repair, and they asked what the fault costs. The count took one minute: 21 archer places of Helm's Deep and 113 in all scenes stand on ground that the engine counts as outside, and in vanilla none do. The number of faces had said nothing about the cost. The rule itself was in `castle-gates.md` since November, as a checklist line that no tool read.

**Prevent:** For a fault in scene data, name the thing that a player loses and count it over every scene and over vanilla as the control. `python tools/audit_siege_reach.py` does it for sieges. A checklist line in an engine doc that a tool can test gets the tool.

**Source:** `docs/reviews/rca-siege-navmesh-ids-2026-12-03.md` N1.

### A gate checked on its own can be shut while the castle is open (Edoras, #1705, 2026-12-03)

**Why missed:** The repair of both Edoras gates was proved by a walk in a circle of 13 m around each gate. A reviewer walked from the field: 849 m round the town a back gatehouse with a closed prop for a door joins the field and the streets, and after the repair it was the only open way.

**Prevent:** Prove a closed castle from the attackers' start over the whole scene, not at the part you changed. The answer must be 0 m2, or ground at the foot of the rubble.

**Source:** `docs/reviews/rca-siege-navmesh-ids-2026-12-03.md` V1.

### Compare a walkable mesh with its collision body, not only with the navmesh (stair at Helm's Deep, 2026-12-03)

**Why missed:** The stair was measured twice, for its barrier and for its navmesh, and both times on the visible mesh. The body was never read: the export of the body had come back empty, and nobody asked why. The maintainer found it by walking: his feet were in the stone.

**Prevent:** For a stair, a ramp or a platform, export the body (`PhysicsShape`, its manifolds) beside the mesh and compute the visible height minus the body height over a grid. Vanilla's step body lies 0.06 to 0.27 m over the treads, along the step edges. An empty export is a failed read and not a result.

**Source:** `docs/reviews/helms-deep-siege-ai-2026-12-02.md` C10.

### A trait that asks for a kind of blow is given by the weapon, not by the role (poisoned blades, 2026-12-03)

**Why missed:** "The melee foot of Dol Guldur poisons" became a list of all 27 of them. Ten strike with maces, a blunt blow never poisons, and their page promised it. The data test repeated the rule of the list, so it was green.

**Prevent:** Before a trait goes on a list of troops, read the line that decides when it acts, and ask each troop's battle sets for that weapon. `python tools/troop_duel.py`'s data module answers it from the install (`load_world`, `weapon_combos`); `PoisonedBladesHaveAnEdge` is the pattern.

**Source:** `docs/reviews/rca-battle-report-poison-blades-2026-12-03.md` finding 1.
