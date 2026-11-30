# RCA: War of the Ring minimum war length review (#1665, 2026-11-29)

## Top-line

The minimum war length gate (`MomentumVictoryService.CheckAndApplyVictory`, default 168 days of Full War
before either side can win) went to a tier 1 review, because the fix for G2 below adds a save key
(`warStartDay`). Lenses 5 (data flow) and 2 (engine compatibility) ran, with two Gemini 4 Neon runs merged
into findings G1 to G8. A `deep-reviewer` cross-examined each outside finding: it confirmed G1, G2, G4, G5,
G6 and G8 at LOW and refuted G3 and G7. No finding reached a player: the change was never committed. G2 needs
this file because it repeats a recorded cause, C04 of
[rca-war-chronicle-events-2026-10-14.md](rca-war-chronicle-events-2026-10-14.md).

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| G2 | LOW | The gate counted from `GetEffectivePhaseDay(WarPhase.FullWar)`, the configured Full War day. A war switched on late (day 212 or later on defaults), a lowered phase day or Test Mode on an old save starts the Full War after that day, so the war could end on its first day. | Repeat: configured phase day used as the phase start | `IWarOfTheRingService.GetEffectivePhaseDay` says in its doc comment that it "is not the day the phase was entered" and names `ChronicleService.PhaseDay` as the pattern. The author read the signature through the call site, not the doc comment. | `MomentumWarState.WarStartDay` (saved as `warStartDay`, noted on the first victory check after the war starts); the earliest day is the later of the configured day and the start day less one, plus the minimum. An old save restores 0, so the configured day decides. Tests in `MomentumVictoryServiceTests` and `MomentumStateStoreTests`. Lesson in `gamemodels-services.md`. |
| G1 | LOW | `WarOfTheRingMomentumKingdomDestroyedTests` passed day 0 into the new gate, so its "the war stays open" asserts passed whatever the elimination logic did. | Vacuous test | The suite stayed green after the new gate, and nobody asked which line made each assert pass. | The test's adapter returns day 1000, past the earliest day. |
| G4 | LOW | `MomentumSettingsProvider.MinimumWarDaysForVictory` had no test of its JSON fallback or MCM clamp. | Test scope | The provider has no test file; the clamp looked too small to need one. | New `MomentumSettingsProviderTests`. |
| G5 | LOW | The two new MCM keys were not in `translation-backlog.md`. | Missing record | `/localize` names the backlog issue, not the in-repo backlog file. | #1665 section in the backlog. |
| G6 | LOW | The gate wrote no `IOutcomeLog` `[Check]` line, and no `tools/ingame_checks/1665.toml` existed. | Missing in-game check | The feature doc's in-game steps were written, and the machine check was not. | `MinWarDaysCheckId` with `stage=held` and `stage=allowed` lines, and the manifest. |
| G8 | LOW | Infinity passed the day gate, and `int` addition came before widening to `double`. | Numeric edge | The NaN case was tested, the other non-finite values were not. | The first fix made the gate a positive `>=` on `double`, which still let +Infinity through (re-review R1). Now a day that is not finite returns no outcome and writes no check line; `CheckAndApplyVictory_DayNotFinite_NoneAndNoCheckLine`. No caller passes such a day: the adapter returns NaN only with no campaign. |
| G3 | REFUTED | The behavior's forwarding of the elapsed day had no unit test. | | | A thin entry point needs no unit test of its own (AGENTS.md "TDD"); the RequiresGame test drives the path. |
| G7 | REFUTED | MCM allows 0 to 840 and JSON 0 to 3650. | | | The provider clamps both to `MaxMinimumWarDays`; the MCM range is the slider's reach only. |

## Fix-loop re-review

The fixes above changed save data, so the fix went to a re-review: lens 5 and one Gemini run on the whole
change against HEAD. A `deep-reviewer` cross-examined the Gemini items that lens 5 had not found; it confirmed
all of them at LOW.

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| R1 | LOW | +Infinity passed the gate and NaN wrote a false "held" check line (Gemini F1). | Incomplete fix | The G8 fix was checked against NaN only. | See G8. |
| R2 | LOW | `OnSessionLaunched` sweeps enrollment, and the sweep can start the war with no victory check after it. A save before the next daily tick held `warStarted=1` and no `warStartDay`, so the load treated it as an old save, the case G2 exists for (lens 5, Gemini F2). | Second producer | The fix noted the day in the victory check and did not ask which other paths call `MarkWarStarted`. | `IMomentumVictoryService.NoteWarStart`, called after a sweep that changed the state at session launch; `NoteWarStart_*` tests. |
| R3 | LOW | The manifest's `fixed_in` (d26a2aafb) was not an ancestor of the branch (lens 5, Gemini F3). | Stale base | The base moved after the worktree was made. | The branch is rebased onto d26a2aafb before the commit. |
| R4 | LOW | The provider tests never read the MCM branch, and said MCM cannot load in a unit test (Gemini F4). | Test scope | `CountingMcm` was not known to the author. | `MinimumWarDaysForVictory_Mcm_WinsOverTheJsonAndIsClamped` through `CountingMcm`. |
| R5 | LOW | The start day and the gate used fractional days, so the win could come one day late (Gemini F5). | Precedent copied in part | The `- 1` rule came from `ChronicleService.PhaseDay`, its `Math.Floor` did not. | Whole days at the note and at the gate; `CheckAndApplyVictory_StartNotedLateInTheDay_CountsWholeDays`. |
| R6 | LOW | The manifest has no fail branch, and its day patterns took any text (Gemini F6). | In-game check | | Day patterns take digits only. NOT APPLIED for the fail branch: the code writes no line for a win that ends the war early, so a log cannot show one; the `[[human]]` items cover it. |
| R7 | LOW | The old-save test asserted only the win (lens 5, Gemini F7). | Weak oracle | | It asserts no win half a day before. |
| R8 | LOW | The interface's doc comment gave the old rule (Gemini F8). | Comment rot | | Rewritten. |
| R9 | LOW | No test asserted that `warStartDay` survives the co-op `ApplyWarState` (lens 5). | Test scope | | Assert added to `ApplyWarState_ReplacesTheWarState_KeepsLocalPlayerEvents`. |

## Why each agent missed these

- **Lens 5 (data flow)** traced the day from the adapter to the gate and the settings to the clamp. Its brief
  named the configured Full War day as the anchor, so it checked that value's sources and not whether a
  configured day is the start day. The brief stated the author's reading as a premise.
- **Lens 2 (engine compatibility)** checked `CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow` and the
  behavior's events. Phase timing is TAOM code, outside its rules.
- **Gemini** found G2 in both runs from the interface's doc comment.

## Repeat offender

C04 (2026-10-14) fixed the same cause in the War Chronicle, and `FireAndTributeService.Spawn` anchors the same
way. The fix then went into the doc comment of `GetEffectivePhaseDay`, where only a reader of that file sees
it. The lessons entry below makes it a rule for every reader of a phase day.
