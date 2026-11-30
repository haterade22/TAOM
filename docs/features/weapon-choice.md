# Weapon Choice

## Overview

An AI foot soldier who carries a polearm and a one or two handed weapon uses the one that fits the
fight. A stat post-pass sets his polearm favour, the engine's own weight in its weapon choice: low
in a siege, by skill in a field battle, high while enemy cavalry rides at his formation. On the
tick a charge starts, a mission behaviour also tells the soldiers who hold a sidearm to draw the
polearm at once. A read-only tool shows per kingdom what every troop opens with and carries.

## Why This Exists

- **Vanilla behavior:** the AI picks its weapon in native code. `AgentStatCalculateModel.
  SetAiRelatedProperties` writes the three favours `AiWeaponFavorMultiplierMelee`, `...Ranged` and
  `...Polearm` to 1 on every stat update (`AgentStatCalculateModel.cs:226-228`, v1.5.7), so the
  choice is the engine's score alone. The weapon in hand at spawn is the first main-hand item in
  the order Item4, Item0, Item1, Item2, Item3 (`Equipment.GetInitialWeaponIndicesToEquip`,
  `Equipment.cs:623-630`); no skill is read.
- **TAOM requirement:** a player reported, and the maintainer sees, that polearm troops with a
  sidearm fight with the sidearm where the polearm is better, cavalry riding at them included. In
  a siege the opposite is wanted: a pike is a poor weapon in the press on the walls.
- **Without this feature:** TAOM's only writer of a favour is `StandWeaponFavor`, for an AI
  formation on a Dismount order; every other soldier, the player's own included, gets 1.

### What the engine does (native, v1.5.7 client)

Read with `tools/native_decompile.py` on 2026-11-29. Every address is an RVA in `TaleWorlds.Native.dll` of
the client build (Ghidra project `Win64_Shipping_Client-27df81f6a94555be`) and holds for no other build.

