# Siege gate link

## Overview

On a configured siege scene, a capped squad of AI melee attackers attacks the inner gate after
TAOM observes the outer gate destroyed. The soldiers must damage the gate with their weapons.
The feature never damages, opens or destroys either gate in code.

This applies after deployment in campaign sieges, Custom Battle, The Long Defeat and siege Story
Missions. Clients and replays are excluded. `CoopMissionRole.Unsafe` excludes co-op sessions until
battle-host authority and replicated scripted orders have been verified.

## Why this exists

Helm's Deep has a narrow pocket between its gates. Vanilla's formation orders can send attackers
toward other lanes or leave them outside melee reach. The maintainer requested an infantry squad
in place of the previous automatic break. The [siege investigation](../reviews/helms-deep-siege-ai-2026-12-02.md)
records the scene measurements; physical clearance and the squad's actual blows remain UNVERIFIED.

## Architecture

`SiegeGateLinkModule` registers the singleton config provider and declares one mission behavior.
The behavior creates a mission-scoped service and adapter in `AfterStart`, retains
`MissionThreadGuard` on the tick, and calls `Stop` before dropping its service at mission end or
behavior removal. It does not install a tactic, patch formation orders or take formation ownership.

The service polls at most every 0.5 seconds. It requires a listed scene, siege battle, authority,
completed deployment, a destroyed outer gate and a closed, intact inner gate. Missing or open
inner gates can become eligible on a later poll. Gate handles survive destruction and The Long
Defeat's between-wave repairs.

### Selection and slots

The pure `SiegeGateLinkRules` computes:

```text
cap = min(squadMax, floor(squadShare * live AI melee infantry attackers))
if live attacker soldiers <= 100: cap = min(cap, smallArmyMax)
```

The denominator includes live AI melee infantry in AI-controlled attacker formations, including
soldiers currently unavailable for recruitment. Candidate selection additionally excludes detached
machine users, ladder queues, fleeing or retreating soldiers and creatures owned by the current
`CreatureSiegeRole` snapshot. It also takes only a man for whom `Agent.CanBeAssignedForScriptedMovement` is true,
so a climber, a man with a scripted position already and a man who uses an object stay where they are.
He must also stand on the approach: on a field face (id 0) or on the outer gate's own face. A man on the wall, on a
tower's bridge or landing, or in the courtyard is past the gate. When only such men are free, no squad can form, and the
outcome is a skip. On all seven scenes the siege faces in front of the outer gate have id 0 (read from `navmesh.bin`,
2026-12-02). Ranged troops, mounted troops, player agents and player-controlled
formations are excluded from both recruitment and the melee denominator. Mount agents do not count
as attacker soldiers.

Eligible candidates are ordered by distance to the outer gate. Existing members retain their
slot index when possible; vacancies refill every poll, and a falling cap releases surplus members.
A free front slot goes to the first member of the staging rank who can reach it, not to a soldier from farther away.
The service refreshes slot offsets when a smaller cap changes the last rank's spacing.

Up to three front slots sit 1.1 m along the inner gate's local +f direction, centered across the
gate with 0.8 m spacing. Remaining slots form centered, three-wide staging ranks outside the outer
gate, starting 1.2 m along its +f direction and spaced 0.8 m apart. The adapter normalizes the
horizontal gate direction so these offsets stay in metres.

Every assigned slot needs a nonzero navmesh handle and a successful
`Scene.DoesPathExistBetweenPositions` query from that agent. Recruiting makes at most 32 slot tests in a poll and
four for one candidate; a candidate who reaches none waits 5 seconds before the next try, and the search starts at
another slot after a failure. The path query compares navmesh islands and does not measure the walk, so the approach rule above keeps a man
from a long walk around.

