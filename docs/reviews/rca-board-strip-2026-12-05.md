# RCA: The Board Is Set bottom strip, pre-commit review (#1768, 2026-12-05)

## Summary

The bottom strip of The Board Is Set became two flank folios (the player's squad bottom left with an orders drawer, the enemy's bottom
right), an open middle slot and a turn panel with a crimson End turn. The tier 2 review before its first commit ran lenses 5, 2, 7 and
Tooling. Two findings were HIGH: the turn panel read the side to move from the rules (F2), and the in-game check bound to builds
without the strip (F1). Nothing had been committed or shipped. Each fix has a test that fails on the old code. No outside review ran:
the maintainer stopped Codex and Grok for the board UI work, and Gemini wrote the code.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | `tools/ingame_checks/1768.toml` took the trunk commit before the work as `fixed_in`. It judges the `[Check] id=taom.board-is-set.match` line that every board build since #1721 writes, so any trunk build after 015a53a0c bound to #1768 and a clean match read PASS with no strip in it. The band (1751) and plate (1762) manifests had the same window. | Tooling | The lesson "use the trunk commit before the work as `fixed_in`" holds only for a check whose line the work adds; the three board manifests reuse an older line | `fixed_in` of 1751 and 1762 now names the band and plate commits; 1768 names the strip commit, in a commit after it. `BoardManifestBindingTests.test_fixed_in_is_the_commit_that_brought_the_feature` fails when a board manifest's `fixed_in` does not touch its feature's view model. Lesson amended in `lessons/build-tooling-workflow.md` |
| F2 | HIGH | `BoardHudVM.Refresh` set the turn panel, the drawer, the ribbon and the hint from live `match.ActiveSide`, before it read the field's events. At the End turn click the rules turn the side only when the round end leaves the match going (`BoardMatch.Rounds.cs` `EndTurn`), so the panel showed "Enemy's turn", or stayed on "Your turn", before the field had played the round end: the end of the match showed early. | Data flow | The read gate listed the plate, the band side and the folio, not the HUD view model that holds the turn panel | `own` and `IsEnemyTurn` read `BoardShown.ActiveSide` and `IsOver` after `Settle`; `BoardHudVM.cs` is in `BoardShownReadGateTests`. Test `Refresh_TurnEndedButNotShown_KeepsTheOwnTurnUntilTheFieldShowsIt` |
| F3 | MEDIUM | The Details cards kept `MarginBottom="190"` from the old middle strip and covered the top 52 px of the own folio (228 px with its drawer, from 14 px) and 34 px of the enemy folio. | XML layout | The builder flagged it as UNVERIFIED; no test pinned the cards against the folio height | Cards at 250; `TheDetailsCards_SitAboveTheOwnFolioAndItsDrawer` ties the margin to `BoardFolioVM.FullHeight` |
| F4 | LOW | The horns and the "0 left" tag read live `match.CallsOf`, which drops at the click and refills at the AI's End turn click. | Data flow | Same as F2 | `BoardShown.CallsOf`; `CallsOf` is in the gate's pattern. Test `CallsLeft_DropWhenTheCallIsShownAndRefillWhenTheTurnIsShown` |
| F5 | LOW | `BoardHudText.Calls` and its key `TAOM_BIS_Call_Left` lost their last caller. | Dead code | The orphan-row check counts a C# literal as a reader | Method and the 13 rows removed |
| F6 | LOW | `BoardMatch.StepsLeft` gained `Math.Max(0, ...)` with no test; a rider slowed after a full walk would read "-2/4 st". | Test gap | | `StepsLeft_ASlowAfterAWalk_IsZeroNotBelow` |
| F7 | LOW | The two "End turn" labels, in ListPanels under their buttons, never took the button's Hovered or Disabled style. | Engine | A widget passes its state to its children only with `UpdateChildrenStates` (`Widget.SetState`) | `UpdateChildrenStates="true"` on both ListPanels. The key badges sit under plain widgets and their brush has no Disabled style, so they stay bright on a disabled End turn; cosmetic, left as is |

Not applied, with the reason:

- **Clicks through the panels** (lens 2, MEDIUM): every panel body has `DoNotAcceptEvents`, so a click on a folio, the ribbon, the
  turn panel or a disabled button reaches `BoardSelection.Click` for the hex under it. The fix (panel bodies take the mouse) changes the
  rule that `EveryButton_IsTheOnlyThingThatTakesTheMouse` pins, which keeps the wheel and the right button for the camera. A gate
  changes only with the maintainer's word: FOLLOW-UP #1758.
- **The Details cards read live values** (lens 5 F2): older code, already on #1758.
- **Steps and pips right after a round end** (lens 5 F4): an effect that runs out raises no event, so `TurnBegan` uses the stacks from
  before; `Settle` corrects it once the field is idle, as the feature doc says.
- **Two short keys beside long ones** (`TAOM_BIS_Strip_EnemyTurn`, `TAOM_BIS_Strip_CallSpent`) and the "st" abbreviation: the turn
  panel and the folio head are narrow; the look in long languages is owed in game.

## The pattern

The plates RCA named the rule (a panel reads `BoardShown`) and its gate. The gate listed files, and the turn panel lived in a file the
list did not hold. Every file that sets a value a player sees during playback belongs in `BoardShownReadGateTests.Panels`. The gate matches reads through variables named `piece` and `match` only; a read
through another name (`_selection.Squad`, `ownPiece`) passes it, so a reviewer still reads those.

## Why each agent missed these

- **The builder (Gemini):** the packet named the folio and the turn panel's looks, not where `own` comes from; the line was older.
- **Lens 5 (Data flow):** found F2, F4, F6 by tracing each value to the rules line that writes it.
- **Lens 7 (XML), lens 2 (Engine):** found F3, F5 and F7, and the click-through.
- **Tooling:** found F1 by binding a real trunk log to the new manifest.
