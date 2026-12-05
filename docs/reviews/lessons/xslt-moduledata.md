# Lessons — XSLT & ModuleData

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new XSLT & ModuleData lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### Use SandBoxCore (not SandBox) as the vanilla XML reference
Always reference `SandBoxCore/ModuleData/` as the authoritative source for vanilla XML structure, NOT `SandBox/ModuleData/`. SandBoxCore uses the element names the engine actually reads (e.g. `<notable_templates>`), while SandBox uses different names (e.g. `<notable_and_wanderer_templates>`) the engine ignores — so the wrong source produces XSLT transforms that silently fail.
- **Prevent:** When writing/debugging XSLT, looking up vanilla element/attribute names, or cross-referencing culture defs, check `SandBoxCore` first.
- **Source:** memory/feedback_sandboxcore.md

### TAOM_Map settlements.xml is external and live; the repo copy is a stale shadow
The campaign-world settlements live in the **external** `TAOM_Map` module: `E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\TAOM_Map\ModuleData\settlements.xml` (+ `Languages/<LANG>/loc_settlements.xml` ×12), registered via `TAOM_Map/SubModule.xml` → `<XmlName id="Settlements" path="settlements"/>`. The repo's `Main/_Module/ModuleData/settlements.xml` is a **stale shadow** (last touched 2026-04-06, commit `59348b9`), NOT registered in `Main/_Module/SubModule.xml`, and its position data has diverged — editing it does NOT affect in-game behavior. Settlement IDs (`<Settlement id="...">`) are save-bound — never rename; the `name="{=key}DEFAULT"` display attribute is safe to change.
- **Why missed:** Existing tools (`tools/Apply-SettlementNames.ps1`, `Generate-Settlements.ps1`, `Settlement-Breakdown.ps1`) all target the stale repo copy; running them only updates the orphan snapshot. Discovered 2026-05-26 during deep-review of the village-placeholder rename pass.
- **Prevent:** For live display-name/data changes, edit the EXTERNAL `TAOM_Map/ModuleData/settlements.xml` directly (or via `tools/Apply-MapVillageNames.py`) and mirror across the 12 `loc_settlements.xml` files. To verify which copy is loaded, grep `Main/_Module/SubModule.xml` for `XmlName id="Settlements"` — no match means the repo copy is shadow.
- **Source:** memory/feedback_taom_map_live_vs_stale_shadow.md + docs/reference/taom-map-settlement-naming.md

### Grep `name="X"` (not `X=`) in XSLT, and verify the EFFECTIVE (last) value
When hand-editing a TAOM `*.xslt` transform (`lords.xslt`, `heroes.xslt`, `spclans.xslt`, …), two silent failure modes no-op your edit with NO error and NO crash. **(1)** XSLT sets attributes via `<xsl:attribute name="X">VALUE</xsl:attribute>`, NOT `X="VALUE"` — so `grep "race="` returns ZERO matches even when many templates set race; always grep `name="X"` (e.g. `name="race"`). **(2)** A duplicate `<xsl:attribute name="race">` → .NET `XslCompiledTransform` emits the LAST one (your added line is discarded). **(3)** A duplicate `<xsl:template match="[same id]">` (e.g. two `Hero[@id='lord_1_56_2']`) → last template in document order wins; if it doesn't set the attribute you added, your override is dropped. An XSLT edit is verified only by confirming the EFFECTIVE (last) value — count occurrences (`name="race"` once per template, one `xsl:template match` per id), not that your new line is present.
- **Why missed:** Bit twice in one session (2026-06-22): manual `race=` edits added `race=uruk`/`race=orc` AFTER the id line on `lord_1_27` (Maugrash) and `lord_1_63` (Gorbag) which already had the opposite race set lower in the template → engine took the stale value, inverting both; a new `heroes.xslt` `lord_1_56_2` template (Rustica clan move) duplicated a pre-existing one at line 1252 → last-wins discarded the `faction` override. A regex extractor using `re.search`-first masked #2 by reading the FIRST attribute. A 4-agent adversarial verification workflow caught both.
- **Prevent:** Before adding any `<xsl:attribute>` / `<xsl:template>`, grep `name="X"` + the id and edit-in-place (or delete the stale one) — never add a duplicate. Prefer replace-within-block scripts (`tools/deconflict_lord_cultures.py`, `reculture_lords.py`, `retheme_groupa_dunland.py`) which replace within a template block and can't create duplicates.
- **Source:** memory/feedback_xslt_attribute_and_template_duplicates_silent_lastwins.md

### Civilian rosters in standalone EquipmentRosters files need `equipmentType="Civilian"`
When authoring/editing a standalone `<EquipmentRosters>` file (`Main/_Module/ModuleData/equipmentsets/taom_equipment_sets_*.xml`, mirroring vanilla `SandBoxCore/ModuleData/sandboxcore_equipment_sets.xml`), every civilian roster MUST carry `equipmentType="Civilian"` on the inner `<EquipmentSet>`. Vanilla `BasicCharacterObject.Deserialize` (verified v1.3.15) keys classification off the `equipmentType` attribute, NOT the roster ID — battle is the implicit default (there is NO `equipmentType="Battle"` in vanilla; zero matches across SandBoxCore). A civilian roster missing the attribute renders battle gear in encyclopedia portraits, dialog scenes, and settlement-walk views, and competes with battle rosters at spawn. (Inline equipment under `<NPCCharacter><Equipments>` uses a different attribute, `civilian="true"` on `<EquipmentRoster>` — a separate pattern.)
- **Why missed:** 2026-05-23 — Faramir rendered as a peasant in his encyclopedia portrait while Boromir rendered correctly only by coincidence (his civilian/battle rosters used near-identical heavy plate, so the misclassification was invisible). 96 civilian rosters across all 16 culture files were missing the attribute (fixed in commit `5ae0a2a`).
- **Prevent:** Before commit, grep `<EquipmentRoster id="[^"]*_civ` and verify the next `<EquipmentSet>` line has `equipmentType="Civilian"` (PowerShell `[xml]` one-liner in the source counts tagged vs total per file).
- **Source:** memory/feedback_equipmenttype_civilian_required.md + equipment-armory-system.md (commits 7807b28, 5ae0a2a)

### Register a new notable NPC in BOTH npcs_{culture}.xml AND the culture's `<notable_templates>`
A TAOM culture's notable pool lives in two coordinated files, and the engine reads ONE as the source of truth. **(1)** `Main/_Module/ModuleData/characters/npcs_{culture}.xml` defines `<NPCCharacter id="spc_notable_{culture}_{N}" is_template="true" occupation="X" …>` (the character). **(2)** `Main/_Module/ModuleData/taom_spcultures.xml` `<notable_templates>` block lists `<template name="NPCCharacter.<id>" />` lines — this is the SPAWN POOL that `HeroCreator.CreateNotable` picks from. An NPC defined in (1) but not registered in (2) is unreachable: the engine reuses an existing template (producing clone notables with identical names/traits) or stalls the spawn, because it does NOT enumerate `npcs_*.xml` to build the pool. Same rule applies to Preachers and Headmen.
- **Why missed:** 2026-05-31 cultural-feats 3-pack — added `spc_notable_{isengard,mordor,dolguldur,gundabad}_23` RuralNotable NPCs for the new village-notable-count feats (target ceils 2 → 3) but did NOT register them in `<notable_templates>`; they were unreachable and the engine would have reused `_21`/`_22` — exactly the clone-notable bug they were meant to prevent. Deep-review Agent 5 (Data Flow) caught it. `tools/validate_moduledata.py` flags the reverse (template ref → missing NPC) but NOT an unreferenced NPC.
- **Prevent:** In the same PR, add `<template name="NPCCharacter.spc_notable_{culture}_<N>" />` (ordered by NPC id). Verify with `grep -c '<template name="NPCCharacter.spc_notable_{culture}_' taom_spcultures.xml` == intended reachable count. (Instance of the *partial replication of a multi-layer convention* family.)
- **Source:** memory/feedback_notable_template_two_layer_registration.md + docs/reviews/rca-cultural-feats-3pack-2026-05-31.md + .claude/rules/xml-data.md

### XSLT transforms must pass through all vanilla attributes
XSLT transforms must copy ALL vanilla attributes and elements, then override only what changes. Critical attributes like `is_main_culture`, `can_have_settlement`, `faction_banner_key` are silently dropped if not passed through, causing hard-to-diagnose runtime issues.
- **Prevent:** Always include `<xsl:apply-templates select="@*"/>` and `<xsl:apply-templates select="*[not(...)]"/>` in XSLT templates. Only exclude elements you are explicitly replacing.
- **Source:** memory/feedback_xslt_passthrough.md

### Diff against the INSTALLED vanilla version before mirroring/relying on its data
Before authoring or trusting anything in TAOM that mirrors, extends, or transforms vanilla Bannerlord (scenes, item/culture/clan/kingdom IDs, XML schemas, API signatures), diff it against the CURRENTLY INSTALLED vanilla version — not memory, not the older version TAOM was built against. "It worked before" is not evidence: vanilla renames/removes/re-schemas every patch, and a stale TAOM ref valid in v1.3.15 silently breaks in v1.4.5 and crashes when exercised (often far from the stale value).
- **Prevent (by data type):** Scenes → `tools/audit_scene_names.py` + `audit_battle_scenes.py` vs on-disk `SceneObj/`. TaleWorlds API → `pwsh tools/taom-src.ps1 path <Type>` against installed DLLs. Culture/clan/kingdom/item IDs → grep vanilla `SandBoxCore` XML. XSLT passthrough → diff the vanilla source the transform targets. Always run the scene audits after a version bump. Enforcement artifact: scoped rule `.claude/rules/vanilla-data-comparison.md` (auto-loads on settlements/sp_battle_scenes/spcultures/spclans/spkingdoms/xslt edits).
- **Source:** memory/feedback_compare_against_vanilla_before_mirroring.md + docs/migration/v1.4.x-changes.md + docs/reference/scene-reference-audit.md (Mike standing preference, 2026-05-28)

