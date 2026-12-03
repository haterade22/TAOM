# RCA: chariot speed and turn tuning (2026-12-01)

**Change:** commit c59fb8173 (ram chariot maneuver 20) and two live edits of
`LOTRLOME_Armory/ModuleData/LOTRLOME_items/LOTRAOM_horses.xml` on the maintainer's word: `taom_chariot_a` speed 70 to
75, `taom_ram_chariot_a` maneuver 25 to 20. The deep review ran after the commit, on the maintainer's order ("commit,
merge, push, pull and then do the deep reviews"): tier 1, lenses 5, 2, 7 and Tooling, two Gemini runs, one
cross-examination of the Gemini findings. No finding was CRITICAL or HIGH. This file exists because F1 repeats a cause
already recorded twice.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| F1 | MEDIUM | The live edit of `taom_chariot_a` (speed 75) had no repo record: no tool, test or gate read its Horse row, so an Armory reinstall would have reset it in silence. Found by Gemini (both runs), the Tooling lens and the cross-examiner. | Unversioned module | The ram row is held by `tools/apply_dwarf_chariot_armory.py`, so `--check` and `/verify` were green, and the green read as cover for the whole file. No tool owns the Rhûn row, and no step asked which tool owns each edited id. | A live test, `test_the_live_rhun_chariot_keeps_its_tuning_and_the_ram_team_turns_wider`, now pins maneuver 25, speed 75 and charge 80 and fails on a reset (proved on a copy with speed 70). Lessons entry gets a repeat line with the check: before a live hand edit, grep `tools/` for each edited id, and add a test or spec row in the same change when none holds it. |
| F2 | LOW | The new test's name said "turns wider than the Rhûn chariot" but it read only the ram row's constants. | Test oracle | Written from the decision, not from what the assert reads. | Renamed to what it pins; the comparison moved to the live test above. |
| F3 | LOW | The waived-issue duties were not done: no "How to verify in game" step, no changelog line, no `Not-tested:` paragraph. | Documentation duty | The commit was made in haste to unblock another session's red tests; `completion-workflow.md` was not re-read. | Done in the fix commit. |
| F4 | LOW | The ram block comment and the tool docstring said the ram row copies the Rhûn values except maneuver; speed differs too. The docstring also named a `skeleton_scale` that `taom_chariot_a` no longer has. | Stale comment | The speed edit of the same day was not carried into the comment written an hour later. | Fixed in the tool and the live file together; `--check` green. |
| F5 | LOW | The live Rhûn comment said its values are 1-for-1 from the upstream pack except speed; charge changed in #615 too. | Stale comment | Older than this change; the edit added a clause to a sentence that was already wrong. | Rewritten to list the retunes. |
| L1 | LOW | The tool's DRIFT message blamed "a person" when the tool's own rows had changed. | Tooling message | First change of a unit's block since the tool was written. | Message names both causes and the `git log -p` command. Owing: the tool cannot migrate its own earlier block (see the follow-up line below). |

Engine points the lenses could not settle (UNVERIFIED, stated in `docs/features/chariot.md` "Configuration"): that
`MountManeuver` sets the turn width, and which way native code reads a mount's `TopSpeedReachDuration`.

FOLLOW-UP (no issue: the maintainer waived public issues for the chariot work): `apply_dwarf_chariot_armory.py` could
keep its earlier blocks as known versions, so `--apply` updates and `--remove` removes an outdated block instead of
refusing it as drift. Not done here: the simplicity criterion, one migration so far.

## Root cause

A live module edit is safe only when something in the repo reads the value back. The same miss happened on
2026-11-14 (Armory cover attributes) and on 2026-11-24 (the first dwarf chariot items), and the lessons entry already
asks for a spec and a check. Each time the edit was made by hand, and the check that did run covered a neighbour.

## Why each agent missed these

The review ran after the commit, so no agent saw the change before it reached trunk. All four lenses and both
Gemini runs reported findings: F1 came from Gemini and the Tooling lens; F4 from every reviewer; F5 from the XML lens
and Gemini; F3 only from Gemini.

## Feedback memories to codify

None new: the lesson exists. Its repeat line carries the one added step.
