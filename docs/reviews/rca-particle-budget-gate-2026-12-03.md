# RCA: the particle gate counted from a file the game no longer uses (#738, 2026-12-03)

Blind outside review of `tools/check_particle_budget.py` before its first commit, then each point measured on the live files. The gate gave a
number that looked exact for every scene, and for most scenes it was not. It was never on trunk and no player saw anything.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The gate took what a scene does not set from the particle XML in `Native/ModuleData`. The game loads `Native/AssetPackages/particles.tpac`. The two differ: `waterfall_foam_circular` has one emitter in the XML and eight in the package. 330 of 453 effects that our scenes change have another number of emitters than the XML says. | Wrong source of truth | The XML parsed, the ids matched, and the number for the Black Gate was right, because that effect sets both values itself. | The gate reads no XML of the game. It counts an emitter only when our file sets its rate and its life, and prints how many it cannot count. |
| F2 | HIGH | Prefabs of the base game counted as nothing: 4,393 places, 16,785 particles in one scene. | Input not read | The gate listed our modules as the owners of scenes and used the same list for prefabs. | The prefabs of the base game are read, ours win; one test. |
| F3 | MEDIUM | An opened prefab (`old_prefab_name`) counted twice: its own parts and the prefab. | Two readings of one thing | The attribute was taken as a name of the prefab in use. | Only `prefab` is followed; one test. |
| F4 | MEDIUM | A broken particle file of ours, or an install without our prefabs, came out as a pass. | Not run read as a pass | The exit for a broken file was written for other people's modules. | Every file that does not parse, and a missing TAOM_Map folder, exits 2; five tests. |

## Root-cause pattern

The rule of #1704 was "list the readers of the file". This is the other half: before a tool uses a file as a source, prove that the GAME reads it.
A file that parses and whose ids match can still be an old copy. One look at a thing that both sources describe (the number of emitters of one effect) was enough to show it.

## Result of the repair

The count found a scene that the first version called small: Minas Morgul keeps 45,816 particles alive, 27,900 of them in 31 copies of the glow on its walls.
