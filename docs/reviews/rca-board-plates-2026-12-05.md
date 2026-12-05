# RCA: The Board Is Set squad plate, pre-commit review (#1762, 2026-12-05)

## Summary

The new squad plate of The Board Is Set shows each squad's turn state, soldiers, health cells, a rail of state marks and its effects.
The tier 2 review before its first commit ran lenses 5, 2, 7 and Tooling. No first-wave finding was CRITICAL or HIGH, so no second wave ran; the convergence pass on the fixes found one HIGH (F4).
Three MEDIUM findings repeat the cause of the #1751 band review ([rca-board-band-2026-12-05.md](rca-board-band-2026-12-05.md)): the
plate read values that the rules change when the order is given, before the field plays it. Nothing had been committed or shipped.
Each fix has a test that fails on the old code, and a new gate test (`BoardShownReadGateTests`) fails on a live read in the plate.
No outside review ran: the maintainer stopped Codex and Grok for the board UI work, and Gemini wrote the code.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | MEDIUM | The new stagger hatch read live `piece.Staggered`. `BoardMatch.Fights.cs` `Stagger` sets it when a die roll at the order says so, and the field shows `SquadStaggered` after the strike, so the hatch gave the roll away at the click. The stun chip and the effect stacks above the plate (`EffectsOf`) had the same fault before this change. | A panel that reads the rules, not the shown state | The build packet named hit points, figures, nerve, life and shield lost as shown values, and called guard, watch and call spent "orders, not rolled results". It did not name the stagger. The test set `Staggered` on the live piece and asserted the hatch, so it locked the leak in. | `BoardShown` keeps the stagger and the effect stacks, set by `SquadStaggered` and `EffectGained`; the plate and the card's marks read them. Tests: `BoardShownTests.Show_StaggerAndEffect_ChangeTheShownSquadOnlyWhenTheirEventsAreShown`, `BoardHudVMTests.Refresh_LiveStaggerGuardAndEffect_DoNotReachPlateWhileTheFieldIsBusy`. |
| F2 | MEDIUM | The guard and watch marks read live `piece.Guarding` and `piece.Watching`. A rolled stagger and a volley that reaches `VolleyHits` clear both at the order (`BoardMatch.Fights.cs` `Stagger`, `ApplyAttackCall`), so the enemy's guard mark vanished at the click and told the player the volley had hit enough. | Same as F1 | The packet's rule "orders, not rolled results" was true of setting a guard and false of clearing it: a rolled result clears it. | `BoardShown` sets the guard on `SquadGuarded` and clears guard and watch on `SquadStaggered`, `SquadPinned`, the side's `TurnBegan`, and a watch `StrikeRolled` (the watch only). Test: `Show_PinAndWatchStrike_ClearGuardAndWatchOnlyWhenShown`. |
| F3 | MEDIUM | The turn state (ready, steady, done) read live `match.ActiveSide`, `match.IsOver` and `match.CanAct`. The old plate hid the turn state during playback (`IsPlayersTurn` includes `!IsBusy`); the new one dropped that. So the blow that ends the match greyed every plate at the click, a walker that a watch strike will kill went grey before the strike, and at End turn the enemy lit up before `TurnBegan` played. | Same as F1 | The packet asked for "done" on both sides and did not say from which state the side to move comes. The tests built idle matches, where live and shown values agree. | `BoardShown` keeps the side to move (`TurnBegan`) and the end (`MatchEnded`); the plate asks the rules only whether the squad has actions left (`BoardMatch.HasActionsLeft`) and asks `BoardShown` whether it is on the board. Tests: `Show_TurnAndEnd_FollowTheShownEventsNotTheLiveMatch`, `Refresh_EndTurnAndUnshownFall_KeepTheTurnStateUntilShown`. |
| F4 | HIGH | The F3 fix still asked the rules whether the squad has actions left (`BoardMatch.HasActionsLeft`). A skirmish attack sets `Done` at the order and gives skirmish steps only when the attacker survives the strike-backs (`BoardMatch.Fights.cs`, `RoleCall.Skirmish`), so a rider that the strike-backs will kill went grey at the click and one that will live stayed lit. | Same as F1 | The F3 fix moved the inputs that the finding named (side, end, life) and left the one it did not name. Found by the convergence pass, which traced every input of `canAct`. | `BoardShown.HasActionsLeftOf` keeps the value from the last `Settle`, and `TurnBegan` sets it for the side that starts; `BoardPlateVM.Read` no longer takes the match. Test: `Refresh_ActionsSpentByAnUnshownOrder_KeepTheSquadReadyUntilTheFieldIsIdle`. |

Some changes reach the rules with no event: a stagger that ends at the end of its side's turn, an effect that runs out at the end of a
round, and the watch flag of a new guard. `BoardShown.Settle` copies them from the rules whenever the field is idle, when every event
has been shown. Test: `Settle_AfterResetsWithNoEvent_TakesTheLiveFlags`.

## The pattern

The band review named the rule; this build broke it again for the values the packet did not list. A list of "the values a strike can
change" is never complete in a packet: a value that an order sets can be cleared by a die. The check that holds is a gate on the
panel's source: `BoardShownReadGateTests.PlaybackPanels_ReadNoLiveValueThatBoardShownKeeps` fails when the plate or a band side reads
a live value that `BoardShown` keeps.

## Why each agent missed these

- **The builder (Gemini) and its packet:** the packet listed the shown values by name and called guard and watch orders. The builder
  followed the list.
- **Lens 5 (Data flow):** it found all three by tracing every plate value to the rules line that writes it.
- **Lens 7 (XML):** it found F1 from the binding of the hatch.
- **Lens 2 (Engine), Tooling:** the timing of the playback is outside their rules.
- **The orchestrator's fix (F4):** it repeated the band's F2 move, fixing the named inputs of one expression and not all of them. The gate now catches `match.CanAct`, `match.ActiveSide` and `match.IsOver` in the plate.

## Left for later

- FOLLOW-UP #1758: the band's middle plate and `BoardBandReading` still read the live side and end. `BoardShown.ActiveSide` and
  `IsOver` now exist for them; when they move, add both files to the gate's list.
- FOLLOW-UP #1758: `BoardSelection` lets go of the chosen squad on the live `CanAct`, so a skirmisher that the strike-backs will kill loses its collar at the click. It should read `BoardShown` like the plate.
- FOLLOW-UP #1758: the Details card's stats (defence after a broken shield, armour after sunder, move after slow, actions left, strike-backs after a pin) and its own effect rows (`BoardCardVM.EffectsOf`) still read live stacks. The Details build (section 6)
  replaces that card.

## Feedback memories to codify

None: the gate and the lessons entry hold the rule in the repo.