- **The chooser** is the function at `0x69D9D0`. It scores three categories and takes the highest:
  ranged, polearm (any usage with the `WideGrip` flag) and melee (a melee usage without it). The
  polearm and melee scores each take a distance factor (the polearm's can carry a bonus term and
  the melee's a scaling, lines 198 to 236 of the pseudo-C), and each favour multiplies its own
  term only: for a soldier who carries both, a higher polearm favour moves the choice to the
  polearm and a lower one to the sidearm. The polearm must be strictly greater (line 251).
  Confirmed by a second and a third decompile: the favours are read at agent+0x390 (melee), +0x394
  (ranged) and +0x398 (polearm).
- **The favour is a plain multiply.** No clamp and no test against 1, so a value below 1 works.
  When the three weighted scores add up to less than 0.01 the engine sheathes the weapon and the
  soldier fights unarmed: a favour is never written near 0. The values 0.01, 3 to 5 s and 8 to
  20 s below are data constants read in the first trace only; a later decompile confirmed the
  structure around them, not the numbers.
- **The per-weapon score** (`0x69FE70`, read from disassembly) uses the weapon's damage against the
  target's armour, its speed, its reach against the target's reach, the distance, whether the
  target is mounted and whether the soldier is. On foot a wide-grip weapon that can thrust scores
  x1.5 against a mounted target, and one that cannot swing scores x0.5 against a target on foot.
  **No skill is read** for melee and polearms. The ranged sub-score was not decoded.
- **When it runs again.** After a choice that kept the category the engine waits 3 to 5 s; after a
  change of category 8 to 20 s. A gate (`0x68CB10`) also refuses a new choice while the wielded
  melee weapon is engaged. This is why a spearman who drew his sword against infantry still holds
  it when the horse arrive.
- **A managed wield order does not hold by itself.** `Agent.TryToWieldWeaponInSlot` wields the
  weapon and clears the pending AI request, and at the chooser's next run `0x69EEA0` writes the
  chooser's own slot back. No flag keeps a weapon. The favour is the lever that holds.

UNVERIFIED: the ranged sub-score (`0x693120`), the units of the engaged gate, twelve other
writers of the choice deadline, that the categories are sorted by `WideGrip` inside `0x69F1A0`,
and that `TryToWieldWeaponInSlot` clears the pending AI request. The favours have no other reader between `0x690000` and
`0x6B0000`; the rest of the DLL was not attributed.

## Architecture

### Design Challenge

- The favour is written at a stat update, not when the fight changes. UNVERIFIED: whether
  `Agent.UpdateAgentProperties` runs off the main thread. `Agent.OnDismount` is a native callback
  (`[MBCallback]`), and no managed line shows its thread, so the stat pass is written for any thread.
- Stat updates are rare. The engine runs one at spawn, on a mount or dismount, when an order
  changes the formation's defensiveness, on an arrangement order, on a captain change, on a banner
  change, on a weapon usage change, and on ammunition, drop and pickup (`Agent.cs:1040, 1123, 1791,
  1816, 2383`, `Formation.cs:2832, 2837`, `ArrangementOrder.cs:143`, `BannerBearerLogic.cs:148`,
  v1.5.7). A wield runs none. A change of formation runs one only for a soldier that
  `AmmoSupplyLogic` supplies (`Formation.AddUnit`, `Formation.cs:2286`). A favour therefore stays
  until the feature itself asks for the next update.
- The engine's 8 to 20 s hold means a raised favour alone reaches a charged soldier too late.
- A wield order alone is undone at the chooser's next run.
- A shield carrier cannot use a polearm whose primary usage needs both hands (#1312).
- The polearm favour scales every wide-grip weapon, some two-handed axes included.

### Solution Approach

Only `AiWeaponFavorMultiplierPolearm` is ever written, and only for a **dual carrier**: an
AI-controlled human on foot whose four weapon slots hold a polearm (weapon class `OneHandedPolearm`,
`TwoHandedPolearm` or `LowGripPolearm`) and a one or two handed weapon with no wide grip, and no
bow, crossbow or sling (`WeaponFavorRules.IsDualCarrier`). The melee and ranged favours stay 1. A soldier
with a launcher is left out whole: a raised polearm favour would also compete with his bow, whose
score was not decoded. On 2026-11-29 the report listed 19 troops that open with a launcher and
carry a polearm.

**The favour** (`WeaponFavorRules.PolearmFavor`, called from both agent-stat models after
`StandWeaponFavor`):

| Situation | Polearm favour | MCM switch |
|---|---|---|
| Field battle, enemy cavalry rides at his formation | `Charge Polearm Favour` (3.0) | Polearms Against Cavalry |
| Siege or sally-out | `Siege Polearm Favour` (0.5) | Weapon Favour by Situation |
| Field battle, Polearm skill above his best sidearm skill | `Skill Favour` (1.3) | Weapon Favour by Situation |
| Field battle, a sidearm skill above his Polearm skill | 1 / `Skill Favour` | Weapon Favour by Situation |
| Equal skills, or any other mission | unchanged | |

A favour an earlier pass raised above 1 (the standing wall) is never lowered, only raised to a
higher charge favour, and a charge never lowers a polearm-skilled soldier below his skill favour. The battle kind is read from the agent's own mission (`Mission.IsFieldBattle`,
`IsSiegeBattle`, `IsSallyOutBattle`: managed enum compares the team AI set before the first spawn),
so a soldier has his favour at his first stat update and nothing is carried between missions.

**The charge** (`WeaponChoiceMissionBehavior`, main thread, twice a second, field battles only).
For each foot formation that is not ordered to retreat, the General and Bodyguard slots included, `ChargeScan` asks whether enemy melee
cavalry of real size (`CavalryThreat.IsSignificant`: at least 5 riders and a tenth of our count) is
on it (within 15 m) or rides at it inside 45 m. The answer is a charge state with a 3 s hold
(`PolearmReadiness.Step`), so horse that wheel and come again do not start a second one. On the
onset and on the release `ChargeWatcher` publishes the state on the `ChargeBoard`, which the stat
pass reads on any thread, and `ChargeOrders` gives each soldier one stat update, at most 16
soldiers a frame. The watcher remembers the soldiers it raised, and the release refreshes them and
the formation's present members: a soldier who changed formation during the charge would otherwise
keep the raised favour, because a formation change runs no stat update. A soldier who joins a
charged formation (a reinforcement spawn, a transfer) gets the raised favour at his own stat
update, so each scan of a formation still under the charge remembers its present members too. At an onset a soldier who holds a one or two handed weapon and passes
`PolearmReadiness.MayOrder` also gets one `TryToWieldWeaponInSlot(slot, WithAnimation)`: the order
skips the engine's hold, and the raised favour makes the chooser keep the polearm. There is no
repeat. A shield carrier draws only a polearm usable with one hand; a soldier with no shield
prefers the one that needs both.

Left alone by the order: the player's own agent, riders, fleeing and detached soldiers, a soldier
at a machine or ladder, one who may not wield or attack (a horn blower playing, a Marshal's Word
shield line), a banner carrier, a soldier with a bow, crossbow or sling, and a soldier whose weapon arm is
not at rest (the upper-body action type is not `Other`, `Idle` or `Guard`). Soldiers in a formation
the player commands are included, by the maintainer's decision. A dual carrier the order skips
still has the raised favour, so the engine's own next choice takes the polearm. The one
exception is a banner carrier: the stat pass gives him no favour at all, because a weapon change
drops the banner (`WeaponSlots.CarriesBanner`). An order is given
only while the formation is still under the charge.

An exception in the charge watch ends every charge state, queues the stat updates that put the
favour back, and stops the scan for that mission; a second one stops the behaviour.

Alternatives rejected: one fixed polearm favour (wrong in a siege, cannot follow a charge); a wield
order repeated on a clock (the chooser undoes it, so soldiers would swap weapons back and forth);
reordering troop slots (fixes only the spawn weapon; `rebalance_troops.py --main-weapon-slots` owns
it); a favour for the weapon kind a soldier is best with across melee and ranged (it would move
archers off their bows; an outside design review, `docs/reviews/raw/weapon-choice-design.md`).

### Component Diagram

```
TaomSettings (MCM) --> WeaponChoiceSettingsProvider
                               |
both agent-stat models --> WeaponChoiceHooks.ApplyStats --> WeaponFavorRules (pure)
                               ^        |
                          ChargeBoard   WeaponSlots (slot kinds, skills)
                               ^
WeaponChoiceMissionBehavior --> ChargeWatcher --> ChargeScan (CavalryThreat), PolearmReadiness.Step (pure)
            |                        |
       ChargeOrders <----------------+   --> Agent.UpdateAgentProperties, Agent.TryToWieldWeaponInSlot
```

## Configuration

MCM, `Battle Tactics/Weapon Choice`. All five are read at each stat update, with no game restart.
Because stat updates are rare, a change to `Weapon Favour by Situation`, `Skill Favour` or `Siege
Polearm Favour` made during a battle reaches most soldiers in the next battle. `Polearms Against
Cavalry` and `Charge Polearm Favour` apply in the same battle, at the next charge.

| Setting | Range | Default | Meaning |
|---|---|---|---|
| Weapon Favour by Situation | on/off | on | the siege and skill rows of the table above |
| Polearms Against Cavalry | on/off | on | the charge row, and the wield order |
| Skill Favour | 1.00 to 3.00 | 1.30 | field battle: favour of the polearm when it is the better skill, its inverse when a sidearm is |
| Siege Polearm Favour | 0.10 to 1.00 | 0.50 | siege and sally-out polearm favour |
| Charge Polearm Favour | 1.00 to 4.00 | 3.00 | polearm favour under a charge |

A value outside its range, or not a number, reads as its default (`WeaponChoiceSettingsProvider`),
and `WeaponFavorRules` refuses such a value again at the point of use. The three numbers are start
values: no battle has measured them yet.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/WeaponChoice/WeaponFavorRules.cs` | the favour table, pure |
| `Main/Features/WeaponChoice/PolearmReadiness.cs` | slot pick, charge state, who may get the order, pure |
| `Main/Features/WeaponChoice/ChargeBoard.cs` | which formations are charged; written on the main thread, read on any |
| `Main/Features/WeaponChoice/WeaponChoiceSettingsProvider.cs` | the MCM values, validated |
| `Main/Features/WeaponChoice/WeaponChoiceChecks.cs` | the `[Check]` line |
| `Main/Features/WeaponChoice/Hooks/WeaponChoiceHooks.cs` | the stat post-pass both models call |
| `Main/Features/WeaponChoice/Hooks/WeaponSlots.cs` | reads a soldier's slots and skills |
| `Main/Features/WeaponChoice/Hooks/WeaponChoiceMissionBehavior.cs` | the 2 Hz charge watch |
| `Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs` | the charge state of each formation and the soldiers it raised |
| `Main/Features/WeaponChoice/Hooks/ChargeScan.cs`, `ChargeOrders.cs` | the threat test; the per-frame stat updates and orders |
| `Main/Features/WeaponChoice/WeaponChoiceModule.cs` | feature module: services, statics, the mission behaviour |
| `tools/weapon_kit_report.py` | the per-kingdom report |

## Dependencies

- `CavalryThreat` (Culture Doctrine): the charge geometry, shared with the doctrine and the #1652 set-spear behaviour.
- `MountDespawnMissionGate`: the battle allowlist.
- `AgentSlotIdentity`: a queued agent handle is checked before any engine call.
- `IOutcomeLog`, `Outcomes`: the check line and the favour counter.

## Tests

- `TAOM.Tests/Features/WeaponChoice/WeaponFavorRulesTests.cs`: every row of the favour table, both switches, the standing wall, and NaN, infinity and out-of-range values of each number.
- `PolearmReadinessTests.cs`: the slot pick (shield, both-hand polearm, bow or banner in hand), the charge state (onset, hold, release, bad clock) and one test per `MayOrder` clause.
- `ChargeBoardTests.cs`: flags per formation, per mission, out-of-range indexes.
- `WeaponChoiceSettingsProviderTests.cs`: one test per validated slider; `HotPathSettingsProvidersTests` holds the provider to one MCM read.
- `WeaponChoiceChecksTests.cs`: pass, fail and each skip reason of the check line.
- `WeaponChoiceWiringTests.cs`: source-text pins: the call in both stat models after the standing wall's favour, the order after the stat update and only for a live dual carrier still under the charge, no favour for a banner carrier, every formation slot watched (General and Bodyguard too), the raise and the joiner recorded, the release set, `ReleaseAll`, both fault paths, the arm-at-rest codes, the slot kind order, the behaviour type `Other`, the module and its co-op role.
- `tools/tests/test_weapon_kit_report.py`, and the `TROOP_WEAPON_IN_EXTRA_SLOT` tests in `test_validate_moduledata.py`.
- No behaviour test: `WeaponSlots`, `ChargeScan`, `ChargeOrders`, `ChargeWatcher` and the mission behaviour read sealed engine types. The wiring tests pin their order of calls; the game run below is their proof.

Co-op: `WeaponChoiceMissionBehavior` is `CoopMissionRole.Unsafe` (not added in a session), because
whether a wield order given on the owning peer reaches the other peers is not known. The stat pass
acts on AI-controlled soldiers only, and a puppet has no AI controller.

## How to verify in game

**Preconditions:** no restart needed after an MCM change; both switches on. Nothing below has been
run: every step is owed (#1666, `triage-needs-ingame`).

1. Custom battle, field: an army of polearm-and-sidearm infantry against infantry and melee
   cavalry, so the spearmen draw swords first and the horse charge after. At the battle's end the
   log holds `[Check] id=taom.weaponchoice.charge result=pass onsets=N orders=N sampled=N held=N`.
   It passes when at least 60 percent of the ordered soldiers who were alive 5 s after the order,
   with their formation still under the charge, held a polearm; it fails below that (the engine
   took the spear back) and with `reason=behaviour-error` when the watch stopped on an exception;
   it skips when no charge came (`reason=no-charge`), nobody held a sidearm
   (`reason=no-sidearm-in-hand`) or every charge ended before its sample (`reason=none-sampled`).
   `orders=0` with `onsets` above 0 in a battle where spearmen visibly held swords means the
   resting-arm test or the kit test refused them all: report it, it is a defect.
2. The same battle with `Polearms Against Cavalry` off: the line reads `reason=setting-off`. A
   town, an arena, a siege and a sally-out write no line.
3. `[Session] counter id=taom.weaponchoice.favor pass=N` at exit counts the stat updates that
   changed a favour. Zero after a siege with pikemen means the stat pass never reached them.
4. Only a person can see: in a siege, pikemen on the walls fight with their sidearms in the press;
   in a field battle no soldier swaps weapons back and forth during a charge; archers keep their
   bows; a banner carrier keeps his banner.
5. A formation the player moves soldiers out of during a charge: after the horse ride clear, those
   soldiers return to their sidearms like the rest.

The manifest is `tools/ingame_checks/1666.toml`. Its `fixed_in` names the commit the branch was cut
from; pin the feature commit once it is on origin.

## How to retune

1. Open MCM, `Battle Tactics/Weapon Choice`, and move a slider. It applies at each soldier's next
   stat update, with no game restart: for the siege and skill sliders that is mostly the next
   battle, for the charge slider the next charge.
2. To change a default, change the property default in `TaomSettings.cs` and the matching
   `WeaponChoiceTuning.Default*` constant. MCM keeps a saved value over a new default: rename the
   setting when the new default must reach existing players (`check_mcm_default_flips.py`).

## Performance

- Stat pass: per stat update of an AI foot human in a battle, four slot reads; for a dual carrier
  his Polearm skill, one skill read per sidearm and one board read. No allocation, no lock, no
  native call.
- Charge watch: twice a second, formations times enemy formations over cached positions.
- A charge onset or release: one `UpdateAgentProperties` per soldier of that formation and, at an
  onset, at most one wield order, 16 soldiers a frame, and one set of agent references per charged
  formation. Not measured in game yet.

## Tools

`tools/weapon_kit_report.py` (read-only): the per-kingdom table. On 2026-11-29 it read 1,336
troops: 345 open with a polearm and carry a sidearm (291 with a shield and a one-hand polearm, 33
with a both-hand polearm and no shield), 119 open with a one or two handed weapon and carry a
spare polearm, and no melee troop's best carried melee skill differs from its opening class. It
leaves heroes out, so the skill row above matters most for lords and companions. One troop,
`fow_rohan_edoras_golden_hall_rider`, has a sword and a shield and nothing in Item0
(`NO_ITEM0_WEAPON`); its kit is not changed here. The tool exits 2 when a roster names a weapon the
install does not class, so a partial install cannot print a table of unarmed troops.
`TROOP_WEAPON_IN_EXTRA_SLOT` (validator error): a weapon, a shield or ammunition in Item4.

## Changelog

- 2026-11-29: first version. The report, the Item4 gate, the favour table and the charge order.
  After its review (four lenses and two outside runs, `docs/reviews/raw/`): soldiers with a bow or
  crossbow are left out, the best sidearm skill is read, a release refreshes the soldiers it
  raised, the resting-arm test accepts `Idle` and `Guard`, and the check line is written for field
  battles only.

## GitHub Issue

- **Issue:** #1666: [AI foot soldiers wield their polearm when enemy cavalry closes](https://github.com/haterade22/TAOM/issues/1666)
- **Status:** Open
