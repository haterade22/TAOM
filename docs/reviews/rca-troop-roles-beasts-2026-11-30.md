# RCA: the beast role and the marksman trait (2026-11-30)

The change gave every troop function a trait of its own (#1649): a new `marksman` trait, a `beast` function with
the weights extra heavy and colossal, and a spear bonus that names beasts in place of the two troll races. The
review ran at tier 1 before any commit: four lenses (data flow, engine compatibility, data files, tooling) and
two blind outside runs. Three reviewers found the same HIGH defect on their own. Nothing reached a player.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH | The spear row's bonus against the troll races became a bonus against the beast function, and the tool that hands out that function read only `troops/troops_*.xml`. Four troll characters live in `characters/troll_bandits.xml` and `fords_of_war/fords_troops.xml`, so they got no beast role and spearmen lost 30 percent against them. | A rule moved from a race to a role | The builder checked the three trolls that the generated file gained and took them for all of them. A rule keyed on a race reaches every character of the race; a rule keyed on a generated row reaches only what the generator reads. Nobody listed the characters of the race before the key changed. | The tool now reads every character file for a race or a mount role, and `EveryCharacterOfATrollRace_InAnyDataFile_IsABeast` loads every `NPCCharacter` of both races in ModuleData and fails on one that is no beast. Lessons entry below. |
| 2 | MEDIUM | A soldier built before the gate opens at the first tick kept the engine's reload and spread until his next stat update. | Gate timing | The stat hook answers only while the gate is live, and the opening army spawns before it. The game run showed `passes=` above zero, which the later updates give. | `RefreshMarksmen` asks one stat update of each marksman when the gate opens. |
| 3 | MEDIUM | The accuracy percent scaled the weapon's spread and one AI error, and left the two AI aim errors that the shooter's skill sets. | Engine values | The values were chosen from the names in one method; `SetAiRelatedProperties` writes more. | The hook scales the vertical and horizontal AI error too. How the native side joins them stays undecompiled and is said so. |
| 4 | MEDIUM | A hit on the animal of a beast troop was never a hit on a beast, so a row with a beast percent above its mounted percent could not apply to a mumak. | Mount and rider | A mount has no character, and the first version stopped there. | The damage hook reads the rider's profile for a mount victim. |
| 5 | MEDIUM | The tool passed a race or a mount name that no character has, and a race listed both with a role and with none. | Gate error paths | The new rule was tested on the repo's data only. | Each is a problem line with a test. |
| 6 | MEDIUM | After a simplification of the tool's loop, a fixed troop whose id stood twice in the troop files was no longer reported as a duplicate. | Refactor parity | The simplification was applied from a review proposal and run against tests that had no duplicate of a fixed troop. The convergence pass caught it before the commit. | The loop keeps the id as seen, and a test holds a fixed troop twice in one file. |

The second wave (standards, completeness, design with efficiency, the data flow lens again, one more outside run) found no HIGH. Its MEDIUM points are fixed in the same change: a behaviour test of the damage hook for a troll, a beast's animal, an ordinary mount and a riderless one; the two penalties for a shot while moving, scaled while a ranged weapon is in the hand; an in-game step for the beast role.

The LOW findings (stale notes, a misplaced summary, a repeated profile read, a report label) are fixed in the
same change and need no entry here.

## Root-cause pattern

Findings 1 and 4 are one mistake seen twice: the role belongs to a character record, and two kinds of thing in a
battle have none or have one elsewhere. A mount has no record, and a character outside the troop files has a
record the role tool did not read.

## Why each reviewer did or did not see finding 1

- The data files lens and the data flow lens both found it by listing every character of the two races.
- Both outside runs found it from the diff and the bandit data.
- The engine compatibility lens and the tooling lens had no reason to: the engine facts were right, and the tool
  did what its own doc said.
- The builder's own tests named three troop ids, so they proved those three and nothing about the race.

## Left open

- The mumak and war elephant troops lost the charge bonus of shock cavalry when they became beasts. That is a
  balance decision for the maintainer and is in the hand-over, not a defect of this change.
- No game run had a troll, a mumak, an elephant, a horse archer or a melee cavalryman on the field.
