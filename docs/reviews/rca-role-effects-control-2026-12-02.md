# RCA: role effects, the control of the large battle (deep review, 2026-12-02)

## Top line

The cost of the role effects (#1690) is judged by an A/B: the same battle with the effects and without. The
documents named the option `Enable Role Effects`, set to off, as a control. A trial run reads that option as on, so this "control" would have
measured the same thing twice. The first series of nine battles had a second fault: its "off" side had every effect row out of the data and
kept the `careers` block, and that block alone holds the gate of the effects open. The review of the trial step `roles_full` found the text
before anyone used it. The first series was thrown away as a verdict on the cost, and ten battles with a proved control replaced it.

`/deep-review` at tier 1 read the slow on mounts (lenses 5 Data flow, 2 Engine and 7 XML, two Gemini runs) and the step (Tooling and Data flow,
one Gemini run). The one HIGH is F1. Every confirmed finding was corrected before the commits `d0f130bd7` and `96e6657eb`.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | `docs/features/troop-roles.md` and the help text of `tools/run_command_trial.py` offered "Enable Role Effects off" as a control of `roles_full`. `TroopRoleSettingsProvider.RoleEffectsEnabled` answers `!TrialOff && (TrialOn || ...)`: in a trial the option has no say. | A control that was named and never run. Repeat of "An A/B instrument is wired and tested in the OFF arm first" (`testing-qa.md`) | The author took the control of a player's game (the option) for the control of a trial. Nothing in the step's result line said which side a run was. | The line of `roles_thousand` and `roles_full` carries `effects=on` or `effects=off` with `effect_hits=` and `effects_total_ms=` (`ThousandTrialRules.Facts`). `TheLine_SaysWhetherTheEffectsWereOn_SoAControlThatWasNoneIsSeen` and a test on the tool's help text hold it. |
| F2 | MEDIUM (own miss) | The "off" side of the first series (17:27 to about 18:12) took out the effect rows and left `careers` in. `TroopRoleResolver.HasAnyEffect` is true on that block alone, so each hit still went through the gate and into the inbox's tests. The logs said so: `effects result=skip reason=no-hits`, where a closed gate says `reason=effects-off`. | The same: the side was set and not read back | The runner checked that the deployed file was the variant. It did not check what the game made of it. | The runner of the second series reads each log and stops when the line is not the one its side must write. The doc names both parts of the control and the line that proves it. |
| F3 | MEDIUM (own miss) | Builds of the same session and map scans of another ran beside the first series. `perf-method.md` section 2 forbids it. | Procedure known and not followed | The game's slot was shared by message. The machine was not. | A file (`HOLD`) kept this session's own suites off, the four other sessions were asked to keep still, and the series started when no test host ran. |

Corrected without a row, all MEDIUM or LOW:

- A horse that was slowed before the player took it stayed slow under him. The engine builds a mount's stats again when its rider changes, so
  the mount's branch of `TroopRoleHooks.ApplyStats` asks who rides it now.
- A hit on an animal that nobody rides was posted to the inbox, where nothing could come of it.
- The troop page promised the slow without its two cases. It now says that it shows when riders pass through or ride away.
- The rows of the two stat models in `gamemodel-registry.md` did not name the slow, and two numbers in the in-game checks were those of a culture with no tier.

## What the two series show

| Median of the battles | First series, 1,001 soldiers | Second series, 1,851 soldiers |
|---|---|---|
| Battles off / on | 4 / 5 | 5 / 5 |
| Control | gate open (`no-hits`) | gate closed (`effects-off`) |
| Other programs beside it | builds, map scans | a file search during the first minutes of the first battle |
| Frames over 33 ms, off / on | 3 / 18 | 2 / 3 |

The 18 slow frames of the first series looked like a cost of the effects. They did not come back in a battle with twice the hits and a quiet
machine. An unclean series can accuse a feature as well as clear it.

## Why the lenses found or missed these

The Tooling lens and the Data flow lens both opened `TroopRoleSettingsProvider` to see what the documented control does, and both found F1.
Gemini found it too, as MEDIUM. F2 was found by the same question, asked of the series that had already run: which line does each side write?
No lens had read the first series, because its record was not part of the change.

## Feedback to codify

The lesson "Prove a control off by the line it writes" in `testing-qa.md`, and one sentence in `perf-method.md` section 4.
