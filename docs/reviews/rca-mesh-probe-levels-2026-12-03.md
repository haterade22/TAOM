# RCA: the level probe could pass a package that lost a distance version (#1676, 2026-12-03)

Review of the first version of `--mesh-probe-levels`, before its first commit (one blind outside run, one Claude lens with the native code). The
step is the proof for packages that a tool writes with no Modding Kit, so a wrong PASS would have sent a broken model to the live module. Nothing
was on trunk and no player saw anything.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | A model that lost version 1 still showed "version 1". The package loader (0x2AB0C0) gives each mesh one bit, and then fills holes upward (0x2A0D60), so every level up to the last has a mesh. The step read the filled masks as if a person had made them. | Input changed before the read | The tests used masks as a package stores them, not as the engine holds them after the load. The reference page said that only `AddMesh` fills. | The lowest bit is the authored level. The tests use masks after the fill. The page is corrected (`static-mesh-lod-selection.md`). |
| F2 | HIGH | The copies were moved by the distance level. The step set a bias and hoped that the entity's own level was 0, then corrected with a computed distance level that knew neither the Environment Detail option nor the model's size after scaling. Two copies could show the same version and the picture looked right. | Two sources for one value | The bias was read in the draw function, the entity's level in another one, and the sum was computed by hand. | `SetEnforcedMaximumLodLevel(0)` takes the distance out. The computed level is deleted, and a wiring test pins the call. |
| F3 | MEDIUM | A default material at level 0 passed, and that is what a wrong material reference gives. | Rule narrower than the fault | The rule was written for one known fault: a far version without its material. | Any default or missing material fails. A model that really uses it is named on the command line. |
| F4 | MEDIUM | Rows went up along the world axis while the camera looks down, so the top rows left the picture. | Frame of reference | The layout test looked at the right axis only. | Rows go along the camera's own up axis. The test checks both axes. |

## Root-cause pattern

F1 and F2 are one mistake: the step judged a value that the engine makes, with a rule taken from the file or from arithmetic. A probe must fix
what it does not want to measure (the distance) and must read the value where the engine holds it, knowing every writer between the file and that place.

## Still open

That the draw adds the bias to the limited level is read from the two functions, not from the call between them. The first run in the game shows it: the copies of one model must look different, and the last one the coarsest.