Each member receives `SetScriptedPositionAndDirection` with `ConsiderRotation`, facing the inner
gate. Only a front member also receives the gate as his target, with
`SetScriptedTargetEntity(innerGate.GameEntity, None, ignoreIfAlreadyAttacking: true)`. A staging member gets a position
only, because a man with both orders does not strike at enemies while he is out of reach of the gate. Vanilla gives the
gate-lane formation the inner gate as a target again every 0.5 s (`MovementOrder.cs:865`), and the squad removes it at its
next poll, so a staging man of that formation holds the target for part of each half second. The effect is UNVERIFIED.
The adapter sends the position again when the agent has lost it or its slot changed, and the front target on every poll.
Held handles pass `AgentSlotIdentity.IsCurrentOccupant`
before the adapter reads native state or writes orders, so a recycled agent slot is not controlled.

### Release and give-up

Both scripted movement flags are cleared for every member together when the inner gate opens or
is destroyed, no soldier is left to recruit, or the squad gives up. A member who
dies, flees or leaves AI control, alone or with the formation, leaves the squad alone and is replaced. Mission end and behavior removal also release the squad.
A man whom a machine, a ladder queue or an object took in the meantime keeps his new movement order; only the gate
target is removed.
Missing gates, outer-gate repair, invalid HP and lost authority release it as defensive exits.
A service fault stops further polling and attempts cleanup for every member. One failed release
is logged and does not prevent the remaining releases.

`GateSquadProgress` keeps the pure timers. Falling HP resets them; rising HP does not.

| Reason | When |
|---|---|
| `no-progress` | A front member stands within 1.2 m of his slot and HP has not fallen for `giveUpSeconds`. The clock does not run while the front rank still walks |
| `no-arrival` | No front member is at his slot, and HP has not fallen for 120 s (or `giveUpSeconds`, if that is longer) |
| `unreachable` | No man has held a front slot for 10 s, also before the first squad forms |

It releases the squad and tries again after
60 seconds, so a later Long Defeat wave still gets a squad when nobody repaired the gate. A time with no soldiers
to recruit is no failure and resets the timers. Destruction of the inner gate completes the fall. Observing the
outer gate intact again re-arms the rule at once. An open gate can close and form a new squad
without resetting the recorded outer-fall time.

The Long Defeat logs one line for each new breach tactic, because vanilla switches to a one-lane assault at 100 attackers
or fewer:

```text
[LongDefeat][Tactic] new TacticBreachWalls: attackers alive <N>; vanilla one-lane shock assault expected: yes|no
```

### Engine evidence

Managed evidence was checked against the installed Bannerlord v1.5.7 shipping assemblies. Locations
below refer to the decompiled source that `pwsh tools/taom-src.ps1 path <Type>` prints. Managed
wrappers establish signatures and calls, not native path clearance or successful weapon swings.

| Engine location | Producing line |
|---|---|
| `Agent.cs:2453` | `MBAPI.IMBAgent.SetScriptedPositionAndDirection(GetPtr(), ref scriptedPosition, scriptedDirection, addHumanLikeDelay, (int)additionalFlags);` |
| `Agent.cs:2471` | `MBAPI.IMBAgent.SetScriptedTargetEntity(GetPtr(), target.Pointer, (int)additionalFlags, ignoreIfAlreadyAttacking);` |
| `AttackEntityOrderSecondaryDetachment.cs:22` | Vanilla calls `allUnit.SetScriptedTargetEntity` with `None` for a nonsurrounding attack and `ignoreIfAlreadyAttacking: true`. |
| `Agent.cs:4320,4325` | `MBAPI.IMBAgent.DisableScriptedMovement(GetPtr());` and `MBAPI.IMBAgent.DisableScriptedCombatMovement(GetPtr());` |
| `Agent.cs:1079` | `public bool IsDetachedFromFormation => _detachment != null;` |
| `Agent.cs:917` | `public bool IsRangedCached => Equipment.ContainsNonConsumableRangedWeaponWithAmmo();` |
| `Mission.cs:2555-2558` | Troop class comes from `agentCharacter.GetFormationClass()` and uses `DismountedClass()` in siege battles. |
| `Agent.cs:3242` | `CanBeAssignedForScriptedMovement()`: active, AI, not detached, not running away, no scripted position, no object in use. |
| `WorldPosition.cs:124-127` | `GetNavMesh()` validates against navmesh and returns `_navMesh`. |
| `Scene.cs:1510-1512` | `DoesPathExistBetweenPositions` delegates to the native scene interface, which compares navmesh islands. |
| `DestructableComponent.cs:356` | `HitPoint -= inflictedDamage;` applies actual blow damage. |
| `CastleGate.cs:1051` | `SetGateNavMeshState(isEnabled: true);` runs on destruction. |

