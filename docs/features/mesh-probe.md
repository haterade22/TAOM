# Mesh probe

## Overview

A step of the command trial, `mesh_probe`, that asks the running game for named metameshes, stands them in the scene and takes a picture. With
`--mesh-probe-levels N` it stands one copy for each authored distance version (LOD) of each metamesh, so one battle proves every level. It is a
test tool for package work done outside the Modding Kit (#1676, #1674), not a player feature. The full description,
the line it writes and its pass rule are in [kitless-mesh-export.md](kitless-mesh-export.md), "The mesh probe step".

## Why This Exists

A package the game cannot use can fail in silence, with no log line and nothing on screen. Unit tests and the tpac
checks prove only the bytes. The step asks the engine itself, draws what it finds and takes a picture. A control
name that no package defines proves that the lookup can miss.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MeshProbe/MeshProbeTrialRows.cs` | The step's name |
| `Main/Features/MeshProbe/MeshProbeTrialRules.cs` | Name checks, the pass rule and the result line (pure, tested) |
| `Main/Features/MeshProbe/MeshProbeLevelRules.cs` | The asked level counts, the levels read from the lod masks, the scale and layout of the copies, the level words (pure, tested) |
| `Client/Features/MeshProbe/Trial/CommandTrialScript.MeshProbe.cs` | The step: look up, place, wait, picture, remove |
| `Client/Features/MeshProbe/Trial/CommandTrialHost.MeshProbe.cs` | The engine calls: `MetaMesh.GetCopy`, `GetLodMaskForMeshAtIndex`, `SetLodBias`, `SetEnforcedMaximumLodLevel`, `GameEntity.CreateEmpty`, `AddMultiMesh` |
| `tools/run_command_trial.py` | `--mesh-probe`, `--mesh-probe-absent`, `--mesh-probe-levels`, `--mesh-probe-min-levels`, `--mesh-probe-allow-default` |

## Tests

`TAOM.Tests/Features/MeshProbe/` (rules, options, the step on the test world) and `MeshProbeStepTests` in
`tools/tests/test_run_command_trial.py`.

## How to verify in game

Stage the packages and their cache files in a module the game loads, then run
`python tools/run_command_trial.py --steps enter,mesh_probe --mesh-probe <names> --mesh-probe-absent <control>` and read
the `[SeatTrial] step=mesh_probe` line and `hud_mesh_probe.png` in the run folder. Read the picture: a package with no cache file passes the step and draws nothing (run `20261202-112140`).

For every authored distance version of a model in one battle, add `--mesh-probe-levels 8` (and `--mesh-probe-min-levels M` to fail a model with fewer levels; `--mesh-probe-allow-default name` for a model
that really uses the default material). Read `levels` and `level_faces` in the line, and look for the same fall in the picture. The words, the scale and the layout are in
[kitless-mesh-export.md](kitless-mesh-export.md), "One battle for every distance version". No run has used the level flags yet.

## GitHub Issue

#1676
