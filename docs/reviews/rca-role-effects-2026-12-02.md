# RCA: role effects slice 1 (deep review, 2026-12-02)

## Top line

Slice 1 of the role effects (#1690) adds a bleed, dented armour and a stun to the troop roles.
`/deep-review` at tier 1 ran four lenses on the uncommitted change (5 Data flow, 2 Engine, 7 XML, Tooling)
and two outside runs (Gemini). No finding was CRITICAL or HIGH after cross-examination. This file exists
because one MEDIUM finding repeats a cause that the lessons already record. Every finding named here was
corrected in the same session, before any commit. The half of F1 that the poison of #1652 already had is on
trunk since that work.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | MEDIUM | The hit callback posts bleeds and dents in `Stealth` mode too. The main thread took them only in `MissionMode.Battle`. A hideout assault is fought in `Stealth` to its end (a sneak-in until its main camp fight), so there the stun worked, nobody bled, and the inbox kept agents until the mission's end. The poison of #1652 had the same gap. | A queue whose drain sits behind a gate that its producer does not share. Repeat of "A latch that stops a queue's drain must also stop its producers" (state-lifecycle-save.md, #607). | The new runner was put beside the poison, in a method that already sat behind the mode test. The test there belongs to the morale rules. Nobody asked which modes the hit callback runs in. The recorded lesson names a latch, a toggle and a window, and the author read it as a rule on fault latches. | `TeamBattleTicker.TickHits` runs on every live frame, outside the mode test. `TheWaitingHits_AreTakenOnEveryLiveFrame_WhateverTheMissionsMode` pins it. The lesson has an addendum that names a mode test, and `traps/mission.md` has a row. |
| F2 | MEDIUM | The stun asked the stat model for the victim's knockdown resistance and took the race's share to be in it. No stat model reads `raceModifiers.knockdownResistanceMultiplier`, so a dwarf (2.5), Sauron (3) and a troll (4) had none of it. | A number whose owner the author inferred from its name | The design note said "with every share that a race, an ability, a role or a leader adds". The author read the overrides of `GetKnockDownResistance` for the role, the ability and the leader, and not for the race. `combat-mechanics.md` has a line that says it: extending the multiplier to the stat model is work not done. | `TroopRoleRuntime.RaceKnockDownFactorOf`, set from `IRaceCombatModifiersResolver`, a hook test and a wiring test. Lessons entry in gamemodels-services.md. |

Smaller findings corrected without a row:

- `SunderArmor` tested `Live` and not `EffectsLive`, and counted a blow on a bare body part as a blow that met
  less armour. It now counts only when the armour went down, as `PierceArmor` does.
- A stun roll was drawn on a blow that kills.
- A hit in the frame in which a man's bleed ended threw away his last unpaid second. The payments run before
  the drain now. A man who left the list for a moment bleeds again at his next hit.
- The player's own agent could bleed while the AI drove him. The poison had the same gap.
- The troop page promised a stun to the 133 shock troops who carry no mace. Two older lines promised poisoned
  missiles to troops who do not shoot, and a missile ward to troops with no shield.
- The duel calculator gave the fit tool the damage of a blow that met no dent.
- The manifest did not name the feature's own stand-down line as a fail.
- Text: who is hit by what, where an effect row may stand, the range of `stun.chance`, the cost table.

## Why each lens missed or found these

F1 came from the Data flow lens, the Engine lens and both outside runs. F2 came from the Engine lens and the
second outside run. The XML and Tooling lenses read files that hold neither. The author's own gates (the full
suites, the data gates, the lint) test no mission mode, and the unit tests of the stun used a fake resistance.

## Refuted in cross-examination

Five outside claims fell, each on a line of the engine or a scan of the data: a health limit of zero in
`StunLands`, a negative armour in `SunderArmor`, the stand-down flag that `Post` reads outside its lock (no
second writer was shown, and the effect would be one extra count), a dent from a blow that does no damage in
the duel calculator (none in 514,836 priced blows), and a `sunder` row without a cap (the game refuses it).

## Accepted

- A won stun roll asks the engine's stat model on the thread of the blow, which perf-method.md section 8,
  gate 5, forbids as written. The engine asks the same model at the same place of the same blow. The gate's
  text is unchanged; role-effects.md "Performance" records the deviation and the maintainer is told.
- In co-op, a blow that TAOM wrote on another peer can leave a dent on the peer that owns the victim, because
  the mark of such a blow is a flag of the peer that wrote it.
- A further hit's step counts for the whole running second, at most 1 to 1.5 health at the shipped numbers.

## The review of the fixes

Three lenses then read only the difference that the fixes made, with one refute pass for each of their twelve
findings. Eleven stood, all LOW, and none of them was a defect in what the fixes do. Corrected: the poison's
half of the player's agent, the calculator's mean blow (the first version put the foot charge's blow into the
number of the men who dent and of nobody else), an allocation test whose later runs met only men at one health,
the two older page lines, and the false or stale sentences. One of those sentences was the cause as this file
and the lessons first gave it: "a hideout is fought in Stealth to its end" is true of the assault alone.
