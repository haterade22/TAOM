# RCA: map scenes with parts that no module defines (#1699, 2026-12-02)

## Top-line

Ten scenes of `TAOM_Map` placed 39 prefab names that no loaded module defines, in 128 places. Such a part loads as an empty
entity. Players of the shipped packages met the holes: rocks and statues in the Minas Morgul tavern, houses and statues in Minas
Tirith, 41 parts at Dol Amroth. The same fault was found on 2026-10-17 in four other settlements
([RCA](rca-kysaro-scene-drop-2026-10-17.md)), and the gate that it asked for was not built.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| P1 | HIGH | 23 names came with scenes whose prefab files were never delivered. The worst is `Lotraom_comprehend_Decoration_28` at Dol Amroth, the platform under two siege ladders. The navmesh lies 2.5 m over the ground there, and by the tower audit nobody can step into the left tower (no siege of Dol Amroth was run for this). In the town scene of Methir and Ost Arndir a 10 m section of the city wall is missing (`Gondor_Wall_8`), with four archer points and the soldiers' navmesh on it. | Delivery without its parts | The artist's Kit has the files, so the scene looks right there. Nothing compared a scene's prefab names with the loaded modules. | `check_scene_prefabs.py`, the data gate `scene-prefabs`, the scene guide's "Send your prefab files together with the scene" |
| P2 | HIGH | 8 names were parked in `Prefabs_Unused` on 2026-07-24, when no scene used them (#359). Scenes of 2026-08-03 use them. | A true fact that expired | The parking compared the prefabs with the scenes of that day, once. | The data gate `map-prefabs` runs the check over every scene when a prefab file changes; `scene-prefabs` runs it when a scene changes |
| P3 | MEDIUM | 8 names of the Dwarf town are in the prefab file of that scene's delivery of 2026-08-13. The live file is older. No settlement uses the scene yet. | Half of a delivery installed | The scene was copied and the file beside it was not. | Same gate |
| P4 | HIGH | The October RCA described the fault and asked for a gate in a line with no issue. The same holes then stayed in other scenes for six weeks. | Follow-up without an owner | The line was written as "not in this change" and nothing tracked it. | The rule of #984: a `FOLLOW-UP` line cites an issue. The gate exists now, and the October line says so |

## How far the search went

The first searches read folders with "prefab" in their name, had time limits, and started with the folders named TAOM. They gave 16 parts, and the others were
called lost. The maintainer pointed at the older folder names, which belong to the same mod. A complete search (every folder of the mod under all of its names,
38,531 XML files, 3,037 scene files, 852 archives with the archives inside them) then found opened copies of 8 more parts. An opened copy is a
prefab that the artist broke up in a scene, and `old_prefab_name` still names it.

**A control decided what such a copy is worth.** For 20 parts whose real file exists and that have 8 or more opened copies, the most frequent form had the
same meshes in the same places in 11. Where at least 80 % of the copies agree it was 3 of 3, all small parts. So only the three parts above that line that a
campaign scene uses were rebuilt, and they count as likely, not as proven.

## Found by the review of the fix

Reviewed before the commit by one Claude reviewer (data flow, XML, tooling) and two blind Gemini 4 Neon runs.

| # | Sev | Bug | Why missed | Fix |
|---|---|---|---|---|
| R1 | MEDIUM (Claude HIGH, Gemini MEDIUM twice; it needs a typing error first) | A wrong release channel path as the first `--modules` folder was skipped, so the channel's scenes passed on the live prefabs. | The channel test used a folder that exists. | A `--modules` folder with no TAOM module is exit 2, also one that stops a level too high |
| R2 | MEDIUM | The data gate runner shows the last 15 lines of a failed gate, and the names of the campaign scenes stood above them. | The gate was read on its own, not through its runner. | The last line names every missing prefab |
| R3 | MEDIUM | The release step pointed at a list in #1699 that was not there. | The step was written before the issue's final text. | The list is in the issue |
| R4 | MEDIUM | The default scenes came from another setting than the prefabs, so two installs could be mixed. | `_scene_files` was reused with its own default. | Scenes and prefabs come from the same folders |
| R5 | MEDIUM | The vanilla test of the tower audit accepted the new verdict `MESH?` as a join. | The new field was unpacked into `_`. | The test asks for no lift |
| R6 | LOW | Two parts of the `MESH?` rule and the exact limit had no test. | The tests were written from the cases that led to the rule. | Three tests; each rule was then broken once and the tests failed |

Left as it is: the GUI gates of `data_gates.py` also match a 3D prefab file through `*/prefabs/*.xml`. That asks for too much and hides
nothing, and a narrower pattern changes an existing gate.

## What stays open

- 19 of the 23 names stay missing until the artist's files come (#1699). 20 parts of the 39 went into the live map on 2026-12-03.
- The platform of Dol Amroth is built new from 41 stone blocks under the artist's name. Its floor lies 0.12 to 0.35 m under the navmesh. A siege there is owed.
- Three of the 23 are rebuilt from opened copies in the live scenes, under the artist's file names: `Decoration_19` (53 of 53 copies have the same
  meshes in the same places), `Gondor_Wall_7` (16 of 18) and `Gondor_Wall_8` (32 of 36, and its floor fits the navmesh of the town). The real files replace them.
- Three torches, the jewels and the stones of the Dwarf town stand on walkable navmesh. The scene needs a navmesh pass before a settlement uses it.
- The restored parts need a look in the game: the Minas Morgul tavern and Minas Tirith.
