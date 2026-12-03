# Range Arc

## Overview

While the order panel is open (which the Seat's command mouse keeps open), each selected company of archers, crossbowmen or javelin
throwers shows how far its missiles reach: a dashed pale gold arc of 120 degrees on the ground in front of it, centred on the way it faces.
The arc lies at the engine's missile range for the company's typical launch speed, farther where the ground falls away and shorter where it
rises. It is part of Marshal's Word ([marshals-word.md](marshals-word.md)), drawn beside the order arrows ([order-arrows.md](order-arrows.md))
and shares their session, gate, ground probe and material. It adds no Harmony patch.

## Why This Exists

- **Vanilla behavior:** nothing on the field shows how far a company can shoot. The AI knows: an Advance stands a ranged company off its
  target by the formation's `MaximumMissileRange` (MovementOrder.cs:1163).
- **TAOM requirement:** from the Seat the player places archers on hills and behind walls, and cannot tell whether the enemy line is in reach,
  or how much a rise buys.
- **Without this feature:** the player learns the reach by loosing and watching where the arrows land.

## Architecture

### Design Challenge

A company's range depends on every soldier's weapon, which is a walk over all its agents; the arc depends on the ground at about 50 points,
each a native probe, and on the height difference to that ground, which in turn depends on how far the point is. Both have to stay cheap while
the panel is open and companies move.

### Solution Approach

Patch (none) to service to adapter, as the rest of Marshal's Word:

- `Domain/MissileRangeRules` (pure, BCL only): `IsRangedCompany`, `HeightRange`, `FrontArc`, `Dashes`, `NeedsNewArc`, the sizes and the colour.
- `IMarshalOrderAdapter.ReadRangeCensus(company)` walks the soldiers (`Formation.ApplyActionOnEachUnit`) and answers the units, the armed, the
  median launch speed and the engine's flat range for it; `ReadRangeFront(company)` answers the centre and `Formation.Direction`.
- `MarshalRangeArcs` (client service) keeps one record per selected company: the census every 2 s (read by `ReadCensus` in the mission tick,
  where the agent tick cannot change the unit lists; a read that throws is logged once and leaves that company with no arc until the next census), the arc laid again only when the centre
  moved more than 1 m, the facing turned more than 2 degrees or the flat range changed more than 0.5 m, and at most every 0.5 s. It hands the
  dashes of all selected companies (at most 640) to `IMarshalScreenAdapter.ShowRangeDashes` only when one of them changed. Every ranged
  company gets an equal share of the 640 (`640 / ranged companies`), and `MissileRangeRules.FitScale` grows its dash and gap by one factor
  until the whole arc takes no more than that share, so a long arc is spaced wider instead of being cut. A company that joins or leaves the
  share lays the others again at once.
- `RangeArcPool` (client) keeps one scene entity per dash, built once and reused, each a unit quad in vertex colour made by
  `OrderArrowPool.BuildPieceMesh` on `OrderArrowPool.CreateGroundMaterial`, laid by `OrderArrowPool.Lay` 0.15 m above the ground.
  `IMarshalScreenAdapter.GroundZ` is the arrows' probe (`OrderArrowPool.ProbeGround`).
- `MarshalSession.RefreshFlags` calls `MarshalRangeArcs.Refresh` every 0.25 s beside the arrows, with the selected companies, and keeps
  that list for `OnMissionTick`, which calls `ReadCensus`. An arc therefore appears one refresh after the company is first selected.

### The range

- **Launch speed.** `Mission.OnAgentShootMissile` launches at the wielded launcher's `GetModifiedMissileSpeedForCurrentUsage()`
  (v1.5.7 Mission.cs:5016). A bow or crossbow is a usage that is ranged and not consumable; a throwing weapon is ranged and consumable; an arrow
  is ammo, not ranged (`MissionWeapon.GatherInformationFromWeapon`, MissionWeapon.cs:493-496). A soldier counts as armed with a launcher and
  ammo (`Agent.IsRangedCached`, Agent.cs:917) or a throwing weapon with some left; his speed is that weapon's
  `GetModifiedMissileSpeedForUsage(usage)` times `AgentDrivenProperties.MissileSpeedMultiplier`, as `MarshalThrowerAdapter.Range` reads it.
  The company's speed is the median over the armed. A company has an arc when at least half its soldiers are armed.
- **Flat range.** `Mission.GetMissileRange(speed, 0f)` (Mission.cs:1900-1903), the engine's own function. Its native body (0x6F46A0) is the
  speed squared over 9.806 for a height difference of 0 or less ([build-spec](marshals-word/build-spec.md) 651): the vacuum 45 degree reach,
  with no air drag. The engine gives arrows drag in flight (`AirFrictionArrow` 0.003, [ranged-ladders.md](ranged-ladders.md)), so real arrows
  fall short of it; the Elven Volley says the same of its own reach (`LongDefeatBattlefieldAdapter.Volley.cs`).
- **Height.** From `h` metres above the target ground, the vacuum 45 degree bound is `(v / g) * sqrt(v^2 + 2 g h)`; with `R0 = v^2 / g` that is
  `sqrt(R0^2 + 2 h R0)` (`HeightRange`), so only the engine's flat range goes in. `h` is the ground under the company's centre less the ground
  at the arc point. Each of the 49 bearings (2.5 degrees apart) solves "distance equals the reach from the height of the ground at that
  distance" by four passes from the flat range; a bearing with no reach (a cliff too high) breaks the arc.
- **Effective range.** The engine has no managed figure for an effective range (searched: `Agent`, `Formation`, `FormationQuerySystem`,
  `AgentDrivenProperties`, `Mission` of v1.5.7), so the arc has one line, at the maximum. `FormationQuerySystem.MissileRangeAdjusted`
  (FormationQuerySystem.cs:464-476) is the mean native height-adjusted range against the closest enemy company, not an effective range.

UNVERIFIED: the native `Mission.GetMissileRange` for a positive height difference, and its sign. The laptop has no Ghidra install, so its body
was not read. The in-game check writes `engine_up10` and `engine_down10` beside `arc_up10` and `arc_down10`, so one battle shows whether the
engine's own height rule agrees with the arc's.

### Look

A front arc, not a ring, in short dashes (2 m, gaps of 2 m), 0.35 m wide, in TAOM's pale gold `0xFFD6B266`, chosen by Luiz (29 Nov 2026) so the
look is TAOM's own and reads apart from the green and red of the order arrows. Each dash end lies on the probed ground. With many ranged
companies selected the dash and the gap grow together (for example about 17 m each for eight 882 m arcs), so the arc is whole and thinner.

## Configuration

MCM group "Marshal's Word", `MarshalRangeArcs` ("Range arcs", Order 12), default on. It is client side only and is not in the co-op fingerprint
(`CoopSettingsRelevance`). Texts `taom_marshal_mcm_range_arcs` and `taom_marshal_mcm_range_arcs_hint`.

The sizes are constants for the first look in the game: `RangeArcPool.DashWidth`, and `MissileRangeRules.ArcDegrees`, `ArcPoints`,
`DashMetres`, `GapMetres` and `DashBudget`.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MarshalsWord/Domain/MissileRangeRules.cs` | `RangeCensus`, `RangeFront`, `RangeDash`, `ArcKey` and the rules |
| `Main/Adapters/IMarshalOrderAdapter.cs`, `MarshalOrderAdapter.cs` | `ReadRangeCensus`, `ReadRangeFront` |
| `Client/Features/MarshalsWord/MarshalRangeArcs.cs` | The cadence, the per-company records, the pass line |
| `Client/Adapters/RangeArcPool.cs` | The pool of dash entities |
| `Client/Adapters/OrderArrowPool.cs` | The shared probe, material, piece mesh and laying |
| `Client/Adapters/IMarshalScreenAdapter.cs`, `MarshalScreenAdapter.cs` | `ShowRangeDashes`, `HideRangeDashes`, `DropRangeDashes`, `GroundZ` |
| `Client/Features/MarshalsWord/MarshalSession.cs` | Refreshes beside the arrows, hides on fault, drops at teardown |
| `Main/Features/MarshalsWord/Domain/MarshalChecks.cs` | `RangeArcId`, `RangeArcLayCounterId` |

## Dependencies

- `IMarshalOrderAdapter` (Adapters): the formations of the player team.
- `IMarshalScreenAdapter` (Client adapters): the scene entities and the ground probe.
- `OrderArrowPool` and, through it, `BorderRenderAdapter`: the probe, material, flags and winding rule.
- `IMarshalSettingsProvider`: the `RangeArcs` value.

## Tests

- `TAOM.Tests/Features/MarshalsWord/MissileRangeRulesTests.cs`: who is ranged; the reach with height against the closed form and its NaN
  gates; the arc's span, facing, slopes up and down, the plateau, the break at a cliff, a failed probe; the dashes' rhythm, ground, corner,
  break and budget; when an arc is laid again, across the half turn; the colour.
- `TAOM.Tests/Features/MarshalsWord/MarshalRangeArcsTests.cs`: the service: an arc at the range in front, no arc for melee, a short range or a
  company that cannot be read, the ground probe, the 2 s census, no new lay while still, a move after 0.5 s, a turn, a company unselected, the
  equal shares of the budget with whole arcs for 1, 2, 4 and 8 companies at 500 m and 882 m, the dash growing, a company joining and leaving
  the share, hide and show again, the pass line.
- `TAOM.Tests/Features/MarshalsWord/MarshalSessionRangeTests.cs` (`RequiresGame`): the session: panel open, deployment, panel closed, setting
  off, fault, teardown.
- `MarshalSettingsProviderTests`, `SettingsFingerprintTests`, `ServerSettingsSchemaTests`: the setting and the pinned counts.

## How to verify in game

**Preconditions:** a single-player battle with Marshal's Word on and Range arcs on (the default), the order panel open or the Seat's command
mouse live.

1. Select a company of archers. A dashed gold arc lies in front of it. The log gets
   `[Check] id=taom.marshals-word.range-arc result=pass` once per mission; note `flat`, `engine_up10` and `engine_down10`.
2. The arc is centred on the way the company faces, spans about a third of a circle, and turns with a facing order.
3. On a hill over a plain, the arc lies farther out than on level ground; facing up a slope, nearer.
4. Order the company to fire at a company standing just inside the arc on level ground: arrows reach it, or fall a little short (no drag in
   the engine's range).
5. Select a company of javelin throwers: its arc is far shorter. Select infantry: no arc.
6. Close the panel: the arcs go. Turn "Range arcs" off in MCM: they go at once, the arrows stay.
7. In a battle of 500 or more soldiers, with all companies selected and the panel open: no hitch.

## Performance

The soldier walk runs once every 2 s per selected company, in the mission tick (`MarshalRangeArcs.ReadCensus`), never in the screen tick.
Laying an arc probes the ground once under the centre, four times on each of the 49 bearings, and twice per dash: 1 + 196 + 2 per dash.
At the 2 m dash and 2 m gap a 500 m arc takes about 282 dashes, so about 765 probes, and an 882 m arc about 493 dashes, so about 1,180
probes (each probe is two native calls). The 640 budget caps one frame: eight ranged companies take at most 8 x 197 + 2 x 640, about 2,860
probes, where an equal-for-all cut of 640 each (the first version) could reach about 9,500. A lay runs only after a move, a turn or a range
change, at most twice a second per company, and at once when the share changes. A company standing still costs one front read per 0.25 s and no probe.

## Accepted limits

- A network or co-op session never goes live (`MarshalView.MayRun`), so there are no arcs.
- The arc ignores air drag, as the engine's range does; real arrows land short of it, by an amount not measured yet.
- The shooter's height is the ground under the company's centre; a soldier on a wall walk with the centre in the yard reads the yard.
- Mounted archers count as any archer.
- A dash is straight between its two probes, so a bump shorter than 2 m can cover part of it.

## Changelog

- 2026-11-29: built on the order arrows (front arc, dashed gold, Luiz's pick); not yet played.
- 2026-11-30: the soldier census moved from the screen tick to the mission tick, with its own catch, so a throw no longer switches Marshal's
  Word off for the battle (as the Space field was moved).
- 2026-11-30: each ranged company gets an equal share of the dash budget and its dash and gap grow to fit the whole arc; the doc's dash and
  probe counts corrected (they were 2 to 3 times too low).

## GitHub Issue

- **Issue:** none; Luiz waived new GitHub issues for this work.