## Configuration

`Main/_Module/ModuleData/siege/siege_gate_link.json` lists seven scenes: Helm's Deep, Lossarnach, east and west Osgiliath, Pelargir, `temp_mission_scene`
and the Calembel work-in-progress scene. Names are matched exactly and case-sensitively.

| Key | Default | Validation |
|---|---|---|
| `enabled` | `false` in code, `true` in shipped JSON | Required Boolean. |
| `scenes` | Empty in code | Required array of nonblank strings. |
| `squadMax` | 12 | Positive 32-bit integer. |
| `squadShare` | 0.35 | Finite number greater than zero and at most one. |
| `smallArmyMax` | 6 | Positive 32-bit integer; cut to `squadMax` when larger. |
| `giveUpSeconds` | 30 | Finite number greater than zero. |

A missing squad key uses its default. Each invalid squad key produces one warning and uses only
that key's default; one summary warning gives the number of reverted keys. Valid keys and scenes remain effective. Malformed JSON or invalid required
`enabled`/`scenes` fields disable the feature with one warning. The provider loads once per process,
so edits need a full Bannerlord restart.

## Logs and outcome checks

The action log reports formation, release and give-up:

```text
[SiegeGateLink] <scene>: squad formed count=<n> front=<n> staging=<n>
[SiegeGateLink] <scene>: squad released reason=<reason>
[SiegeGateLink] <scene>: give-up reason=no-progress|no-arrival|unreachable hp=<hp>
```

`IOutcomeLog` keeps id `taom.siege-gate-link.inner-break`, keyed by scene. Each detail starts with `scene=<scene>`, so
the manifest counts only a Helm's Deep line:

- `pass scene=<scene> fall_t=<s> break_s=<s> squad=<n>` when the gate is destroyed during an active squad.
- `fail scene=<scene> reason=no-progress|no-arrival|unreachable hp=<hp>` when the squad gives up.
- `skip scene=<scene> reason=<reason>` when no squad can form, for example an open gate, no eligible soldiers
  or a zero share cap.

The fall timestamp is the first poll observing destruction. `break_s` starts at squad formation,
not at the fall. A squad counts from the first man on a front slot. The squad count includes members still alive at that poll; an entirely dead
squad cannot report a pass. Outcome logging deduplicates a scene/result across the process, so later Long
Defeat waves contribute counters; the action log still records each formation and release.
A pass establishes observed destruction during routing. The human checks establish who broke it.

## Key files

| File | Purpose |
|---|---|
| `Main/Features/SiegeGateLink/Domain/SiegeGateLinkRules.cs` | Pure selection, caps, slot layout and snapshots. |
| `Main/Features/SiegeGateLink/Domain/GateSquadProgress.cs` | The three give-up timers. |
| `Main/Features/SiegeGateLink/SiegeGateLinkService.cs` | Polling, squad lifetime, refill, promotion, retry and outcomes. |
| `Main/Features/SiegeGateLink/SiegeGateLinkMissionBehavior.cs` | Mission lifecycle and thread guard. |
| `Main/Features/SiegeGateLink/SiegeGateLinkModule.cs` | Config and behavior registration. |
| `Main/Features/SiegeGateLink/SiegeGateLinkConfigProvider.cs` | Validated lazy JSON loader. |
| `Main/Adapters/ISiegeGateLinkMissionAdapter.cs`, `SiegeGateLinkMissionAdapter.cs` | Gate discovery, mission state and attacker inventory. |
| `Main/Adapters/ISiegeGateLinkAgentAdapter.cs`, `SiegeGateLinkAgentAdapter.cs` | Agent state, slot path checks and scripted orders. |
| `tools/check_siege_scene_contract.py` | Scene gate: R2 fails a scene whose inner gate is within 5 m of its outer gate unless this list names it. R1 checks the barrier tags of towers and ladders, R3 the landing of a tower without a tag, R4 finds hidden gates. |
| `tools/ingame_checks/1687.toml` | Machine outcomes and human gameplay checks. |