### Stale settlement scene_name refs crash after a version bump — audit vs on-disk SceneObj
Symptom: "fighting battles near specific places crashes" / entering certain towns/villages crashes after a Bannerlord version upgrade. Root cause: TaleWorlds renames/removes scenes between versions; a `<Location scene_name="X">` in `settlements.xml` pointing at a scene with no matching `SceneObj/X/` folder crashes when the engine loads it (entering the settlement, its houses, or a battle/siege there). This is a stale data reference, NOT an engine-internals bug. Confirmed v1.3.15 → v1.4.5 (2026-05-28): v1.4.5 renamed house-interior scenes (e.g. `battania_house_a_interior_house` → `battania_town_house_b_interior_b_house`, `khuzait_house_a_interior_house` → `khuzait_house_c_interior_a_house`, `sturgia_house_a_interior_house` → `sturgia_town_house_d1_interior_b_house`, `vlandia_house_d_interior_house` → `vlandia_city_house_a_interior_house`) — only the `house_N` refs were stale (taverns were already updated); 61 occurrences across town_L1/M1/RU1/RU2/E1/E2/V4. TAOM_Map carries explicit per-location scene_names for everything, so it's far more exposed than vanilla settlements.xml (~6 explicit scene_names in v1.4.5 SandBox; most resolved by convention).
- **Prevent:** `python tools/audit_scene_names.py` (case-insensitive matching — Windows resolves `HART_ISENGARD` vs `HART_isengard`; an exact-case audit false-positives; also scans `SceneEditData/` to distinguish missing-everywhere from WIP-not-yet-exported). Fix with `python tools/remap_stale_scene_names.py --apply --backup` (verifies each replacement exists on disk). For a missing CUSTOM scene, check `TAOM_Map/SceneObj/` for a near-match (typo like `lotraom_e_osgiliath` vs on-disk `lotrtaom_e_osgiliath` → repoint, don't downgrade to vanilla); fall back to a vanilla scene of the matching settlement type only when no custom exists.
- **Source:** memory/feedback_scene_name_refs_break_on_version_bump.md + docs/reference/scene-reference-audit.md

### XSLT passthrough silently inherits vanilla attributes you didn't intend to keep
When TAOM XSLT overrides a vanilla element (e.g. `<xsl:template match="Culture[@id='sturgia']">`), `<xsl:apply-templates select="@*"/>` preserves EVERY vanilla attribute except the ones explicitly overridden — and vanilla XML may bind attributes you don't realize exist, so your "passthrough" silently inherits them and your new TAOM templates become dead code.
- **Why missed:** Codex Review #227 (Dale culture, 2026-05-26, P1) — Dale's XSLT set 9 military attributes but missed 6 others (`militia_party_template`, `rebels_party_template`, `vassal_reward_party_template`, `settlement_patrol_template_level_1/2/3`); vanilla `spcultures.xml` declares all 6 with sturgia-prefixed values, so passthrough preserved them and Dale's new `militia_dale_template` etc. became dead code. 5 prior `/deep-review` agents missed it because they checked "what we DID is correct" not "what we DIDN'T set, was that intentional." Repeat-offender risk: Rohan (vlandia) has the same gap — `militia_rohan_template` declared but not bound.
- **Prevent:** Before authoring an XSLT culture override, decompile the engine deserializer (`taom-src path TaleWorlds.CampaignSystem.CultureObject`) and enumerate every attribute it reads; read the vanilla XML; for each engine-readable attribute explicitly classify BIND / PASSTHROUGH / N/A and code-comment the decision. Symptom in the wild: a new template/roster/NPC declared but grep finds zero consumers → likely dead because the XSLT binding is missing. Same pattern for heroes.xslt, spclans.xslt, spkingdoms.xslt, spnpccharacters.xslt.
- **THIRD INSTANCE 2026-08-04 (Khand/battania, #374) — the trigger was too narrow.** This entry said "before *authoring* an XSLT culture override". The Khand work was framed as "point Khand's troops at the Rhun roster" — an *edit* to an existing template — so neither this rule nor `/new-culture` was consulted, and the same bug landed a third time (Dale → Rohan → Khand). It bound 6 attributes and let the passthrough inherit **7 more engine-read ones** on Calradian values: `elite_basic_troop`, `villager_party_template`, `militia_party_template`, `rebels_party_template`, `settlement_patrol_template_level_1/2/3`. **The BIND / PASSTHROUGH / N-A enumeration is required for ANY edit to a `Culture[@id=...]` template, including a one-attribute re-point.**
- **Mechanical form (stop relying on judgement):** transform with lxml and diff the emitted element against a sibling already re-themed the same way — `ET.XSLT(...)(vanilla)`, then flag every attribute whose value still matches the vanilla culture id. That is a 10-line script and it found all 7 in one pass. Also check the deserializer before binding: `caravan_party_template` / `elite_caravan_party_template` look bindable but `CultureObject.Deserialize` (v1.4.7) reads only the plural child elements, so binding them is dead markup.
- **FOURTH INSTANCE 2026-08-12 (settlement patrols), and the mechanization now exists, so there should be no fifth.** The third instance recorded the Khuzait/Rhun party templates resolving to Calradian troops as "a pre-existing TAOM gap ... separate content work" and moved on. It stayed separate for eight days, during which every town owned by Dunland, Harad, Rohan, Rhun, Khand, Umbar, Shaghana or Abanissa spawned Calradian patrols, villagers, militia, rebels and caravans. Four of the six retagged cultures never named the patrol attributes at all, so nothing in the file looked wrong. Two things this instance adds that the earlier three did not have:
  - **The check is now a test, not a discipline.** `TAOM.Tests/Core/CulturePartyTemplateTests.cs` runs `spcultures.xslt` over a synthetic vanilla document whose every party-template binding is a unique `PartyTemplate.SENTINEL_*` value, then fails on three states: attribute absent, sentinel survived (unbound, so the passthrough would hand it Calradia), or bound to an id `taom_partyTemplates.xml` does not define. The sentinel half catches ABSENT bindings, the whitelist half catches PRESENT-but-Calradian ones, and battania is the case proving you need both: it named every attribute and was still wrong.
  - **Whitelist, never a blacklist of vanilla prefixes.** Index every id TAOM authors and require membership. TAOM redefines zero vanilla party-template ids, so "not TAOM-authored" is exactly "resolves to Calradian troops". A prefix blacklist needs an exemption for every intentional cross-culture share (Lothlórien uses Rivendell's, Umbar uses Harad's, Khand uses Rhun's) and goes stale on the next engine bump.
  - **Child elements have their own version of the trap, with a worse failure.** `caravan_party_templates` is read only as a child, and `CultureObject.Deserialize` (v1.4.8, `CultureObject.cs:485-497`) does `mBList10.Add(...)` inside a loop over EVERY matching child. It unions, it does not overwrite. So emitting a TAOM caravan block without also adding the wrapper to that block's `not(self::...)` passthrough filter leaves the culture holding both and rolling Calradian roughly half the time, which is worse than a clean miss because it is nondeterministic. The emit and the filter edit must land in the same commit.
  - **Deferring a known gap is the mechanism, not an accident.** The third instance wrote the gap down accurately, in the right file, next to the code, and it still shipped for eight more days. Writing a gap into a comment is not a plan to fix it. Either fix it or file it as an issue with a number the comment can name.
- **Source:** memory/feedback_xslt_passthrough_unintended_inheritance.md + feedback_enumerate_from_source_of_truth.md + .claude/rules/troops.md; third instance `docs/reviews/rca-landless-culture-spawn-2026-08-04.md`; fourth instance `docs/features/culture-playability-wiring.md` "Party-template binding contract"

### A grep over ModuleData that becomes a factual claim must be comment-aware
XML comment spans are invisible to line-oriented greps. `SandBox/ModuleData/spclans.xml` contains three commented-out `<Faction>` blocks (`guardians`, `chosen_of_the_sky`, `freemen`); a raw-text regex finds 98 factions, an `ElementTree` parse finds 95 live ones. The commented three are the ONLY ones lacking `initial_home_settlement`, so a comment-blind grep produces the exact false claim "vanilla ships three clans without a home settlement" — which then propagated into a patch comment, a service comment, a feature doc, a patch-registry entry and an RCA before anyone parsed the file.
- **Why missed:** the three commented entries are single-line while live factions are multi-line, so `grep -c '<Faction id='` returns a plausible-looking small number and reads as a discovery rather than an artifact.
- **Prevent:** any grep over ModuleData whose result becomes a factual claim in a comment, doc, validator or commit message must be re-run with comment spans stripped, or via a parser. `tools/taom_schema.py:_read_stripped` is the reference implementation and exists for exactly this; one-off scripts and investigative greps are where it keeps getting skipped.
- **Source:** `docs/reviews/rca-landless-culture-spawn-2026-08-04.md` (deep-review L5, 2026-08-04)

### After renaming any entity, grep ALL of ModuleData for the OLD name
When renaming a TAOM entity (NPC, settlement, item, faction, kingdom), grepping only the defining file + structurally-linked files (heroes.xslt, lords.xslt, `Languages/**/std_*.xml`) is NOT enough. Human-authored lore/flavor text mentions characters by literal name and lives in `settlements.xml` `text="..."` blurbs, `taom_*_strings.xml`, quest/dialog/`cs_*.xml` narratives, etc., and goes stale silently (and player-visibly).
- **Why missed:** RCA 2026-05-26 — a Gondor lord review renamed `lord_1_45_1` "Vanyalos" → "Berethiel" in `lords.xml`; the data-flow audit traced lords.xml/heroes.xslt/lords.xslt/taom_xslt_strings.xml/Languages (clean) but `settlements.xml:2904` (town_EW7 Bar Melui / Arnach, Forlong's seat) had flavor text *"…through his marriage to Lady Vanyalos"* — player-visible in the Encyclopedia after shipping.
- **Prevent:** Run `grep -rn "OLD_NAME" Main/_Module/ModuleData/` (NO glob filter) and audit every hit. In `/deep-review`, Agent 4 (Completeness) should always include a final loc-consistency grep across the FULL ModuleData tree for any renames in the changeset.
- **Source:** memory/feedback_rename_grep_all_moduledata.md

### Grep-counting XML elements: a `<TagNames>` wrapper overcounts `<TagName>` by 1
`grep -c '<TagName'` also matches a wrapping parent `<TagNames>` (plural), so the count is high by 1. TAOM's `troops_<culture>.xml` wrap N `<NPCCharacter>` elements inside one `<NPCCharacters>`, so `grep -c '<NPCCharacter'` returns N+1.
- **Why missed:** 2026-05-23 (Issue #212 deep-review) — a Completeness agent's count was dismissed as a false positive using `grep -c '<NPCCharacter'`; the agent was right and the CHANGELOG was off by +1 per culture. Self-RCA at `docs/reviews/rca-troop-revamp-212-2026-05-23.md`.
- **Prevent:** Count with a discriminating pattern (`grep -cE '<NPCCharacter\s+id='`) or, better, Python `re.findall(r'<NPCCharacter\s+id="([^"]+)"', content)`. When checking a Completeness agent's count, use a STRICTER method than the agent did, not a sloppier one — cheap-grep validates ">0" but not "=N."
- **Source:** memory/feedback_xml_grep_wrapper_offset.md + docs/reviews/rca-troop-revamp-212-2026-05-23.md

### Match XML element starts with `<Tag\b`, never the bare substring `"<Tag"` — a longer sibling hijacks the match
The sibling lesson above is an off-by-one you can see. This is the same defect where you *can't*: a scanner that splits a file into blocks on `"<skin" in line` also fires on `<skin_color_gradient_points>`. In `skins.xml` that is 3710 matching lines against 140 real `<skin>` elements — a 26× overcount — and a false block-START silently RESETS per-block parser state mid-block, so the tool attributes findings to the wrong block and still prints success. Same trap one level down: `"<eyebrow_mesh" in s` matches the `<eyebrow_meshes>` parent, so an indent derived from "the first child" comes from the parent instead.
- **Why missed:** 2026-07-23 female-elf `skins.xml` swap. The post-condition check walked the file counting `<skin` starts to attribute each `<face_textures>` block to a maturity; `<skin_color_gradient_points>` sits *before* `<face_textures>` in every block, so gender state was wiped exactly where the real defect lived, and the check printed "zero elf refs remain" over four broken `m_elf_basemesh_a1_head` references. A separate instance in the same session mis-indented 17 `<eyebrow_mesh>` lines. **Most telling: during `/deep-review` of this very change, 2 of 5 agents grep-counted `<tattoo_material` (which matches the `<tattoo_materials>` parent) and both reported the count one high — one of them quoting the `<TagNames>` lesson above two paragraphs earlier.**
- **Prevent:** word-boundary the element start — `re.match(r'<skin\b', line)` or `grep -nE '<skin($|[[:space:]]|>|/)'` — or drop the hand-rolled splitter for `xml.etree.ElementTree` and iterate real elements. Before trusting any block splitter, print the block COUNT and assert it equals what a parser reports. A failure mode this durable needs a mechanical guard, not another paragraph of documentation.
- **Source:** docs/reviews/rca-elf-female-skins-2026-07-23.md

### Smoke-test every new/modified ModuleData XML with an actual parser before commit
Before committing any modified/new XML under `Main/_Module/ModuleData/` (or a sibling TAOM module's `ModuleData/`), run an XML-parser smoke test (`pwsh -Command '[xml]$x = Get-Content -Raw "<file>"; "OK"'`). XML spec edge cases that pass eyeball review but reject at parse time include `--` inside a `<!-- ... -->` body (FORBIDDEN), unescaped `&`/`<`/`>` in attribute values, mismatched tags, duplicate attributes, invalid attribute names, stray BOM, and encoding mismatches. The engine's XML loader is MORE permissive than `[xml]` AND less verbose — by the time it surfaces an error you're staring at a black-screen crash log with no file:line.
- **Why missed:** Bandit Management 2026-05-27 — `taom_partyTemplates.xml` had a comment block using `--` as a separator (`{culture}_raider_party_template  -- regular bandit warbands…`); the `[xml]` parser rejected it, but it shipped past 5 `/deep-review` agents because all read it semantically — none parsed the modified XML (Agent 1 is C#-focused; Agent 4 checks SubModule.xml registration; Agent 5 traces references). Codex caught it as CRITICAL. Fix: replaced `--` with `=`.
- **Prevent:** Add a parser smoke-test to Agent 5 (Data Flow): every modified `ModuleData/` XML must parse via `[xml]$x = Get-Content` without throwing → CRITICAL if not. Anti-pattern: assuming "the engine will tell us if the XML is bad" — it often won't.
- **Source:** memory/feedback_xml_parser_smoke_test_before_commit.md + .claude/rules/xml-data.md

### Bannerlord prefix-ref matchers must be attribute-agnostic, not anchored on `id=`
When building a matcher for prefixed references (`Item.`, `NPCCharacter.`, `Culture.`, `PartyTemplate.`) for validation/auditing, match the PREFIX on ANY attribute (`="Prefix\.(...)"`), never anchor on a specific attribute name like `id=`. The prefix is globally unambiguous but the carrying attribute varies: items `id="Item.x"`, troop-in-stack `troop="NPCCharacter.x"` (NOT `id=`), upgrade target `id="NPCCharacter.x"`, culture `culture="Culture.x"`, party templates `villager_party_template="PartyTemplate.x"`, etc. Definitions never carry the prefix in their value (`<NPCCharacter id="x">`), so a prefix-anchored matcher never mistakes a def for a ref.
- **Why missed:** `tools/taom_schema.py` shipped (pre-review) with ref patterns anchored on `id=` — dead-troop refs inside `<PartyTemplateStack troop="NPCCharacter.x"/>` passed silently, a false negative in a tool whose whole job is catching false negatives. Deep-review 2026-05-30 caught it HIGH. Root cause: the pattern was derived from ONE sample file (`troops_gondor.xml`, where troop refs only appear as `upgrade_target id=`). Generalising to `="NPCCharacter\.(...)"` raised troop-ref coverage 628 → 2,869 with zero new false positives.
- **Prevent:** Before settling a prefix-ref matcher, `grep -rho '="<Prefix>\.[^"]*"' Main/_Module/ModuleData` to enumerate every attribute the prefix appears on; write the regex attribute-agnostic; add a test exercising a NON-`id=` attribute (e.g. `troop=`).
- **Source:** memory/feedback_prefix_ref_matchers_are_attribute_agnostic.md + docs/reviews/rca-moduledata-validation-2026-05-30.md
- **Recurrence, the quote half (#617, 2026-09-18 and 09-19):** the same class along the other axis. Two militia binding regexes drifted on quote style, and the fix round then wrote `rebalance_troops.undefined_ladder_ids` with `id="Item\.(ladder_...)"`, so a single-quoted reference read as absent. XML accepts either quote, and the engine does. When the question is "which element names X", parse with ElementTree (quotes, comments and attribute order all handled); a regex that must stay takes `["']` and a single-quoted test row. Source: `docs/reviews/rca-ranged-rebalance-second-review-2026-09-18.md` F1.

### A validator's SCOPE is part of its correctness — a clean PASS only ever means "clean within the scope you pointed it at"
`tools/validate_mesh_refs.py` existed since #262 specifically to test "a missing `bo_` collision body causes infinite battle-load hangs", and it catches the bug at the exact line — but its `DEFAULT_ITEMS` scanned `ModuleData/LOTRLOME_items/`, and crafting pieces live in `ModuleData/LOTRLOME_crafting_pieces.xml`, one directory up. **The tool built to catch this class never looked at the file containing it, and reported PASS the whole time.** When a purpose-built validator says clean and the bug is still live, suspect its scope before you suspect its logic — and never let a clean run print "hypothesis WEAKENED" when it can only support "clean within scope" (that text has been corrected).
- **Why missed:** LOTRLOME_Armory v2.0.8 shipped two `body_name` typos (surfaced 2026-07-16, #352). `bo_dunland_caerdh_sword_blade_2h` (should be `..._2h_a` — the `mesh` attr carried the `_a`, the `body_name` didn't) hung **every siege with Dunland troops**: `PreloadHelper.WaitForMeshesToBeLoaded` polls every registered body name and only exits once each resolves, so one bad name spins the main thread forever — no crash, no error log, one core at 100%. `bo_wm_harad_spear_a02_blade` (should be `..._a02_head`; Harad spears use `_head`, only swords/glaives use `_blade`) went unreported longer because it reaches missions via a crafting-template `UsablePiece` rather than a troop roster, so only players who crafted it hung. Both assets shipped correctly — only the refs were wrong.
- **Prevent:** Run `python tools/validate_mesh_refs.py --scan-bodies` after any weapon/armor/crafting authoring; the default scope now covers `ModuleData/`. Three traps beyond running it. (1) **A missing asset is a typo until proven otherwise** — the reporting user concluded "never shipped" and worked around it by replacing the sword in their loadout; the body sat in `pack1.tpac` one suffix away. Diff the ref against the packaged names for a near-match before deleting content. (2) **Verify a tool's assumptions, not just its output** — Tier C byte-scanned raw bytes because its header asserted bodies "are NOT in the .tpac TOC"; they are (`PhysicsShape`, 382 in pack1), so the tier was coarse for no reason for a year. (3) **A grep that returns nothing is not evidence of absence** — an empty `grep -rln "body_name" tools/` (a silent false negative) is what convinced this session no body validator existed, sending it to extend the wrong, superseded tool before the overlap was caught. Confirm a negative grep with a positive control.
- **Source:** #352 (user field report; scope fix + exact `PhysicsShape` Tier C in `tools/validate_mesh_refs.py`)

### A crafting-piece head must exclude the attack it has no damage for — and the weapon DESCRIPTION decides that, never the piece's name
`excluded_item_usage_features` tokens are **name fragments of an `item_usage_sets.xml` id**, not capability flags: `GetItemUsage()` (`Crafting.cs:423-447`) strips every token any used piece excludes and joins the survivors with `_`. So a swing-only head (`<Swing>`, no `<Thrust>`) must exclude `thrust` **iff its description carries a `thrust` token** — mandatory for `Mace` (`onehanded:block:shield:tipdraw:swing:thrust`) and all four sword descriptions, unnecessary for `OneHandedAxe`/`TwoHandedAxe` (`onehanded:shield:axe` / `twohanded:widegrip:axe` have no such token). The mirror applies to thrust-only heads and `swing`. Never declare damage you then exclude: vanilla ships **zero** blades with a `<Thrust>` element plus `excluded_item_usage_features="thrust"`, because the item card would advertise a stat the animation set cannot deliver. And when auditing, enumerate **cross-slot combinations**, not pieces — exclusions are unioned across every piece in the weapon, so a Blade+Handle pair can compose a name no single piece would.
- **Why missed:** TAOM shipped all 20 blade pieces of the `Mace` description without the `thrust` exclusion (vanilla tags 30/30 of its own mace heads), giving 19 `<CraftedItem>`s across 7 cultures a thrust attack with `ThrustDamageType = DamageTypes.Invalid` and factor 0 (`BladeData.cs:39`). There is no crash, assert, log line, or validator for it — the engine accepts any composed name and `WeaponComponentData` just stores the string. It surfaced only because a session asked what the attribute does. The near cause: `weapon-creation-workflow.md` documented one of the five shipped values (`swing`), and its **correct** swing-only *axe* example teaches the omission that is wrong for maces — several of the 20 heads are even named "Orc Axe" while authored into `Mace`.
- **Prevent:** Read [`docs/reference/item-usage-features.md`](../../reference/item-usage-features.md) before adding a blade head — it carries the token table, the per-family vanilla convention, and the union-audit method. Do **not** strip inert exclusions: vanilla ships 17 fully-inert ones of its own 93 (`mace_head_31`–`39` tag `thrust` while appearing only in `TwoHandedMace`), so tagging a head by its own nature is deliberate practice. Candidate mechanisation (not built): a `validate_moduledata.py` check recomputing every reachable piece × description name and flagging unknown names, declared-but-excluded damage, and missing exclusions.
- **Source:** [rca-crafting-usage-features-2026-07-26.md](../rca-crafting-usage-features-2026-07-26.md)

### A harness can carry the rider's SEAT, not just armour, so an empty slot is a rendering defect
Where the saddle is modelled is a property of a mesh someone authored, it varies per mount, and **nothing in any XML records which is which.** The vanilla horse and the warg model the seat on the mount BODY (`warg_low_fur_with_saddle`, with a separate `warg_saddle` harness on top), so they look correct with an empty `HorseHarness`. The war ram does not: `sk_eb_goat_a` and `sk_eb_goat_b` are bare pelts and every seat lives on one of the eight `sk_eb_goat_bard_*` harness meshes, so leaving the slot empty removes the saddle rather than the armour and the dwarf sits on hide. No reference is broken, no mesh is missing, the XML is valid, and `HARNESS_FAMILY_MISMATCH` never fires because it `continue`s when either half of the pair is absent.
- **Why missed:** `ironpass_ram_herder` (#515) was authored with no harness in all four of its sets, and the reasoning was recorded in [war-ram.md](../../features/war-ram.md) as deliberate: the four sets must agree, so barding three of four would ship a ram that sometimes spawns bare anyway. That constraint is correct, which is what made the conclusion look sound. The unexamined premise was "harness = armour", inherited from the sibling `family_type` lesson below, which is entirely about equippability. A test comment stated it outright ("a bare ram is legal data and renders fine"), so a wrong belief was pinned in two places and the [war-ram RCA](../rca-war-ram-2026-08-28.md) passed the rosters without any agent asking what the mount mesh contains. Players reported it 2026-09-06.
- **Prevent:** `MOUNT_WITHOUT_HARNESS` (ERROR) in `tools/taom_schema.py` REQUIRES a harness beside every `Horse` slot, judged per equipment set, with exceptions argued in `_HARNESSLESS_BY_DESIGN` and a reason recorded for each. The first version scoped itself to a pinned set of mounts believed saddleless, on the argument that a universal rule would flag every plain horse. **That was the same error one level up**: it decided from a desk which mounts were fine bare, and it rested on a survey claim that the spider carries its own seat, which is false. Requiring the harness and forcing each exception to be defended is the only version that does not depend on a belief about a mesh, and it immediately caught a second case the scoped version passed: `eomer_bat_equipment`, full Theoden kit on a bare charger while all fourteen of its Rohan siblings had a harness. Deliberately not gated on the installed-game registry, unlike its two harness siblings, or it would go silent exactly when `LOTRLOME_Armory` is partial. Sibling discipline: "do not build a cause on the half of a correlation you have not verified" ([animation-skeleton.md](animation-skeleton.md)).
- **Source:** #515 + [war-ram.md](../../features/war-ram.md) + [lotrlome-war-ram-changes.md](../../reference/lotrlome-war-ram-changes.md) + [rca-war-ram-2026-08-28.md](../rca-war-ram-2026-08-28.md)

### A `HorseHarness` without `<Armor family_type>` is silently unequippable on every mount
`ArmorComponent.Deserialize` defaults a missing `family_type` to **0 — the human family** — and the v1.4.7 inventory screen compares it against the equipped mount's `Monster.FamilyType`, returning false with **no message, no tooltip, no log line** (`SPInventoryVM.IsItemEquipmentPossible`, `:4112`); the same comparison at `:3923` force-unequips a harness that an equipment-set XML placed directly (XML rosters bypass the VM entirely, so the item looks equipped until the player's first inventory transfer). `Equipment.IsItemFitsToSlot` checks item *type* only, so nothing upstream rejects it either. Mount-side family type comes from the monsters XML alone — `HorseComponent.Deserialize` never reads `family_type` off the `<Horse>` element, so those attributes in `LOTRAOM_horses.xml` are dead data and a comment crediting them (line ~524) is wrong.
- **Why missed:** `starter_cavalry_gondor_horse_armor_a` ("[Gondor] Riding Caparison") was hand-authored 2026-05-21 by copying stats — not the full attribute set — from an existing harness, shipped with `Not-tested:`, and stayed broken until a player bought one on 2026-07-29 (#364). The failure is invisible by construction: no error, no crash, and the career start *looks* correct in the character-creation preview. It was the only one of 86 harness ids missing the attribute, and also the only one missing `<Flags Civilian="true"/>` — a second silent gate (`:4042`, civilian mode only).
- **Prevent:** `python tools/validate_moduledata.py` now emits `MISSING_HARNESS_FAMILY_TYPE` (harness with no `family_type`) and `HARNESS_FAMILY_MISMATCH` (a `Horse` + `HorseHarness` pair in one `EquipmentSet`/troop `EquipmentRoster` whose family types disagree) as ERRORs; the pre-commit gate blocks on them. When authoring any harness, copy a *complete* sibling block that uses the same mesh rather than transcribing stats — the mesh sibling also carries the right `mane_cover_type` and Civilian flag. Family types: 1 horse/warg/spider, 4 chariot, 10 elephant/mûmakil.
- **Source:** #364 + [armory-guide.md](../../reference/armory-guide.md) "Harness rule" + [moduledata-validation.md](../../features/moduledata-validation.md)

### An unconditional `<xsl:template match="X"/>` deletes a whole earlier contribution — model the strip or you reason about a world the game never builds

`<game>/Modules/TAOM_Map/ModuleData/settlements.xslt` contains `<xsl:template match="Settlement"/>` —
one empty template, no test, which DELETES every vanilla `<Settlement>` (494 of them). TAOM_Map's own
988 replace them wholesale. Any tool reasoning about merged ModuleData must therefore walk the
contributing modules in load order (`Native`, `SandBoxCore`, `SandBox`, `CustomBattle`, `TAOM_Map`)
and RESET the accumulated set when a module strips everything before it. `build_settled_cultures`
without that reset counts vanilla's 494 deleted settlements, reports every culture as landed, and
prints PASS while the game crashes on a landless culture (`HeroSpawnCampaignBehavior.SpawnLordParty`
— see [data-content-cultures.md](data-content-cultures.md)).
- **Why missed:** an empty template is a single self-closing line that reads as a no-op, and the
  deletion leaves no marker anywhere in the merged result — the "before" state is simply absent. Every
  other XSLT lesson in this file is about a transform that changes an element; this one is about a
  transform that makes 494 of them stop existing, which no amount of reading the OUTPUT will tell you
  about.
- **Prevent:** before writing any tool over merged ModuleData, grep the module's XSLT for empty-body
  templates (`<xsl:template match="[^"]*"\s*/>`) and model each one explicitly in the merge. State the
  merge semantics in the builder — append, replace, or strip-then-append — rather than assuming the
  additive case.
- **Source:** #374 (`tools/taom_schema.py` `build_settled_cultures`)

### The attribute-exclusion trap: `@*[local-name() != 'x']` drops an inherited attribute the template may or may not restore

`spclans.xslt` and `spkingdoms.xslt` copy attributes with `@*[local-name() != 'initial_home_settlement']`
— dropping the inherited attribute — and then re-add it further down with `<xsl:attribute>`. Reading
the vanilla XML alone therefore answers a question about the wrong document, and it is wrong in BOTH
directions: a first pass that modelled the vanilla attribute reported 23 dangling
`initial_home_settlement` refs including the whole `clan_battania_*` set; a second pass that ignored
the exclusion filter reported zero. Neither number was real. This is the mirror of the passthrough
lesson above — passthrough silently KEEPS what you didn't intend, exclusion silently DROPS what you
assumed was kept.
- **Why missed:** the exclusion is one predicate inside an `@*` select that reads as a passthrough at
  a glance, and the `<xsl:attribute>` that restores it sits far enough down the template body that
  neither half is visible from the other. Both wrong answers were internally consistent, so nothing
  in either analysis contradicted itself.
- **Prevent:** run the transform and read the attribute off the OUTPUT — the Variag culture check did
  exactly this (lxml against vanilla `spcultures.xml`) and is the only step that produced a number
  worth quoting. Before trusting any inherited attribute, grep the template for `local-name() !=` and
  for a matching `<xsl:attribute name="…">`; presence of one without the other changes the answer.
- **Source:** #374 investigation, 2026-08-04

### A regex of `<tag ` misses `<tag\n  attr=…` — this project's XML wraps attributes onto continuation lines

Counting the actions inside `as_dwarf_warrior` in the live
`<game>\Modules\LOTRLOME_Armory\ModuleData\action_sets.xml` with `<action ` returns **134**. The same
slice matched with `<action[\s>]` returns **4,842**. The generated blocks put the element name on one
line and its attributes on the next, so a pattern anchored on a trailing space only ever sees the
handful of single-line entries — a 36× undercount that reads as a plausible figure rather than as a
broken query. It was one step away from going into an issue comment as evidence that the dwarf action
set had never been populated.
- **Why missed:** `<action ` is the obvious pattern and it is correct on every hand-authored XML in
  the repo. The failure surfaces only in machine-generated or reformatted files, and a partial match
  count is indistinguishable from a real one.
- **Prevent:** match `<tag[\s>]`, or parse the file. `tools/check_prefab_budget.py` already uses
  `rb"<game_entity[\s>]"` for exactly this reason — copy that shape instead of re-deriving it. Before
  any element count goes into a doc, an issue, or a CHANGELOG, reproduce it by a second method (lxml
  `findall`, or a count of the closing tag) and confirm the two agree.
- **Source:** #300, `docs/audits/issue-triage-2026-08-08.md`

### `grep -r` over a live ModuleData folder reads `.bak` files the engine never loads

The installed `LOTRLOME_Armory/ModuleData/` holds **40** backup files sitting beside the live ones —
`action_sets.xml.bak`, `action_sets.xml.bak_actionfix_20260803`, four `skins.xml.bak-*`,
`monsters.xml.bak-sauron`, more under `Animations/` and `LOTRLOME_items/`. A recursive grep reads all
of them and reports values from an arbitrary past snapshot as the current state of the data. Worked
example: `grep -rl "Culture\.rohan"` over that folder returns two hits
(`LOTRAOM_horses.xml.bak-dangling-culture-20260802` and `…bak-startergear-20260630`); the same grep
with `--include='*.xml'` returns **zero**, which is the true live answer. Reading the first result
would have reopened a culture-alias regression that was fixed on 2026-08-02.
- **Why missed:** this is the flip side of the backup-extension rule elsewhere in this file. Those
  files are deliberately named so the engine's `*.xml` glob cannot see them — which is precisely what
  removes them from your mental model when a grep hands back a real path with a real value. Nothing
  signals that the directory being searched is now largely history.
- **Prevent:** search the exact file the engine loads, not the directory. Resolve it through the
  module's `SubModule.xml` `<XmlName id="…" path="…"/>` first, then grep that one path. Where a
  directory sweep is genuinely wanted, `--include='*.xml'` filters the current `.bak-*` naming, but
  that is a convention rather than a guarantee — read the matched paths before drawing a conclusion
  from a count.
- **Source:** `docs/audits/issue-triage-2026-08-08.md`, 2026-08-08

---

### ModuleData XML breaks attributes onto their own lines, so `grep 'elem attr='` silently under-reports

Hunting the race-to-voice bindings in `LOTRLOME_Armory/ModuleData/skins.xml`,
`grep 'voice_type name='` returned 78 hits, every one of them a vanilla `male_0x` / `female_0x`.
The conclusion drawn was that TAOM's three custom voice definitions bind to nothing and are dead
data, and that conclusion went to the user. It was wrong. The file holds 45 custom refs, written as:

```xml
<voice_types>
    <voice_type
        name="dwarf_01" />
</voice_types>
```

Vanilla's entries are single-line, the mod's hand-authored ones are not, so the pattern matched
exactly the subset that made the wrong answer look complete and consistent. A multiline-aware
`<voice_type\s+name="…"` recovered all 45 and produced the real picture: 7 races bound, 3 of them
diluted with vanilla entries alongside the custom one.

- **Why missed:** the grep returned a large, plausible, internally consistent result set. Nothing
  about 78 vanilla hits reads as truncation, and the shape of the answer (all vanilla, no custom)
  was exactly the shape the hypothesis predicted. Confirmation arrived in the form of missing
  evidence, which is the form hardest to notice. The same grep run against the repo's snapshot copy
  "corroborated" it, because both files share the formatting.
- **Prevent:** for any ModuleData element-plus-attribute search, match across whitespace
  (`<elem\s+attr="`) rather than assuming a single line, and prefer a parser over a grep when the
  answer is a count or a mapping rather than a location. Cross-check any zero-custom-entries result
  against a positive control: grep the element name alone and compare counts. Here,
  `grep -c '<voice_types'` returned 141 blocks against 78 attribute hits, and that mismatch was
  visible in the same output that produced the wrong conclusion.
- **Corollary that generalises past XML:** a user contradicting a tool-derived finding ("I can
  confirm those work in game") outranks the tool. Field observation beat static analysis here, and
  the productive response was to hunt the mechanism rather than to re-assert the grep. Treat the
  contradiction as a pointer to a measurement error, not to a disagreement.
- **Source:** voice-system research, 2026-08-12. Full state table:
  [`docs/features/kingdom-voices.md`](../../features/kingdom-voices.md)

---

### Line endings vary file by file under ModuleData, so CAPTURE the terminator instead of assuming it

Four shapes coexist, counted byte by byte on 2026-08-14:

| Files | BOM | Line ending |
|---|---|---|
| 120 of the 145 XMLs under `Main/_Module/ModuleData/Languages/` | none | **doubled CR**, `\r\r\n` |
| 24 more there (the 12 per-language `language_data.xml`, the 12 `std_taom_enlistment_strings_*`) | none | plain CRLF |
| the 145th, `Main/_Module/ModuleData/Languages/language_data.xml` (the root index) | none | bare LF |
| `Main/_Module/ModuleData/taom_partyTemplates.xml` | **yes** | plain CRLF |

A substitution regex whose pattern ends `\r?\n` therefore matches **nothing at all** in the 120-file
majority: `\r?` eats the first CR and then `\n` is asked to match the second CR. The run reports zero
replacements, which reads as "nothing to do" rather than "the pattern is wrong". The obvious repair is
worse than the bug: normalising the endings on the way out rewrites every line of those 120 files,
burying a twelve-row change in a 106,152-line diff that no reviewer can read.

- **Why missed:** line endings are invisible in every tool that displays the file, `git diff` included
  once the file already has them. The repo's own `.claude/rules/xml-data.md` Formatting section states
  "CRLF line endings", which holds for `taom_partyTemplates.xml` and for 24 of the 145 Languages
  files, and fails for the other 121, so the documented convention actively confirms the wrong
  assumption. The fourth shape is the sharper warning: 13 files here are named `language_data.xml`, 12
  of them CRLF and the 13th LF, so a spot check that samples one file per NAME pattern generalises the
  12 over the odd one and never sees it.
- **Prevent:** match the terminator as a capture group (`(\r*\n)`) and re-emit the captured bytes
  verbatim. Read and write bytes, or open with `newline=""`, and preserve the BOM per file (decode
  `utf-8-sig`, re-encode with the BOM only where one was present).
  `tools/rebalance_party_template_maxes.py` documents that round-trip inline at lines 211-212 for exactly
  this reason. Before any bulk edit, walk **every** file you are about to touch and print
  `b.count(b"\r\r\n")`, `b.count(b"\r\n")` and `b.startswith(b"\xef\xbb\xbf")`; it is one loop, and it
  is the only thing that would have surfaced the bare-LF outlier above. And assert the expected
  replacement count: a zero-replacement bulk substitution is a FAILURE signal, never a clean pass.
- **Sibling entries:** same root cause as "A regex of `<tag ` misses `<tag\n  attr=…`" and "ModuleData
  XML breaks attributes onto their own lines" earlier in this file (a regex written against an assumed
  file shape rather than the bytes on disk), one level lower down. Those two miss rows; this one misses
  whole files.
- **Source:** 2026-08-14 localization and party-template balance pass.
- **Update (2026-10-21):** the counts above are the 2026-08-14 shape and no longer hold. Measured per file
  type, the same in all 12 languages: 18 of the 22 `std_taom_*` types are doubled CR, three mix doubled and
  plain CRLF line by line, and `std_taom_module_strings_*` is stored as LF with a blank line after all but 61 of its 3,153 rows
  since the merge `85cbd20c8` (2026-10-19). `language_data.xml` is LF in git, and no file under `Languages/`
  has a BOM (0 of 277). The rule is unchanged and now carried by
  [TRANSLATOR_GUIDE](../../localization/TRANSLATOR_GUIDE.md) "Line endings and encoding": measure, capture each
  line's own terminator, re-emit it.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/lord-skills-authoring.md](../../ai-includes/lord-skills-authoring.md)
- [docs/features/culture-playability-wiring.md](../../features/culture-playability-wiring.md)
- [docs/modding/cultures.md](../../modding/cultures.md)
- [docs/modding/editing-safely.md](../../modding/editing-safely.md)
- [docs/modding/file-catalogue.md](../../modding/file-catalogue.md)
- [docs/modding/id-cheatsheet.md](../../modding/id-cheatsheet.md)
- [docs/modding/load-order-and-dependencies.md](../../modding/load-order-and-dependencies.md)
- [docs/modding/submodule-and-registration.md](../../modding/submodule-and-registration.md)
- [docs/modding/troubleshooting.md](../../modding/troubleshooting.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/rca-dale-2026-05-26.md](../rca-dale-2026-05-26.md)
- [docs/reviews/rca-v1.5.2-bodydiff-2026-09-14.md](../rca-v1.5.2-bodydiff-2026-09-14.md)
- [docs/reviews/skill-usage-audit-2026-10-08.md](../skill-usage-audit-2026-10-08.md)

<!-- backlinks-end -->
### In a stylesheet the owning entity is the template's match predicate, not an enclosing element

Attributing a reference to its owner by scanning for an enclosing `NPCCharacter` element works in
authored XML and finds nothing in a stylesheet, where the owner is an
`xsl:template match="NPCCharacter[@id='lord_1_1']"` predicate. On 2026-08-28 that made all 778
roster references in `lords.xslt` resolve to no owner, so every one of roughly 389 XSLT-authored
vanilla lords was reported as unaffected by a change that did affect them. Angbor, Forlong,
Golasgil, Hirluin and Imrahil only appeared in the blast radius once it was fixed.
- **Why missed:** the sweep walked `*.xslt` files, so it looked like stylesheet coverage was
  handled. Reading the files is not the same as understanding their ownership model, and the
  failure is silent: no error, just a smaller answer.
- **Prevent:** any ownership scan over a tree containing stylesheets must recognise BOTH shapes,
  the element and the template match predicate. Same for `spcultures.xslt`, where the six
  re-skinned vanilla cultures' reward items and default rosters exist ONLY in the stylesheet.
  Corollary re-confirmed: a fix applied to merged output is discarded, because `lords.xslt`
  replaces each lord's whole `Equipments` block via a `not(self::Equipments)` predicate.
- **Source:** docs/features/armoury-mesh-cleanup.md; tools/audit_deleted_mesh_impact.py.

### An anonymous wrapper element steals ownership from a "next id below the tag" scan

Resolving an owner by setting a flag on an opening tag and taking the next `id` seen breaks on
TAOM's troop and character files, where equipment sits inside an ANONYMOUS
`EquipmentRoster civilian="true"`. The scan walks past the id-less roster and latches onto the
first item reference underneath, so every character comes out named after a sword. The result
looks populated and is entirely wrong.
- **Why missed:** it produces plausible data rather than an error, and the ids it invents are real
  ids that exist elsewhere in the file. It survived a unit test that used a named roster.
- **Prevent:** match the WHOLE opening tag (a pattern that spans to the closing angle bracket, so
  multi-line opens still resolve) and read the id from inside that match. An element with no id
  then contributes no owner instead of hijacking the next one. Pin it with a test whose fixture
  uses an anonymous wrapper, and assert no owner ever starts with a reference prefix.
- **Source:** docs/features/armoury-mesh-cleanup.md.

### Duplicating a `project.mbproj` id is safe only when no XSD exists for it

Two rules govern `project.mbproj` and they pull in opposite directions, so knowing one and not the
other produces a wrong edit either way. First, an **invented `soln_*` id is inert**:
`GetMergedXmlForNative` matches `XmlResource.MbprojXmls` entries on exact string equality and is
reached only from eight hardcoded ids plus a native callback building `"soln_" + xmlType`, so a
custom id opens no file and logs nothing while looking exactly like registration. Second, the
obvious fix, adding a second row under the standard id, is the documented elephant "Crash #3"
startup `KeyNotFoundException`. Both are true, and the reconciliation is the XSD:

```csharp
string text = ModuleHelper.GetXsdPath(id) ?? string.Empty;   // <game root>/XmlSchemas/<id>.xsd
if (!File.Exists(text)) { text = ""; }
...
if (keepDuplicates || xsdPath == "") xDocument.Root.Add(...);       // plain append, safe
else MergeElements(xDocument.Root, xDocument2.Root, xsdPath);       // raw dict index, can throw
```

No XSD means a plain append, which is why three `soln_monsters` rows ship without incident. An XSD
means `MergeElements`, whose `elementSchema[...]` lookup throws on any element XPath the schema does
not carry. `soln_action_types`, `soln_action_sets`, `soln_skins` and `soln_monster_usage_sets` all
have one; `soln_monsters`, `soln_physics_materials`, `soln_collision_infos` and `soln_module_sound`
do not.
Correction (2026-10-24, #987): the `soln_monsters` rows shipped "without incident" because nothing reads
them, not because a plain append is safe. Nothing requests that id; the audit reports the rows
`INERT-ROW`, and the Monster loads through `<XmlName id="Monsters">`.
Correction (2026-10-26, #987): "eight hardcoded ids" undercounts. v1.5.5 requests 13 ids: six from
`Module.cs` that something calls (the animations and sound-event-data callbacks have no caller), the
world-map colour grades, the soundtrack and five that native code asks for by type name. The earlier
count stands above as history.
- **Why missed:** the spider's 2026-06 `soln_spider_*` DivideByZero taught rule one, and the lesson
  was written as a comment at the top of the Armory's own `project.mbproj`. Two custom-id rows
  survived that cleanup for two years, one sitting directly underneath the comment explaining why it
  could not work, because nothing mechanical ever read the file. A comment is not a gate.
- **Prevent:** fold the content into the single file already registered under the standard id, and
  only consider a second row after confirming `<game root>/XmlSchemas/<id>.xsd` does not exist.
  Gated by `tools/audit_mbproj_registration.py`, which also flags actions bound in `action_sets.xml`
  but declared in no `action_types.xml` (the observable symptom: 221 bindings resolving to
  `act_none`). Note that a Monster does not need the native row at all; four ship registered only via
  `SubModule.xml`.
- **Source:** docs/reference/lotrlome-soln-id-fix.md. No issue filed; found while auditing a
  cross-session report on 2026-08-28.

### A module's stylesheet runs over the EARLIER modules' merged file, never its own: coverage is the union, and a template on your own id is dead
`MBObjectManager.CreateMergedXmlFile` walks the registered files of one XML id in module load order; for module i it applies module i's stylesheet to the document accumulated from modules 0..i-1 and only then merges module i's own XML. Two consequences a per-file reading gets wrong. First, a template's input is the UNION of every earlier module's file registered under that XmlName id (`Native`, `SandBox` and `StoryMode` all ship a `module_strings.xml`), so a coverage check that evaluates each file separately reports a template that hits one file as dead in the others: the first draft of `XsltTemplateCoverageTests` printed 156 dead templates, 140 of them false. Second, a template matching an id the module itself defines can never fire: three `heroes.xslt` templates on `lord_1_9_5`, `lord_1_52_4` and `lord_1_71_1` (TAOM heroes from `characters/heroes.xml`) had matched nothing on every engine version, and the sixteen `str_adjective_for_faction.*` / `str_short_term_for_faction.*` suppressions went dead when v1.5.2 stopped reading those ids.
- **Why missed:** the well-formedness gate passes a stylesheet that matches nothing, and the transform "runs" without error; the only symptom is the vanilla value shipping. The Python prototype had the same per-file loop and truncated its own output to twelve misses per file, which hid the false positives.
- **Prevent:** `XsltTemplateCoverageTests` (BindingVerification) sums hits across every installed vanilla file registered under the stylesheet's XmlName id (not its basename: `lords.xslt` also runs over SandBox's `spspecialcharacters.xml`, #758) and fails a template that selects nothing in the union. Put attributes for a hero, culture or string the module itself defines in the module's own XML, never in its stylesheet. `SubModule.xml` registering `path="heroes"` (stylesheet carrier, no XML) before `path="characters/heroes"` is what makes this order visible; keep that shape.
- **Source:** `docs/reviews/rca-v1.5.2-bodydiff-2026-09-14.md` finding 2; `TaleWorlds.ObjectSystem.MBObjectManager.CreateMergedXmlFile` (v1.5.2).

### An art drop synced into the live Armory is an edit nothing gates, so a body-ref audit is part of the sync, not a follow-up
An Armory art drop that re-exports meshes under new names (`wm_elven_bow_v1..v4` to `wm_elven_bow_a01..a04`, bodies alike, 2026-09-11) breaks every `body_name` that still holds the old name, and a missing BODY is the #352 infinite load: `PreloadHelper.WaitForMeshesToBeLoaded` counts each unresolvable `PhysicsShape.GetFromResource` on every pass. The player character is always first in `FightTournamentGame.GetParticipantCharacters`, so the player's own kit is in every arena and tournament preload set; that is why an elf start hung on the Rivendell tournament while a human in the same process played it (#599).
- **Why missed:** the Armory is unversioned here, so the sync (a plain file copy plus one mirror commit) touches nothing the commit hook or CI can see, and `tools/validate_mesh_refs.py --scan-bodies` was never run after it. Worse, a session HAD run it on 2026-09-13, got the exact 18 MISSING_BODY / 14 MISSING_MESH inventory, and wrote it into a memory note as a diagnosis; a diagnosis that is not an issue and not a fix is a two-day-old hang waiting for the next player. The catalogue's `--diff` also kept reporting "18 REFERENCED, will break" after the refs were repaired, because the flag on a deleted row is the committed 09-01 flag, not today's.
- **Prevent:** after ANY Armory sync (a KEYforce pull, a "TAOM Update" commit on the mirror, an editor re-import), run `python tools/validate_mesh_refs.py --items <Armory>/ModuleData --scan-bodies --no-rgl-log` and `python tools/generate_armory_catalogue.py --diff`, and treat every MISSING_BODY as a hang, not a warning. Repoint the refs to the art that ships (no tpac restores) and regenerate the catalogue in the same change; `--diff` is only trustworthy against a catalogue regenerated after the last repair. When a diagnosis lands in a memory note, file the issue the same session.
- **Source:** #599 (dump-confirmed, `E:\taom-hang-2026-09-15\windbg_stack.txt`); #352 for the mechanism; memory `features/shader-precompilation.md` for the 2026-09-13 sighting.

### When a lesson refutes a claim, grep `docs/` for the claim's words, or the doc keeps teaching it
`docs/features/moduledata-validation.md` "Coverage boundary" told readers to KEEP `family_type` on `<Horse>` as a real attribute the XSD failed to declare. The #364 lesson above had already established the opposite (`HorseComponent.Deserialize` never reads it; mount family comes from the `Monster`), so for months the feature doc and the lessons file disagreed, and the doc was the one a validator author reads. The 2026-09-18 XSD gate flagged the three `<Horse family_type>` in the Armory's `LOTRAOM_horses.xml`, and the doc's advice would have waved them through as XSD lag.
- **Why missed:** the #364 fix corrected the code comment it was looking at and recorded the lesson; nobody searched the feature docs for the same claim in other words.
- **Prevent:** when a lesson or RCA overturns a statement, grep `docs/` and `.claude/` for the claim's vocabulary (here `family_type` beside `Horse`), and correct or mark every hit in the same change. Same shape as the #618 "grep the old VALUE" lesson in `build-tooling-workflow.md`.
- **Source:** `/deep-review` overhaul review, 2026-09-18, `docs/reviews/rca-deep-review-overhaul-2026-09-18.md`; #364.

### A `*.xml` folder glob matches `foo.xmlbak` only on a volume with 8.3 short names
The engine loads a folder registration with .NET Framework's `DirectoryInfo.GetFiles("*.xml")`. Win32 matches that pattern against short names too, so a `foo.xmlbak` (short name `FOO~1.XML`) loads on a volume that generates 8.3 names, which Windows system volumes do by default. Measured 2026-09-18: on C: the glob returned `foo.xml`, `foo.xmlbak`, `foo.xmla` and `bar.xmlx`; on this machine's E: (game, Armory, TAOM_Map, repo; no short names) it returned only exact `.xml`; .NET 10 returned only `foo.xml` everywhere. A `foo.xml.bak` never loads.
- **Why missed:** the first docstring of `tools/validate_xml_schemas.py` stated the "extension starting with xml" rule as unconditional engine behaviour, from the documented .NET quirk, without measuring it on the drive the game runs from.
- **Prevent:** measure a filesystem claim on the volume that matters and say which volumes it holds on. Tools keep matching the union (`suffix.startswith(".xml")`), because a backup that loads on a player's 8.3 volume must never be missed; backups still never carry an `.xml`-prefixed extension in a globbed folder.
- **Source:** `/deep-review` overhaul review (engine-claims lens), 2026-09-18, `docs/reviews/rca-deep-review-overhaul-2026-09-18.md`.

### A moving prefab: every body `moveable`, `bo_barrier` scaled on (x, z), and a fit checked pairwise (#627, 2026-09-19)
The ADOD_Beasts-derived howdah cage was re-framed onto the elephant every tick with no body flagged `moveable`, and its walls scaled `bo_barrier` 20x on y, the plane's zero-thickness axis, so they were 1 m tall and solid to arrows for three months. The rebuild then claimed four 0.37 m crew capsules "just fit" a 1.4 m deck after checking each against the rails and not against each other (side by side they are 0.70 m apart where 0.74 m is needed).
- **Why missed:** the port copied the donor's numbers without reading the shapes (`bo_barrier` is x[-0.5, 0.5], y 0, z[-0.06, 0.94] in `Native/AssetPackages/core_game.tpac`), and the fit check looked at boundaries only.
- **Prevent:** follow the vanilla moving platform (`Native/Prefabs/props_siege_siegetowers.xml`): every body on a re-framed entity is `moveable`; scale `bo_barrier` (width, 1, height) and flag it `barrier` so agents are held and missiles pass. Measure a shape before scaling it, and check a fit pairwise as well as against the walls. `HowdahPrefabTests` pins all three for the howdah.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`, #627.

### A collision body that resolves can still be borrowed, and no "does it resolve" gate can tell (#633, 2026-09-21)
Three Rhun longbow meshes had no `bo_` twin and carried the elven bow's `bo_wm_elven_bow_a03`. The name resolves, so `MISSING_COLLISION_BODY` and `audit_armory_refs.py` both read CLEAN (2026-09-20) while a player narrowed a hanging battle down to the four ids by hand. `weapon-creation-workflow.md` already stated the rule (`bo_` plus the exact mesh id, in the mesh's own FBX) and already called a borrow a placeholder; the placeholder shipped, six generated `ladder_*` clones inherited it by `copy.deepcopy`, and nothing watched for it. A borrow is a dependency on art the borrower does not own: the same body had been renamed by the 2026-09-11 art drop (#599) once already.
- **Why missed:** every gate asked whether a name resolves, and a borrowed name does. The version history misdirected too: #617 renamed the items and #599 repaired these very refs, so both looked like they had covered it, and neither touched the pairing. "The last change touched this file" is not evidence it addressed this defect.
- **Prevent:** `COLLISION_BODY_BORROWED` in `validate_moduledata.py` errors on a body that is provably another kit's twin (`bo_<M2>` for a shipped mesh M2 that is not the item's own); same-kit sharing (recolours, `_a2` on `_a`) is design, authorised cross-kit shares live in `_SHARED_BODY_BY_DESIGN` with a reason, vanilla bodies and shields are exempt. Pairing a body with its owner's mesh needed `validate_mesh_refs._ITEM_OPEN_RE` to learn `<CraftingPiece>`; before that every piece ref carried item id `""`. Fix by authoring the twin (`tools/blender/add_collision_body.py`, then a Kit import), never by repointing the borrow.
- **Also, the mechanism first written down for this was wrong, and the review caught it before commit.** The first gate compared owning tpacs on the theory that the release cook strands a body cooked apart from its mesh. The shipped patreon tree refutes it: every Armory body cooks into `pack0`/`pack1`, every mesh elsewhere, the working elven bow is split identically, and the borrowed body is present in that tree's `pack0`. Three review lenses found it independently; my byte-grep "evidence" had matched `wm_elven_bow_a03` inside `bo_wm_elven_bow_a03`. So why the player's build hung is still open (leading hypothesis: packs that predate the 2026-09-11 art drop under post-#599 XML), and it was written as fact in eleven places before the review. A substring grep is not a TOC read; `validate_mesh_refs.scan_tpac_metameshes` reads cooked packs and should have been the first tool, not the last.
- **Source:** player report on the September Nexus build, #633; `docs/reviews/rca-rhun-longbow-collision-body-2026-09-21.md`.

### A roster edit reaches the files generated FROM it; find them before calling the change done (#636, 2026-09-22)
The great elk was wired into `mirkwood_bat_template_medium_a..e` and Thranduil's roster, and the review found the four Mirkwood lord and ruler battle rosters in `equipmentsets/taom_lord_template_equipment.xml` still on `charger`. That file is generated: `tools/generate_lord_template_equipment.py` copies each culture's FIRST `bat_template` roster into its `IsLordTemplate` / `IsKingdomRulerTemplate` rosters, which the engine hands to a hero coming of age, a new ruler, a companion made lord and the culture's `spc_<culture>_lord_*` lord and rebel templates. Its header says to regenerate after a source change; doing so today would delete 40 rosters and re-equip 78 more (#637).
- **Why missed:** the scope was read off `lords.xml` (which rosters do the lords name), a forward trace from the change. Nothing asked the backward question: which files copy the rosters I just edited.
- **Prevent:** after editing any roster, template or item a generator reads, `grep -rn "<source id or file name>" tools/` and grep ModuleData for "Generated by" headers that name the source; update each generated copy (by generator when it is safe, by hand with a dry-run diff when it is not) and pin it in a data test. `ElkMountWiringTests.GeneratedMirkwoodLordAndRulerTemplates_RideTheElkWithItsSaddle` is the example.
- **Source:** #636 deep review, `docs/reviews/rca-elk-2026-09-22.md` finding F1.

### Record a shared resource's dependents at the SOURCE, not only at the consumer (#636, 2026-09-22)
The elk names the war ram's action set `as_war_ram` and plays its `act_war_ram_butt`. The elk's docs explained this thoroughly; the ram's feature doc, ledger and `WarRamConfig` said nothing, so the next person to roll back, rename or re-cut the ram's set would have taken the elk down with no signal where they were reading, and a missing `as_war_ram_map` throws on every campaign-map icon carrying either mount.
- **Why missed:** documenting the coupling on the new side reads as "documented". The reader who can break it is the one editing the shared thing, and they read the donor's files.
- **Prevent:** when a new feature borrows a set, clip, prefab, roster or config another feature owns, add one line to the OWNER's feature doc, its ledger (next to any rollback or redo recipe) and its config comment naming the dependent and what breaks.
- **Source:** #636 deep review, `docs/reviews/rca-elk-2026-09-22.md` finding F2.

### Troop-level `<equipment>` overrides beat roster slots and reach every set, civilian included (#636, 2026-09-22)
In `troops_*.xml`, a direct `<equipment>` child of `<Equipments>` is not a default a roster can override: `BasicCharacterObject.Deserialize` adds the troop's rosters first, then `MBEquipmentRoster.AddOverriddenEquipments` deserializes each override node into EVERY equipment the troop has (v1.5.3), battle and civilian. So `mirkwood_rochenlas` rides its mount into town, and a roster-level Horse beside a troop-level one never ships. 88 troops get their mount this way.
- **Why missed:** the elk's wiring test was written from the markup, reading the roster's slot first as the more specific scope, and a doc sentence ("civilian sets keep their horse") followed from the same assumption. `tools/generate_troop_roster_page.py` reads only the rosters, so the published roster page shows none of the 88 mounts (#641).
- **Prevent:** a check of what a troop carries reads the `<Equipments>`-level override first and the roster slot only as the fallback, and treats the override as present in the civilian set too. Read the deserializer (`taom-src path TaleWorlds.Core.BasicCharacterObject`) before modelling precedence from XML shape.
- **Source:** #636 deep review, `docs/reviews/rca-elk-2026-09-22.md` finding F3.
- **Recurred 2026-09-30 (#696, `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` fix review R1), in a tool:** `generate_enlistment_rosters.py`'s creature-rider filter, already fixed once for reading only the first roster, still read only `EquipmentRoster` children, so a spider written as an override would have left its rider an enlistment donor. Neither the author nor the Codex review read this entry: it sits in this category, and no rule that loads for a `tools/` script carried it. `parse_troops` now builds each battle set as the engine does (the roster's slots, then the overrides written over them; an empty or unknown override id clears the slot), and `.claude/rules/moduledata-validation.md`, which loads for `tools/**/*.py`, states the rule in a short section.

### A vanilla lord in both `lords.xslt` and `characters/lords.xml` is two definitions merged, not an override (#644, 2026-09-23)

The engine merges every file of one XML id: the later `characters/lords.xml` row wins each attribute
it states, and `<Equipments>` is `AlwaysPreferMerge` with `EquipmentSet` unique on id + civilian +
stealth, so a set whose id differs is ADDED and `Hero.SetInitialValuesFromCharacter` then picks one at
random per campaign (v1.5.3 `Hero.cs:2315`, picks at `:2352`, `:2356`). Three of the Nine wore the
Nazgul kit or a generic Mordor kit by coin flip, and their age of 20 came only from the row (the
templates carried the vanilla children's ages, 9 and 11). Until #648, 176 vanilla ids had both, 113 of
them with differing kits; #648 folded every row into its template.

- **Why missed:** the #644 plan read "three are race uruk in characters/lords.xml" from a doc, grepped
  `lords.xslt` only for the six ids it expected there, and edited the row. Either file alone looks
  complete, and no gate compares the two.
- **Prevent:** before editing a lord, grep BOTH files for its id. Mike's rule (2026-09-23): vanilla
  lords live only in `lords.xslt`, new ones only in `characters/lords.xml`. Moving one means folding
  every value the row wins into the template, checked by transforming the installed vanilla file
  (the #644 shape), then deleting the row. `NazgulRaceDataTests.LordsXml_DefinesNoneOfTheNine` pins
  the Nine; #648 added the general gate, `LordDoubleDefinitionTests.NoLordIsDefinedInBothLordsFiles`.
- **Source:** `docs/reviews/rca-nazgul-race-2026-09-23.md` finding 1 (2026-09-23).

### A module's XSLT runs before that module's own XML merges (#791, 2026-10-14)
`MBObjectManager.CreateMergedXmlFile` (v1.5.5, lines 962 to 978) walks the registered entries in module load
order and, for each, applies its XSLT to the document built so far, THEN merges its XML. So a module's
stylesheet sees only what earlier modules defined. The #791 plan bound the orc and goblin rows with a template
in the Armory's `action_sets.xslt` matching `as_orc_warrior`; that template could never fire, because the
Armory's own `action_sets.xml` defines the set. A module that loads after the Armory does see it (DualWield's
`action_sets.xslt` rewrites every `*_warrior` set).
- **Why missed:** the plan assumed a module's XSLT post-processes the merged result, the way a reader
  pictures "patch the data". The Armory's existing `action_sets.xslt` worked only because its elephant rows
  target Native's `as_human_warrior`.
- **Prevent:** before an XSLT edit, name the module that defines the target element and check it loads
  BEFORE the stylesheet's module. To change a set the same module defines, edit its XML (the
  `bind_*_action_set.py` binders do this, with a `--check` gate for reinstalls).
- **Source:** `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` finding W1-4; `docs/features/orc-goblin-locomotion.md`
  "Design Challenge".

### An artist's rows inside a TAOM tool's marker block belong to the tool; check who owns the region a merge lands in (03320a65, 2026-10-16)
KEYforce added his javelin pieces inside `OneHandedPolearm_JavelinAlternative`, a template `generate_starter_kit.py`
had created and wrapped whole in `TAOM-STARTER-KIT` markers. The three-way merge kept them, every gate passed, and the
tool's next `--apply` would have rewritten the block to its own three rows (`--revert` deletes it), leaving the javelins
throw-only while its `--verify` stayed green.
- **Why missed:** a merge is checked for "his additions plus our edits present", which says nothing about which tool
  rewrites that text later; a presence-only `--verify` cannot fail on a row it never wrote.
- **Prevent:** after merging an artist's XSLT, list the TAOM marker blocks (`TAOM-*:START`) his hunks fall inside. Move
  the markers so they fence only the tool's own rows (the tool then takes its in-template path and reports `noop`),
  and gate the artist's rows with the tool's blocks set aside (`HaradWeaponsLiveEditTests`).
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) finding 1.

### A tool that owns a region of a shared file checks the whole file on every run (binder, 2026-10-18)
`bind_orc_goblin_locomotion.py` writes its variant sets between `BEGIN/END` comments in the Armory's `action_sets.xml`.
Two holes: rewriting the block silently deleted any set someone had put between the markers, and the "defined outside the
block" guard ran only when no block existed, so with a block present an earlier hand-kept `as_orc_warrior_b` survived
beside the generated one. The engine merges a repeated `action_set` id into its FIRST definition (`Module.cs:1472`), so
the earlier copy's wrong `base_set` won while the checker read the later copy and passed. Codex reproduced it in memory
against the live file.
- **Why missed:** the guard sat on the first-insertion path, and the checker built its id map with a dict comprehension,
  which keeps the last duplicate.
- **Prevent:** a tool that owns a marker region refuses before it deletes an element it does not own, and on every mode,
  with or without an existing block, checks the whole file for a repeated owned id, an owned id outside the region and a
  second region. A checker that indexes by id fails on a repeat. See also "An artist's rows inside a TAOM tool's marker
  block belong to the tool".
- **Second pass (2026-10-18):** the first fix for the deletion compared sets of ids, so a foreign definition inside the
  region still vanished on rewrite when another definition with the same id survived elsewhere (the engine keeps the
  FIRST, `Module.cs:1467-1490`). Compare definitions, not ids: any element the tool does not own inside the replaced
  region is refused, with a `Counter` of ids before and after as a backstop.
- **Source:** [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) findings 15, 16 and 45; `tools/bind_orc_goblin_locomotion.py`.

### A negative relationship `value` declares war whatever `isAtWar` says (#818, 2026-10-18)
To remove the start wars, five kingdom rows were set to `isAtWar="false"` and kept `value="-1"`. `Kingdom.Deserialize`
(v1.5.5 `Kingdom.cs:780-791`) calls `DeclareWar` for any `value` below 0 and reads `isAtWar` only to add a war, so a new
game still opened with five wars. `Clan.Deserialize` does the same for clan rows.
- **Why missed:** the attribute name was read as its meaning; `docs/modding/kingdoms.md` already said `isAtWar="false"`
  does nothing.
- **Prevent:** read the deserializer before editing an attribute whose effect you infer from its name.
  `ShippedKingdomDataTests` now fails on a negative `value` or `isAtWar="true"` in any ModuleData file and on the
  `spkingdoms.xslt` output.
- **Source:** `docs/reviews/rca-wotr-war-rule-2026-10-18.md` finding 1.

### The region-owner check is a gate now, because the manual step failed three times in three days (#818, 2026-10-18)
After the two lessons above, a hand retarget of `kingdom_hero_party_arthedain_template` landed inside the
`TAOM-ARTHEDAIN-PT` region `generate_arthedain_troops.py` owns, and the start-war fix left
`generate_new_faction_kingdoms.py` still writing the old row. Both generators' next `--apply` would have reverted the
data with every gate green.
- **Why missed:** "check who owns the region" was a step to remember, and the edit looked like plain data.
- **Prevent:** `tools/tests/test_generator_regions_in_sync.py` runs every region owner's `--check` in `/verify`. When a
  generator gains a passing `--check`, add it to `OWNERS`; `promote_borrowed_cultures.py` joins once its block position
  and the Arthedain start point are fixed.
- **Source:** `docs/reviews/rca-wotr-war-rule-2026-10-18.md` findings 2 and 3.

### Module precedence for a duplicate id is decided in the XML merge, before any object exists (v1.5.6, 2026-10-27)
TAOM defines two GameText ids that v1.5.6 looks up and no vanilla module defines. Three readers concluded that a
later TaleWorlds definition would win because `GameText.DefaultText` returns the first variation. That lookup runs
on an already merged document: `GameTextManager.LoadGameTexts` builds it with
`MBObjectManager.GetMergedXmlForManaged("GameText", ...)`, `GameText.xsd` declares `string/@id` unique, and
`MergeElementAttributes` copies the later module's attributes over the earlier element. TAOM loads after Native, so
its row would replace vanilla's text and translation key.
- **Why missed:** each reader started at the object API and never traced the file through the merge.
- **Prevent:** to answer "which module wins" for any ModuleData id, read the schema's unique key and the merge path
  (`GetMergedXmlForManaged`, `MergeElements`) first. A TAOM row that defines a vanilla id must be deleted once
  vanilla defines it; `/engine-bump` Phase 4 now says so for the `str_last_seen` block.
- **Source:** [rca-engine-bump-v1-5-6-2026-10-27.md](../rca-engine-bump-v1-5-6-2026-10-27.md) finding 7; Codex
  pre-review F2; #1036.

### A script that reads troop rosters treats both civilian spellings as civilian (Black Uruk review, 2026-11-07)

The engine reads a troop roster as civilian when it carries `civilian="true"` or `equipmentType="Civilian"`. Three TAOM loaders disagree: `analyze_melee_ladder.load_troops` skips only `equipmentType="Civilian"`, `generate_career_kits.index_troop_gear` skips only `civilian="true"`, and the roster writer in `fix_upgrade_armour_regressions.py` skips both. So 33 of the 72 swaps `fix_melee_ladder.py` planned on 2026-11-07 were silent writer no-ops, civilian weapons fed the fixer's pool and `MELEE_LADDER_INVERSION`, and a reviewer's count of refused swaps came out four times too high.

- **Why missed:** each loader was written alone, and the loader test pins one spelling.
- **Prevent:** a script that reads what a troop carries skips a roster on either spelling, as `derive_armor_tiers.py` does, and tests both. Count a planner's output against the writer's own filter before you quote it.
- **Source:** [rca-black-uruk-weapons-2026-11-07.md](../rca-black-uruk-weapons-2026-11-07.md) F6 and F7.

### A comment directly inside a settlement's `<Components>` drops that settlement and every one merged after it (v1.5.7)

On v1.5.7 a comment node inside `<Components>` reaches `CreateObjectFromXmlNode` as `#comment`, the null component throws, and `LoadXML` swallows the exception, so that settlement and every later one stay unready; the only clue is a `Null object reference found with ID: <id>` line in `rgl_log` [TAOM-verified, v1.5.7 cache]. The mechanism and its lines are in [settlements.md](../../modding/settlements.md) "Gotchas". yotthani's TAOM_POI guide reports the symptom (`TAOM_POI/docs/CONFIG-GUIDE.md@c45d8374:322-327`) and blames the merger and the attribute order; the v1.5.7 code shows neither. A POI module's settlements merge last, which fits what yotthani saw.

- **Why missed:** a strict validator passes the file (yotthani's report; TAOM's validator was not tried on a commented component), the exception is swallowed, and the visible symptom (a missing settlement) is far from the XML.
- **Prevent:** keep comments out of `<Settlement>` and `<Components>`; put them between settlements. TAOM_Map's 59 comments are all children of the root (counted 2026-11-13, live file), so nothing is exposed today. A settlement that is missing from the map starts with `Null object reference found` in `rgl_log`, then the comments around it.
- **Source:** yotthani, `yotthani/bannerlord` `TAOM_POI/docs/CONFIG-GUIDE.md`@c45d8374:322-327; TAOM's v1.5.7 reading in [settlements.md](../../modding/settlements.md) "Gotchas" and [adopt-yotthani-2026-11-13.md](../adopt-yotthani-2026-11-13.md).
### Deleting a vanilla-id lord's `characters/lords.xml` row deletes him from Custom Battle (#648, 2026-11-13)

SandBox registers its `lords.xml` for `Campaign` and `CampaignStoryMode` only, so in a Custom Battle a
`lords.xslt` template has no vanilla node to rebuild and the `characters/lords.xml` row was the whole
definition. #648 folded 176 such rows into their templates and stubbed only the ten that a config named, so
166 lords left Custom Battle, Dunland and Khand had no commander of their own, and the Easterlings' default
commanders changed. The same fold left `generate_new_faction_kingdoms.py` reading two template rows and the
Gondor faces that were gone.

- **Why missed:** the merge model that proved the fold ran the campaign pipeline only, and the stub rule
  allowed a stub only for an id a config lists, so a lord the default commanders pick by culture had no way
  in.
- **Prevent:** prove a lords change on every game type that loads `characters/lords.xml` (Campaign,
  CustomGame, EditorGame) and grep `tools/` for the ids a deleted row carries. Gates:
  `CustomBattleCommandersShippedDataTests.ShippedData_EveryOfferedCulture_ResolvesAnOwnCultureCommander`,
  `CustomBattleLordStubsTests` (a stub for any whole-lord template without a row) and
  `tools/tests/test_generate_new_faction_kingdoms_inputs.py`.
- **Source:** the #1171 and #1172 reviews, findings XLE-F1, XLC-F1, XLE-F2, XLC-F2, XLC-F3.

### A clan colour lives in four places, so a recolour reads the heraldry doc first (minor-faction colours, 2026-11-14)

A clan's tint is set in `spclans.xslt` or `clans.xml`, but the same colour also sits in the clan's `banner_key`, in its `clan_heraldry/<culture>.json` spec and in `docs/reviews/_clan_registry.json`. Recolouring 14 minor factions in the XSLT alone left their banners vanilla, left the spec generator and its test blind to them, left the registry on vanilla values and made a Known Limitations line in `clan-heraldry.md` false. Every gate passed.

- **Why missed:** the request named troop colour, and no validator, test or build compares the four stores.
- **Prevent:** before a clan colour change, read `docs/features/clan-heraldry.md`, compare the clan's `banner_key` colours with the new pair, grep `docs/features/` for the limitation the change removes, and prefer a spec entry over a hand edit of the XSLT. A save keeps its saved `Clan.Color`, so say "new campaign only" in the commit body.
- **Source:** [rca-minor-faction-colors-2026-11-14.md](../rca-minor-faction-colors-2026-11-14.md) F1 to F5.

