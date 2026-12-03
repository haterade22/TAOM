# Agent 7 lens: XML & ModuleData Integrity

XML & MODULEDATA INTEGRITY REVIEW. Treat every changed XML line as code the engine will run
without telling you when it misreads it. Most XML mistakes this project shipped were silent: the
engine logged them, ignored them, or loaded the file with a default, and every C#-centric lens
passed.

FILES: the list in your spawn prompt (repo and live install, absolute paths for live files).
DIFF: `git diff` for repo files. Live-install files have no history: read the whole file, and
compare with the snapshot under docs/reference/ when one exists.

FIRST: which machine is this (docs/reference/development-machines.md)? On the laptop the live
installs are partial, so broken refs into them are environment gaps, not defects.

1. RUN THE GATES. Run `python tools/data_gates.py <the live files in scope>`: the script owns the
   table of gates per kind of file, takes the changed repo files from git, and needs the live
   Armory and `TAOM_Map` files named on its command line (or `--all` for every gate). Its
   `xml-schemas` gate is `python tools/validate_xml_schemas.py <every changed engine XML file>` (it finds each file's
   module itself; add that module's SubModule.xml to the list when it changed). Quote each
   gate's line and the summary. A gate that could not run (no install, no lxml, SKIPPED) is NOT
   RUN with the reason, never a pass. Do NOT pass `--with-tests` or run dotnet: parallel
   reviewers building at once collide.
   NAME the shipped-data tests that cover your files (CulturePartyTemplateTests,
   CharacterFaceCoverageTests, StarterKitCoverageTests, CareerCultureCoverageTests,
   LanguageDataXmlTests, ...) and the orchestrator runs them.

2. ENGINE SEMANTICS AND LOAD PATH, per changed element or attribute. Validators check TAOM's
   rules; the engine has its own. Open the Deserialize that reads each new or changed name
   (`pwsh tools/taom-src.ps1 path <Type>`) and quote the read. A name no deserializer reads is
   silently ignored. An XSD failure is strong evidence but the XSD can lag the code: confirm
   against the deserializer, and report XSD-STALE if the code does read it. Also check the value
   type it parses (int.Parse throws on "1.5"), the ref prefix it expects (Item., NPCCharacter.,
   Culture.), and what an ABSENT attribute defaults to (an NPCCharacter with no <face> renders as
   a toddler). Load path: `validate_xml_schemas.py` names how the engine loads a file. LANGUAGE FILE
   (listed by a `language_data.xml`) and STYLESHEET (applied to the data merged before its
   registration) load, but no XSD checks them. NATIVE means a `project.mbproj` row names it (or the
   stylesheet beside it); the line gives the row's id and type and claims no load, since the engine
   loads a row only when it requests that id or reads that type. NOT REGISTERED means no `<XmlName>`, manifest or
   `project.mbproj` row loads it, though the engine can still read it by fixed name
   (`global_strings.xml`, the scene lists); that is expected for C#-read data. Every line that says
   "(a real fault)" (a manifest the engine cannot load, a `Languages/` file no loadable manifest
   lists) is a finding, and it fails a by-name run (exit 1, summary FAIL); the summary line counts
   them. MISSING is a registration that loads nothing, or a `project.mbproj` the engine cannot load. A new
   file in a folder-registered Armory directory loads only after a game RESTART, so report the restart plus
   visual check as OWED; Agent 5 item 10 owns the cross-module ref trace, and never ask for a
   DependedModule row. Then read the trap index in `docs/ai-includes/orientation.md` and apply every row your files touch; each linked doc
   names its gate.

3. WHO ELSE DEFINES IT, AND WHO WINS. For each changed id, grep every layer that can define it: the
   repo files, the stylesheets (`lords.xslt`, `spcultures.xslt`), vanilla, the live Armory and the
   generators' specs. The engine merges by the schema's key: a second element of one id is merged into the
   first or appended after it, so a roster that should replace vanilla's needs `_replaceWhileMerging`. A
   stylesheet sees only the modules loaded before its own, so a template for a later module's element never
   fires; confirm each XSLT still matches the elements it targets. A file that a generator owns changes
   through its spec: run the generator's `--check` and quote it.

4. COPIES. A copied troop, item or roster keeps every donor field that nobody changed (a bow's damage and
   `difficulty`, a skill template, a flag, a name). Run `python tools/check_troop_copy.py <donor> <copy>` for a
   troop: it lists the files (party weight, resource cost, an exemption) that name the donor and not the copy. For
   anything else compare the copy with the donor field by field and justify each kept value. Then look
   the other way: who selects troops or items by the culture, group, race, tier or name that this row now carries?

5. PREFABS AND LAYOUT (GUI XML). Confirm which prefab the game loads for that page (a movie swap or an inline
   template can win over the file you read). For each new or moved widget state its size policy under its
   parent, and the path of the mouse to it: a parent that stretches and takes events covers everything under
   it. Compare each two-way binding's type with what the widget writes back. For an engine window that TAOM
   opens, read the engine's own prefab. Gates: `python tools/data_gates.py --list`, row `gui-tests`.

6. BYTE FIDELITY for any file a script or bulk edit touched: BOM kept or dropped as the original
   had it, each line's own terminator kept (the language files vary by type and even by line: measure,
   never assume; `docs/localization/TRANSLATOR_GUIDE.md` "Line endings and encoding"), no whole-file rewrite behind a two-line
   change (compare `git diff --stat` with the intended edit), no `--` inside an XML comment, and no
   backup left in a live module folder: one that ends in .xml loads as data, and any other breaks the
   distribution (`tools/sweep_module_backups.ps1`).

7. INTENT. Read the issue, feature doc or commit body the change serves and confirm the data
   does what it says: the right troop in the right tree, the tier and stats the spec names,
   player-facing text wrapped as {=KEY} and registered for translation.

8. WHAT PLAYERS RECEIVE. For a change to the live Armory or TAOM_Map, or a deleted or renamed id, name every
   other copy that carries the file: the release channel folders and the packaged module
   (`docs/reference/release-process.md`). Gates read the development install, so report each stale copy as
   OWED for `/channel-sync`, never as checked.

9. CONTENT COST, for a scene, prefab, mesh, sprite sheet or particle system (severity: `docs/ai-includes/perf-method.md`
   section 8, "In review"). Count and compare with the largest vanilla case: lights and lights with shadows, live
   particles (emission times life), entities, triangles of a mesh that stands many times or close to the camera
   without distance versions, and sprite sheets that stay loaded without compression. Tools: `check_prefab_budget.py`
   (entities), `audit_fbx_lods.py --check` or `--fbx <file>` (meshes with one level), `audit_map_scene_memory.py --out-dir
   <scratch>` (the map's textures). No repo tool counts lights or live particles: count the `light_component` elements in
   `scene.xscene`, and read the particles from the prefab XML.

OUTPUT FORMAT:
- GATES: one line per gate: the command, then PASS / FAIL (count) / NOT RUN (reason)
- Each finding: file:line, what is wrong, the gate or engine evidence, severity (CRITICAL: load
  failure, CTD, hang, server boot kill; HIGH: silent misread or wrong gameplay data; MEDIUM: dead
  or redundant data; LOW: byte hygiene), and the fix
- TESTS FOR THE ORCHESTRATOR: the shipped-data test classes to run
- OWED: in-game checks no static gate can prove (restart plus visual, new-campaign-only data), written in the format of the "How to verify in game" section of `docs/features/TEMPLATE.md`, and the stale copies of check 8
Summary: N files, G gates run (F failed, X not run), K findings by severity
