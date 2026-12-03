# RCA: role effects slice 2, morale (deep review, 2026-12-02)

## Top line

Slice 2 of the role effects (#1690) lets the missiles of archers (`suppress`) and the blows of orcs
(`demoralize`) drain morale. `/deep-review` at tier 1 ran three lenses on the uncommitted change (2 Engine,
5 Data flow, 7 XML) and two outside runs (Gemini). One finding was HIGH: a Python test that reads the
edited role table failed, and the author sent the change to review before that suite had run. The full suite of
`/verify`, run beside the review, showed the same single failure. No commit hook runs either one. Every finding
named here was corrected in the same session, before any commit.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | `test_sun_and_shadow_in_the_repo_exempts_the_uruk_breeds` (`tools/tests/test_troop_roles.py`) asserted that the Uruk breeds have no row under `races`. Slice 2 gives them one for `demoralize`, so the Python suite was red. | Verification scope, with a test that asserts an absence in place of its rule | Before the review the author ran the C# tests of the role table and `python tools/data_gates.py`, whose `troop-roles` gate runs `troop_roles.py --check`. That check has no rule about the content of a race row. No gate ran the three Python test modules that read the shipped table. The test itself stood for "no Uruk fears the sun" and asked "no Uruk has a row", which was the same thing until the rows had a second use. | The assertion names its rule now: no `conditional` in such a row. `tools/data_gates.py` has a `troop-roles-tests` row that runs `test_troop_roles`, `test_troop_duel` and `test_bane_reach` when a role table, `troop_roles.py` or a troop file changes (about 8 seconds), with a selection test. Lessons entry in testing-qa.md. |

Corrected without a row, all MEDIUM or LOW:

- The design said that a Custom Battle makes the drain "up to four times" as strong, and accepted it. TAOM's
  troops reach tier 10, so it was up to six times, and a battle test there could not speak for a campaign.
  `TroopRoleService.RankFactor` applies the campaign soldier's rule where the engine's model divided by nothing. This holds for the drain and not for the rout (see the second wave).
- The four warg archers of Gundabad are beast riders by their mounts and had no `suppress` row. #1671 had met
  the same gap with their reload. They carry the archers' row as an override.
- A man who had already panicked went into the morale table and into `victims=` at his next hit, and left it a
  second later. The drain refuses him now; his wounds still bleed.
- The role's fear resistance was applied after the limit "no more than the morale he has". It comes before that
  limit now, as in the Dread Aura. The difference at the shipped numbers is at most 0.22 morale.
- Text: the hero's divisor, when the engine gives morale back, which missions have its morale interaction, two
  counts of the `overrides` block, the number of check lines, and an option hint that promised the effect for
  every arrow.

## Why each lens missed or found these

F1 came from the XML lens, which ran the Python tests of the files it read. The Engine lens found the four wrong
sentences about the engine's morale rules. The XML lens and the second outside run both found the warg archers.
The outside runs found the panicked man and the order of the factors.

## Refuted in cross-examination

- "A missile that a shield stops raises no `OnScoreHit`, so the shield half never fires" (Data flow lens). The
  Engine lens said the opposite. The native code settles it: `TaleWorlds.Native.dll` v1.5.7 sets
  `AttackBlockedWithShield` for collision type 3 (0x652BE0), and the missile path (0x651B40) then calls the
  managed `Mission.OnAgentHitBlocked` (0x5F62E0), which raises `OnScoreHit` with `isBlocked`. The addresses are
  in [role-effects.md](../features/role-effects.md). The game run must still show `shields=` above 0.
- Seven outside claims: a weaker hit that lists an unlisted man again (it resumes the stack he still holds), a
  zero guard in `MoraleShock.LossOf` (a zero comes out as a zero: `FearDrainMath.Compute` answers 0 for a drain
  that is not above 0), a unit test of one line of wiring (the source
  pin holds more, and the test would fail on the stub DLLs of the PR checks), a health test on a shield hit, the
  order of several hits in one frame, the duel calculator's copy of the row (nothing reads it), and three more
  test rows (each repeats a covered path).

## The second wave

F1 was HIGH, so six lenses (1 Standards, 3 Efficiency, 4 Completeness, 5 Data flow on the fixes, 6 Design and
Tooling) read the corrected change, and two refuters tested their 25 findings. Twenty-one stood, 4 MEDIUM and 17
LOW, and none asks for a change in the game's code. Several lenses found the same three faults:

- The first text of `RankFactor` said that a test in a Custom Battle speaks for a campaign. The drain is equal, and
  the rout is not, because the engine's own loss for a death beside a man is not divided by rank in a Custom Battle.
  The author checked the new factor and not the number that the owed test counts.
- The new gate ran one of the three test modules that read the shipped table, and only for the tables and not for a
  troop file. One reviewer changed the bleed to step 2 on a copy: the gate passed and `test_troop_duel` failed.
- The doc named The Long Defeat as the one mode with a one-sided drain. The campaign's story missions hold their
  attackers in the same way, and their waves have role rows. Both runs stand in the issue's manifest now.

Refuted: a replacement for the design text of slice 5 (wrong for heroes), two more entries in the cost table, names
of functions derived from the code so that the race `berserker` could have a row, and a gate row for the C# tests
that `/verify` runs already.

## Accepted

- `missiles=` and `shields=` count what the inbox took, before the main thread refuses a horse, a friend or the
  player. The comments say so now. To count after the refusal needs a seventh argument and two more counters for
  a diagnostic number.
- A mix of arrows and blows on one man in one frame can end up to one `demoralize` step lower or higher by the
  order of the hits. The rule "a weaker source leaves a stronger stack alone" has that effect between frames too.
