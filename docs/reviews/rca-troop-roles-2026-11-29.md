# RCA: troop roles (deep review, 2026-11-29)

## Top line

Troop Roles (#1649) gives every troop a weight and a function, attaches battle traits to them, and forms the
player's troops up by role. `/deep-review` at tier 1 ran four lenses (2 Engine, 5 Data flow, 7 XML, Tooling)
on the uncommitted change. The Engine lens verified about 45 engine facts and found none incompatible. The
review confirmed 3 HIGH and 4 MEDIUM findings. All were corrected in the same session, before any commit, each
with a test that failed first. No finding reached a player. Two unattended custom battles had passed before the
review; neither could have shown any of these findings.

The outside review that tier 1 calls for did not run: its dispatch file is not in this branch, which was cut
before that tooling reached trunk. It is owed before merge.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH (XML) | `gundabad_mountain_troll` had no row in `TroopWeights/troop_weights.xml`. `TroopWeightService.GetTroopWeight` returns 1.0 for an id with no row, so the troll took 1 party slot where the hill troll takes 4. | A copied troop missing a per-id row | The donor id was searched with a result list capped at 20 lines, and translation files filled the list. The lesson of 2026-11-24 ("A new troop is a row in every per-id ledger of its line") was not read before the troop was added. | Row added. `TrollTroopRowsTests` pins both troll tables for every troop of a troll race. `tools/check_troop_copy.py` lists every file that names a donor id and not its copy; `.claude/rules/troops.md` names it as step 8. |
| F2 | HIGH (XML) | The same troop had no row in `special_resources/troop_resource_costs.xml`, so a captured mountain troll cost no War Spoils to recruit or to keep. | Same as F1 | Same as F1. | Row added. Same test and tool as F1. |
| F3 | HIGH (Data flow, Engine; the lenses rated it MEDIUM) | Patch179 skipped the Order of Battle screen's load of the saved layout but not its save. `SPOrderOfBattleVM.SaveConfiguration` runs whenever the player is general, so one role battle replaced the player's saved layout with the role layout. `SandboxBattleSpawnModel` then applies the saved layout to every side, so later battles could seat ordinary AI infantry in the slot the doctrine reads as a vanguard. | A patch that skips half of a load and save pair | The slice was designed from the question "what undoes the role split", which named the load and the re-deal. Nobody asked what the screen writes on the way out. The builder noticed that the save dereferences a private field and set that field so the save would not crash, which made the save work. | A third prefix, `Patch179_SaveLayout`, skips the save. The three prefixes share one decision per screen (`RoleScreenDecision`), so a fault in one cannot leave the others skipping. The private field write is gone. |
| F4 | MEDIUM (XML) | The troll's party stack was added to the general Gundabad template only. Five clans use templates of their own, so 4 of 10 clans could field it. | A change made to one of several sibling templates | The clan bindings in `characters/clans.xml` were not read. | The stack is in the five per-clan templates too, and `clan_heraldry/gundabad.json` was synced from them. The Snow Orc clan has none, on purpose. |
| F5 | MEDIUM (Tooling) | `tools/troop_roles.py` read an armour item that no item file defines as 0 armour, even in its strict mode, so an Armory reinstall could turn a troop light with "0 problems". | A lookup with a silent default | The strict check was written for weapon slots, where the first real case appeared, and not carried to the armour slots. | An unknown armour item raises in strict mode. Tests cover it, with the note key, duplicate id, race override, empty folder and unreadable file cases the lens listed. |
| F6 | MEDIUM (Tooling) | The trial runner passed a run whose log held a `[TroopRoles]` error line or a failed Patch179 line, while the manifest counts the same lines as a fail. | Two judges of one log that disagree | The builder's scope in `tools/` was the step tuple and the failed-check pattern, and it said so in its report. The error scan was left for later and not picked up. | `ROLES_ERROR` joins the runner's error scan, with a test per line form. |
| F7 | MEDIUM (Engine) | With the load and the re-deal skipped, the screen's Begin button is disabled when a troop class has no formation card. | An engine rule that depends on the data | Not known before the review. | Counted: 0 of 1120 troops sit in a role formation of another engine class. `test_every_troop_in_the_repo_forms_up_among_its_own_engine_class` keeps it at 0. A person still owes the campaign check of the screen. |

LOW findings corrected without an entry here: four wrong comments, the "player's own party" wording (the code
acts on the player's team), the manifest header, a `data_gates.py` row for the role file, and the tools README.

One reviewer claim was not accepted. The Tooling lens read `Equipment.GetRandomEquipmentElements` as drawing all
armour slots from one set. That is the path with no seed. With a seed the method draws the three set numbers
again for every slot, so the rule text in `.claude/rules/troops.md` holds for a seeded agent. The tool's armour
mean is the expected value on both paths, so nothing changed.

## Root-cause pattern

F1, F2 and F4 are one pattern: a thing was added by copying or by editing one place, and the other places that
hold facts about its sibling were not found. The search that would have found them was run and then cut short.
This is the second time in five days (the dwarven war chariot, 2026-11-24, F3 to F5 and F7 of that RCA), so the
prevention is a tool that does the search and a rule line that names it, not a second lesson alone.

F3 and F6 are one pattern too: a change handled one half of a pair (load without save, check lines without
error lines) because the question that shaped the work named only that half.

## Why each agent missed these

- **The builders** worked from briefs that named the files to change. No brief asked for the donor id search
  (F1, F2), the clan bindings (F4) or the screen's exit path (F3).
- **The orchestrator** added the troll by hand, ran the validators, and took exit 0 as complete. A validator
  pass says the references resolve, not that the per-id tables are complete.
- **Lens 2 Engine** rated F3 as a documentation gap, because every call resolves and nothing crashes.
- **Lens 5 Data flow** found F3 by tracing what the screen writes. It did not look at data tables.
- **Lens 7 XML** found F1, F2 and F4 by reading the files that name `hill_troll`.
- **Tooling** found F5 and F6 by breaking each value the tools own.

## Feedback memories to codify

None beyond the tool and the rule line. The capped search is already covered by
`.claude/rules/evidence-over-claims.md` C4 ("a capped result proves neither a complete list nor a total").

## Not verified in a game

The Order of Battle screen in a campaign battle (opens with the role split, Begin works, the earlier saved
layout is still there afterwards), the troll's party slots and War Spoils cost on the party screen, and a
second campaign battle after a role battle.
