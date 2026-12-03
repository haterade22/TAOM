# RCA: an old 0Harmony.dll in the game's bin folder closed the game (2026-12-02, #1692)

A player's game closed at startup on TAOM v2.0.41 and v2.0.42. The game's own `bin\Win64_Shipping_Client`
held a `0Harmony.dll` 2.2.0.0, and .NET bound it before TAOM's 2.4.2 copy. The first design only told the
player about the file. The engine compatibility lens showed that TAOM can load its own copy first.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH (reached a player) | TAOM bound whatever `0Harmony.dll` sat in the game's bin folder | Assembly loading | The manifest note said the CLR loads Harmony on first use, and nobody asked from which folder. Clean installs have no such file, so every test run bound the right copy | The first entry lists `0Harmony.dll` in `<Assemblies>`; `DependenciesManifest_FirstSubModule_LoadsOurHarmonyFirst` pins it |
| 2 | HIGH (design, never committed) | The plan said TAOM cannot load its own copy first, and built a message box on that | Unproved engine claim | The plan reasoned from the order of submodule classes and did not read the loop that loads each entry's `<Assemblies>` before its DLL | Lesson below |

## Root-cause pattern

Both findings come from one unread step: which file the loader takes, and when. A console program with the
old DLL beside it and the real mod DLLs answered both questions. Without the pre-load, seven of seven DLLs
bound 2.2.0.0; with it, seven of seven bound 2.4.2.0.

## Why each agent missed these

Lens 2 found finding 2 in its first pass. Lens 5 and the first two Gemini runs were stopped when the design
changed. On the final diff, lenses 5 and 7 and two Gemini runs found only stale comments, counts and a
missing path in `diag.log`, all fixed. Two proposals were declined: a pre-load on the dedicated server,
whose setup removes the modules' Harmony copies, and a tag check that `DependenciesClientIlTests` already
makes.

## Still owed

The in-game check in [module-dependencies.md](../modding/module-dependencies.md) (the trap "An old
`0Harmony.dll`"), and the player's word that deleting the file starts the game.
