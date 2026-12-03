# RCA: the map tour would have measured the wrong view (#1709, 2026-12-03)

Review before the first commit: two Claude lenses with the engine source and one blind outside run. Both lenses found the same HIGH on their own.
The tool had never run, so no number came from it and no player saw anything.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The tour set the zoom and the tilt, and then the camera flew to the place for seconds. The flight is a straight line through hills, and while the ground is in the way the engine raises the tilt and the zoom target (`MapCameraView` 516 and 546) and never takes them back. By simulation over the live terrain 7 or 8 of 10 stops at height 15 arrive at 80 to 89 degrees and not at 26.5, or the tour ends with `camera_not_still`. The result changes with the frame rate. | A value set before its last writer | The engine lines were read for the moment of the call. The frames between the call and the arrival have other writers. The test fake always arrived right. | The camera jumps (input off puts it on its target in the next frame), and the zoom comes after. Each half line has the tilt. The test fake can arrive tilted. |
| F2 | MEDIUM | Nothing looked at the pose on arrival: the check accepted any tilt. | A measuring tool that cannot see that it measures the wrong thing | The check tested the place and the distance only. | The machine compares the tilt with the one that belongs to the distance, and the log names a view that the ground raised. |
| F3 | MEDIUM | The runner counted lines and read none: eight equal lines, models that came back, or one frame for a window passed. | A judge that counts | The test data were eight equal lines. | The judge wants the plan's exact set of halves, hidden models above 0, none shown again, at least 5 frames for each second of a window, no logged failure, one end line. Each has a negative test. |
| F4 | MEDIUM | In co-op and while another window holds the time, the tour measured a moving map. | One shared lock | The lock was taken and never read again. | The tour refuses outside single player and ends with `time_released` when the lock or the stop is gone. |

## Root-cause pattern

F1 is the cause of #1676's level probe again, on the same day: a value was set, and the code trusted that it stays until it is used. Between a set
and a use that are some frames apart, every writer of that value counts. The lesson is in `docs/reviews/lessons/build-tooling-workflow.md`,
"A probe fixes what it does not measure, and reads a value after its last writer"; this file is its second case.
