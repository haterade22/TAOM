# RCA: siege lines of the war ledger and the village type pins (#1688, 2026-12-02)

Review of parts 4 and 5 of the siege AI job before their first commit. Tier 1: the Data flow, Engine compatibility, XML and
Tooling lenses, and two blind Gemini runs. Two HIGH findings, both in the code that turns an engine battle into a log line. No
player saw either; the lines exist to measure sieges, so wrong lines would have moved the balance numbers of part 3.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The winner of a battle came from `MapEvent.EventType`. The engine rewrites that type while the battle runs: an assault reads `SiegeOutside` once a relief party joins it (`SiegeAssaultEventComponent.cs:263-268`). The line then said `type=relief` with the winner reversed. Relief parties joined 65 of 143 assaults in the 150-day run quoted in `fief-granting.md`, so this was the common case. | Engine state read by name | The test pinned the rule of `SiegeEvent.OnBeforeSiegeEventEnd`, which also reads the type. The builder quoted that engine line and took it as proof; nobody asked whether the type still described the battle at its end. | The kind and the besiegers' side come from `MapEvent.Component`, which never changes. The test stages each component with each type the engine can give it. |
| F2 | HIGH | A relief battle that the garrison joined reads `SallyOut` (`SiegeOutsideEventComponent.cs:73-80`). When the besiegers won it, the ledger marked the fort as captured, and the end line of a siege that was later lifted said `taken`. | Same | Same. The sibling rule in `FiefSiegeCaptureRules` had the same gap: there the win left a record for a fort that nobody took, which a later fief election could read. | One rule for both: `FiefSiegeCaptureRules.SideThatCapturesOnVictory` returns `None` for every `SiegeOutsideEventComponent`, and the ledger calls it. |
| F3 | MEDIUM | A siege that the engine ends with parties in its camp raises `OnSiegeEventEnded` twice, because the last party that leaves calls `FinalizeSiegeEvent` again. The second line counted as an end with no start. | Event assumed to fire once | The doc traced the path in which the last party leaves by itself, where it fires once. | Only the call with an empty camp writes a line; a test holds both states. |
| F4 | MEDIUM | The analyzer kept one of two equal lines, so two relief battles at one fort on one day counted as one. | De-duplication by value | The rule exists for a reload, which writes lines again; it ran without one. | Lines are dropped only as often as the last load kept them. |
| F5 | MEDIUM | `siege_clock.py --check` had no row in `data_gates.py`, so a change of the food numbers ran no check of the siege length. It also read "no towns" as a pass. | Gate without a trigger | The check was written as a tool and called by hand. | The gate `siege-clock`, and exit 2 when the map has no town or no castle. |

Both Gemini runs found the analyzer's count on the day of a second start, the wrong `clans.xml` path in `siege_clock.py`, a missing
Waterworks factor in its starving test, a spec with only villages that the validator refused, and the test and doc gaps. All are
fixed. They could not find F1 to F3: a packet for an outside model holds no engine code.

Refuted: "a battle line has `kind=na` when the siege ended before the battle event" (Gemini run 2, F4). `MapEvent.FinalizeEventAux`
raises `OnMapEventEnded` before the component ends the siege (`MapEvent.cs:1737-1738`), and a battle that the end of a siege
finalizes has no winner, so it writes no line.

Not applied: moving the source-text tests to a class without `RequiresGame`. The suite runs with the game installed before each
commit.

## Root-cause pattern

F1, F2 and the gap in `FiefSiegeCaptureRules` have one cause, and it is a repeat: `lessons/campaign-mechanics.md` "A map event's
type is not its fight" (#831, 2026-10-20) and `fief-granting.md` "A siege map event changes its type" both say it. The builder
read neither, because the brief for a ledger line named the War Chronicle docs only. The stronger action is code: one rule in one
place, with a test that stages the rewritten types. The trap line in the campaign sheet now loads with the files that read the
type of a map event; the first version of its paths missed most of them (second wave, Standards and Completeness lenses).

FOLLOW-UP #1701: five other readers take the kind of a battle from the rewritten type (special resource pay, war meter momentum,
the Eye of Sauron's hunt, sitting out a battle while enlisted, an army that storms a wall).

## Why each lens missed or found it

Data flow and Engine compatibility both found F1 and F2, from different ends. XML and Tooling had no C# in scope.

## Second wave

Standards, Efficiency, Completeness and Design on the fixed tree, and a Gemini refute pass on F1 to F3 and the fief rule (all four
confirmed, rated MEDIUM, because the ledger lines change no game rule). Found and fixed:

- HIGH: `WarChronicleSiegeBehavior` had no row in `coop-interop.md`, so `CoopGateDocCoverageTests` would have failed. The fix pass
  had run no C# test, because a measurement series kept the PC quiet, and the gate is a C# test.
- MEDIUM: the "Sieges" report had one length figure for all sieges. A siege that is lifted after two days pulls that median down,
  and the siege clock's target is about forts taken after their food ran out. The report has both figures now, `--compare` has the
  siege rows, and the garrison fill is apart for towns and castles.
- MEDIUM: the reader's fields had no test with a real siege in them. One staged siege checks each field and the double end event.
- LOW: `siege_clock.py` let the free garrisons of Blue Craig eat; the map writer verified two of its three kinds of edit.
