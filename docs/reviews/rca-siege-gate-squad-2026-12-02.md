# RCA: Helm's Deep gate squad and siege scene repairs (#1687, 2026-12-02)

## Top-line

A player report from The Long Defeat led to a new feature (an AI squad that breaks the inner gate), a scene gate and live
repairs of `TAOM_Map` scenes. The change went to a tier 1 review before any commit: lens 5 (data flow), lens 2 (engine),
lens 7 (XML), Tooling, and three blind Gemini 4 Neon runs on two states of the tree. Two HIGH findings were confirmed by two
lenses each. Nothing reached a player: the code was never committed or deployed. The scene edits were live for some
hours with no game run on them. One of those edits, the debris ids, was wrong and is recorded in
[the review page](helms-deep-siege-ai-2026-12-02.md) under "Correction".

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| H1 | HIGH | `SiegeGateLinkAgentAdapter.Release` cleared the scripted position of every member who left the squad. A member leaves when a machine or a ladder takes him, so the release wiped the order the machine had just given. | Order ownership | The release was written from the squad's view: "undo what we set". One native slot holds the scripted position, and nobody asked who had written it last. | `Release` returns before `DisableScriptedMovement` when the man is detached, queues for a ladder or uses an object. Pinned by `Release_ManTakenByAMachineOrALadder_KeepsHisNewMovementOrder`. |
| H2 | HIGH | Recruiting took men on ladders, on the wall and in the courtyard, and sent them back around to the gate. | Candidate scope | `DoesPathExistBetweenPositions` was read as "he can get there soon". It compares navmesh islands and says nothing of the walk. | First `CanBeAssignedForScriptedMovement` and a walk limit for faces that end in 1. The re-review found that tower bridges and the landings at Helm's Deep (ids 122 and 222) do not end in 1. The rule is now the positive one: only a man on the field (id 0) or on the outer gate's face (`IsOnApproach`). |
| M1 | MEDIUM | The fix of H2 produced a failed in-game check whenever the only free men were inside the walls. | Incomplete fix | The fix refused men at assignment, after the service had counted them as candidates. | The test moved into `ReadState`, so these men are no candidates and the outcome is a skip. |
| M2 | MEDIUM | Staging men kept the squad "reachable" when no front slot could be reached, so it stood idle for 120 s (Gemini rated it HIGH; a closed inner gate for two more minutes is no wrong result). | Wrong signal | "Any member" was read as "the squad can work". Only the front rank can. | `unreachable` counts the front rank. |
| M3 | MEDIUM | The inner gate of Lossarnach that the AI binds is a hidden one 92 m away; Gondor castles 001, 002 and 003 also hold a hidden inner gate. | Scene data | The fault is in `castle-gates.md` since November, from Helm's Deep. No gate read the other scenes for it. Two earlier passes over "all scene faults" did not either. | Repaired in the live scenes; rule R4 of `check_siege_scene_contract.py`. |
| M4 | MEDIUM | The scene gate could pass a scene it had not judged (a spawner without its prefab, a bad child slot, an unreadable number) and missed a tower that lands against an untagged barrier. | Gate fails open | The first version was proved only on good scenes and on one broken value for each rule. | Each marker alone, each malformed input and each landing edge has a test; R3 was run on the scenes from before the repair and finds exactly the known faults. |
| M5 | MEDIUM | `1687.toml` took a pass from any of seven scenes as proof for Helm's Deep. | Check scope | The check line had no scene in its text, only in its latch key. | `scene=<scene>` in each line and each pattern. |

A last Gemini run on the final tree gave 4 MEDIUM and 4 LOW. One came from the fix of an earlier finding: the poll in which the
whole squad dies no longer ended the attempt, so a new wave could inherit its clocks. That and six others are fixed with tests. Left as
it is: a squad whose front rank leaves and returns can hold on for up to 30 s past the 120 s.

The LOW findings (documents against code, loose test patterns, a config warning, the arrival radius, one timer's order) are
fixed in the same change. Refuted or left: a barrier prefab that no module defines (the game spawns nothing), a
member who picks up an item (the engine clears its own order), and the test budget of 80 candidates, which the approach
rule empties. Whether vanilla's repeated gate target makes a staging man passive is UNVERIFIED and stays in the feature doc.

## Root-cause pattern

H1, H2 and M2 share one cause: a native query or order was used for what its name suggests. "Path exists" is not "near",
"release" is not "mine to release", and "a member" is not "a man who can strike". The debris-id edit of the same day has
the same cause: the effect of `_overDebris*` was read from its name.

M3 is a known fault found again. The knowledge was written as engine documentation, and a document finds nothing. A gate
that reads all scenes does.

## Why each agent missed these

- **The builders (Codex, then Claude)** tested the service with fakes whose agents have no second owner, so no test could
  show H1. The fakes answer "reachable" without a place, so no test could show H2.
- **Gemini** has no engine source by rule. It could not see who else writes the scripted position. It found M2, M4 and M5.
- **Lens 5 and lens 2** found H1 and H2 in the first wave and the rest of H2 and M1 in the re-review.
- **Lens 7 and the scene passes** compared tags and barriers. None listed `visible="false"` on a gate. M3 came from a
  check of the approach faces, where one scene gave a gate distance of 92 m.

## Lessons

Entries in [adapters-taleworlds-api.md](lessons/adapters-taleworlds-api.md) (who owns a scripted order) and
[data-content-cultures.md](lessons/data-content-cultures.md) (a known scene fault needs a gate over every scene, and the
path test before a navmesh edit).

## After the first game run (2026-12-02)

The unattended run `20261202-153129` proved the squad and showed two faults. Both had reached players.

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| G1 | HIGH | No man could enter the second siege tower of Helm's Deep: its entry ramp hung 2.1 m under the soldiers' floor, and the engine joins the two only within 2 m. Its lane never opened. | Scene data against a native limit | The diagnosis of that morning named a wrong barrier tag (C1), which was real and lies behind this fault: nobody came far enough to meet the barrier. The report said "they gather and do nothing", and a barrier on the wall does not stop men from climbing. That mismatch was not asked about. | `audit_siege_tower_ramps.py`, the paragraph in the scene guide, and the rule below. |
| G2 | MEDIUM | An upgrade put a soldier of the wall walk on the ground 5 m below (#1402, the second sighting at the same spot). | Second look at a closed issue | In November the check was given a height band, and the cause of the 5.7 m case stayed open. The issue was closed with its game check owed. | `HasSpawnFloor`. |
| G3 | MEDIUM | The first fix of G2 asked the navmesh. A native spawn asks the physics floor. At the logged spot the navmesh would have said yes in 45 of 121 samples. | A fix that asks a neighbouring question | The navmesh hole at the spot looked like the cause. The spawn code was not read. | Lens 2 read the native spawn. The rule now calls the same ray with the same flags. |
| G4 | MEDIUM | The first version of the audit took the longest open edge of a ramp, and the engine takes the side opposite the shared one. Five 5 m towers read "joins" wrongly, one of them in Osgiliath west. | Native rule read in part | The branch for a quad with one shared side stands before the fallback, and only the fallback was modelled. Every test used a wide ramp. | The rule, a test with a long narrow ramp, and literal tests for each value of the pose. |

**Why the first review did not find G1:** no lens computes where a tower stands. The scene passes compared tags, ids and distances,
and the tower's data is correct in all of them. Only a run, or the native rule, shows it.

**The rule:** before a cause is called confirmed, check that it explains the place where the men stop, not only that it is wrong.