## Dependencies

- `IPathService` locates the module data; `IModLogger` and `IOutcomeLog` record actions and results.
- Mission and agent adapter interfaces isolate engine objects from the service and pure rules.
- `CreatureSiegeSnapshot` identifies creatures owned by CreatureSiegeRole for this mission.

## Tests

`TAOM.Tests/Features/SiegeGateLink/` covers each eligibility exclusion, nearest selection, caps,
refill, promotion, slot layout, unreachable slots, the path-test budget, release triggers, the three timers,
retry after a give-up, a second wave, repair re-arming, outcomes, individual config failures and the shipped scene list. Adapter binding
checks inspect compiled calls against installed engine signatures. Lifecycle wiring tests pin
release before the service is dropped. None of these tests runs a battle.

Non-deploying full-suite command:

```powershell
dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=
```

## How to verify in game

The unattended run `20261202-153129` (The Long Defeat, Helm's Deep, three waves, build `a1c2aa547`) passed the machine check in
wave 1, and the log shows the inner gate broken 38, 33 and 61 s after the squad formed. Run `20261202-181425` repeated it (44 and 48 s; in wave 3 the outer gate held). Attackers then went through the gateway
into the courtyard in wave 2. Nobody has watched the blows yet, and the other cases below remain UNVERIFIED. In a fresh game
process:

1. Assault Helm's Deep in a campaign siege and in Custom Battle. Destroy the outer gate with the
   inner gate closed. Watch the squad take its slots and strike the inner gate. Confirm the blows,
   final wreck and passage into the courtyard. Check the pass detail and formation/release logs.
2. Run `taom.ld_start helms 2`. Let both gates repair between waves, then repeat the outer fall.
   Require one squad per eligible attempt, release at the inner break and re-arming after repair.
3. Use a small attacking army and inspect that at most 6 members are routed with shipped defaults.
   Confirm tower, ladder and ram users stay with their machines and trolls retain CreatureSiegeRole.
4. Open the inner gate: require the whole squad to release. Make one member flee: require
   only that soldier to leave. Close an opened gate to check a fresh squad can form.
5. Block access or damage progress. Require the appropriate give-up line, cleared scripted orders
   and no new squad for 60 seconds. Confirm neither gate is automatically broken.
6. Watch the men who climb a tower or stand in the courtyard when the outer gate falls: none of them walks back to the gate.
7. Bring trolls and a ram to the gate. Check that the trolls keep their own role, and that the ram's body leaves the
   staging rank a way past it.
8. Check an unlisted scene, a client/replay and a co-op mission for absence of this squad.

The manifest retains tower and tactic checks owned by the larger issue, and adds a human item
requiring visible attacker blows and the inner wreck. A log alone cannot satisfy that item.

## Performance

The main thread performs a timer check each frame. Gate polling, attacker inventory, sorting,
refill, slot validation and order reapplication run at most twice per second during an attempt.
Gate discovery scans mission objects only while a gate handle is missing. The default cap is 12,
or 6 for small armies. Ranking scans the live attacker inventory. Recruiting makes at most 32
path queries in a poll, whatever the number of candidates. Promotion adds at most one for each waiting man and free front
slot, which is 27 with the default cap.
A member that keeps its orders costs no path query and one gate-target call for each front member. The
native cost of one query under crowding is UNVERIFIED.

## GitHub Issue

#1687

## Changelog

- 2026-12-02: Recruiting only from the approach, three give-up timers, a squad of 12 (issue #1687 review).
- 2026-12-02: Replaced the automatic inner-gate break with a capped AI squad, reachable slots,
  release and give-up rules, validated tuning values and visible-blow verification for issue #1687.
