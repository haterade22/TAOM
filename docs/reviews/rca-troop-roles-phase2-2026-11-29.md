# RCA: troop roles phase 2 (deep review, 2026-11-29)

## Top line

Phase 2 of Troop Roles (#1652) adds conditions, the team board, resistances, morale sway, auras, bane weapons,
poisoned missiles and the spear rules. `/deep-review` at tier 1 ran four lenses on the uncommitted change
(5 Data flow, 2 Engine, 7 XML, 3 Efficiency; Efficiency ran in the first wave because the maintainer put
performance first for this work). The Engine lens verified about 30 engine uses and found none incompatible.
The review confirmed 1 HIGH and 1 MEDIUM finding and a list of LOW ones. The HIGH and every LOW with a code or
text fix were corrected in the same session, before any commit. No finding reached a player. About 20
unattended custom battles had passed before the review; none could show the HIGH finding, because no trial
roster has an elf, a Gondor ranger or an Umbar archer.

The outside review ran after the two waves, on the maintainer's word ("Outside review" below).

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH (XML) | The elven arrow bane selected the arrow by its item culture. `troops_gondor.xml` (16 lines) and `troops_umbar.xml` (8 lines) give troops `wm_elven_arrow_*`, and Faramir, Aragorn and an Umbar enlistment kit carry them too. Each got 15 percent more missile damage against the orc breeds. | A rule keyed on an item, checked only against the troops it was written for | The builder listed which troops of the four elven files carry the weapons. It did not ask the reverse question: who else carries them. The blade list got that reverse check by script; the arrow rule, written by culture and class, got none. | A rule can name `wielderCultures`, and the arrow rule names the four elven cultures. `tools/tests/test_bane_reach.py` fails on a culture-selected rule with no wielders, and on an item rule for everyone whose item a troop of another culture carries. |
| F2 | MEDIUM (XML) | The mountain home ground reaches almost no battle. Erebor, Ered Luin and Gundabad settlements use vanilla `sturgia_*` scenes, which Dale and others share, and three scene rows name scenes that no settlement and no custom battle uses. | Data written from scene names, not from the settlements that use the scenes | The repo test proves each prefix starts a real scene. It does not prove a battle is ever fought there. | Not corrected: a `sturgia_` row would also give the bonus in Dale's scenes, so the choice is the maintainer's. Recorded as owed in the feature doc. |

LOW findings corrected without a row here:

- The bane item cache kept the item objects of earlier games for the life of the process. The mission's end
  now empties it (`BaneTable.ForgetItems`). Two lenses found this independently.
- A kill by a mount gave the rider's culture no kill gain, while the engine gives the gain to the rider.
- A general who routed counted as fallen. Only `Killed` and `Unconscious` mark the leader dead now.
- Aura sources registered during deployment were all overdue at the battle's first tick, pulsed in groups of
  eight in one frame, and stayed in step. `RallyPulseScheduler.Restart` gives them new phases at that tick.
- Six decision comments in `TaomCombatMechanicsModel.cs` had been squeezed into one-line `///` summaries to
  pass the 150-line gate, and lost content. They are `//` blocks again, wrapped wider. The ratchet row is 29.
- Doc and note text: three sentences on knock-back that said the opposite of the engine, two cost claims on
  the pulse, the atmosphere names, the co-op row, the registry's caller list, and four notes in the data file.

Left open by the review and then built on the maintainer's word of 2026-11-29 (the walker now skips the soldier, and the dropped rows are counted on the aura line and logged once):

- The sway walker reads `Team.ActiveAgents` by index, and a removal off the main thread could shrink the list
  between the count check and the read. No such caller was shown, the engine's own readers have the same
  exposure, and the catch turns sway off for that mission with one log line. A guard here is a guard for a
  speculative race, which needs the maintainer's word (`simplicity-criterion.md`).
- Aura rows past 16 for one source are dropped without a count. The shipped data has one row.

## Second wave

The HIGH finding called for a second wave on the files involved: lenses 1 Standards, 4 Completeness and
6 Design. None found a HIGH. What they changed:

- Design: the bane entry is one flat array of parts (a class mask and an optional wielder set each) instead of
  three shapes; the bane hook uses the shared `WeaponBitOf`; `Add` and `Restart` share one phase rule.
- Standards: the four new overrides in `TaomCombatMechanicsModel.cs` are wrapped like their siblings and their
  four summaries are gone; stale comments in `BaneTable`, `TroopRoleRuntime`, `TroopRolesMissionLogic` and
  the snapshot are corrected; run measurements left the code comments for the feature doc; the two new values
  of the rally line are required arguments, and a test now sends non-zero values through them.
- Completeness: the `Restart` call has a wiring test; the feature doc's status lines, its data tables and
  "Current Values" describe the shipped phase 2 data; the manifest has five `[[human]]` rows for #1652; the
  feature map row names phase 2; the bane rule also names `mirkwood_stalkers`, whose boss carries elven arrows,
  and a test fails on a wielder culture that no troop has.

Not applied: the Standards lens asked to move the decision records in the comments of
`TaomCombatMechanicsModel.cs` to the docs. Those comments are older than this change, so that is a
`/delete-comment` job for that file.
FOLLOW-UP: no issue: the file passes the 150-line gate at 148 lines and the ratchet at 29.

Two cuts from the issue's plan were not recorded before the review: the `braced` condition key, and the AI
input that makes a spearman brace. Both are now in the feature doc and on #1652 for the maintainer's ruling.

## Outside review

Gemini 4 Neon read the whole uncommitted change (#1649, #1652, the AI part of slice 10 and the two guards) in two
blind runs (`docs/reviews/raw/gemini-prereview-troop-roles-2026-11-29-1.md` and `-2.md`, gitignored). A
cross-examiner then tested each finding against the code. No finding was CRITICAL. The reviewer's four HIGH
ratings did not hold as HIGH.

| # | Outside rating | Cross-exam | Finding | Result |
|---|---|---|---|---|
| O1 | HIGH | known state | 77 English keys have no row in the 12 language files | Not a defect of this change: the language files are the project lead's, and the red test names the keys |
| O2 | HIGH | found by the suite too | The new MCM option moved three pinned settings counts, and the new behaviour lacked its second text row | Corrected: the three test files, two co-op docs and the text row |
| O3 | HIGH | CONFIRM, LOW | `SpawnAssignmentHooks.Adjust` returns before it puts the AI doctrine routes back when the mission has no player team | Not corrected: every battle sets the player team before the first spawn (`MissionCombatantsLogic.cs:256`), so no caller makes the state |
| O4 | HIGH | CONFIRM in part, MEDIUM | A role charge's knockdown roll answered before the engine's rule, so the victim's knockdown resist never counted against it | Corrected: the chance is multiplied by the share the resist leaves (`TroopRoleService.KnockdownShare`). The reviewer's claims about mounts and riders were refuted: the engine asks knockdown only for a human on foot |
| O5 | MEDIUM | CONFIRM, MEDIUM | The set-spears behaviour outweighed a braced wall of the Culture Doctrine and could square a wall that holds a choke | Corrected: it weighs nothing while such a wall runs the formation, and is not handed out in a siege |
| O6 | MEDIUM | CONFIRM, LOW | A stand-down of the board, the sway or the poison left its state in place | Corrected: each clears its state; a poison stand-down now fails the poison line |
| O7 | MEDIUM | CONFIRM, LOW | `slowest_at` could print a negative number when only one frame pulsed | Corrected |
| O8 | MEDIUM | CONFIRM, LOW | A failed read of the battle conditions answers "in a mission, not a siege" | Not corrected: a test pins the in-mission answer on purpose, and no shipped row names `siege` |
| O9 | MEDIUM | CONFIRM, LOW | The manifest watched the old stand-down text of the pulse | Corrected |
| O10 | LOW to MEDIUM | CONFIRM, LOW | `placed` counts only troops moved to another formation | The doc now says so; the count is unchanged |
| O11 | MEDIUM | CONFIRM, LOW | A troop with no role traits gets its culture's conditional rows only when the culture also has a sway or a banner aura | Not corrected: today every such troop is Gundabad's, and the rule for role-less troops is the maintainer's to set |
| O12 | LOW | CONFIRM | Eight doc statements contradicted the code or each other | Corrected |
| O13 | LOW | CONFIRM, hypothetical | The trial's brace probe attached a component before it recorded it | Corrected: recorded first |
| O14 | LOW | REFUTE | The bane book is built without a lock | It is built inside `lock (_baneGate)` (`TroopRoleRuntime.cs:92`) |

FOLLOW-UP: no issue: O3 has no caller that makes the state. O8 and O11 go to the maintainer with the open
data questions on #1652.

Left UNVERIFIED by both the reviewer and the cross-examiner: whether the engine asks for a knockdown on a blow a
weapon parried (a role charge would then knock down through a parry), what native code puts in a rider's
velocity, and how the co-op layer replicates a health write.

## Evening review (the screen, the `braced` key, the culture rows)

After the checkpoint commit `35bedf337` the maintainer asked for more: the `braced` key, rows for every culture, and
a way for spearmen to be the cavalry's nearest target. That change had a review of its own before its commit:
lenses 5, 2 and 7, and two blind Gemini runs. Two HIGH findings, both in data the orchestrator wrote by name.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| E1 | HIGH (XML, outside) | Ten troops were made guards by their names. Five carry no shield, so the guard's missile ward could never work for them, and nine were spear troops, which lost the set spear, the reach, the bonus against riders and their place in the spear formation. | An override chosen by a name, not by what the troop carries and what the change takes away | The list was built from a search for "guard" and "warden" in troop ids. Nobody asked what each troop loses. | The ten are removed. The rule is in the data note and the feature doc: a guard is a foot troop whose kit role was line and who carries a shield. FOLLOW-UP: no issue: a gate for "a guard override carries a shield in every battle set" is worth writing when the next culture gets overrides. |
| E2 | HIGH (XML) | Gondor's Fountain Guard and the Orthanc bodyguard became guards and fell out of their culture's shield-wall row, which listed line and spear only. | A filter list not read again after a role changed | The override and the culture row were written in one script, in two places. | `guard` is in both lists. |
| E3 | HIGH by the outside reviewer, MEDIUM here | The `braced` row gave blunt resist "against a horse's charge". The damage hook declines a charge collision for every trait, so the row could never do that. | A data row written for an effect the code path does not reach | The author reasoned from the damage type, not from the hook's first test. | The row is a small pierce resist, and the no-rout part is gone. |
| E4 | MEDIUM (Engine) | The square's weight was 10 with the comment "ten wins whatever the tactic chose". The engine's all-out charge gives its behaviour a factor of 10000, so an AI side in that tactic never set its spears. | A claim about the engine made from one method, not from its callers | `FindBestBehavior` was read; the tactics that set the factors were not. | The weight is 100000, with the engine lines in the comment and a test that names them. |
| E5 | MEDIUM (outside) | The behaviour kept out only while a Culture Doctrine braced wall was already running, so it could take the formation first and lock the wall out. | A guard on "is running" where "is armed" was meant | The first fix answered the reviewer's sentence, not the state behind it. | It reads the walls' weight factors. |

Corrected without a row: a stale held ground after a square turned into a screen; an invalid screen anchor; dead
list entries; two cultures with no row (Khand, Abanissa) and five bandit cultures; a culture table in the doc that
left values out (the table is now written from the data file); the zero-damage test reads the blow.

Left for the maintainer: a dwarven spearman can reach 20 percent less damage with 10 more against pierce in a
square; two spear formations of one team screen the same point; a formation that no tactic has named yet can be run
by the behaviour at weight zero for a moment (the engine lens, hypothetical).

The fixes of this review were tested and run in the game, and not reviewed again.

## Root-cause pattern

F1 is a reverse-reach miss. A rule that grants something through a shared object (an item, a scene, a race row)
reaches everyone who holds that object, and the builder checked only the holders the rule was written for. The
same pattern, at lower severity, is in three LOW items of this review: the race rows for sun, shadow and
poison also reach orc lords and a player hero of those races; the orc sway reaches the human soldiers of Mordor
and Dol Guldur; the heavy weight row reaches 265 troops of every culture. Those three are the intended design,
but none had its reach counted before the review counted it.

The pulse and comment items share a second pattern: a claim written when the code was first built ("sources
that register together fall due in different frames", "one closure a second") was not read again after the
code around it changed.

## Why each agent missed these

- The slice 8 builder wrote the blade list with a script that excluded blades other cultures carry. It wrote
  the arrow rule by hand as a culture and class selector and ran no such exclusion for it.
- The orchestrator (this session) accepted "elven arrows are elven" without a search for the arrow ids.
- No game run could show it: no trial roster fields an elf or a carrier of elven arrows.

## Not verified in a game

Bane weapons (with or without the wielder filter), the chieftain pass and the rage, hold nerve, fear resist,
home ground, weather, a siege, a campaign battle, and co-op. The first pulse frame's cost (`first_ms`) and the
effect of the new phases are measured by the next trial run.
