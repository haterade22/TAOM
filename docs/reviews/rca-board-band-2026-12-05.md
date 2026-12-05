# RCA: The Board Is Set top band, pre-commit review (#1751, 2026-12-05)

## Summary

The top band of The Board Is Set shows each side's points, its army worth against the break line, and the hold of each standing
stone. The tier 2 review before its first commit ran lenses 5, 2, 3, 7 and Tooling; the confirmed HIGH below started a second wave
(lenses 1, 4, 6) and a re-review of the fix by lens 5. One HIGH and one MEDIUM have the same cause: the band read the rules' live
values, which hold the end of an attack before the field shows it. Nothing had been committed or shipped. Each fix has a test that
fails on the old code. No outside review ran: the maintainer stopped Codex and Grok for the board UI work, and Gemini built most of
the code, so the Gemini cross-exam of the HIGH was not run.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | `BoardBandReading.Of(match)` summed worth from live `Piece.Hp` and held stones from live `Piece.OnBoard`. The rules settle a strike when the order is given (`BoardMatch.Fights.cs`), and the field plays it over the next seconds. So the worth bar and the stones changed when the player clicked, before the first blow: the band gave the result away, which `BoardShown` exists to prevent for the plates and the cards. | A panel that reads the rules, not the shown state | The build packet named the domain readers (`Worth`, `HolderOf`) as the band's source and never named `BoardShown`. The band was a new panel; the rule "no result before the blow" lived in the feature doc and in `BoardShown`'s summary, not in a test that a new panel meets. The tests built a match and read the band with no playback, where live and shown values agree. | `BoardMatch.Worth(side, onBoard, hpOf)` and `HoldOf(stone, onBoard, hexOf)` take readers; the rules pass the live ones, `BoardBandReading.Of(match, shown)` passes `BoardShown`'s. `BoardHudVM.Refresh` reads the band after `ReadEvents`. Tests: `BoardBandReadingTests.Of_WoundAndFallNotYetShown_KeepsWorthAndStonesAsShown`, `BoardHudVMTests.Refresh_WoundedArmy_ScalesWorthFillWidthAndLightsNearBreakPlate` (25 % only after the `EffectHurt` is shown). |
| F2 | MEDIUM | After the F1 fix, the stone holds still read live `Piece.Hex`. A shove moves the target when the order resolves (`BoardMatch.Fights.cs:78`, only when `hits > 0`, so the push is a rolled result), and a walk moves the squad before the field walks it (`BoardMatch.cs:304`). The band's stone changed early. | Same as F1 | The F1 fix replaced the two readers the finding named (hit points, life) and did not list every live value the hold reads. The re-review by lens 5 found it by tracing each input of `HoldOf`. | `BoardShown` keeps a shown hex, set by `Begin`, `SquadMoved` and `SquadPushed`; `HoldOf` takes it as a third reader. Tests: `Of_ShoveOffStoneNotYetShown_KeepsHoldUntilPushIsShown`, `Of_MoveOntoStoneNotYetShown_HoldsStoneOnlyWhenWalkIsShown`. |

## The pattern

Both findings are one move: a new panel took the number the rules keep, and the rules keep the result of an order before the field
has played it. The fix for one input left a second input on the live path. The question that finds this class: for each value a panel
shows during playback, which event of the field makes it change, and does the panel read that event or the rules?

## Why each agent missed these

- **The builder (Gemini) and its packet:** the packet gave the domain methods as the source and the shown state was not in it.
- **Lens 5 (Data flow), first wave:** it found F1. Its finding named the hit points and the life, and the fix followed the finding.
- **Lens 2 (Engine), lens 3 (Runtime cost), lens 7 (XML), Tooling:** the timing of the playback is outside their rules.
- **Lens 5 re-review:** it traced every input of `HoldOf` and found F2.

## Left for later

- FOLLOW-UP #1758: the band's points, round and end still read live values (about a second early at the end of a turn), the turn text
  reads the live side, and the field's stone tiles (`BoardPainter.Paint`) read live values, so the ground still shows a fall or a shove
  before the blow lands.

## Feedback memories to codify

None beyond the lessons entry: the rule belongs in the repo, where a new panel's author reads it.
