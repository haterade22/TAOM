# Consequence ledger

Every design packet asks for this, and the synthesis page holds it. One section per lever.

## For each lever

| Order | Question |
|---|---|
| 1st | What changes directly, and by how much? |
| 2nd | Which systems react? Walk the checklist below. |
| 3rd | What do those reactions cause over a long campaign: snowball, stalemate, economy collapse, a war that never ends, an eliminated kingdom, the player's own fiefs? |
| Evidence | File, line and quoted line for each mod behaviour, or UNVERIFIED. An outside model marks every engine behaviour UNVERIFIED, and Claude adds the engine line. |
| Sustain | What keeps the change alive: who pays, who feeds, what fills it, what drains it. |
| Compensate | What must move with it so it does not break another lever. |
| Measure | The signal in a long unattended campaign that proves it works, and the value that means we overshot. |
| Undo | The config key or switch that reverts it. |

## Second-order checklist (campaign)

- **Economy:** wages and who pays them, clan gold, kingdom gold, tribute.
- **Food:** town food stock, consumption, starvation, the siege food clock.
- **Manpower:** recruitment, notables, volunteer pools, what fills a garrison and what drains it
  (lords taking or leaving troops, desertion, capture).
- **AI gates:** every strength or score gate that reads the changed value (a 2x strength gate can
  turn "harder" into "never").
- **Army life:** army creation, cohesion, influence cost, inactivity disband.
- **Player:** the player's fiefs and party, the difficulty curve, the UI numbers they see.
- **Other TAOM features:** faction power, War Chronicle, Long Defeat, Hold the Walls, King's Muster,
  Horde Plunder, culture feats ([feature-map.md](../../../../docs/reference/feature-map.md)).
- **Co-op and the dedicated server:** who computes it, and whether both sides agree.
- **Saves:** does an old save carry state the change now reads differently?
- **Cost:** how often the code runs (per hour, per day, per scored target), on which thread, and what
  it allocates ("Runtime cost before design" in `.claude/rules/csharp-architecture.md`).

## Mission-side checklist (when the lever reaches battles)

Agent count and frame cost, siege scene limits, formation and AI behaviour, morale, the battle
size setting.
