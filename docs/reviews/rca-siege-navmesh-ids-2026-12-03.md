# RCA: siege scenes whose navmesh ids mean something else to the engine (#1705, 2026-12-03)

## Top-line

The engine reads two things from the group id of a navmesh face: the scripts that switch the face on and off, and, from the last digit, whether a man on it is inside the castle. 22 of
the 28 siege scenes of `TAOM_Map` got one of the two wrong. 113 archer places of the defenders lay on ground that counts as outside, and in the castles and towns of
vanilla that were tried it is 0 of 756. Edoras had no usable breach, and Orthanc and Edoras had gates that close no path. Nothing crashed and no log line
named any of it. Players of the shipped packages met these sieges.

The scenes were found through a debate: Gemini and Grok were asked to argue against repairing the wall-top ids of eight scenes, and asked what the fault costs. The count of archer places
answered that, and the search for the answer found the other scenes.

## Findings

| # | Sev | Fault | Scenes | Why missed | Preventive action |
|---|---|---|---|---|---|
| N1 | HIGH | The walkway on a breachable wall has an id that does not end in 1. A defender on it gets no archer place and no machine (`StrategicArea.cs:265`, `UsableMachine.cs:852`). | 17 | `castle-gates.md` states the rule since November. It was read as a rule for gates, and no tool compared the scenes with it. On 2026-12-02 it was noted as C7, "minor, 17 faces only", at Helm's Deep alone. | `repaint_siege_navmesh.py --check` (gate `siege-navmesh`), the count of places in `audit_siege_reach.py` |
| N2 | HIGH | The outer yard and the wall walk of one castle scene had 0, and its ladder faces had 0 too, so the way up was always open. Three castles use the scene (Linhir, Méreharn, Tumladen). | 1 | Each ladder names its id, and no face had it. `audit_scene_navmesh.py` listed such ids since 2026-11-28, and nobody judged the list. | A recipe, the reach audit |
| N3 | HIGH | Both walls name the same ids. The state of one switches the faces of the other, so a breach can close again or a whole wall can count as open. | Minas Tirith, Goblin Town, one work scene | Each wall is right on its own. No check compared the two. | Rule SPLIT and its gate |
| N4 | HIGH | The wall scripts name the ids in other roles than the faces have. When a wall falls, a face in the middle of the way over the rubble goes off. | Edoras | The scripts and the faces have the same set of ids. | A recipe |
| N5 | HIGH | A gate names an id that no face of the siege level has, so its closed doors block no path. | Edoras (2), Orthanc (2), Western Moria, Gondor castle 001, two work scenes | Same list as N2, not judged. The one of Gondor castle 001 was made on 2026-12-02, with ids left at -1 as a Kit task. | Contract rule R5 |
| N6 | MEDIUM | The top of one wall had its id in the peace level only. | Pelargir | Counts over both levels hid it. | The tool and R5 read the siege level |

## Found by the review of the repair

One Claude reviewer (engine, data flow, XML, tooling) and two blind Gemini runs. The repair was not applied to any live scene before.

| # | Sev | Fault | Why missed | Fix |
|---|---|---|---|---|
| V1 | HIGH | With both gates of Edoras repaired, a back gatehouse with a door that never opens stayed the only open way: 849 m round the town to a closed door. | Each gate was checked on its own, in a circle of 13 m. | `audit_siege_reach.py` walks from the siege engines over the whole scene. Face 2073 leaves the siege level. |
| V2 | HIGH | A write that stopped after one of the two files looked clean to the tool and to its gate: the script named an id that no face had, and the tool took the wall for a stand-in. | "No face with this id" had one meaning in the tool, and it has two. | Both files go in together, and the old ones come back on an error. A wall with painted faces near it and none on its top is refused. Tests for both orders. |
| V3 | HIGH (gate) | `--check` passed a folder that does not exist, and a run that judged nothing. | The test gave it an absent `SceneObj` folder and not an absent scene. | Exit 2 |
| V4 | MEDIUM | A wall-top id alone would have made ten faces "inside" in the middle of ground that counts as outside (N2). | The rule looked at the top and not beside it. | Refused when no neighbour is inside |
| V5 | MEDIUM | The check after the edit compared sets of values without their places, and left the recipe out of the second run. | It was written for one wall. | Compared entity by entity, and the second run gets the recipe |
| V6 | MEDIUM | A later Kit save that numbers the faces anew would have turned a repaired scene red. | "Done" was read from face numbers. | Done is read from the scripts and the ids |
| V7 | MEDIUM | The first reach audit missed N2: ground that is wrong and reachable shows in neither number. | Both numbers start from the ids. | The third number counts archer places |

| V8 | MEDIUM | A half-finished write still looked clean where two walls had shared their ids, and where only the top of a wall is painted (second Gemini pass). | The tests of V2 used one form of wall. | A wall that looks like a stand-in and has faces near it with ids that no script names is refused. Tests for each form in both orders |
| V9 | MEDIUM | The way back after an error copied the old files over files that were never replaced. | The test failed at the second file only. | Only a replaced file is taken back |

Two mistakes of the author were caught before they went further. The level of a face was read by its place in the level list and not by its `mask`, which made Serelond look
broken (its masks are 64 and 128). And both gates of Osgiliath were taken for faulty, until `castle-gates.md` said that they are stand-ins beside an open door.

## Why the writer is safe

- `navmesh.bin` is one LZ4 block behind a header. The compressor writes its own result there: type, raw size, packed size, error flag, and the address of a text object (RVA `0x242840`, `0x43FA20`).
- With no change, `scene_bin.regroup` gives the same bytes back for 471 of 471 installed files.
- It puts values into the unpacked body in place, so a field that nobody understands stays as it is.

## What stays open

- All 22 scenes are repaired in the live map since 2026-12-03 09:46 (backups: `E:/TAOM_Backups/siege-navmesh-2026-12-03/`). The maintainer played Helm's Deep with whole walls before that: the archers on both breachable walls shot.
- Owed in the game: a fallen wall at Helm's Deep, the gates of Orthanc or Edoras, the split at Minas Tirith, the left lane of Dol Amroth. The native join of the rubble faces at Minas Tirith was not read.
- 3 archer places of 113 stay outside. They are in Eastern Osgiliath, which is open by design.
- Players get the repairs only with the next `TAOM_Map` package.
