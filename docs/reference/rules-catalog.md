# Rules Catalog — `.claude/rules/`

> What each rule is for. A rule's scope is its own `paths:` frontmatter, the only source of truth;
> this table no longer repeats the globs, because 11 of 16 copies had drifted by 2026-09-23. To see a
> scope: `grep -A14 '^paths:' .claude/rules/<rule>.md`. Where knowledge goes, and why these tiers:
> [ADR-011](../adrs/011-knowledge-delivery-tiers.md).

## Load convention

A rule with `paths:` loads when Claude reads, writes or edits a matching file in the repo; a rule without it loads in
every session and subagent. The details and their sources (never for a file outside the repo, the
`/compact` behaviour, a frontmatter that fails to parse) are in `.claude/rules/harness-loading.md`
"Rule loader (memory) semantics" and "Context loading". In a sibling worktree no path rule loads by
itself: `.claude/hooks/point-worktree-rules.sh` names the rule files a file matches, and the agent
reads them ([hooks catalog](hooks-catalog.md)).

## Always-load rules (no `paths:`)

_(7 rules; `python tools/lint_docs.py --context-budget-json` gives their sizes. `harness-facts.md` became path-scoped on 2026-09-23.)_

| Rule | Content |
|------|---------|
| `environment-failures.md` | Report environment failures (missing tools, paths, MCP down) and stop; don't fix infra. Check which machine you are on first. |
| `evidence-over-claims.md` | Verify a review finding before implementing it; no performative agreement; no "done" without fresh output (a subagent's self-report doesn't count); never state an unread fact. |
| `model-effort-selection.md` | The main session does most work (Mike, 2026-11-02); a delegated task gets the cheapest model and effort that fits (the tiers, one-tier escalation, a one-line note before each spawn). Tier agents `fast-reader`, `implementer`, `architect`. |
| `output-style.md` | Part 1 (chat): open with scrutiny, not agreement; tag every response `[Certain]`/`[Likely]`/`[Guessing]`; one step per message in a live session; lead a reply with the decision; STE wins in STE text. Part 2 (produced prose): no em or en dash, the tells in strength order, full list in `docs/reference/writing-tells.md`; boldface and tables stay. |
| `simplicity-criterion.md` | Keep-or-reject matrix: a tiny gain with added complexity is rejected; a deletion that holds parity always wins. |
| `think-before-coding.md` | State load-bearing assumptions before the first edit and ask when one is uncertain; don't ask on trivial work; make the goal testable; a concise plan that ends with its unresolved questions; a pointer to the reuse ladder in `csharp-patterns.md`. |
| `working-discipline.md` | Autonomous-loop stewardship (continue established work, never stop to ask permission) and edit-scope discipline, including during a review gate. |

## Path-scoped rules (load when a matching file is read, written or edited)

| Rule | Content |
|------|---------|
| `adapters.md` | Adapter pattern: interface and wrapper per sealed type, recursive wrapping, defensive validity |
| `config-providers.md` | Config files, MCM settings and editor-visible fields validate semantics at load, not only syntax; NaN and range checks, both-surface MCM clamps, reload scope |
| `csharp-architecture.md` | Non-negotiable rules, IoC lifetimes, entity state matrix, session reset, float gates, lookup fallbacks, mission-scope agent handles and threads |
| `csharp-patterns.md` | The reuse-before-write ladder, lazy `IoC.Resolve` on a hot path; Hook, Strategy and GameModel patterns, quick reference |
| `data-scripts.md` | Scripts under `tools/`: the XML I/O convention, backups, dry run, parse before write; model the deserializer when reading what a troop carries |
| `external-skill-ports.md` | Authoring a skill from scratch, and the per-field checklist for porting one from an external suite |
| `gamemodels.md` | GameModel override pattern, base-class rules, registration |
| `gui-ui.md` | Sprite and brush verification, prefab clones, UIExtenderEx safety, GauntletLayer input, ViewModel bindings, file locations |
| `gui-vm-properties.md` | C# that writes a TaleWorlds-owned ViewModel property: guarded setters, the public setter over a reflected field |
| `harmony-patches.md` | Patch types, thin entry points, thread-local state, the per-feature deferred `Patch_MissionTime_<Feature>` categories for `MovementOrder` patches |
| `harness-facts.md` | Verified Claude Code hook lifecycle and visibility, the PreToolUse output contract, settings, with sources |
| `harness-loading.md` | Verified load semantics: what a session, a subagent and a compaction load; the rule loader and its globs; MEMORY.md |
| `harness-skills-agents.md` | Verified skill and agent frontmatter allowlists, model and effort resolution, spawn limits |
| `hook-authoring.md` | Hook conventions: sibling-mirroring, the two-stage git-commit matcher, amend handling, fail open but never silent, timeouts, prove a gate live, log rotation |
| `moduledata-validation.md` | Run `python tools/validate_moduledata.py` before committing ModuleData; the gate per file kind; the codes are in [moduledata-validator-codes.md](moduledata-validator-codes.md) |
| `native-cpp-ports.md` | The 6-point C++ port audit (hot-path logging, SEH specificity, offsets, atomics, SRWLock, C++ review) |
| `test-workflow.md` | Every test file, Python tool tests included: the TDD workflow, when a test with a known failure is not run (the `not run` line), the two-edit test, the gate rule, coverage (split from `tests.md`) |
| `tests.md` | C# tests: naming, MSTest and NSubstitute, skip guards, transform output tests, test categories, layout |
| `troops.md` | Troop checklist, races, party templates, save compatibility |
| `vanilla-data-comparison.md` | Compare against the installed vanilla before modifying mirrored data; stale references crash |
| `xml-data.md` | NPC naming, region codes, culture ids, equipment roster schema, formatting |
| `xslt.md` | XSLT passthrough, SandBoxCore reference |

## Trap sheets (`.claude/rules/traps/`, path-scoped)

One line per trap, loaded with the files of its area. The orientation.md trap index holds one row per
sheet and the traps no sheet's paths can reach (the live Armory and TAOM_Map, the Kit, cross-area
renames). A new trap is a row in its sheet ([ADR-011](../adrs/011-knowledge-delivery-tiers.md),
amendment of 2026-11-13).

| Sheet | Area |
|-------|------|
| `traps/campaign.md` | Campaign behaviors, ticks, menus, map events, capture, marriage, settings, console commands, parked features |
| `traps/mission.md` | Mission logic, agents, formations, siege ladders, moving platforms, native calls |
| `traps/creatures-assets.md` | Mounts, creatures, race rigs, skeletons, animation clips, Kit and Unreal imports |
| `traps/data.md` | Troop and character XML, equipment sets, player start kits, culture files, ranged ladders |

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../INDEX.md)

<!-- backlinks-end -->
