# Troop Roles

## Overview

Every troop has a role: a weight (light, medium, heavy, and extra heavy and colossal for the beasts) and a function. A troop can have 22 functions, named here as a page names them, with the data key where it differs: Melee Infantry (`line`), Shock Infantry, Spear Infantry, Pike Infantry, Shieldbearer, Dual Wielder, Skirmisher, Berserker, Archer (`bowman`), Marksman (`longbowman`), Crossbowman, Hybrid Archer, Shock Cavalry (`shock_cavalry`), Melee Cavalry (`melee_cavalry`), Outrider, Horse Archer, Mounted Skirmisher, Support, Beast, Beast Rider, Charioteer and Machinery. A kit gives the melee infantry, shock, spear, skirmisher, archer, crossbowman, shock cavalry, melee cavalry and horse archer roles. The data alone gives berserker, support and the seven hand-assigned roles of #1671 (outrider, mounted skirmisher, pike, shieldbearer, dual wielder, hybrid archer and longbowman, shown as Marksman). Since #1691 the guard and the cataphract are gone: a guard is a shieldbearer (with the `elite` variant from tier 7), a cataphract is shock cavalry (with the `heavy` variant in heavy armour), and a function row may carry variants ("Variants (#1691)" below). A race gives beast, and a mount gives beast rider and charioteer, and machinery when a mount row names it (no troop has it since 2026-12-01: the three ram chariots are charioteers). Commander and captain, the two hero functions, make 24 functions in the enum. A role gives its
soldiers traits in battle, a culture scales them, and the troops of the player's team form up by role. Heroes
have a role of their own: the general of a side is a commander and every other hero is a captain.

Status: built and unit tested on `feat/troop-traits`. Three unattended custom battles passed on 2026-11-28 and
2026-11-29
(the runs table under "The command trial step"). Still unchecked in a game: the troll weakness, the AI shock
vanguard, the Order of Battle screen, the encyclopedia line, morale by tier (low tiers rout, tier 6 and
higher hold), a siege and a campaign battle. No control run with the switch off has been made. The team board, the dynamic keys and Last Stand (#1652 slice 3), the knock, stagger and fear resistances (slice 4), the outnumbered trial step and morale sway with Slay the Chieftain (slices 5 and 6) are unit tested and have had no game run. The run table under "The command trial step" is the newer record for #1652 and wins where this paragraph differs: the banner aura, the drift, the poison, the set spear and the reach have data rows and passing game runs; the bane weapons have data rows and no game run; no troop has the support function yet.

#1671 (2026-12-01) is built and unit tested in the roles tree: four tiers, nine new functions, the role code on a troop tree card and the Troops section of the kingdom selection screen. Nothing of it has been seen in a game. The owed checks are 20 to 33 of "How to verify in game" (31 is dropped) and the `[[human]]` items in `tools/ingame_checks/1670.toml`. The deep review of the same day found two HIGH defects, fixed in the tree and written up in the [RCA](../reviews/rca-role-list-2026-12-01.md): the role code was in a prefab the game does not load for a troop page, and the role tool dropped 41 characters outside `troops/` without a word. Slice 2 of the same issue (the three weights, stamina under a tier, Charioteer and Machinery as two functions) is built and unit tested in the roles tree as well: "The three weights, stamina under a tier, Charioteer and Machinery (#1671 slice 2)" below. It has had no game run either. On the same day the maintainer's worksheet was applied ("The worksheet of 2026-12-01 (#1671)" below): the kingdoms' tiers, 311 more hand-assigned troops and the assassin list changed, and so did every count in this document that the data fixes. The C# and Python tests that pin them were changed to the new values. Nothing of it has been seen in a game.

## Why This Exists

- **Vanilla behavior:** a troop is Infantry, Ranged, Cavalry or Horse Archer, and what it can do comes
  only from its skills and kit.
- **TAOM requirement:** cultures should fight differently, and so should the troops inside one culture.
  TAOM's battle rules keyed on race or culture (stamina, race abilities, the dread aura, the Culture
  Doctrine). Almost every Gundabad troop is race `pale_uruk`, so a level 16 Brawler and a level 36
  Mountain Guard fought under the same rules.
- **Without this feature:** there is no reason to bring a spear line, a shock block or a shield line, because
  nothing in the rules tells them apart.

Gundabad is the first culture with tuned rows. No C# under `Main/Features/TroopRoles/` names a culture, a
troop or a race: the next culture needs data only (`TroopRolesCode_NamesNoCultureTroopOrRaceId` fails the build
otherwise). The one place that names Gundabad ids is the trial roster, `SeatTrialRoster`, which is test data.

## The rules

### How a troop gets its role

`tools/troop_roles.py` reads each troop's battle kit the way the skill table does and writes
`troop_roles_generated.json`.

| Part | Rule |
|---|---|
| Function, mounted | A launcher troop is a horse archer; a polearm in Item0 is shock cavalry; every other rider is melee cavalry |
| Function, on foot | A launcher troop is a bowman or crossbowman; a thrown weapon in Item0 is a skirmisher; a polearm is spear; a two-hander is shock; a one-hander is line with a shield in half its battle sets or more, and shock without |
| Weight | The armour total (head, body, arm and leg values of the Head, Body, Leg, Gloves and Cape items, the mean over the battle sets) against the usual armour of the troop's tier: heavy from 1.15 times it, light under 0.8 times it |
| Berserker, support and the seven hand-assigned roles | A kit cannot show these. They are rows under `overrides` in `troop_roles.json` (support: the aura rows of #1652 slice 7; the seven: "Four tiers, nine functions, role codes and the kingdom screen (#1671)" below) |
| Variants (#1691) | A function row may have a `variants` table: small trait rows that some troops of the function get in addition. The rule that gives a troop a variant stands in `classifier.variants`; the tool writes the names into the troop's generated row ("Variants (#1691)" below) |
| Beasts | A troop of a race under `classifier.raceRoles` (the two troll races) gets the beast role, whatever the kit holds, in every character file under ModuleData and not only `troops/` (the troll bandits of `characters/` and the trolls of `fords_of_war/` too): a troll is an extra heavy beast (the maintainer, 2026-11-30). The race row under `races` still adds to a troll. Since #1671 `beast` is a creature with a hidden rider or no rider (the maintainer, 2026-12-01): the 7 trolls, the 3 brood husks of `characters/creature_bandits.xml` and, by the maintainer's hand, the Bear-warden ("Hidden-rider creatures" under "Four tiers, nine functions"). A beast has no formation row, so the engine's own class places it. `classifier.racesWithoutRole` still exists and is empty |
| Beast riders | A troop whose mount is an item under `classifier.mountRoles` with the function `beast_rider` is a beast rider, whatever the kit holds (#1671). There are 17 creature mount rows, and the mumak and the war elephant rows, which keep their weights colossal and extra heavy and now name `beast_rider` instead of `beast`. The role is the rider's: the animal is a mount with no character. A mount row wins over a race row. In the player's army a beast rider takes the field slot HeavyCavalry with the chariots and has no siege row, except that a horse archer class beast rider is never moved to a cavalry slot ("Formations by role" below). "Beast and beast rider" below lists the mounts and the troops |
| War machines | A troop whose mount is an item under `classifier.mountRoles` with a function and no weight (the two chariot items, `taom_chariot_a` and `taom_ram_chariot_a`) is a war machine with the weight its kit gives: `charioteer` for both (`taom_ram_chariot_a` was `machinery` from #1671 slice 2 to the maintainer's word of 2026-12-01, night: "Rams should be chariots"; #1670 slice 3, "War machines" below). Only a mount row may leave the weight out: the gate refuses a weightless race row. A weightless mount row also gives a character outside `troops/` the kit's weight (a character with no weapon needs an override that names its weight and function), except in the two files under `ROLELESS_FILES` (the Fords of War roster and the tournament sets): their characters take no role from such a row and do not count as riding it, so a row ridden only by them fails the gate |

Weight is relative to tier because armour follows tier closely: the median total was 23 at tier 2 and 194
at tier 8 when measured on 2026-11-28, so a fixed limit only repeated the tier.

### Traits

A troop's traits are its weight row plus its function row, scaled by its culture row, plus its race row,
with the troop's own override last.

| Trait | Effect | Engine seam |
|---|---|---|
| `chargeImpact` | Melee damage and a knockdown chance that grow with the attacker's own speed, from `minSpeed` to `fullSpeed`. A war beast's trample takes the damage part too | `ApplyDamageAmplifications`, `DecideAgentKnockedDownByBlow`; for the trample `TroopRoleHooks.TrampleCharge`, asked by `ElephantLikeAttackTaskBase.Execute` |
| `bonusVs` | More damage against a rider or a mount (`mountedPercent`), against a beast (`beastPercent`: the victim, or the rider of a victim mount, has the function beast, that is a troll or a creature with a hidden rider or no rider; the animal of a beast rider does not count) and against a listed race. The larger of the mounted and the beast percent counts, the two are never added; a race percent adds | `ApplyDamageAmplifications` |
| `weakTo` | More damage taken from the named weapon classes (trolls from polearm thrusts) | `ApplyDamageAmplifications` |
| `missileWard` | A chance to ignore a missile while a shield is in the hand; the merged chance is held to 0.75 (`TraitValidator.MissileWardMax`, #1670 slice 5) | `IsDamageIgnored` |
| `armorPiercing` | A share of the victim's armour is ignored | `CalculateAdjustedArmorForBlow` in the two TAOM strike magnitude models |
| `rallyAura` | Morale each second for allies inside the radius, up to a ceiling | `TroopRolesMissionLogic`, a pulse once a second |
| `stamina` | Pool and recovery multipliers. A factor that scales a row (a tier or a culture's factor) scales a value above 1 and leaves a value of 1 or below as it is (#1671 slice 2, "A factor scales a stamina bonus, never a penalty") | `StaminaHooks.RoleMultipliers`, read when Stamina enrols a soldier |
| `holdNerve` | The troop never panics from morale; in a dynamic entry, only while its conditions hold (#1652) | `CanPanicDueToMorale` in the two TAOM morale models |
| `auras` | A list of rows: morale, melee damage, charge damage or stamina recovery for allies in a radius, growing while the source lives (#1652 slice 7, "The support role and auras") | `AuraPulse` for morale; `ApplyDamageAmplifications` for melee and charge; `StaminaHooks.RegenBoost` for recovery |
| `poison` | A missile of the attacker's that hits and takes health poisons the victim: health a second for some seconds, never below one (#1652 slice 9, "Bane weapons and poisoned missiles") | `OnScoreHit` in `TroopRoleHitLogic`, then `PoisonRunner` |
| `setSpear` | A still foot spearman's polearm thrust does more damage to a charging rider or mount and may make the mount rear (#1652 slice 10, "Spears that matter") | `ApplyDamageAmplifications`, `DecideMountRearedByBlow` |
| `reach` | A polearm thrust that hit with the tip pushes a man back, and one that missed with it does more damage (#1652 slice 10) | `CanWeaponKnockback`, `GetKnockBackPenetration`, `ApplyDamageAmplifications` |
| `marksman` | A ranged troop reloads a percent faster, and his missile spread and his AI aim errors are a percent smaller (#1649). The two penalties for a shot while moving or unsteady are a percent smaller too, while the weapon in the main hand is a ranged one (the engine rewrites them only then, so a multiply at any other time would compound). How the native side joins these values into one shot was not decompiled. Since #1680 a third member, `rangePercent` (0 to 50, the longbowman's): while the weapon in the main hand is a ranged one, a share of the AI shooter error moves into the AI error the engine's range does not read, so the AI's missile range grows by the percent until the bow's missile speed limits it, and the shot is as wide as it was ("Longbow range (#1680)") | `TroopRoleHooks.ApplyStats` in `UpdateAgentStats` of the two TAOM agent stat models, on `ReloadSpeed`, `WeaponInaccuracy`, `AiShooterError`, `AiRangerVerticalErrorMultiplier`, `AiRangerHorizontalErrorMultiplier`, `WeaponMaxMovementAccuracyPenalty` and `WeaponMaxUnsteadyAccuracyPenalty`; the range percent acts on `AiShooterError` and `AiShooterErrorWoRangeUpdate` only; `RefreshMarksmen` asks one stat update of each marksman when the gate opens and reads a longbowman's range around it for the `taom.troop-roles.range` line |
| `ramCharge` | More damage on the horse charge of the troop's mount, when that mount is a war machine item (a `classifier.mountRoles` row with the function machinery or charioteer, review L5-1): the engine's charge damage times one plus `damagePercent` over 100 (#1670 slice 3). Scaled by the culture factor, as every percent is | `ApplyDamageAmplifications`: the horse charge branch of `TroopRoleHooks.ScaleDamage`, `TroopRoleHooks.RamCharge` |
| `mountWeakness` | More damage any missile does to the troop's mount, when that mount is a war machine item (review L5-1): times one plus `missilePercent` over 100 (#1670 slice 3). Never scaled; where two rows name it, the larger stands | `ApplyDamageAmplifications` |
| `shieldBreak` | More damage a melee blow of the troop does to the shield that blocks it: times one plus `damagePercent` over 100 (#1675). Scaled by the culture factor and the tier; two rows add; held to 200 | `CalculateShieldDamage` in both damage models, through `TroopRoleHooks.ShieldDamage` |
| `bleed`, `sunder` | A melee hit leaves an effect on the man that grows with each further hit: health a second, or a percent of his armour for every attacker (#1690, [role-effects.md](role-effects.md)). The steps and caps of two rows add and are scaled, the longer seconds stand | `OnScoreHit` in `TroopRoleHitLogic`, then `RoleEffectRunner`; the dents through `CalculateAdjustedArmorForBlow` |
| `suppress`, `demoralize` | One growing drain on the morale of the man hit, for a few seconds: the first by a missile that wounds him or that his shield stops, the second by a melee hit (#1690, [role-effects.md](role-effects.md)). The steps and caps of two rows add and are scaled, the longer seconds stand | `OnScoreHit` in `TroopRoleHitLogic`, then `RoleEffectRunner` through `Agent.ChangeMorale` |
| `slow` | A hit, melee or missile, that wounds a rider or his mount takes a percent of the mount's speed for a few seconds, and each further hit more (#1690, [role-effects.md](role-effects.md#the-slow-slice-3)). The steps and caps of two rows add and are scaled, the longer seconds stand | `OnScoreHit` in `TroopRoleHitLogic`, then `UpdateAgentStats` for the mount |
| `stun` | A chance that a hard melee hit with one of the named weapon classes knocks a man on foot down (#1690, [role-effects.md](role-effects.md)). Scaled; two rows add; held to 0.25 | `DecideAgentKnockedDownByBlow` |

The damage traits decline a blow blocked by a shield, fall damage and a horse charge (the shield break acts on the shield's damage of a blocked blow, never on the man's); only the ram reads a
horse charge, on a branch of its own. A ward and a weakness never apply to a mount; the mount weakness of
its rider does. A rally reaches every team that is not hostile, so it reaches allied
armies; it does not bring back a soldier who is already routing.

**Blows the traits do not reach.** A blow that writes its own damage skips the damage model: troll
smashes, warg bites, spider and dwarf special attacks, signature strikes (`CustomAttacksUtils`), the
scripted blows of The Long Defeat, and the console damage cheat. Two exceptions. A war beast's trample
asks `TroopRoleHooks.TrampleCharge` for its rider's charge. And in a Fords of War match every such blow
goes through the damage model (`FordsScriptedBlows`), so the traits act on it there.

### Culture specialties (#1670)

Slice 1a of [#1670](https://github.com/haterade22/TAOM/issues/1670): the roles each kingdom is known for, by the maintainer's lists (2026-11-30). A culture names a role it has made its own and a tier, and the tier's factor scales that role's row for the culture's troops. #1671 renamed the tiers and added a third: the tables below use the names of 2026-12-01, uncommon, rare and legendary. Status: the data, the loader, the resolver and the tool gate (slice 1a), and the troop page and kingdom page text (slice 1b), are built and unit tested. No game run, and nobody has seen either page (step 17 of "How to verify in game"). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`.

**The data.** One top-level block and one member in a culture row:

```json
"specialtyTiers": { "uncommon": 1.15, "rare": 1.3, "legendary": 1.5 },
"cultures": { "vlandia": { "specialties": { "spear": "rare", "shock_cavalry": "legendary", "horse_archer": "rare" }, ... } }
```

- A role name is a function name or a weight name; the two sets do not overlap. `commander` and `captain` are refused: a hero has no specialty. `assassin` is a third name, the mark of slice 2 ("The assassin mark (#1670 slice 2)" below); `machinery` is a function since slice 3 ("War machines (#1670 slice 3)" below), and since #1671 slice 2 `charioteer` is the function of the Rhun chariots and, since the maintainer's word of 2026-12-01 (night), of the dwarven ram chariots too, so `machinery` has no troop.
- A tier is a key of `specialtyTiers`: `uncommon`, `rare` or `legendary` (`TroopRoleTier`: None, Uncommon, Rare, Legendary, low to high). The key `specialist` is gone: the reader refuses it as a name that did not load. A factor is a finite number from 1 to 3.
- The tier REPLACES the culture's own factor for that role. A culture row may not name the same function under `functions` and under `specialties`, or the same weight under `weights` and under `specialties`. Rare is 1.3, the largest factor shipped before #1670, so Gundabad's shock and berserker numbers did not change. The factor of a tier always comes from `specialtyTiers`, never from a constant in code.
- `TroopRoleResolver.RoleTraits`: the function factor is the tier's factor when the culture names the function, else `functions[f]`, else 1; the weight factor the same way. Both still multiply the culture's `scale`. Race rows, conditional entries and overrides are never scaled. A stamina value above 1 in a scaled row is scaled and one of 1 or below is not (#1671 slice 2). The profile carries `FunctionTier` and `WeightTier`; a hero and a troop with no role have None. `TroopRoleResolver.SpecialtiesOf(cultureId)` returns the culture's role-to-tier map, the same lookup the resolver scales by.
- A specialty acts on the troop's own culture. A bandit culture carries the same `specialties` member as its parent, and the same `sway` row and `bannerAura`.
- **Loading.** `specialties` is taken off the culture row before the strict read, as `sway` is. A bad member (a name that is no function or weight, a hero function, a tier that did not load, a role also under `functions` or `weights`, a member that is not an object) is skipped whole with one warning and one count in `SkippedRows`; the culture row and its sway stay. In `specialtyTiers` a bad name or a factor out of range skips that tier only. A key that starts with `_` is a note.
- **The gate.** `python tools/troop_roles.py --check` checks the members, also on a machine with no game install (there it counts against the generated file on disk): every role name is real and no hero function, every tier a key of `specialtyTiers`, no role is named twice, a bandit culture carries its parent's member (and the rest of the parent's row, `sway`, `bannerAura` and any other member, `pair_member_problems`; note keys aside), and every specialty reaches a troop of the culture or its pair. A specialty that reaches no troop is a PROBLEM, exit 1. A bandit culture's parent is the culture that is not a bandit one (`is_bandit` in `taom_spcultures.xml`) with the most troops that have a role in the troop files that hold the bandit's troops. Today the pairs are `dunland_raiders` and `empire`, `rhun_raiders` and `khuzait`, `harad_raiders` and `aserai`, `gundabad_raiders` and `gundabad`, `umbar_corsairs` and `umbar`, `gondor_soldiers` and `gondor`, `erebor_warriors` and `erebor`, `mirkwood_stalkers` and `mirkwood`; `feral_orcs`, `wild_trolls` and `mirkwood_spiders` have none.

**Words to roles.** "Melee cavalry" is `shock_cavalry` and `melee_cavalry` (a lance rider is shock cavalry). "Line infantry and guards" is `line` and `shieldbearer` (the guard function merged into it in #1691). "Shock troops" is `shock`. "Heavy troops" is the weight `heavy`. "Beasts" is `beast`. "Assassins" is the mark of slice 2, `assassin` in the specialties map. "Machinery" is the function `machinery`, which no troop has today; it waits for machine crews (ballista, cannon and other dwarven machines). The chariots of Rhun and the dwarven ram chariots of the Iron Hills are the function `charioteer` (slice 3, split in two by #1671 slice 2, the ram chariots moved to Charioteer on 2026-12-01, night). "Orcs" is the Misty Mountain Orcs (`mistymountainorcs`), not Dol Guldur and not the feral orc bands, which have no specialty (the maintainer's correction of 2026-11-30). "Near Harad" is Shaghana (`shaghana`) and "Far Harad" is Abanissa (`abanissa`).

From #1671 a page names `line` Melee Infantry, `bowman` Archer, `shock_cavalry` Lancer, `melee_cavalry` Cuirassier and, until #1671 slice 2 split it in two, `machinery` Charioteer; since then `charioteer` is Charioteer and `machinery` is Machinery; the data keys and the words of the maintainer's lists above are unchanged. Since #1691 a page names `shock_cavalry` Shock Cavalry (code SC), `melee_cavalry` Melee Cavalry (MC) and `longbowman` Marksman (MK); the ids stay.

**The ward's cap.** The factors stack, and a ward ignores the whole missile while the shield is in hand (`TroopRoleService.WardsMissile`). A heavy guard of a culture with guard legendary and a heavy specialty came to 0.88 (Erebor and the Blue Mountains, guard L and heavy S: 0.5 x 1.5 + 0.1 x 1.3) and would come to 0.90 in Isengard (guard L, heavy L: 0.5 x 1.5 + 0.1 x 1.5): nine missiles in ten turned, close to immunity. So `TroopTraitsBuilder` holds the merged chance to 0.75, `TraitValidator.MissileWardMax` (decided on 2026-12-01 after the review of slice 1a, and applied in slice 5, which adds heavy guards): at least one missile in four lands. One row may still name more than 0.75; only the sum is held. After #1691 eight troops come to more than 0.75 before the cap, computed from the shieldbearer row (0.4), its elite variant (0.1), the heavy weight row (0.1) and the tiers of their culture: `battlemaster_of_the_first_age`, `eredluin_kings_guard`, `imladris_guardsman`, `imladris_warden` and `rivendell_warden_gondolin` at 0.90 (0.5 x 1.5 + 0.1 x 1.5), and `dg_khamul_shadow_guard`, `dg_khamul_veiled_guard` and `iron_hills_noble_shield_guard` at 0.80 (0.5 x 1.3 + 0.1 x 1.5). The cap holds each to 0.75. `eredluin_halls_warden` and `eredluin_ironbound_warden`, which stood at 0.90 as guards, have no elite variant (tier 6) and come to exactly 0.75 (0.4 x 1.5 + 0.1 x 1.5). Before the merge it held six troops, and before the worksheet of 2026-12-01 four from 0.88. The cap changes no troop that has no tier: on trunk (`a5cde9833`, before the specialties) the highest ward was 0.6, the guard's 0.5 and the heavy weight's 0.1, because no culture factor touched either row, and a troop with no tier still has at most that. The troop page's ward line shows the capped number: `TroopRoleDescriber.TraitLines` reads the built traits (`ShippedWardLine_AHeavyShieldbearerOfALegendaryHeavyCulture_ShowsTheCappedChance`).

**The shipped specialties** (read from `troop_roles.json` on 2026-12-01 after the maintainer's worksheet: L is legendary, U is uncommon, every other one rare; a pair culture has the same member as its parent; 24 kingdoms in 32 culture rows):

| Kingdom | Culture ids | Specialties |
|---|---|---|
| Mirkwood | `mirkwood`, `mirkwood_stalkers` | line U, shock U, spear U, shieldbearer, bowman L, longbowman L, medium L, heavy U, assassin |
| Rivendell | `rivendell` | line L, shock, shieldbearer L, bowman, shock_cavalry, melee_cavalry, outrider, horse_archer, heavy L |
| Lorien | `lothlorien` | line, shock, spear, bowman, longbowman, hybrid_archer L, shock_cavalry U, horse_archer, light U, medium, heavy L |
| Lindon | `lindon` | line, shock, spear, shieldbearer, medium, heavy L |
| Erebor | `erebor`, `erebor_warriors` | line, shock U, spear, shieldbearer, crossbowman U, beast_rider, charioteer L, medium U, heavy L, assassin U |
| Dale | `sturgia` | shock U, spear, pike L, shieldbearer U, bowman, longbowman L, crossbowman, shock_cavalry, melee_cavalry, outrider U, light U, medium U |
| Mordor | `mordor` | line U, shock, spear, shieldbearer U, bowman, crossbowman U, beast_rider, beast L, heavy L, assassin L |
| Isengard | `isengard` | line U, shock, spear, pike L, berserker L, crossbowman, beast_rider, light U, medium U, heavy L, assassin U |
| Gundabad | `gundabad`, `gundabad_raiders` | line, shock, shieldbearer, berserker, beast_rider, beast, medium U, heavy, assassin |
| Gondor | `gondor`, `gondor_soldiers` | shock, spear U, shieldbearer U, longbowman, crossbowman U, hybrid_archer L, melee_cavalry, shock_cavalry L, outrider U, medium U, heavy, assassin L |
| Rohan | `vlandia` | spear U, shock_cavalry L, melee_cavalry L, outrider, horse_archer |
| Harad | `aserai`, `harad_raiders` | line U, shock U, bowman L, shock_cavalry, beast_rider L, light U, medium, assassin L |
| Rhun | `khuzait`, `rhun_raiders` | line U, spear U, pike U, shieldbearer U, shock_cavalry L, melee_cavalry, outrider U, horse_archer, charioteer L, medium U, heavy |
| Goblins | `goblin` | line, shock, bowman, beast_rider U, light |
| Dol Guldur | `dolguldur` | line, shieldbearer, bowman, beast_rider, medium U, heavy L, assassin L |
| Umbar | `umbar`, `umbar_corsairs` | line, shock L, bowman U, crossbowman U, heavy U |
| Blue Mountains | `eredluin` | line, shock U, spear, shieldbearer L, hybrid_archer U, heavy L |
| Arthedain | `arthedain` | shock U, spear U, bowman, hybrid_archer L, shock_cavalry U, medium U, heavy |
| Cardolan | `cardolan` | shock, pike U, melee_cavalry, medium U, heavy U |
| Dorwinion | `dorwinion` | shock_cavalry U |
| Anduin Vale | `anduinvale` | shock, beast L, light U, medium U, heavy |
| Angaladh | `angaladh` | line U, shock, spear U, shieldbearer, bowman, light, medium U |
| Near Harad | `shaghana` | shock U, bowman, shock_cavalry U, heavy U |
| Dunland | `empire`, `dunland_raiders` | shock, berserker, light L, medium U, heavy U |

**Dunland's light troops (2026-12-01, night).** The maintainer: "Make Dunland Light Legendary". `empire` and `dunland_raiders` name `light` legendary where they named it rare, so the light weight row is scaled by 1.5 and no longer by 1.3. By the scaling rule of "The three weights" below, a Dunland light troop's stamina pool goes from 1.195 to 1.225 and its recovery from 1.325 to 1.375 (computed from the rule, not seen on a page). Nothing else of the two rows changed.

The old `functions` factors these replace are gone: Gundabad's shock, berserker and shock_cavalry, Isengard's shock and berserker, and the shock_cavalry factor of Rohan, Rhun and Harad and their pairs. So Gundabad's shock cavalry went from 1.2 to 1.3 (#1670; since #1671 its riders are beast riders at the same 1.3), Rohan's lancers from 1.2 to 1.5, Rhun's from 1.1 to 1.3 and Harad's from 1.15 to 1.3. Isengard's row was replaced whole in #1671 ("Isengard" below). The old factors on roles nobody named stay: `rhudaur` shock 1.15 and `battania` (Khand) shock_cavalry 1.1. The worksheet of 2026-12-01 replaced the shock factor 1.2 of `anduinvale`, `empire` and `dunland_raiders` with tiers. The numbers in this paragraph are those of 2026-11-30; the table above is today's. Mordor's beast specialty scales the beast row's knock-back and fear resistance from 50 to 65 percent on its trolls (legendary since the worksheet: 75). On a troll both parts act: the engine asks a man on foot for his knock-back resistance, and a troll counts as human ("Why the beast rows have these numbers" under "Current Values"). Harad's `beast_rider` specialty (it was `beast` until #1671) scales the beast rider row, whose only resistance is fear 50, to 65 (legendary since the worksheet: 75): on a war beast troop the role is the rider's, so it acts on the rider's morale under a dread aura ("Resistances to knocks, stagger and fear (#1652)"). The war beasts' charge is an override, and an override is never scaled. A warg rider of Gundabad has the unscaled row's charge of 30 times the rare factor, 39. The dismount resistance that the cuirassier row carries does nothing for a creature rider, because `Patch48_SpiderHitDismountGuard` takes the dismount flag off every blow on him; the beast rider row therefore has none.

**Specialties that wait for a troop.** The gate refuses a specialty that reaches no troop, so such a tier is left out of the data. The worksheet of 2026-12-01 replaced the older wait list (it held the maintainer's words of 2026-11-30): the tiers are now his own, and the five that no troop of the kingdom could use were dropped (`adjustments_c.json`). Each one becomes real when the kingdom gets such a troop.

| Kingdom | Culture ids | Left out | Why |
|---|---|---|---|
| Anduin Vale | `anduinvale` | berserker | no Anduin Vale troop is a berserker |
| Arthedain | `arthedain` | line, shieldbearer | no Arthedain troop has these (the three Arthedain guards carry two-handers and no shield, so their kit reads Shock Infantry) |
| Near Harad | `shaghana` | assassin | no Near Harad troop is on the assassin list |
| Misty Mountain Orcs | `mistymountainorcs` | all | no tier named; its one troop is an elite shieldbearer, and its armies field goblin troops, which take the Goblins row |
| Blue Craig | `bluecraig` | all | no tier named |
| Khand | `battania` | all | no troop of its own: its armies field Rhun's troops, which take the `khuzait` row |
| Far Harad | `abanissa` | all | no troop of its own: its armies field Harad's troops |

**What the player sees** (slice 1b). Two encyclopedia pages show the specialties. Both read `TroopRoleResolver.SpecialtiesOf`, the lookup the battle scales by, so a page cannot disagree with a battle. With `Enable Troop Roles` off, neither shows anything.

- **A troop's page.** A second row under the Role line, in the tier's colour: "Legendary role", "Rare role" or "Uncommon role" (`taom_troop_tier_marker`, `{TIER} role`). It names the higher of the tier of the troop's function and the tier of its weight, and it shows only when one of the two has a tier; a hero and a troop with no role have none. The row is 24 px high and takes no space when it is hidden. It shares the Role line's hover, which now starts with one line for each tiered part, highest first and the function before the weight at one tier ("Legendary: Melee Infantry", then "Rare: Heavy troops"), and then the trait lines. The row shows no percent: the trait lines already show the scaled numbers. The marker is built from parts joined by the engine's comma (`TroopRoleDescriber.TierMarker`), so slice 2 can put "Assassin" before the tier.
- **A kingdom's page.** A section "Specialist roles" (`taom_troop_specialties_title`, a heading and no tier name) at the top of the overview's scrolling description, after the realm title that Realms inserts and before the kingdom's description. It has one row for each tier the kingdom's culture uses, in the order Legendary, Rare, Uncommon, each in its tier's colour: the functions in enum order, then the weights, then the assassin mark when the mark loaded (`TroopRoleResolver.HasAssassinMark`), joined by the engine's comma (for Isengard "Legendary: Berserker, Pike Infantry, Heavy troops", "Rare: Shock Infantry, Spear Infantry, Crossbowman, Beast Rider" and "Uncommon: Melee Infantry, Light troops, Medium troops, Assassin", the lines the Isengard test of `TroopRoleDescriberTierTests` pins). The culture is the page's own kingdom's `Culture`. A kingdom whose culture names no specialty (Khand, Far Harad, the Misty Mountain Orcs, Blue Craig and the others outside the table) has no section.
- **The colours.** Legendary `#FF8000FF` (orange), rare `#C28BFFFF` (purple) and uncommon `#6FD66AFF` (green), from `TroopRoleDescriber.TierColor`; a troop or role with no tier is Normal, drawn in pure white `#FFFFFFFF` (the maintainer, 2026-12-01; `TierColor` returned `#C4BBA4FF` for it before) and never named; a hidden row holds that white too, because Gauntlet cuts a bound colour string by `Substring` and an empty one throws. The colour is a view model string bound to `Brush.FontColor`, as the Fords command panel does; a new tier needs an enum value, a name key and a colour, and no prefab or brush edit.
- **"Heavy troops"** means the weight `heavy` only: an Extra Heavy or Colossal troop of a culture with the heavy specialty gets no tier from it, because the resolver keys the weight exactly.
- **The words** are seven keys (`taom_troop_tier_uncommon`, `taom_troop_tier_rare`, `taom_troop_tier_legendary`, `taom_troop_tier_marker`, `taom_troop_tier_row`, `taom_troop_specialty_weight`, `taom_troop_specialties_title`), registered by `tools/harvest_literal_loc_keys.py` and waiting for the project lead's language pass ([translation backlog](../localization/translation-backlog.md)). `taom_troop_tier_specialist` was replaced by the uncommon and rare keys in #1671.
- **Not yet:** nothing is open here. The realm card at character creation, planned as slice 4, is the kingdom selection screen, which has its Troops section ("The kingdom selection screen" under "Four tiers, nine functions"). The older screen behind the setting `FrontEndFactionScreen` off (`CharacterCreationCultureStage.xml`) has no Troops section, on purpose.

### The assassin mark (#1670 slice 2)

Slice 2 of [#1670](https://github.com/haterade22/TAOM/issues/1670): the troops the maintainer named as assassins (2026-11-30). The mark is not a function: each troop keeps his weight, his function and their rows, and adds one more row, and a second for a troop whose function shoots. Status: the data, the loader, the resolver, the tool gate, the C# gates and the page text are built and unit tested. No game run, and nobody has seen the marker (step 18 of "How to verify in game"). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`: `AssassinConfigReader` is static, and no registered type is new.

**The data.** One top-level block in `troop_roles.json`, and the name `assassin` in a culture's `specialties`:

```json
"assassins": {
  "traits": { "might": { "meleePercent": 15 }, "armorPiercing": { "share": 0.15 } },
  "rangedTraits": { "might": { "missilePercent": 15 }, "marksman": { "reloadPercent": 10 } },
  "troops": [ "gondor_ithilien_ranger", "urukhai_berserker", ... ]
}
```

- **The resolver.** `TroopRoleResolver.Resolve` marks a troop whose id is on the list, when the row loaded. It adds the row to the role's traits with `TraitMerge.Combine`, as two rows add, times the tier factor of the troop's own culture for `assassin` (`TierFactor`: 1.15 for uncommon, 1.3 for rare, 1.5 for legendary, one when the culture names no tier). The culture's `scale` and its `functions` factors never reach the row. The add comes before the override's `Replace`, so an override (a war beast's charge) still wins for what it names. The `rangedTraits` row (the missile might and the reload) is added the same way, at the same factor, only for a listed troop whose function shoots: archer, longbowman, crossbowman, hybrid archer, horse archer, mounted skirmisher or skirmisher (`TroopRoleResolver.Shoots`, review L7-1; #1671 added the longbowman, the hybrid archer and the mounted skirmisher). Of the 84 listed troops 33 shoot (18 archers, 9 longbowmen, 5 hybrid archers and one crossbowman); no listed troop is a mounted skirmisher, a beast rider does not shoot, and none of the four Gundabad warg archers is on the list. A listed troop with no generated row takes the `traits` row alone. The profile carries `IsAssassin`. A hero is never marked: `ResolveHero` does not read the list.
- **Loading.** `AssassinConfigReader` reads the block at the end of the hand file's load. A block that is JSON `null` is no block, with no warning. The whole block is skipped, with one warning and one count in `SkippedRows`, when it is not an object, has a member other than `traits`, `rangedTraits` and `troops`, has no `traits` row, has a `troops` that is not a list, or has a `traits` or `rangedTraits` row the trait reader refuses. `rangedTraits` is optional. In `troops`, an entry that is not a string or is blank, and an id named a second time, are skipped alone, with one count each.
- **The gates.** `python tools/troop_roles.py --check` (also with no game install) and two tests in `TroopRolesDataGateTests` refuse an id with no role in `troop_roles_generated.json`, an id named twice, and an id of a race under `classifier.raceRoles` (the trolls). The tool also checks the block's shape (a `rangedTraits` that is not a trait row is a problem), and that a culture which names `assassin` in its specialties has a listed troop of its own or of its pair. `TroopRolesDataGateTests.ShippedAssassins_TheMissilePartIsInTheRangedRowAlone` refuses a missile might or a marksman row in `traits` and anything but the missile part in `rangedTraits`, and the no-ids-in-code gate also reads the listed ids. `ShippedAssassinsResolveTests` pins the list exactly as the worksheet gives it (84 troops), and that the missile part reaches the 33 listed troops whose function shoots and none of the other 51.
- **The role decides the ranged part (the maintainer's choice of 2026-12-01, #1673).** The `rangedTraits` row goes to an assassin whose function shoots (`TroopRoleResolver.Shoots`), and to no other. Eleven assassins of other functions can throw and get the melee part only: `gundabad_berserker` and `gundabad_veteran_berserker` carry javelins, and since #1681 all nine chariot crews carry a thrown weapon in Item3 (the Iron Hills axe, a Rhun javelin, or the Jagged Throwing Spear `eastern_throwing_spear_1_t3` on `wainrider_swift_chariot` and `wainrider_warlord_chariot`, whose crafting template has a thrown usage). The chariots' missile might comes from the `charioteer` row, not from the mark; the two berserkers have none from their role. A flag by weapon was considered and rejected: a new data path in the tool, the game and the duel calculator for these troops.

**The numbers.** Each row times the factor; a listed troop's role rows add to these. The last two columns are the `rangedTraits` row, for a troop whose function shoots only.

| Culture's tier for `assassin` | Factor | Might, melee | Armour piercing | Might, missile (shooters) | Reload (shooters) |
|---|---|---|---|---|---|
| none (Rhun, Anduin Vale, Arthedain) | 1 | +15% | 0.15 | +15% | 10% faster |
| uncommon (Isengard, Erebor) | 1.15 | +17.25% | 0.1725 | +17.25% | 11.5% faster |
| rare (Gundabad, Mirkwood and their pairs) | 1.3 | +19.5% | 0.195 | +19.5% | 13% faster |
| legendary (Gondor, Harad, Mordor, Dol Guldur and their pairs) | 1.5 | +22.5% | 0.225 | +22.5% | 15% faster |

The calculator: a listed troop's melee might is 15 times the factor, his armour piercing 0.15 times the factor, each added to his role rows' own; when his function shoots (the list above), his missile might is 15 times the factor and his reload 10 times the factor, added the same way; otherwise neither.

Example: `gondor_ithilien_ranger`, a light hybrid archer of Gondor (hybrid archer legendary, assassin legendary): melee might 30 (the hybrid archer's 5 and the mark's 15, times 1.5), missile might 22.5, armour piercing 0.345 (the hybrid archer's 0.08 and the mark's 0.15, both times 1.5) and reload 21% faster (4 and 10, times 1.5), since #1681. His page rounds the missile might to 22, the even neighbour of 22.5. Before the worksheet he was a rare bowman with might 19.5, piercing 0.26 and reload 23.4%.

**The list** (84 troops, 33 of them shooters; the tier is the one their culture gives the mark). The worksheet of 2026-12-01 took out `isengard_orc_berserker` and put in 11: `anduinvale_bear_warden`, `arthedain_ranger`, `arthedain_ranger_captain`, `arthedain_ranger_of_the_north`, `arthedain_steel_bowman`, `arthedain_veteran_ranger`, `gondor_ith_moon_guard`, `gondor_ith_sharpshooter`, `harad_serp_archer`, `harad_serp_marksman` and `mirkwood_palaceguard`.

| Kingdom | Tier | Troops |
|---|---|---|
| Gondor | legendary | `gondor_brv_archer`, `gondor_brv_bowman`, `gondor_brv_ranger`, `gondor_brv_scout`, `gondor_brv_shadowbow`, `gondor_brv_shadowhunter`, `gondor_brv_vet_archer`, `gondor_da_swan_knight`, `gondor_ith_moon_guard`, `gondor_ith_sharpshooter`, `gondor_ithilien_ranger`, `gondor_mt_captain`, `gondor_mt_fountain_guard`, `gondor_mt_longbowman`, `gondor_mt_sergeant`, `gondor_mt_sharpshooter`, `gondor_mt_trainee`, `gondor_mt_veteran` |
| Harad | legendary | `fow_harad_elephant_rider`, `fow_harad_mumakil_rider`, `harad_elephant_rider`, `harad_mumakil_rider`, `harad_serp_archer`, `harad_serp_guard`, `harad_serp_marksman` |
| Mordor | legendary | `mordor_num_archer`, `mordor_num_cavalry`, `mordor_num_infantry`, `mordor_num_initiate`, `mordor_num_knight`, `mordor_num_marksman`, `mordor_num_shadowbow`, `mordor_num_temple_guard`, `mordor_num_temple_knight`, `mordor_num_vet_archer`, `mordor_num_vet_cavalry`, `mordor_num_vet_infantry`, `mordor_num_warden` |
| Dol Guldur | legendary | `dg_khamul_shadow_bowman`, `dg_khamul_shadow_guard`, `dg_khamul_shadow_knight`, `dg_khamul_shadow_reaper`, `dg_khamul_veiled_guard`, `dg_khamul_veiled_knight`, `dg_khamul_veiled_marksman`, `dg_khamul_veiled_reaper` |
| Mirkwood | rare | `mirkwood_borderwardens`, `mirkwood_militia_archer`, `mirkwood_militia_veteran_archer`, `mirkwood_palaceguard`, `mirkwood_sentinels`, `mirkwood_stalkers_boss`, `mirkwood_thingolheir` |
| Gundabad | rare | `gundabad_berserker`, `gundabad_lurker`, `gundabad_snow_wolf_rider`, `gundabad_tracker`, `gundabad_veteran_berserker` |
| Isengard | uncommon | `isengard_orc_warg_raider_v2`, `isengard_orc_warg_ravager_v2`, `isengard_orc_warg_rider_v2`, `isengard_orc_warg_scout_v2`, `orc_warg_enforcer`, `orc_warg_lieutenant`, `orc_warg_overseer`, `orc_warg_scout`, `urukhai_berserker`, `urukhai_nazg_hai`, `urukhai_veterancrossbowman` |
| Erebor | uncommon | `ironpass_ram_chariot`, `ironpass_steel_chariot`, `ironpass_war_chariot` |
| Rhun | none | `rhun_khamul_black_chariot`, `wainrider_raider_chariot`, `wainrider_sun_chariot`, `wainrider_swift_chariot`, `wainrider_war_chariot`, `wainrider_warlord_chariot` |
| Arthedain | none | `arthedain_ranger`, `arthedain_ranger_captain`, `arthedain_ranger_of_the_north`, `arthedain_steel_bowman`, `arthedain_veteran_ranger` |
| Anduin Vale | none | `anduinvale_bear_warden` |

The tier of a troop is that of the culture in his troop file, so a troop of another culture on a kingdom's line takes his own culture's tier.

**Left out.** The trolls (`cave_troll`, `hill_troll`, `gundabad_mountain_troll` and every troop of a race under `classifier.raceRoles`): Troll Strikes replaces a troll's swing damage after the trait, so the might would be a false line on his page, and the gate refuses them. Shaghana's Red Serpent Guard (`harad_redserp_guard`): Shaghana is Near Harad, whose only named assassins are berserkers it does not have (the maintainer's correction 4).

**What the mark does not act on.**

- **A chariot's or a mount's charge.** A horse charge blow (`IsHorseCharge`) takes its own branch in the damage hook, which reads the ram alone (`TroopRoleHooks.RamCharge`, slice 3), so the might adds nothing to a chariot's impact or a horse's bump, and armour piercing gets no man to read for a mount. On the chariot troops the mark acts on the crewman's own weapon blows and shots.
- **A creature mount's scripted blows outside a Fords of War match.** A war beast's trample and a warg's bite write their damage outside the damage model (`CustomAttacksUtils.TakeDamage`), and `TroopRoleHooks.TrampleCharge` gives the trample only the beast's charge. Inside a Fords of War match, `FordsScriptedBlows` sends every such blow through the damage model with its attacker, and `WargAttackService` names the warg's rider as the attacker of its bite; so there the might of a man on a war beast or a warg does act on the trample and the bite. Armour piercing still does not reach a scripted blow.
- **A troop whose function does not shoot.** The missile part is in its own row (`rangedTraits`, review L7-1 of 2026-12-01), so a berserker, a chariot, a war beast's rider, a shieldbearer or a shock cavalry rider on the list shows no missile might line from the mark and no reload line (a chariot's missile might line comes from the `charioteer` row since #1681), and takes no marksman stat pass (design rule 12: a trait line on a page is true for that troop). The function decides, not the kit: a listed troop whose kit carries a spare bow but reads melee takes no missile part. In the shipped list 33 troops take it and 51 do not. A kit read of the first 50 (2026-12-01, before the worksheet) found no launcher troop among them; it was not repeated for the troops the worksheet added.

**What the player sees.** The troop page's marker row under the Role line reads "Assassin" (`taom_troop_assassin`) in the legendary orange, and "Assassin, Uncommon role", "Assassin, Rare role" or "Assassin, Legendary role" when the troop's role has a tier too: the mark goes first, joined by the engine's comma, and its orange outranks a rare role's purple (`TroopRoleDescriber.MarkerColor`). The mark adds no hover line of its own: the trait lines already show the summed might, piercing and reload. A kingdom page whose culture names `assassin` lists "Assassin" last in that tier's row ("Legendary: Shock Cavalry, Hybrid Archer, Assassin" for Gondor, "Legendary: Heavy troops, Assassin" for Dol Guldur). A kingdom with listed troops and no `assassin` specialty (Rhun, Anduin Vale and Arthedain) shows no "Assassin" on its page. With `Enable Troop Roles` off, nothing shows. The new key waits for the lead's language pass ([translation backlog](../localization/translation-backlog.md)).

**Cost.** Resolve time only: one set lookup per troop and one `Combine` for a listed troop (two for one whose function shoots), cached per character with the rest of the profile. A blow reads the merged traits as before, and pays nothing more. The stat models: the `rangedTraits` row gives a `marksman` trait to a listed troop whose function shoots, who has one from his role row already; a listed troop of any other function gets none from the mark, so the marksman stat pass (`TroopRoleHooks.ApplyStats` in `TroopRoleHooks.Marksman.cs`) and its check line are unchanged by the mark for him.

### War machines (#1670 slice 3)

Slice 3 of [#1670](https://github.com/haterade22/TAOM/issues/1670): the war machine function for the nine chariot troops, and its two traits. It was one function, `machinery`, shown as "War Machine" until #1671 and as "Charioteer" after. #1671 slice 2 split it in two: `charioteer` ("Charioteer") for the six chariots of Rhun and `machinery` ("Machinery") for the three ram chariots of the Iron Hills. His word of 2026-12-01, night: "Rams should be chariots." So all nine are charioteers and `machinery` has no troop ("The three weights, stamina under a tier, Charioteer and Machinery (#1671 slice 2)" below). Both are war machines, and this section holds for each, with the numbers of slice 2 where they differ. Status: the data, the tool, the loader, the merge, the builder, the service, the hook, the counts and the page text are built and unit tested. No game run (step 19 of "How to verify in game"). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`: no registered type is new.

**Who is a war machine.** The two chariot mount items are rows under `classifier.mountRoles` with a function and no weight:

```json
"taom_chariot_a": { "function": "charioteer" },
"taom_ram_chariot_a": { "function": "charioteer" }
```

`tools/troop_roles.py` gives such a troop the function and keeps the weight its kit gives. Nine troops, all charioteers (six of Rhun and, since 2026-12-01 night, the three of Erebor, which were machinery from #1671 slice 2): six of Rhun (`wainrider_raider_chariot`, `wainrider_war_chariot`, `wainrider_sun_chariot`, `wainrider_swift_chariot`, `wainrider_warlord_chariot`, `rhun_khamul_black_chariot`) and three of Erebor (`ironpass_ram_chariot`, `ironpass_war_chariot`, `ironpass_steel_chariot`). By the worksheet of 2026-12-01 their weights are light for `wainrider_war_chariot` and `wainrider_raider_chariot`, medium for `wainrider_sun_chariot` and `wainrider_swift_chariot`, and heavy for `wainrider_warlord_chariot`, `rhun_khamul_black_chariot` and the three Iron Hills chariots (slice 3 had `wainrider_war_chariot` and `ironpass_ram_chariot` heavy and the other seven medium). These nine were shock cavalry, and they are the only rows of `troop_roles_generated.json` that changed in slice 3.

**The row** (the `charioteer` row; since #1671 slice 2 the `machinery` row equals it except for the missile might of #1681, with a mount weakness of 200 again since the maintainer's correction of 2026-12-01).

```json
"charioteer": {
  "chargeImpact": { "minSpeed": 5.0, "fullSpeed": 10.0, "damagePercent": 30, "knockdownChance": 0.0 },
  "ramCharge": { "damagePercent": 100 },
  "mountWeakness": { "missilePercent": 200 },
  "might": { "missilePercent": 5 }
}
```

- `chargeImpact` is the shock cavalry row's, so the crewman's own weapon blows act as before.
- `ramCharge.damagePercent` is from 0 to 500 (`TraitValidator.RamChargeMax`). It is scaled by the culture factor, and two rows add.
- `mountWeakness.missilePercent` is from 0 to 500 (`TraitValidator.MountWeaknessMax`). It is never scaled, and where two rows name it the larger stands (`TraitMerge`): the animals of a culture with a tier are no weaker.
- A dynamic entry may carry neither (`TraitValidator.DynamicProblem`).

**Specialties, conditions and slots.** `charioteer` is legendary for `khuzait`, `rhun_raiders`, `erebor` and `erebor_warriors` (Erebor's two rows named `machinery` from slice 2 to 2026-12-01 night, and before slice 2 all four named it; rare until the worksheet of 2026-12-01). Rhun's steppe and plain entry names `charioteer` beside its other mounted functions (+8% melee and missile might). The player's formations put a charioteer or a machinery troop in HeavyCavalry in the field and HeavyInfantry in a siege. Shock Cavalry left HeavyCavalry for Cavalry on 2026-12-01 (night), so the chariots now share the slot with the beast riders ("Formations by role").

**The numbers** (every chariot's culture makes the war machine a specialty, legendary since the worksheet of 2026-12-01, factor 1.5, and 1.3 before; `ShippedMachineryResolveTests` pins them):

| Trait | Row | Resolved |
|---|---|---|
| Ram | +100% | +150%: the horse charge does 2.5 times the engine's damage |
| Charge, the crewman's weapon | +30% between 5 and 10 m/s | +45% |
| Mount weakness | +200% | +200%: a missile does 3 times its damage to the animals of both |

The assassin mark of slice 2 still adds its `traits` row to all nine, and not its `rangedTraits` row: a war machine is no function that shoots. Rhun names no tier for it, so it adds at one there; Erebor names it uncommon, so it adds at 1.15 for the three Iron Hills chariots.

**The hook.** `TroopRoleHooks.ScaleDamage` asks `collision.IsHorseCharge` right after the call count and before its decline, and sends a horse charge to `RamCharge` (`TroopRoleHooks.Machinery.cs`). That returns the damage unchanged when no agent was hit, the charge was blocked with a shield, the attacker is no mount, the mount's rider has no ram, or the mount is no war machine's (review L5-1); else it returns the damage times one plus the percent over 100 (`TroopRoleService.RamDamage`). The mount is the attack's `AttackerAgent` on a horse charge, and its item is the Horse slot of its spawn equipment (`TroopRoleRuntime.MountItemOf`), which `Mission.SpawnAgent` and `SpawnMonster` fill with the mount's own item (Mission.cs:4319-4325, 4445-4450). The war machine items are the `classifier.mountRoles` rows whose function is `machinery` or `charioteer`, read by `WarMachineMountReader` (no item id in C#). The cost: one managed read of the mount's spawn equipment and one set lookup, only for a horse charge whose rider has a ram and a missile at a mount whose rider has a weakness; any other blow pays nothing more. `Declined` still holds the horse charge, so the knockdown roll and the ward stay out of it. Two source pins in `MachineryTraitTests` hold both facts. The summary of `TroopRoleHooks.Machinery.cs` lists each step of both damage models that the larger number meets after the hook.

For a missile at a mount, the hook reads the rider's profile before its early return (`beastProfile`, `TroopRoleHooks.cs`); for a melee blow at a mount it reads it after the early return, only when the blow goes on. `TroopRoleService.MountWeaknessPercent` gives the rider's percent for a missile at a war machine's mount (the attack's `VictimAgent`, read only for a missile at a mount whose rider has a weakness), and the service multiplies it as one more factor after the bane and the spear factors. A melee blow at the animal, a missile at the crewman, a riderless animal, an animal whose rider has no weakness and a plain horse a crewman rides are unchanged. The ward and the rider's own victim traits stay off the mount, as before.

**Counts.** The damage line ends `... bane=<n> ram=<n> mountweak=<n>`. `ram=` counts the horse charges of a war machine's mount whose rider has a ram, and never adds to `charge=`, which keeps counting the weapon charge alone; a ram blow counts as a call. `mountweak=` counts the missiles at a mount whose damage the weakness raised. `tools/ingame_checks/1649.toml` reads both.

**The page.** The Role line read "Heavy War Machine" or "Medium War Machine" (since #1671 "Heavy Charioteer" or "Medium Charioteer", and from slice 2 to 2026-12-01 night "Heavy Machinery" for the Iron Hills ram chariots, which read "Heavy Charioteer" since), and two trait lines follow the charge: "Ram charge: +150% damage to whatever it runs down" and "Its animals are weak to missiles: they take 200% more damage". The four keys (`taom_troop_function_machinery`, `taom_troop_function_charioteer`, `taom_troop_trait_ram`, `taom_troop_trait_mount_weak`) wait for the lead's language pass ([translation backlog](../localization/translation-backlog.md)).

**Known limits** (from the code and the data; no game run):

- **The charge rules already floor every man a chariot hits.** `ChargeKnockdownService` floors a man at a weight ratio of 6 or more and a charge speed of 0.4 times the reference 4.3 m/s, so from 1.72 m/s, whatever his knockdown resistance (`chargeKnockdown` in `combat_mechanics_config.json`). The ram adds no roll of its own. The service's other branch reads the blow's damage after the model, so a ram makes that branch floor a man more often.
- **A Custom Battle charge's magnitude is 2.5 times a campaign one.** The engine writes `MountChargeDamage` as the harness charge times 0.004 in the campaign (`SandboxAgentStatCalculateModel.cs:914`) and times 0.01 in a Custom Battle (`CustomBattleAgentStatCalculateModel.cs:48`). That is the charge's magnitude; against armour the damage is a little more than 2.5 times, because the blunt damage the magnitude becomes has an armour term. The ram multiplies either, so a test run must name its mode.
- **Rhun's culture charge factor multiplies the ram.** `MountChargeDamageApplier` multiplies a mount's charge damage by its rider's culture factor before any blow: `khuzait` 1.4, `erebor` 1.0 (`chargeDamage` in `combat_mechanics_config.json`). A Rhun chariot's horse charge is about 3.5 times the engine's base (1.4 x 2.5), and an Erebor chariot's 2.5 times.
- **The traits follow the chariot** (review L5-1 of 2026-12-01). Both need the rider's role and the mount's item: a chariot crewman whose chariot died and who takes a free horse gives that horse neither, and a lancer who takes a free chariot gives it neither, because he has no ram or weakness of his own. Before the fix both were read from the rider alone.
- **The weakness counts every missile**: arrows, bolts, javelins and stones alike.
- **A string id read.** `IsWarMachineMount` looks the mount's item id up in a set of strings. It runs on the horse-charge blow of a rider who has the ram (`RamCharge`) and on a missile hit at a mount whose rider has a mount weakness (`ScaleDamage`), and on no other blow. The cost is accepted, because both are gated to chariot blows.

**Game runs owed** (step 19 of "How to verify in game"). A battle with Rhun's chariots against foot troops: the damage line shows `ram=` above 0 while `charge=` does not grow by the same count. A battle with archers against the chariots: `mountweak=` above 0. A person watches the horse charge of a chariot and the losses of its animals under arrows, in a campaign battle and in a Custom Battle. Whether the chariot rig reaches `Mission.ChargeDamageCallback` like a horse is UNVERIFIED: no run has shown a ram blow yet.

### Variants (#1691)

The guard merged into the shieldbearer and the cataphract into shock cavalry ([#1691](https://github.com/haterade22/TAOM/issues/1691)). A function row can carry a `variants` table: small trait rows that some troops of the function get in addition to the function row.

- **The rule** is in the tool-only block `classifier.variants` of `troop_roles.json`. A troop gets each variant of its function whose every condition holds: `tierFrom` (the engine tier of its level is at least this), `mainWeapon` (the weapon class its kit mostly uses, as `function_of` reads it, so a side polearm does not count) and `weight` (its final weight, an override included).
- **The names** are written by `python tools/troop_roles.py --apply` into the troop's row of `troop_roles_generated.json` (`"variants": ["elite", "spear"]`, sorted). A troop with no variant has no member, so every other row is as it was.
- **The traits** of a variant are under `functions.<function>.variants` in `troop_roles.json`. `TroopRolesConfigProvider.LoadVariants` reads each as any trait row: a bad one is skipped, warned and counted, the function row stays, and a `conditional` entry is refused. `TroopRoleResolver.RoleTraits` adds each variant of the troop to the function row at factor one, before the culture's factor, so a tier multiplies the sum: a rare shieldbearer with `elite` has a ward of (0.4 + 0.1) x 1.3 = 0.65. A hero takes no variant.
- **The gate** is `python tools/troop_roles.py --check`: the two blocks name the same variants, each rule is legal, each variant reaches a troop, and a generated row names only variants its function has.

| Variant | Rule | Adds to the function row | Troops |
|---|---|---|---|
| `shieldbearer.elite` | engine tier 7 and up | missile ward +0.1, rally 1.5 morale a second within 8 m to 70, knock-back resist 30, fear resist 25 | 41 (37 alone, 4 with `spear`) |
| `shieldbearer.spear` | main weapon a polearm | the spear row's +30% against riders and beasts, set spear 40 with a 0.35 rear chance, reach | 13 (9 alone, 4 with `elite`) |
| `shock_cavalry.heavy` | final weight heavy | dismount resist 30 | 31 |

Counts: 70 shieldbearers (47 old guards and 23 old shieldbearers) and 86 shock cavalry troops (9 old cataphracts and 77 lancers), from `troop_roles_generated.json`; `python tools/troop_roles.py` prints each role and each variant with its troops. No troop changed its weight and none changed its function except by the two merges.

**What changed for a troop.** 72 of the 156 troops change a resolved trait (checked by comparing every troop before and after, with only these 72 differing):

- The 32 old guards of tier 7 and up keep every number.
- The 15 old guards below tier 7 lose the rally, the knock-back and the fear resistance, and 13 of them a part of the missile ward (`imladris_swordguard` 0.75 to 0.60, `orthanc_guard` 0.50 to 0.40; `eredluin_halls_warden` and `eredluin_ironbound_warden` stay at 0.75). Two of the 15, `angaladh_forest_guard` and `angaladh_ironwood_guard`, carry a spear and gain the `spear` variant.
- All 23 old shieldbearers change. Eleven carry a polearm as the main weapon and gain the `spear` variant (four of them also become `elite`). The other 12 are one-handed and lose the +30% against riders (the issue's order: main weapon only); five of them become `elite`. Eight of those 12 carry a side polearm in every battle set: with the MCM option "Polearms Against Cavalry" on they still draw it against riders in a field battle, now without the +30%.
- 24 heavy lancers gain dismount resistance and 10 lancers gain charge, because Shock Cavalry is now legendary in Rhun and Gondor (the merged tier is the higher of the two). One old cataphract gains by a tier too: `harad_pz_dune_cataphract` has charge and dismount resist 39 in place of 30, because Harad names Shock Cavalry rare and never named the cataphract. `dragon_wrath_ash_knight` and `wainrider_khans_chosen` are medium and lose the dismount resistance 45.
- **AI lines set their spears in more armies.** A formation of the AI braces, squares or screens against riders when at least 30 percent of its men, and at least eight, hold the set spear (`SpearBraceRules.IsSpearFormation`, option Enable AI Spear Brace). The `spear` variant raises the holders from 191 troops to 204. By the average stacks of the party templates the infantry of seven lord templates crosses the line: two of Rivendell (0 percent to 31 and 38), four of Mirkwood (19 to 28 percent, to 39 to 52) and the one of Angaladh (29 to 51). The 13 troops were spear infantry before the worksheet of 2026-12-01. Such a formation also runs the two enemy scans of that behaviour. How the mixed armies of a real battle land is UNVERIFIED. The player's own formations do not change.
- The spear row's +10% pierce resistance while braced does not come back with the `spear` variant: it is a conditional entry, and a variant holds none.

**Cost.** A role is resolved once for each character and kept in `TroopRoleCache`. A variant adds one or two `TraitMerge.Combine` calls at that first resolve. Nothing new runs per frame, per hit or per agent; the AI spear behaviour, which exists, acts in more formations (above).

**Undo.** Revert the commit: no save, setting or live module file holds any of it. In data only: change a `tierFrom`, or delete a variant from both blocks, then run `python tools/troop_roles.py --apply`.

### Guard and line review (#1670 slice 5)

Since #1691 the `guard` function no longer exists: its 47 troops are shieldbearers, and the 32 of tier 7 and up keep every number through the `elite` variant. This section keeps the words of slice 5.

Slice 5 of [#1670](https://github.com/haterade22/TAOM/issues/1670), on the maintainer's word of 2026-11-30: "review the Line Guard and Line Infantry troops and ensure we have a healthy number in each of the kingdoms we put them at legendary for... but maybe even overall". Status: data and tests; no game run. Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`.

**Guards.** A guard exists only by an override row (`overrides` in `troop_roles.json`). Slice 5 adds 25 rows `{ "function": "guard" }`, for 40 guards in all. Before each row went in, the troop was checked against the rule of the `_overrides` note (2026-12-01): it is in `troop_roles_generated.json`, its kit gives it `line` today, it is on foot, and it carries a shield in every one of its battle sets. All 25 passed. `python tools/troop_roles.py --apply` then changed those 25 rows from line to guard and no other row. The tool test `test_every_guard_override_in_the_repo_is_a_foot_troop_with_a_shield_in_half_his_sets` (named `..._whose_kit_is_line` in slice 5) holds the rule for all 40 (it reads the kits from the game install). Rivendell and Lindon now have guard troops, so `guard` is a rare specialty of both; it left the waiting table. The worksheet of 2026-12-01 changed the rule and the count: a guard now needs a shield in half his battle sets whatever his main weapon, and the data holds 47 guards ("The worksheet of 2026-12-01 (#1671)"). The tables below are the state of slice 5, with its tiers and counts.

Counts are of each culture id alone, from `troop_roles_generated.json` and the culture in each troop's file, 2026-12-01. A new guard of slice 5 is marked +.

| Kingdom | Culture id | Guard tier | Guards before | Guards after | Troops with a role | Guards |
|---|---|---|---|---|---|---|
| Erebor | `erebor` | legendary | 2 | 6 | 68 | `erebor_noble_royal_warden`, `iron_hills_noble_royal_warden`, +`erebor_noble_gate_warden`, +`iron_hills_noble_gate_warden`, +`erebor_noble_shield_guard`, +`iron_hills_noble_shield_guard` (heavy) |
| Isengard | `isengard` | none since #1671 (legendary when counted) | 1 | 3 | 52 | `orthanc_bodyguard`, +`orthanc_warden`, +`orthanc_guard` |
| Blue Mountains | `eredluin` | legendary | 1 | 3 | 27 | `eredluin_kings_guard`, +`eredluin_ironbound_warden`, +`eredluin_halls_warden` (all three heavy) |
| Rivendell | `rivendell` | rare (new) | 0 | 2 | 30 | +`battlemaster_of_the_first_age`, +`imladris_swordguard` |
| Lindon | `lindon` | rare (new) | 0 | 2 | 30 | +`lindon_battlemaster_of_the_first_age`, +`lindon_imladris_swordguard` |
| Mordor | `mordor` | rare | 1 | 3 | 65 | `mordor_num_temple_guard`, +`mordor_num_warden`, +`mordor_uruk_captain` |
| Gondor | `gondor` | rare | 1 | 7 | 187 | `gondor_mt_fountain_guard`, +`gondor_da_swan_guard`, +`gondor_pel_anchor_guard`, +`gondor_mt_captain`, +`gondor_ith_captain`, +`gondor_lin_high_guard`, +`gondor_leb_sea_guard` |
| Rhun | `khuzait` | rare | 1 | 4 | 120 | `dragon_wrath_ash_shieldguard`, +`dragon_wrath_obsidian_shieldmaster`, +`loke_rim_gilded_shieldguard`, +`darkhun_ironbound` |
| Dol Guldur | `dolguldur` | rare | 1 | 3 | 50 | `dg_khamul_shadow_guard`, +`dg_khamul_veiled_guard`, +`dg_uruk_black_guard` |
| Gundabad | `gundabad` | rare | 2 | 2 | 46 | `gundabad_chosen_of_tharzog`, `gundabad_bolgs_ironfang` |
| Goblins | `goblin` | none | 2 | 2 | 28 | `goblin_chosen_of_tharzog`, `goblin_bolgs_ironfang` |
| Dale | `sturgia` | none | 1 | 1 | 35 | `dale_royal_guard` |
| Misty Mountain Orcs | `mistymountainorcs` | none | 1 | 1 | 1 | `mistymountainorcs_bolgs_ironfang` |
| | `bluecraig` | none | 1 | 1 | 1 | `bluecraig_bolgs_ironfang` |

Every new guard is medium except the three heavy ones named above (`iron_hills_noble_shield_guard`, `eredluin_ironbound_warden`, `eredluin_halls_warden`). The guard row's ward resolves to 0.75 for a legendary guard (0.5 x 1.5; a heavy one reaches the cap, "The ward's cap" above), 0.65 for a rare guard and 0.5 with no tier (Isengard's guards, since #1671). Three new guards are also on the assassins list and keep the mark: `mordor_num_warden`, `gondor_mt_captain` and `dg_khamul_veiled_guard`. The cultures not in the table have no guard override; slice 5 took the design's list of 25 and searched no further.

**Line infantry** cannot be given by a row: a troop is line by its kit (a one-hander and a shield in half its battle sets or more). So the slice reports the low counts and changes none. Each new guard was a line troop, so a culture's line count fell by its number of new guards.

| Culture id | Line specialty | Line before | Line after |
|---|---|---|---|
| `erebor` | legendary | 26 | 22 |
| `isengard` | uncommon (legendary when counted) | 15 | 13 |
| `eredluin` | legendary | 9 | 7 |
| `gondor` | rare | 64 | 58 |
| `khuzait` | rare | 31 | 28 |
| `mordor` | rare | 19 | 17 |
| `gundabad` | rare | 8 | 8 |
| `dolguldur` | rare | 9 | 7 |
| `goblin` | rare | 4 | 4 |
| `umbar` | rare | 4 | 4 |
| `rivendell` | rare | 5 | 3 |
| `lindon` | rare | 5 | 3 |
| `lothlorien` | rare | 3 | 3 |
| `aserai` (Harad) | rare | 3 | 3 |

The low ones where the line is a specialty: Lorien 3, Harad 3, Rivendell 3, Lindon 3, Goblins 4 and Umbar 4; the legendary and uncommon line cultures (Erebor, the Blue Mountains and Isengard) keep 7 or more. Overall, cultures with no line specialty and four line troops or fewer: `mirkwood` 4, `shaghana` 4, `rhudaur` 3, `feral_orcs` 3, `angaladh` 2, `dorwinion` 2, `southrhovanion` 2, and none in `arthedain`, `cardolan` and `wild_trolls` (the two troll bandit troops, both beasts). Left out of both lists are the cultures with one troop that has a role: `dunland_raiders` (1 line troop), and `bluecraig`, `mistymountainorcs`, `mirkwood_stalkers`, `gundabad_raiders`, `erebor_warriors`, `gondor_soldiers`, `harad_raiders`, `rhun_raiders` and `umbar_corsairs` (0 line troops; the last six have line as a specialty, legendary for `erebor_warriors`). `battania` and `abanissa` have no troop with a role. A culture gets more line troops only by a kit change in its troop file. Recount with `python -c "import sys,json,collections;sys.path.insert(0,'tools');import troop_roles as t;c=t.troop_cultures(t.MODULEDATA_DIR);g=json.load(open('Main/_Module/ModuleData/troop_roles/troop_roles_generated.json',encoding='utf-8'))['troops'];print(sorted(collections.Counter((c.get(k),r['function']) for k,r in g.items() if r['function'] in ('line','guard')).items()))"`.

### Four tiers, nine functions, role codes and the kingdom screen (#1671)

[#1671](https://github.com/haterade22/TAOM/issues/1671) follows #1670, on the maintainer's word of 2026-12-01. Status: the data, the tool, the C#, the two screens and their tests are built; the checks listed under "How to verify in game" (20 to 33, 31 dropped) are owed and nothing here has been seen in a game. The in-game look of the troop tree card and of the Troops section is the maintainer's to check.

**The tiers.** Four tiers replace two. The factor of a tier is the number under its key in `specialtyTiers`, read at load; no code holds one.

| Tier key | Factor | Colour | Name on a page |
|---|---|---|---|
| none | 1.0 | pure white `#FFFFFFFF` | Normal, never named |
| `uncommon` | 1.15 | green `#6FD66AFF` | Uncommon |
| `rare` | 1.3 | purple `#C28BFFFF` | Rare |
| `legendary` | 1.5 | orange `#FF8000FF` | Legendary |

The key `specialist` is gone from the data, and `TroopRoleNames.TryTier` refuses it. Every `specialist` in a culture's `specialties` became `rare`, so no kingdom's factor changed through the rename. Isengard's factors changed for another reason (below). Every list on a page runs Legendary, Rare, Uncommon (`SpecialtyLines` and `TierLines` sort by the enum, descending). The troop page marker reads "Uncommon role", "Rare role" or "Legendary role". `tools/troop_roles.py` takes the three names in `TIER_NAMES`.

**The nine new functions** (eight since #1691: the cataphract merged into shock cavalry). Each has an enum member (appended after `Machinery`; `Charioteer` was appended after `Longbowman` in slice 2), a page name, a trait row, a code and a formation row for the player's troops (the beast rider has a field row and no siege row).

| Function | Page name | Trait row | Field and siege formation | Troops today |
|---|---|---|---|---|
| `beast_rider` | Beast Rider | the shock cavalry charge (30% between 5 and 10 m/s, no knockdown roll) and fear resist 50% | HeavyCavalry, none (the engine's class in a siege) | 49, by mount (the `beast_rider` rows of `python tools/troop_roles.py --check`) |
| `outrider` | Outrider | stamina pool 1.1, recovery 1.1 | Cavalry, Infantry | 11 |
| `mounted_skirmisher` | Mounted Skirmisher | stamina pool 1.1, recovery 1.1; since #1681 missile might +10% | Cavalry, Infantry | 5 |
| `pike` | Pike Infantry | the spear row, with set spear +50% and rear chance 0.45 (spear: 40% and 0.35) | LightCavalry, Skirmisher | 24 |
| `shieldbearer` | Shieldbearer | missile ward 40%, knockdown resist 30%, 25% less missile damage in the order Shield Wall; the variants `elite` and `spear` add to it ("Variants (#1691)") | Infantry, Infantry | 70 |
| `dual_wielder` | Dual Wielder | stamina pool 1.1, recovery 1.1 | Infantry, Infantry | none |
| `hybrid_archer` | Hybrid Archer | since #1681 armour piercing 8%, reload 4% faster, melee might +5% (the archer row until then) | Ranged, Ranged | 14 |
| `longbowman` | Marksman | the archer row (armour piercing 5%, reload 8% faster) and, since #1680, range 8% ("Longbow range (#1680)") | Ranged, Ranged | 24 |

The rows are in `troop_roles.json` under `functions` and the slots under `playerFormations`; the troop counts are from `troop_roles_generated.json` on 2026-12-01, after the worksheet. The renames change the page name only: `line` is Melee Infantry, `bowman` Archer, `shock_cavalry` Lancer, `melee_cavalry` Cuirassier and `machinery` Charioteer (since #1691 `shock_cavalry` is Shock Cavalry, `melee_cavalry` Melee Cavalry and `longbowman` Marksman; since #1671 slice 2 `machinery` is Machinery again and `charioteer` is Charioteer). A renamed English default stales its 12 translations until the lead's language pass.

**The hand-assigned roles** (eight until #1691, which merged the cataphract into shock cavalry). The maintainer sets the troops of outrider, cataphract, mounted skirmisher, pike, shieldbearer, dual wielder, hybrid archer and longbowman himself, from a worksheet. His worksheet of 2026-12-01 gave troops to seven of the eight (outrider 11, cataphract 9, mounted skirmisher 5, pike 24, shieldbearer 23, hybrid archer 14, longbowman 24); no troop is a dual wielder yet. Each is a row under `overrides`, and the culture tiers that name these roles are in the culture table. `python tools/troop_roles.py --check` still fails a specialty that reaches no troop. To give a troop one of the eight, add an override row and run the tool; `build_roles` holds each to a kit rule (`_hand_role_problem`):

- A foot function (pike, shieldbearer, dual wielder, hybrid archer, longbowman) refuses a troop that rides, and a rider function (outrider, mounted skirmisher) refuses one on foot.
- Pike needs a polearm in every battle set and the polearm as the kit's main class (the way `function_of` reads a spear troop), shieldbearer a shield in every set, hybrid archer a bow or crossbow in every set and longbowman a bow in every set. Mounted skirmisher needs a throwing weapon in half the battle sets or more, and at least one battle set. Outrider and dual wielder have no kit rule beyond foot or rider.
- Pike, shieldbearer, dual wielder and outrider refuse a kit with a launcher in every battle set, because the game would drop such a troop from the shooters and move its formation. The tool holds no table of which old function a role may replace.
- An override naming one of the seven on a character whose role a race or a mount gives is a problem.
- A `beast_rider`, `charioteer` or `machinery` override is refused unless the troop's mount row gives that function. A `beast` override is refused unless a race or a mount row fixes the character's role, which means a creature, or the same override names a weight (a deliberate, whole role: the Bear-warden, a man, is an extra heavy beast).

**Beast and beast rider.** The maintainer's rule (2026-12-01): "Anything with a hidden rider or is riderless (Troll) is a beast. Anything with a rider (spiders, wargs, etc) is a beast rider." So `beast` is the 7 trolls, the 3 brood husks and, by the maintainer's hand, the Bear-warden (11 in all), and a creature with a visible rider, a war beast troop among them, is a beast rider by its mount.

- **Mounts.** 17 creature mount items are rows under `classifier.mountRoles` with `{ "function": "beast_rider" }` and no weight: `warg_brown`, `warg_dark`, `warg_albino`, `fell_warg`, `dire_wolf_grey`, `dire_wolf_white`, `dire_wolf_black`, `dire_wolf_brown`, `taom_war_ram_a`, `taom_war_ram_b`, `taom_elk_a`, `taom_animalia_elk_a`, `spider_mount_a`, `spider_mount_brown`, `spider_mount_pale`, `spider_mount_mountain_a1` and `spider_mount_mountain_a2`. The mumak (`taom_mumakil`, colossal) and the war elephant (`taom_war_elephant`, extra heavy) keep their weights and now name `beast_rider`. The two chariots are no beast riders: `taom_chariot_a` and `taom_ram_chariot_a` are both `charioteer` (the second was `machinery` from #1671 slice 2 to 2026-12-01 night). Camels and horses have no row. Each item's monster was read in the Armory's `LOTRAOM_horses.xml`.
- **Troops.** 46 troops were beast riders at first; the three riders of `characters/spider_creature.xml` joined them in the review, 49 in all. By their function before: 30 shock cavalry, 8 cuirassiers (melee cavalry), 4 horse archers and 4 beasts (the war elephant and mumak troops of Harad and their Fords of War twins). The generated file then held 7 beast, 132 shock cavalry, 4 melee cavalry and 25 horse archer troops; the husks below raised beast to 10 and the Bear-warden to 11 (the counts by function are the output of `python tools/troop_roles.py --check`).
- **What a rider gains and loses.** He gets the shock cavalry charge and fear resist 50. A former cuirassier loses might +10% melee and dismount resist 30 (the dismount resist did nothing for a creature rider, `Patch48_SpiderHitDismountGuard`). A former horse archer loses the stamina row. The war elephant and mumak troops lose the beast row's knock-back resist 50: the engine never asks a rider for it, because the animal is a mount with no character, so it never acted. Their page loses that line. Their charge override (+30% between 2 and 4.5 m/s) is unchanged.
- **Warg archers.** The four Gundabad warg archers (`gundabad_scout`, `gundabad_raiders_boss`, `gundabad_despoiler_of_the_vale`, `gundabad_scout_merc`) were horse archers. They carry `{ "marksman": { "reloadPercent": 10 } }` as a trait override, so they keep the horse archer's reload, and since #1690 the archers' `suppress` row (1.5, 4.5, 6 s) beside it.
- **Trample gate.** `TroopRoleHooks.TrampleChargeTraits` answers for function `BeastRider`, weight extra heavy or colossal, and a charge. That is the mumak and the war elephant troops. The ram, elk, warg, wolf and spider riders gain no trample charge, whatever charge they hold for their own weapons.
- **Bonus against beasts.** `TroopRoleHooks` marks a victim a beast only when the victim, or the rider of a victim mount, has the function `Beast` (the `BlowOf` call in `ScaleDamage`), so the bonus acts on trolls and on the hidden-rider creatures, and not on a beast rider. A hit on the animal of a beast rider takes the mounted bonus, and the spear row names the same 30 percent for both.
- **Specialties.** `gundabad` and `gundabad_raiders` lost `melee_cavalry` and `shock_cavalry`, because no Gundabad troop has either function now, and gained `beast_rider` rare. `aserai` and `harad_raiders` changed `beast` to `beast_rider` rare. The Fords of War twins carry no culture in the troop files, so they take no tier. A Gundabad or Isengard beast rider has the charge 30 times 1.3, 39 (the tiers of these cultures are rare for the function, unchanged by the worksheet).
- **Creature-troop traits check** (`.claude/rules/traps/data.md`). A warg bite, a spider bite and the ram and elk attacks reach the victim through `CustomAttacksUtils.TakeDamage`, which sets `blow.DamageCalculated = true` (`CustomAttacksUtils.cs:240`), so a campaign battle's bite never reads the damage model and takes no beast rider charge. In a Fords of War match `FordsScriptedBlows.Damage` runs the scripted damage through `AgentApplyDamageModel.CalculateDamage`, so there the rider's profile applies. The eight Fords of War creature riders have no role (below), so a Fords warg or spider bite takes no charge; only the mumak and elephant twins hold a role there. `TroopRoleHooks.AttackerCharacter` maps a mount attacker to its rider. The role damage hooks skip `IsHorseCharge`, so no charge row touches a trample. No troll gains a number. Read: `WargAttackService.cs:88`, `ElephantLikeAttackTasks.cs:102`, the header of `SpiderAttackTaskBase` and the hooks above. The dire wolf has no attack code of its own: `WargConfig.WargMonsterIds` lists `warg`, `fell_warg` and `dire_wolf`, so it runs the warg tree and bites through `WargAttackService`. `TroopRoleHooks.ScaleDamage` has two callers outside the feature, `TaomCombatMechanicsModel.ApplyDamageAmplifications` and `TaomCustomBattleDamageModel.ApplyDamageAmplifications` (a grep of `Main/Features`, 2026-12-01), and a scripted bite reaches neither.
- **Hidden-rider creatures (the review of 2026-12-01).** A character outside `troops/` whose mount row gives a function and no weight now takes its weight from the same kit read as a troop; before, `build_roles` skipped it without a word. In `characters/creature_bandits.xml` the three `taom_spider_brood_forest`, `taom_spider_brood_brown` and `taom_spider_brood_pale` hold only a Horse slot and no weapon (lines 20 to 36 for the first), and the header of `CreatureBanditsConfig.cs` (lines 7 and 8) says the spawn patch swaps the hidden troop for a riderless creature. By the rule above each is a beast, by an override `{ "weight": "medium", "function": "beast" }`. In `characters/spider_creature.xml` the three `taom_spider_creature`, `taom_spider_rider_brown` and `taom_spider_rider_pale` each have a visible goblin rider with 3 weapon slots, `default_group` Cavalry and a spider mount, and the file's header comment says the engine spawns the goblin rider and the spider mount. They are beast riders by the kit read (light, light and medium), with no override.
- **Characters with no role, on purpose.** `ROLELESS_FILES` in `tools/troop_roles.py` names `fords_of_war/` (8 creature riders; the maintainer: the Fords roster may differ from the campaign) and `characters/taom_tournament_templates.xml` (27 tournament equipment sets, which are not roster troops). Only a mount row with no weight is skipped there: the weighted race and mount rows (the Fords of War trolls, the mumak and elephant riders) still give those characters their roles, and the skipped row is not counted as ridden by them. The dry run and `--check` print one `NOTE` line for each file, with the count and the ids, for example "NOTE fords_of_war: 8 creature riders take no role: ...". A NOTE is no problem and leaves the exit code alone. The C# never reads these two files, so no data key holds the list. The Fords twins of the mumak and the war elephant keep their rows in the generated file; a Fords warg or spider bite takes no beast rider charge.
- **The tool's run time.** `--check` took 1.96, 1.96 and 1.97 s on the command line on 2026-12-01. Each ModuleData XML file is parsed once a run (`parsed_root`, cached on path, modification time and size); in process the run took 2.5 s uncached and 1.35 s cached.
- **Formation slots (the review).** In the field table outrider and mounted skirmisher are both Cavalry, because in TAOM the player's LightCavalry slot is the foot spear formation; pike stays there with spear. A beast rider takes the field slot HeavyCavalry with the chariots (2026-12-01, night; it first had no slot, and the engine's class placed him). He has no siege row. The four Gundabad warg archers, whose `default_group` is HorseArcher, stay in HorseArcher: "Formations by role" has the rule. The worksheet of 2026-12-01 gave 11 troops outrider and 5 mounted skirmisher. The five mounted skirmishers (`dunland_lizard_horseman`, `dunland_lizard_outrider`, `dunland_lizard_noble_cavalry`, `harad_pz_camel_rider`, `harad_pz_camel_marauder`) have the `default_group` Cavalry, and the field table sends the function to Cavalry too, so `test_every_troop_in_the_repo_forms_up_among_its_own_engine_class` passes. That open point is closed (final corrections of 2026-12-01).

**Isengard.** The maintainer's own list of the first #1671 build (berserker and pike legendary; crossbowman, beast rider, spear and shock rare; line uncommon) was changed by his worksheet of 2026-12-01. Today Isengard names berserker, pike and heavy legendary; shock, spear, crossbowman and beast rider rare; melee infantry, light, medium and the assassin mark uncommon; and no guard. Pike and shieldbearer joined the `shieldWall` conditional row that names spear and line, so Isengard's pikemen and its two shieldbearers keep its 8% less cut, pierce and blunt damage. Isengard has no bandit pair row.

**Role codes on the troop tree.** Each card of the encyclopedia troop tree shows the troop's role code at its top left, in place of the engine's type icon. A code is a `{=KEY}default` string, `taom_troop_role_code_<function key>`, so a translator can change it.

| Function | Code | Function | Code |
|---|---|---|---|
| `line` | MI | `shock_cavalry` | SC |
| `shock` | SI | `melee_cavalry` | MC |
| `spear` | SP | `outrider` | OR |
| `pike` | PK | `horse_archer` | HA |
| `shieldbearer` | SB | `mounted_skirmisher` | MS |
| `berserker` | B | `beast_rider` | BR |
| `dual_wielder` | DW | `beast` | BE |
| `skirmisher` | SK | `machinery` | MA |
| `bowman` | AR | `support` | SU |
| `longbowman` | MK | `commander` | CO |
| `crossbowman` | XB | `captain` | CP |
| `hybrid_archer` | HYA | assassin mark (`taom_troop_role_code_assassin`) | A |
| `charioteer` | CH | | |

- **Colour.** The code takes the colour of the tier that the troop's own culture gives his function: pure white (`#FFFFFFFF`) for none, then green, purple, orange. The tier of his weight shows in the hover, not in the colour. A marked assassin has a second code, "A", coloured by the culture's assassin tier (pure white when it names none).
- **Hover.** The hover is built when it opens: the role name as its title, then, for a marked assassin, one line (`AssassinLine`: "Assassin", or "Rare: Assassin" when the kingdom gives the mark a tier), then the tier lines and the trait lines that `TroopRoleDescriber` builds for the troop page. The card has no describer of its own (`RoleCode`, `RoleCodeColor`, `AssassinCode` and `AssassinCodeColor` on `TroopRoleDescriber`). A hero shows CP.
- **When the type icon stays.** With `Enable Troop Roles` off, or for a troop with no role, the card shows the engine's type icon as before.
- **Where.** `EncyclopediaUnitRoleCodeMixin` binds the card's view model; the same widgets sit in two prefabs: `TAOMEncyclopediaUnitPage.xml`, the page a player sees for a troop (`FrontEndMovieService` swaps the movie), in its inline card template, and `EncyclopediaUnitTreeNodeItem.xml` (TAOM's clone), the card of the base page. Each wraps the type icon in a widget bound to `ShowTypeIcon` and adds the code and the mark in two fixed-width holders with their hover (a stretch child inside a cover-children parent fails the prefab gate). The widgets are copied, not shared through a prefab: no prefab of this repo proves that an included prefab binds its parent's data source from an `ItemTemplate`. `TroopRoleCodeTests` loops over both templates and compares the binding shape of the two copies. The themed page keeps its own icon size (24 px at `MarginLeft` 8, `MarginTop` 7). The first build put the widgets only in the clone, which the game does not load for a troop page, and every gate passed ([RCA](../reviews/rca-role-list-2026-12-01.md)). The mixin reads the troop from the unit view model's private `_character` field by reflection, pinned in `ReflectionSiteBindingTests` and `reflection-sites.md`. The `ClientIsolationGateTests` count of UI extensions is 78.
- **Click on the code area (known, not a defect).** A click on the code area of a card does not open the troop page, because the code holder takes the press so that its hover works. The engine's own type and tier icons behave the same way. The dead area is at most 52 by 24 px.
- **Estimates.** The holder widths (11 px a capital plus 2) and the font size 16 are estimates; nobody has seen the card. On the themed page the holder is 24 px high, and how the font size and the width formula fit there is unchecked in a game.

**The kingdom selection screen.** The left column of `TAOMFactionScreen.xml` has a Troops section after the Difficulty line: a thin divider, the heading "Troops" (`taom_fui_troops`, brush `Preview.Section`), and one row for each tier the kingdom names, Legendary first. A row has the `fs_bullet` sprite, the tier name in its colour and the role names after it. The section is hidden when the kingdom names no tier or `Enable Troop Roles` is off.

- **Data.** `FactionTroopRoles` calls `TroopRoleDescriber.SpecialtyLines`, the call the encyclopedia kingdom page makes, so the two cannot disagree; `FactionScreenCatalog` takes it through the `IFactionTroopRoles` seam. The screen opens before a campaign, and the role files load lazily from the module path on first use, so they are loaded by then; the switch reads `TaomSettings.Instance`, which is null-safe and defaults to on. No second loader exists. A throw in the lookup leaves that kingdom no Troops rows and logs one warning for the process ("[FactionUI] troop role rows could not be read"); it would otherwise have switched the themed front end off.
- **Culture.** The kingdom's culture is `FactionData.PowerCulture` when set, else `GameFaction`. All 18 playable factions in the file have a `GameFaction` that is a culture id, and none sets `PowerCulture`. This assumes the start culture and the kingdom culture agree for those 18; nobody checked it in a game. `FactionScreenCatalog` takes the culture from `FactionPowerCatalog.RealmCulture`, which trims `GameFaction`; the old inline rule did not.
- **Height.** The column has 630 px between `MarginTop` 322 and `MarginBottom` 128 (it had 718 px and 40, and its clip area then overlapped the Home button, which reaches 120 px up from the bottom edge, and the button's hover label). A word-wrap estimate (a count of wrapped lines, not a render) puts Rohan, the longest column, at about 708 px without the section and about 848 px with it, so it would have run into the Home button. The column is now a `ScrollablePanel` with a scrollbar, copied from the right column's structure (ids `LeftColumnScroll`, `LeftClipRect`, `LeftList`, `LeftScrollbar`, `LeftScrollbarHandle`). To undo it, remove the wrapper from the prefab. Choosing a kingdom puts both columns back at the top (`FactionScreenWidgets.ResetColumnsToTop` walks the ids of the screen's two scrolling panels; a test reads them from the prefab).
- **The older screen.** The kingdom screen behind the setting `FrontEndFactionScreen` off (`CharacterCreationCultureStage.xml`) has no Troops section, on purpose: the section belongs to the themed screen.
- **Test seam.** A per-feature DryIoc container that registers `FactionUIIoC` must register a substitute for `IFactionTroopRoles`, as `FactionUIWiringTests` does.

### The three weights, stamina under a tier, Charioteer and Machinery (#1671 slice 2)

Slice 2 of #1671, on the maintainer's word of 2026-12-01. Status: the data, the role tool, the merge rule, the describer and their tests are built in the roles tree. The filtered C# runs and `tools/tests/test_troop_roles.py` pass; the full suites and the game were not run for this slice. `LanguageFileCoverageTests.EveryLanguage_DeclaresARowForEveryEnglishKey` stays red until the lead's language pass, because of two new keys. The duel calculator in the sibling tree mirrors the merge rule in a separate step that this document does not describe.

**The maintainer's words (2026-12-01).**

- "Light should be fast and mobile, a lot of stamina regeneration. Medium should be balanced, good all around. Heavy should be slow, defensive or offensive power houses depending on their role."
- On the rule below: "Please go with your recommendations! I like that light will never receive a stamina penalty."
- "I like having a role of Machinery as that will include the Dwarfs. There should be charioteer and then machinery."
- On the two: "Machinery does a lot of damage but has a hard time being controlled and is prone to breaking in battle. Chariots massive damage, like we already have." The maintainer's later reading of "prone to breaking" (2026-12-01) is under "Prone to breaking".

**The weights.** The `weights` block of `troop_roles.json` now reads (a `_weights` note key stands before it):

| Weight | Stamina | Resist | Change |
|---|---|---|---|
| light | pool 1.15, recovery 1.25 | none | recovery from 1.1 |
| medium | pool 1.0, recovery 1.05 | knockdown 10%, stagger 8% | new: the row was empty |
| heavy | pool 0.9, recovery 0.9 | knockdown 20%, stagger 15%; missile ward 10% | none |
| extra heavy, colossal | none | as before | none |

The row changes reach the 204 light and the 658 medium troops of the 1140 with a role (counts from `troop_roles_generated.json` at slice 2; 267 were heavy, 9 extra heavy, 2 colossal). After the worksheet of 2026-12-01 they are 251 light, 565 medium, 312 heavy, 10 extra heavy and 2 colossal. The generated file itself did not change for the weights, because a role carries no numbers. No C# test pinned the old light or medium row, so none needed a new weight value.

**A factor scales a stamina bonus, never a penalty.** Before this slice `TraitMerge` never scaled stamina, so a tier on a light troop changed nothing. Now every row that a factor scales (the weight row by the weight's factor, the function row by the function's factor, whatever the factor's source: a tier or a culture's `functions`, `weights` or `scale` factor) is scaled by `TraitMerge.StaminaScaled`: a value above 1 becomes `1 + (value - 1) * factor`, and a value of 1 or below is taken as it is. The two rows then multiply as before, and `StaminaService` keeps its clamp of 0.7 to 1.6. A factor of 1 gives the old numbers. So a light troop of a culture with a rare light tier has recovery `1 + 0.25 * 1.3` and a heavy troop of a culture with a legendary heavy tier keeps 0.9. The merge runs at resolve time into the cached profile, so no hit or tick pays anything. The stamina line of the encyclopedia (`taom_troop_trait_stamina`) reads the merged traits and shows the scaled values with no change to its code. Race rows, conditional entries and overrides are still never scaled.

**Shipped stamina changes.** Old values are those before slice 2 and new values include the new weight rows. These are the groups where a function row with stamina meets a tier, from the culture join of the data step. Hand overrides that set a function were not included, and `gundabad_raiders` showed no matching troop in that join. The groups and counts here are those of slice 2; the worksheet of 2026-12-01 moved troops between weights, functions and tiers, so none of them was counted again.

| Group | Troops | Pool, old to new | Recovery, old to new |
|---|---|---|---|
| Gundabad berserker, rare (1.3), medium | 2 | 1.20 to 1.26 | 1.00 to 1.05 |
| Isengard berserker, legendary (1.5), medium | 1 | 1.20 to 1.30 | 1.00 to 1.05 |
| Isengard berserker, legendary, light | 1 | 1.38 to 1.495 | 1.10 to 1.25 |
| Vlandia horse archer, rare, medium | 4 | 1.15 to 1.195 | 1.10 to 1.1865 |
| Vlandia horse archer, rare, light | 3 | 1.3225 to 1.37425 | 1.21 to 1.4125 |

The weight rows alone change whole groups, whatever the function: light (204 troops) recovery x1.1 to x1.25 with the pool unchanged at 1.15, so each light troop recovers about 14% faster before its function row; medium (658) from no stamina row to pool 1.0 and recovery 1.05, and from no resist row to knockdown 10% and stagger 8%. Heavy (267), extra heavy (9) and colossal (2) are unchanged, and a heavy troop never gets a tier-scaled penalty. A function row with stamina multiplies with the weight row: skirmisher 1.1 and 1.1 (1 light, 6 medium, 1 heavy), horse archer 1.15 and 1.1 (5 light, 18 medium, 2 heavy), berserker 1.2 and 1.0 (3 light, 4 medium). No shipped culture names a tier for the skirmisher, the outrider, the mounted skirmisher or the dual wielder, so the rule changes nothing for them.

**Charioteer and Machinery.** The nine chariot troops are two functions. `charioteer` is appended to the function enum after `Longbowman`, never inserted.

| | Charioteer | Machinery |
|---|---|---|
| Page name and code | Charioteer, CH | Machinery, MA |
| Mount item | `taom_chariot_a` | `taom_ram_chariot_a` |
| Troops | 6 of Rhun: `wainrider_raider_chariot` (light), `wainrider_war_chariot` (light), `wainrider_sun_chariot` (medium), `wainrider_swift_chariot` (medium), `wainrider_warlord_chariot` (heavy), `rhun_khamul_black_chariot` (heavy) | 3 of Erebor, the Iron Hills: `ironpass_ram_chariot`, `ironpass_war_chariot`, `ironpass_steel_chariot` (all heavy) |
| Row | charge +30% between 5 and 10 m/s, ram +100%, mount weakness +200% | the same charge, ram and mount weakness |
| Kingdoms that name it, legendary (rare before the worksheet of 2026-12-01) | `khuzait`, `rhun_raiders` | `erebor`, `erebor_warriors` |
| Player's slots | HeavyCavalry in the field, HeavyInfantry in a siege | the same |

- Both are war machines. `WarMachineMountReader` reads both functions from `classifier.mountRoles`; `TroopRoleHooks.Machinery.cs`, `IsWarMachineMount` and the resolver's `Shoots` do not name the function, so the ram and the weakness follow the mount item and the rider's profile. A grep of `Main` for the function found no other C# site. A grep of `Client/` and `CoopCompat` found no site; in `tools/` only `troop_roles.py` (`FUNCTIONS` and the override rule) names it.
- `TraitValidator.MountWeaknessMax` is 500, so 200 is in range. Resolved since the worksheet (legendary, 1.5): a Rhun charioteer and an Erebor machinery troop each have ram +150%, charge +45% and weakness +200% (a missile does 3 times its damage to the animal; the weakness is never scaled). At rare (1.3) the ram and the charge were +130% and +39%. The main session had read "prone to breaking" as a team that falls to missiles sooner and set the machinery weakness to 300; the maintainer corrected it on 2026-12-01 (see "Prone to breaking").
- Rhun's steppe and plain entry, which gives +8% might, names `charioteer` where it named `machinery`, so the Rhun chariots keep the bonus. That one-word change in the `khuzait` and `rhun_raiders` rows went beyond the brief.
- The tool: `FUNCTIONS` has `charioteer` last (24 names), and the override rule that refuses `machinery` unless the mount row gives it refuses `charioteer` the same way.
- The maintainer's worksheet answers of 2026-12-01 (not applied, outside the repo) name `machinery` for `khuzait` and `rhun_raiders`. A dry run reports both as a specialty that reaches no troop, so the main session changes them to `charioteer` when it applies them.
- English: `taom_troop_function_machinery` is "Machinery" and `taom_troop_role_code_machinery` is "MA" (both appear in no `Languages/` file, so editing them in place stales no translation); `taom_troop_function_charioteer` ("Charioteer") and `taom_troop_role_code_charioteer` ("CH") are new ([translation backlog](../localization/translation-backlog.md)).

**Rams are chariots (2026-12-01, night).** The maintainer: "Rams should be chariots." `ironpass_ram_chariot`, `ironpass_war_chariot` and `ironpass_steel_chariot` (mount `taom_ram_chariot_a`) are charioteers: the mount row reads `{ "function": "charioteer" }`, and Erebor and Erebor Warriors name `charioteer` legendary where they named `machinery` legendary. The tool's dry run changed 3 rows of the generated file, each from heavy machinery to heavy charioteer. The generated file now holds 9 charioteers (2 light, 2 medium, 5 heavy) and no machinery troop, and `python tools/troop_roles.py --check` reports 0 problems. `machinery` stays a function in full (enum member, name "Machinery", code MA, trait row, formation slots, the tool's `FUNCTIONS`, the mount reader that accepts both functions), and nothing fails because it has no troop: it waits for machine crews (ballista, cannon and other dwarven machines) whose "breaks down in combat" mechanic is not yet specified. The table above describes slice 2; its Machinery column holds no troop and no kingdom now. The tests that pinned three machinery troops were changed to what the data holds, and `ShippedMachineryResolveTests` pins nine charioteers and no machinery troop.

**Prone to breaking (not specified).** The maintainer, 2026-12-01: "Prone to breaking means that the machine sometimes doesnt work or breaks down in combat. Machines in this case being like ballista, cannons, whatever else dwarves bring to the fight." That is a mechanic that does not exist yet and has no specification: a machine that sometimes fails or stops in combat, for machine troops (ballista, cannon and other dwarven machine crews) that are not in the troop files yet (the field ballista is issue #1102, another line of work). This change adds no trait, no number and no code for it.

**Hard to control.** The role adds no handling trait: a role cannot change a mount's handling, and the lever is the mount item's manoeuvre, which the chariot item files own. Another session reports that it set the dwarven ram chariot `taom_ram_chariot_a` to manoeuvre 20 against 25 for Rhun's `taom_chariot_a` on the maintainer's word on 2026-12-01, in the live Armory, uncommitted there; this tree does not show it. Machinery has no mechanical difference from the Charioteer beyond its name, and the three ram chariots are Charioteers now, so the lever applies to a Charioteer troop.

### The worksheet of 2026-12-01 (#1671)

On 2026-12-01 the maintainer set, in a worksheet, the tier of each role for each kingdom and the role, weight and assassin mark of troops. He sent it in three files and called the third finished: 332 troop changes and the tiers of 24 kingdoms. The files are outside the repo, in `E:/Temp/troop-roles/worksheet/`: `answers_2026-12-01_c.json`, the main session's `adjustments_c.json`, and `target_hand_c.json`, the hand file as it had to read. `troop_roles.json` equals that target key for key. He also said the weights stay as he set them by hand, so the weight rule did not change.

**The adjustments.** The role gate refused some rows, and the main session told him each point before it applied them (he said to go with the recommendations):

- Two troops are pike in place of the function the answers named: `gondor_ring_guardsman` and `dale_lake_town_hearthguard`.
- Three Arthedain troops (`arthedain_kings_guard`, `arthedain_citadel_guard`, `arthedain_veteran_citadel_guard`) are left to their kit's reading, Shock Infantry: they carry two-handers and no shield. Their weight from the answers stays.
- Five tiers are dropped, because no troop of the kingdom has the role and the gate refuses such a tier: Anduin Vale berserker; Arthedain melee infantry, shieldbearer and guard; Near Harad assassin.

**What changed in the data.** The `specialties` member of 32 culture rows (24 kingdoms: the table under "Culture specialties (#1670)"); the old `functions.shock` factor 1.2 of Anduin Vale and Dunland went, as a tier replaces it; `overrides` went from 60 to 371 rows; `assassins.troops` from 74 to 84. `troop_roles_generated.json` still holds 1140 troops with a role: 328 rows changed, none was added or removed. `python tools/troop_roles.py --check` reports 0 problems and the same two NOTE lines as before (27 tournament equipment sets and 8 Fords of War creature riders take no role).

**Two rules of the tool changed** (tests first, `tools/tests/test_troop_roles.py`):

- **A guard** is a foot troop with a shield in half his battle sets or more, whatever his main weapon. The old rule asked for a kit that reads line. The maintainer puts Guard on spearmen who carry a shield in every set (`angaladh_forest_guard`, `angaladh_ironwood_guard`). A troop whose role a race or a mount fixes still cannot be a guard, and the 40 old guards still pass.
- **A beast by hand.** A `beast` override on a troop whose role no race or mount fixes is accepted when the same override names a weight. Without a weight the old rule stands. `beast_rider`, `charioteer` and `machinery` keep their rule: the mount row must give the function. This is how `anduinvale_bear_warden` is an extra heavy beast.

**Counts** (`troop_roles_generated.json`, before and after #1671; since #1691 the 47 guards are shieldbearers (70 in all) and the 9 cataphracts are shock cavalry (86 in all); run `python tools/troop_roles.py --check` for the current ones):

| Function | Troops before | Troops after |
|---|---|---|
| `line` | 236 | 206 |
| `shock` | 126 | 151 |
| `spear` | 216 | 167 |
| `pike` | 2 | 24 |
| `shieldbearer` | 0 | 23 |
| `skirmisher` | 8 | 9 |
| `berserker` | 7 | 7 |
| `guard` | 40 | 47 |
| `bowman` | 238 | 203 |
| `longbowman` | 0 | 24 |
| `crossbowman` | 38 | 35 |
| `hybrid_archer` | 0 | 14 |
| `shock_cavalry` | 132 | 77 |
| `melee_cavalry` | 4 | 34 |
| `cataphract` | 0 | 9 |
| `outrider` | 0 | 11 |
| `horse_archer` | 25 | 25 |
| `mounted_skirmisher` | 0 | 5 |
| `beast` | 10 | 11 |
| `beast_rider` | 49 | 49 |
| `charioteer` | 6 | 6 |
| `machinery` | 3 | 3 |

By weight, before to after: light 204 to 251, medium 658 to 565, heavy 267 to 312, extra heavy 9 to 10, colossal 2 to 2.

After the maintainer's word of 2026-12-01 (night) that rams are chariots, the generated file reads `charioteer` 9 and `machinery` 0 (read from the file by script; the other counts above did not move, and the weights are the same).

**Overrides and the assassin list.** The 371 override rows are counted under "Current Values". The assassin list has 84 troops, 33 of them shooters (18 archers, 9 longbowmen, 5 hybrid archers, one crossbowman): "The assassin mark (#1670 slice 2)". The nine chariots have their weights by hand now: "War machines (#1670 slice 3)".

**The Bear-warden.** `anduinvale_bear_warden` is a man (`default_group` Infantry) whose override reads `{ "weight": "extra_heavy", "function": "beast" }`, and he is on the assassin list. Anduin Vale names beast legendary and no assassin tier, so he resolves as an extra heavy Beast with function tier Legendary and the mark at one. Values (pinned by `AnduinValeBearWarden_AManWhoIsAnExtraHeavyBeastByHand_ResolvesAsOneWithTheMark`): knockdown resist 100, stagger resist 30, knock-back resist 75 and fear resist 75 (the beast row's 50 times 1.5), no charge row, melee might +15%. These are a man's rows, not the troll race rows. What each consumer does with him, read from the code:

- The damage hook marks a victim a beast when his function is `Beast` (`TroopRoleHooks.cs` line 80), so a spear or pike `bonusVs` beast percent applies against him. No race is checked.
- The trample gate needs the function `BeastRider` and a weight of extra heavy or more (`TroopRoleHooks.Trample.cs` line 35), so he tramples nothing.
- His knockdown resist of 100 stops a role charge knocking him down; nothing in the code read for this special-cases a beast there.
- He has no formation row (the beast has none), so the engine's `default_group` places him with the infantry.
- His page prints the resist lines from the merged traits and the function name Beast. No test showed a crash or a false line, so no code changed for him. Nobody has seen the page ("How to verify in game", 32).

**Command trial steps this touches** (`SeatTrialRoster` fields `rohan_eastemnet_elite_lancer` for the riders, a medium `shock_cavalry` troop with a charge row, since the final corrections of 2026-12-01; every id in it, compared before and after; the other rosters under `Main/Features` hold no troop whose role changed). `gundabad_veteran_spear_warrior` is pike now (medium), `gundabad_veteran_berserker` and `gundabad_tracker` went from medium to heavy with the same function, and `gundabad_guardian_of_the_tower` went from medium spear to heavy pike. The steps that field them: `roles_battle` (the spear warriors, the riders, the berserkers and the trackers), the two `roles_thousand` steps (the same ids), `roles_outnumbered` (the berserkers: weight only), `roles_screen` (the 60 riders are `rohan_eastemnet_elite_lancer`), and the brace probe (the 40 guardians of the tower are pike, whose set spear row is +50% where the spear row is +40%, and the 40 riders are `rohan_eastemnet_elite_lancer`). The `roles_battle` pass rule (`RolesTrialRules.FirstUnmet`) needs the gate open, blows at the damage hook, a trait that changed a blow, troops placed by role, and the ward and knockdown counts in range; it names no charge, so an enemy that is no longer a lancer cannot fail it. Whether a step still shows what it was written to show (a charge landing on spears) was not re-run in a game.

**Bear-warden, the role's meaning (2026-12-01, night).** The maintainer: "Bear-Warden is a future troop that will be able to morph into a bear for combat." His extra heavy beast role anticipates that bear form, which is a future feature and does not exist. Until it does, `anduinvale_bear_warden` fights as a man with the beast and extra heavy rows. The `_beast` note of the hand file says the same.

**Open.** Nothing is open about the five mounted skirmishers or the empty override row of `harad_serp_archer`: both closed on 2026-12-01 (the field table sends the mounted skirmisher to Cavalry, as it does the outrider; the empty row is gone). `LanguageFileCoverageTests` and a game run were not part of this step.

### Shield breaker (#1675)

[#1675](https://github.com/haterade22/TAOM/issues/1675), on the maintainer's word of 2026-12-01: players asked for a troop type that does more damage to shields, and Shock Infantry was his choice ("Because they have usually two handed weapons"). Status: the data, the loader, the merge, the builder, the hook, the page line, the check line, the duel calculator's mirror and their tests are built. No game run.

**The rule.** A melee blow of a troop with a `shieldBreak` row does `damagePercent` more damage to the shield that blocks it. The `shock` row and the `berserker` row carry 40. A culture's factor and tier scale it as they scale a charge: 46 for an uncommon role and for Rhudaur's shock factor of 1.15, 52 for a rare role, 60 for a legendary one. In the shipped data 158 troops have it: 28 at 40, 40 at 46, 86 at 52 and 4 at 60; none rides, and none is a troll. The rule is the role's and not the weapon's: it acts with any melee weapon in the troop's hand, with a bare hand, a kick and a shield bash. A missile, a thrown weapon and a mount's charge take none. A troll has no row; Troll Strikes keeps its own shield rule.

**Where it acts.** The engine works out the damage of a blocked blow in `MissionCombatMechanicsHelper.ComputeBlowDamageOnShield` (read from the installed 1.5.7 code on 2026-12-01): the raw damage against the shield's armour, a factor by damage type or missile class, double for a weapon with the flag `BonusAgainstShield`, the stance and side factors, and then `AgentApplyDamageModel.CalculateShieldDamage`, which has that one managed caller. TAOM's two damage models already override it: the engine's base (in a custom battle times 1.25, and the banner effect), the runtime flag correction of shield penetration (off in the shipped config), Troll Strikes, and now `TroopRoleHooks.ShieldDamage`, which multiplies the result. So the trait multiplies after the engine's own doubling: a two-handed axe with the flag does 2 times 1.4 the damage. After the model the engine takes the whole part of the number, with no cap, and runs the blocked blow through `CalculateDamage` (`Mission.GetAttackCollisionResults`): in the campaign the base game's own perks for a blocked blow (Two Handed Wood Chopper and Shield Breaker, on the attacker and his captain, and One Handed Prestige) multiply it there, so a captain with Shield Breaker and this trait stack. TAOM's other damage traits decline a blocked blow in that step. UNVERIFIED: the number that native code hands `Agent.OnShieldDamaged` (the managed side computes the break from `InflictedDamage`).

**The melee test.** `CalculateShieldDamage` gets no collision data, so the hook reads the weapon usage from the blow's `AttackInformation`: no usage (a bare hand) or a usage that is neither consumable nor a ranged weapon is melee (`TroopRoleHooks.IsMeleeUsage`, the test Troll Strikes uses). For a missile the engine puts the missile's own weapon there (a thrown weapon in its thrown usage, a launcher's ammunition), so an arrow, a bolt and a thrown weapon are not melee; a javelin used in its melee usage is. The test rests on the item's flags: an ammunition item with no `Consumable` flag would read as melee, which matters only if a shooting role ever gets the row. A mount's charge has the mount as attacker and returns early. A damage that is not a positive, finite number is returned as it came.

**Cost.** One read of the attacker's profile from the mission's cache for each blow that a shield blocks, then one float test for a troop with no shield break. No allocation, no string work and no log line on that path.

**What the duel calculator says** (`tools/troop_duel_engine.py` `shield_damage` mirrors the rule, with the whole part taken once as the engine takes it; numbers of 2026-12-01 from a scratch script over 15,058 pairs of a troop with the trait against a line, guard or shieldbearer troop with a shield, within 5 levels, custom battle mode): the shield damage of one blocked blow has a median of 69 without the trait and 104 with it, and a shield of the median 450 hit points breaks after a median of 5 blocked blows, where it took 7. The time to kill the shield troop is shorter in 381 of the 15,058 pairs (2.5%), by 7.9% on average and 17.3% at most, and the same in the others: the calculator lets 60% of melee blows pass a shield (`SHIELD_BLOCK_SHARE` 0.40), so in most duels the man falls before his shield does. The calculator cannot judge the number; a battle against a shield line can.

**The check line.** `taom.troop-roles.shield` at a mission's end: `blows=<n>` counts the blocked blows to which the trait gave a whole point of shield damage or more, and the line is a skip (`reason=none`) when there was none. `tools/ingame_checks/1675.toml` reads it. It is the sixteenth line that `TroopRoleChecks.AtMissionEnd` writes.

**On a page.** The line "Shield breaker: +N% damage to a shield that blocks its melee blow" is one of the trait lines in the hover of the Role line of a troop's encyclopedia page.

**Co-op.** UNVERIFIED which peer computes a blocked blow and whether shield hit points are synchronised: the same open point as the other damage traits (`docs/features/coop-interop.md`).

**Not specified yet.** The final percentage (40 is the start value). Thrown weapons against shields are another mechanic and are not part of this.

### Longbow range (#1680)

[#1680](https://github.com/haterade22/TAOM/issues/1680), on the maintainer's word of 2026-12-01: "Longbowmen should have a slight range boost to make them better than archers." Status: the data, the loader, the validator, the merge, the builder, the hook, the page line, the check line, the duel calculator's mirror and their tests are built. No game run.

**The rule.** The `marksman` row has a third member, `rangePercent`, a bonus from 0 to 50. While a ranged weapon is in the troop's main hand, the marksman post-pass takes a share out of `AiShooterError` and adds it to `AiShooterErrorWoRangeUpdate`. The share is `(WeaponInaccuracy + AiShooterError) x (1 - 1 / (1 + rangePercent/100))`, and never more than `AiShooterError` holds (`MarksmanMath.RangeShift`). After it `WeaponInaccuracy + AiShooterError` is that sum over 1 + rangePercent/100, and `AiShooterError + AiShooterErrorWoRangeUpdate` is what it was. `WeaponInaccuracy` is not written. Only the `longbowman` row carries the member, at 8. A culture's longbowman tier scales it as it scales the reload percent: 8 for Rhun, Arthedain, Harad and Rivendell, which name no longbowman tier, 10.4 for Gondor and Lothlorien (rare) and 12 for Dale and Mirkwood (legendary). The 24 longbowmen (counted from `troop_roles.json` and `troop_roles_generated.json` on 2026-12-01) take the row through their `function` override, and none has a marksman override that would replace it. The archer, hybrid archer and horse archer rows keep their values, and the assassins' ranged row and the four Gundabad warg archer overrides carry no range percent (`TheShippedRows_GiveOnlyTheLongbowmanARangePercent_AndTheOtherArchersKeepTheirRows`, `ShippedLongbowRangeTests`).

**Why these values.** The range an AI soldier has is native code: `Agent.GetMissileRange` (`Agent.cs:3159-3162`) calls `IMBAgent.GetMissileRange`. Read with `tools/native_decompile.py` and a disassembly from the installed 1.5.7 `TaleWorlds.Native.dll` on 2026-12-01 (the addresses hold for that build only). The native copy of the driven properties starts at `+0x2e8` of the agent (`IMBAgent.UpdateDrivenProperties`), so `+0x38c` is property 41, `AiShooterError`, `+0x404` is 71, `WeaponInaccuracy`, and `+0x408` is 72, `AiShooterErrorWoRangeUpdate` (`DrivenProperty.cs:47`, `:77`, `:78`):

- `0x692C20`: the range is the smaller of the flight range and one fixed width over the tangent of an angle. The flight range on level ground is the speed squared times the constant at `0xB2F954`, 0.101978384, which is 1 over 9.806. The result is multiplied by 1.5 when the agent's flag `0x400` at `+0x2114` is set.
- `0x692B80`: the angle is the larger of `0.5 x (WeaponInaccuracy + AiShooterError)` and `0.5 / missile speed`, where the missile speed is the weapon's own, without `MissileSpeedMultiplier`.
- `0x692CE0`: the caller hands `0x692C20` the weapon's missile speed times `MissileSpeedMultiplier` for the flight range only.
- `0x5DFFB0`, the shot: the spread of the shot starts from a value of the weapon's own state (`+0x5b0`; how it is built was not traced). For an agent whose value at `+0x568` is 1 (read as the AI controller; not traced) and whose wielded weapon passes one flag test, it adds `+0x38c`, and then `+0x408` when that is above zero; both adds stand under the same two tests. The range angle of `0x692B80` reads `+0x404` and `+0x38c` and never `+0x408`. So an amount moved from `AiShooterError` to `AiShooterErrorWoRangeUpdate` leaves the sum the shot adds as it was and lowers the sum the range reads. A scan of the code for float instructions with the offset `+0x408` gave four hits in four functions (`0x300E0`, `0x12B560`, `0x5DFFB0`, `0x74FB10`); the review of this job read the shot function as the one in agent code, and the other three were not traced by this job. The scan covers scalar float instructions only, so an integer copy would not show.

The flight range of a longbow is 574 m at the slowest shipped longbowman bow (speed 75) and 1,189 m at the fastest (108), so for every longbowman the angle sets the range. While `WeaponInaccuracy + AiShooterError` is above 1 over the missile speed, the range is inversely proportional to that sum, and a sum divided by 1.08 gives 8% more range. Under that value, the speed floor, only the bow's own missile speed sets the range and the move adds none (`MarksmanMath.ReachFactor`).

The formation reads the same number. `FormationQuerySystem` takes the largest `Agent.MaximumMissileRange` of its units as `MaximumMissileRange` and the mean of `Agent.MissileRangeAdjusted` as `MissileRangeAdjusted`, each cached for 10 seconds (`FormationQuerySystem.cs:448-476`). `BehaviorSkirmish` leaves its Shooting state for Approaching when few of its soldiers loose and the enemy is beyond `MaximumMissileRange` (`BehaviorSkirmish.cs:56-76`), and the Advance order halts a ranged formation `MaximumMissileRange` short of its target (`MovementOrder.cs:1160-1163`).

**The writers of the three values**, in the order they run in a stat update. `WeaponInaccuracy`: `SetAllWeaponInaccuracy` (`AgentStatCalculateModel.cs:231-241`) writes it afresh from `GetWeaponInaccuracy`, which for a bow is `(100 - accuracy) x (1 - 0.002 x skill) x 0.001` in a Custom Battle (`AgentStatCalculateModel.cs:81`; the Custom Battle model changes only a sling, `:164-172`) and `(100 - accuracy) x (1 - 0.0009 x Bow skill) x 0.001` in the campaign (`SandboxAgentStatCalculateModel.cs:351-392` with `DefaultSkillEffects.cs:249`), where a captain's Quick Adjustments perk also enters. `AiShooterError`: 0.008 (`AgentStatCalculateModel.cs:198`), times a weather factor of up to 1.4 (rain and fog add at most 0.3 and night adds 0.1: Sandbox `:826-836`, Custom Battle `:349-359`). Then TAOM's culture aggression multiplies `AiShooterError` by the culture's `shooterError` (`AgentAggressionApplier.cs:27`; `culture_doctrines.json` has 0.5 for Lothlorien, Mirkwood, Rivendell and Lindon, 0.8 for Harad, 1.0 for Gondor, Dale and Rhun, and no row for Arthedain), then the marksman pass runs (`TaomAgentStatCalculateModel.cs:131` and `:136`, `TaomCustomBattleAgentStatCalculateModel.cs:57` and `:60`), and after it a live race ability, hero aura or Long Defeat effect may multiply `AiShooterError` again, and `AiShooterErrorWoRangeUpdate` by the same factor (`RaceAbilityStatApplier.cs:34-35`). A hero with the ranged kit has `AiShooterError` set to zero (`HeroPrecisionApplier.cs:15`); no hero has a marksman row. `AiShooterErrorWoRangeUpdate`: the engine writes 0 in `SetAiRelatedProperties` (`AgentStatCalculateModel.cs:170`), the method that also writes `AiShooterError`, and no other line writes it in the 1,439 decompiled files of the `taom-src` cache for 1.5.7, which hold both stat models and their base (a search for the name; the cache is not the whole engine); in TAOM the marksman pass adds the range share (`TroopRoleHooks.Marksman.cs`), a live aim effect scales it with `AiShooterError` (`RaceAbilityStatApplier.cs`), and the ranged hero pass sets it to 0 (`HeroPrecisionApplier.cs:16`). Every stat update starts from the engine's fresh values, so the move never compounds.

**What a longbowman gets** (computed on 2026-12-01 from each troop's first bow in the live Armory, his Bow skill in the troop XML, the shipped `shooterError` and the rule above, on a clear day; the metres use a width of 0.37 times 2.5, which is an illustration, and the gains do not depend on it):

| Troop | Culture id | `shooterError` | Bow speed | Percent | Custom Battle (m) | Gain | Campaign (m) | Gain |
|---|---|---|---|---|---|---|---|---|
| `arthedain_steel_bowman` | `arthedain` | 1.0 | 90 | 8.0 | 152.2 to 164.3 | 8.0% | 134.8 to 145.6 | 8.0% |
| `black_sun_chosen_marksman` | `khuzait` | 1.0 | 84 | 8.0 | 133.7 to 144.4 | 8.0% | 114.7 to 123.9 | 8.0% |
| `black_sun_longbowman` | `khuzait` | 1.0 | 78 | 8.0 | 113.8 to 122.9 | 8.0% | 101.0 to 109.1 | 8.0% |
| `black_sun_marksman` | `khuzait` | 1.0 | 81 | 8.0 | 123.4 to 133.2 | 8.0% | 107.6 to 116.2 | 8.0% |
| `dale_black_arrow_marksman` | `sturgia` | 1.0 | 81 | 12.0 | 119.8 to 134.2 | 12.0% | 106.3 to 119.1 | 12.0% |
| `dale_bowman` | `sturgia` | 1.0 | 75 | 12.0 | 88.9 to 99.6 | 12.0% | 84.0 to 94.1 | 12.0% |
| `dale_longbowman` | `sturgia` | 1.0 | 77 | 12.0 | 101.1 to 113.2 | 12.0% | 93.5 to 104.7 | 12.0% |
| `dale_royal_archer` | `sturgia` | 1.0 | 79 | 12.0 | 110.4 to 123.6 | 12.0% | 99.8 to 111.7 | 12.0% |
| `dragon_wrath_ash_marksman` | `khuzait` | 1.0 | 84 | 8.0 | 133.7 to 144.4 | 8.0% | 114.7 to 123.9 | 8.0% |
| `dragon_wrath_longbowman` | `khuzait` | 1.0 | 81 | 8.0 | 123.4 to 133.2 | 8.0% | 107.6 to 116.2 | 8.0% |
| `dragon_wrath_obsidian_warbow` | `khuzait` | 1.0 | 87 | 8.0 | 144.7 to 156.2 | 8.0% | 122.5 to 132.3 | 8.0% |
| `gondor_brv_shadowbow` | `gondor` | 1.0 | 93 | 10.4 | 157.4 to 172.0 | 9.3% | 136.6 to 150.9 | 10.4% |
| `gondor_ith_moon_guard` | `gondor` | 1.0 | 99 | 10.4 | 179.6 to 183.1 | 2.0% | 157.0 to 173.3 | 10.4% |
| `gondor_ith_sharpshooter` | `gondor` | 1.0 | 96 | 10.4 | 166.4 to 177.6 | 6.8% | 145.6 to 160.8 | 10.4% |
| `gondor_mt_sharpshooter` | `gondor` | 1.0 | 84 | 10.4 | 133.7 to 147.6 | 10.4% | 114.7 to 126.6 | 10.4% |
| `harad_serp_marksman` | `aserai` | 0.8 | 84 | 8.0 | 155.4 to 155.4 | 0.0% | 155.4 to 155.4 | 0.0% |
| `imladris_marchwarden` | `rivendell` | 0.5 | 99 | 8.0 | 183.1 to 183.1 | 0.0% | 183.1 to 183.1 | 0.0% |
| `imladris_marksman` | `rivendell` | 0.5 | 96 | 8.0 | 177.6 to 177.6 | 0.0% | 177.6 to 177.6 | 0.0% |
| `loke_rim_gilded_marksman` | `khuzait` | 1.0 | 81 | 8.0 | 123.4 to 133.2 | 8.0% | 107.6 to 116.2 | 8.0% |
| `lorien_longbowman` | `lothlorien` | 0.5 | 96 | 10.4 | 177.6 to 177.6 | 0.0% | 177.6 to 177.6 | 0.0% |
| `mirkwood_borderwardens` | `mirkwood` | 0.5 | 105 | 12.0 | 194.2 to 194.2 | 0.0% | 194.2 to 194.2 | 0.0% |
| `mirkwood_sentinels` | `mirkwood` | 0.5 | 102 | 12.0 | 188.7 to 188.7 | 0.0% | 188.7 to 188.7 | 0.0% |
| `mirkwood_thingolheir` | `mirkwood` | 0.5 | 108 | 12.0 | 199.8 to 199.8 | 0.0% | 199.8 to 199.8 | 0.0% |
| `wainrider_wind_arrow_sharpshooter` | `khuzait` | 1.0 | 78 | 8.0 | 113.8 to 122.9 | 8.0% | 101.0 to 109.1 | 8.0% |

On a clear day 17 of the 24 gain AI range in both modes (14 the whole percent and 3 a part of it in a Custom Battle, 17 the whole percent in the campaign), and the mean gain over the 24 is 6.2% in a Custom Battle and 6.7% in the campaign. The seven who gain none are the six elven longbowmen and `harad_serp_marksman`: their culture's `shooterError` puts the sum under the speed floor of their bow before the trait acts. In rain or fog (a factor of up to 1.3, or 1.4 at night) the Harad troop gains and the six elven ones still gain none; at night alone (1.1) the Harad troop gains none in a Custom Battle and about 1% in the campaign. The largest share of `AiShooterError` the percent moves for a shipped longbowman is 30% (`dale_bowman` in the campaign, by the same computation), so the limit of the rule, that no more than the whole error can move, binds for none of them. Most elven archers are on their bow's floor too (9 of the 10 Lothlorien archer rows in a Custom Battle, by the same computation), so with the shipped culture doctrine an elven longbowman has the range of an elven archer with the same bow before and after this change. That floor is about 1.85 m for each unit of the bow's missile speed in the illustration, and only a faster bow item lifts it.

**The shot is not changed.** `WeaponInaccuracy`, the two AI ranger error multipliers, the lead errors and the two movement penalties are not written by the range percent, and the sum of the two AI errors that the native shot adds is what it was. A race ability or Long Defeat effect that changes the AI's aim scales both AI errors (`RaceAbilityStatApplier.Apply`), so the shot stays as wide as an archer's under one too. So a longbowman's arrows spread as wide at any given distance as an archer's with the same bow and skill; he judges a target in range from farther out, and at that added distance his cone is wider by the percent. A first build of this change divided `WeaponInaccuracy` and `AiShooterError` instead. That gave the same range and also made every shot 7 to 11% tighter, which the duel calculator showed as up to 12% more hits at 60 m for the Dale longbowmen. The request was for range, so that build was replaced before it was committed. The seven troops on their bow's speed floor therefore gain nothing at all from this member on a clear day.

**Arrow damage.** None at the bow: the launch speed is not changed, and a missile's magnitude is `(speed / MissileStartingBaseSpeed)^2 x MissileTotalDamage` (`DefaultStrikeMagnitudeModel.cs:9-15`). An arrow that lands from the added distance is weaker by air drag alone: 0.930 times for 101.1 m against 113.2 m by the duel calculator's drag rule (`MISSILE_DRAG_PER_M` 0.003; the native flight was not decompiled).

**Why not missile speed.** `MissileSpeedMultiplier` enters the launch speed (`0x5DFFB0`) and the flight range, and neither sets a bow's AI range. The base speed of the damage rule is the weapon's own (`Mission.cs:5008`), so a multiplier m multiplies the magnitude by m squared: 1.05 would give 10.25% more damage and no range.

**Side effects.**

- A formation halts by its longest soldier. In a formation that mixes longbowmen with archers who carry the same bow, the stand-off is now the longbowmen's. `BehaviorSkirmish` walks the formation in only while `MakingRangedAttackRatio` is at or under its threshold (0.1 to 0.33 times the ranged share, `BehaviorSkirmish.cs:56-60`); when the longbowmen alone are above it, the formation stays, and the archers in it do not judge a target in range until the enemy closes. Under the player's Advance order the stand-off is the longest soldier's range for as long as the order stands. UNVERIFIED how this plays: the native in-range test uses a larger target size against a crowd or a rider (the research's reading of `0x692CE0`), so archers may still loose at a massed enemy from there. `tools/ingame_checks/1680.toml` has the watch as a human item. If archers stand idle for long, the remedy is the value (6), not a new rule.
- `MissileRangeAdjusted` uses the same angle (native `0x6E5D50`, by the research of this job), so it rises by the same percent for a soldier above the floor. The pull-back test of `BehaviorSkirmish` (`:82`) and an enemy `BehaviorCautiousAdvance` that reads the longbowmen's value (`:98`) move with it. Two TAOM readers move with it. `HighGroundAnchor` stops re-picking a marching defender's high ground once the enemy is inside 0.8 times the archer formation's `MissileRangeAdjusted`, at least 30 m (`HighGroundAnchor.cs:265`); with longbowmen above the floor it locks its point up to 8% (Rhun), 10.4% (Gondor) or 12% (Dale) farther out. It does not decide when the infantry leaves the slope (`TaomTacticBase.HasBattleBeenJoined` reads time, not range). The Ride to Ruin stance of Marshal's Word engages a ranged company at 0.8 times the same value, capped at 80 m (`MarshalStanceAdapter.cs:33`, `MarshalStanceRules.cs:54`), so it moves only for a company under 100 m, such as `dale_bowman`. `VolleyControl` also fires by it (`VolleyControl.cs:48`), but it runs only under ArcherRing and ArcherAdvance, which only the elven cultures use, and their longbowmen gain no range with the shipped bows; so no shipped army's volleys move. UNVERIFIED in a game; the anchor case is a `[[human]]` item of `tools/ingame_checks/1680.toml`.
- With a melee weapon in hand nothing changes. The native angle for a ranged weapon that is not the wielded one does not read the `WeaponInaccuracy` driven property: `0x692B80` takes a value cached at `+0x21fc`, which `0x6ACA80` fills from the managed `Agent.GetWeaponInaccuracy` callback (callback 4 of `CoreCallbacksGenerated`), the model's own value. It still adds `AiShooterError`, which the range percent has not lowered while a melee weapon is out. So a longbowman with his sword out judges his bow's reach by the unscaled values and gains the percent when he draws it: the native function that applies a wield change (`0x5D40B0`) calls the managed `OnWieldedItemIndexChange` through `0x5D4260` and then `Agent.UpdateAgentStats` (callback 22) with no branch around the second call. Two other callers of `0x5D4260` (`0x5DA140`, `0x5DB9BA`, by the review of this job) hold no stat update of their own and were not traced.
- A player who takes over a longbowman troop gets nothing from the member: his `WeaponInaccuracy` is not written, and the two AI errors enter a shot only under the test at `+0x568` (read as the AI controller). The gold range arc of Marshal's Word does not move: it draws the flight range from the launch speed. Its check line's `formation_max` does move.
- Rivendell, Arthedain, Harad and Rhun name no longbowman tier, so their longbowmen have 8 while those cultures' archers may hold a tier on the reload percent. That was so before this change and is the maintainer's to decide.

**On a page.** "Long shot: shoots from up to N% farther away" in the hover of the Role line, with N the whole percent: 12, 10 (10.4 rounds down) or 8. "Up to" carries the speed floor: a troop whose bow is at its limit gains less than N. For the seven troops that gain no range on a clear day the line promises more than they get, which is part of the decision owed below (design rule 12 asks that a trait line be true for the troop it stands on).

**The check line.** `taom.troop-roles.range`, the seventeenth line that `TroopRoleChecks.AtMissionEnd` writes (#1690 added five after it). When the gate opens, `TroopRoleHooks.RefreshMarksmen` asks one stat update of each marksman; for a longbowman with a missile weapon in hand it reads `Agent.GetMissileRange` before and after that update, until one soldier's range has grown. The line passes with `percent= before= after= gain= expected= speed= spread=` for that soldier (`expected` is the gain the rule above gives for his numbers). With no soldier whose range grew it reports the first soldier the rule owed a gain the game did not show (a fail), and with none of those the first one read (a skip `reason=speed-cap`). It skips with `reason=none` when no longbowman had a missile weapon in hand at the gate and `reason=no-range` when a reading is no usable number. Only a pass is evidence. `before` times the tangent of half of `spread x (1 + percent/100)` gives the engine's width for a soldier above the floor, which settles the illustration's 0.37 times 2.5. A pass says only that the range grew by more than a tenth of a percent, so it counts as proof of the value only with `gain=` within about half a point of `expected=`. Two cases could fail the line falsely, and no shipped row or doctrine has either: a row with a negative `accuracyPercent` beside a range percent, and a soldier whose `AiShooterError` is 0 or far smaller than his weapon's spread at the role pass (the share is bounded by it, while `expected=` is computed from the percent).

**The duel calculator.** The merge port scales and bounds the member (`tools/troop_duel_roles.py`), and nothing reads it: the spread of a shot is not changed, and every missile troop of the calculator opens at `ENGAGE_RANGE_M`. A duel of a longbowman against the same troop without the member gives the same numbers, and the report's unknowns say so ("Opening range").

**Cost.** For a troop with a marksman row and a ranged weapon in hand: one more call of a pure function in each stat update, one compare for a troop with no range percent and up to six compares, two divides and one multiply for a longbowman, then one subtract and one add on two driven properties. No allocation, no lock and no new read. Once a mission, at the gate's first tick on the main thread: two native range reads and four property reads for each longbowman with a missile weapon in hand, up to the first whose range grew (every one of them when none grows). At the mission's end one more check line from stored numbers. Nothing is added per blow, per frame or to a formation query. The native side asks a stat update from four functions (six call sites of callback 22: `0x5D40B0`, `0x5F06F0`, `0x600B30`, `0x600E50`); the first is the wield change, and whether any of the others sits on a per-frame path was not traced.

**UNVERIFIED.**

- The width of the range rule in metres. The research of this job read it as the shooter's capsule radius (0.37 for the Native human) times a run-time global that matches `ranged_target_radius_multiplier` (2.5) by its position; neither live value was read. The gains in percent and which troop is on the floor do not depend on it.
- The table uses base bow values of the live Armory on 2026-12-01 and troop XML Bow skill. A campaign spawn rolls an item modifier, and a captain's perk, a banner, a live race ability and the weather move the two values, so a soldier's side of the floor can differ in play.
- How the weapon's own spread value at `+0x5b0` is built from `WeaponInaccuracy` and the penalties, and the chain from the in-range test to the loosing of an arrow, were not decompiled. The range percent does not write those inputs. No hit rate is claimed, and that the shot is unchanged rests on the reading of `0x5DFFB0` above, not on a game run.
- Whether an integer copy of `AiShooterErrorWoRangeUpdate` feeds another native reader (the scan for its readers covers float instructions only).
- Whether soldiers stand with a bow in hand at the first mission tick. If none does, the check line skips with `reason=none` in every battle and the proof is the two custom battles of step 35.

**Owed, the maintainer's decision.** His sentence reads as all longbowmen, and the Mirkwood, Lothlorien and Rivendell longbowmen and `harad_serp_marksman` gain nothing from this lever on a clear day with the shipped culture doctrine, while their pages show the "Long shot" line. The recommendation is to accept that for this change and to open a follow-up for a faster longbow item on those lines in `tools/ranged_ladders.json`: the item's missile speed is the one lever that lifts the floor with no damage change. The other way is the first build's divide of `WeaponInaccuracy` and `AiShooterError`, which gives those seven tighter shots and gives all 24 more hits; it is his to choose. The fallback value if a battle shows idle archers or too long a stand-off is 6 (6, 7.8 and 9 by tier).

### Hybrid archers, skirmishers and chariot crews (#1681)

[#1681](https://github.com/haterade22/TAOM/issues/1681), on the maintainer's words of 2026-12-01. Status: the data and its tests are built. No game run.

| Row | Before | After |
|---|---|---|
| `hybrid_archer` reload | 8 | 4 |
| `hybrid_archer` armour piercing share | 0.05 | 0.08 |
| `hybrid_archer` `might.meleePercent` | none | 5 |
| `skirmisher` and `mounted_skirmisher` `might.missilePercent` | none | 10 |
| `charioteer` `might.missilePercent` | none | 5 |

A Hybrid Archer is a weaker shot than an Archer or a Longbowman (reload 4 against 8) and a stronger blow. A culture tier scales all three values, so a legendary Hybrid Archer has reload 6, armour piercing 0.12 and melee might 7.5. The Archer, Longbowman and Horse Archer rows are unchanged. A Charioteer gets no reload row: the maintainer corrected "reload speed" to thrown damage.

**Thrown weapons for the chariot crews.** Item3, the fourth weapon slot, was empty on the chariot troops. In every battle roster of each troop:

| Troop | Item3 |
|---|---|
| `ironpass_ram_chariot`, `ironpass_war_chariot`, `ironpass_steel_chariot` | `southern_throwing_axe_1_t4`, the thrown axe that `troops_erebor.xml` already named 20 times |
| `wainrider_raider_chariot` (level 26), `wainrider_war_chariot` (31), `wainrider_sun_chariot` (36) | `eastern_javelin_3_t4`: Rhun's foot troops of levels 26, 31 and 36 (`far_rhun_gate_guard`, `far_rhun_iron_legionary`, `sagarun_storm_forged_marine`) all carry this javelin; the one other tier in `troops_rhun_new.xml` is `eastern_javelin_1_t2` on `wain_darkhan` alone |
| `wainrider_swift_chariot`, `wainrider_warlord_chariot` | no change: the Jagged Throwing Spear |
| `rhun_khamul_black_chariot` | `eastern_javelin_3_t4`, so the Charioteer row's missile bonus has a weapon to act on (a review finding of 2026-12-02: without one, his page listed a bonus no blow of his could use) |

**Throwing skill.** `python tools/rebalance_troops.py --apply` writes it from the role table of [troop-skill-balance.md](troop-skill-balance.md): a carried thrown weapon that is not the main weapon takes 0.9 N x (1 + the culture's Throwing share). Before and after: Ram Chariot 75 to 170, War Chariot 85 to 195, Steel Chariot 95 to 220, Raider-Chariot 50 to 115, War-Chariot 60 to 135, Sun-Chariot 75 to 160, Khamul's Black Chariot 95 to 205. The Swift-Chariot (85) and the Warlord Chariot (95) go to 160: the item registry classes the Jagged Throwing Spear as a Polearm (its crafting template is `TwoHandedPolearm`), so the table does not read it as a thrown weapon, and these two take their parent's new Throwing value through the upgrade clamp. No other skill changed.

**Owed.** A person checks in a battle that a charioteer throws the new weapons from the chariot (the maintainer saw javelins thrown from a chariot in play, the axe is unseen), and the Role line hover of a Hybrid Archer. No game run.

### Morale by tier

The Culture Doctrine's morale row takes two more fields ([culture-doctrine.md](culture-doctrine.md),
"Morale by tier"). Gundabad no longer stands as one block: tiers 1 to 3 start with less morale and can
rout, and tier 6 and higher never rout. A rally aura does nothing for a soldier who can never panic.

The Snow Orc tree (`troops_gundabad_snow.xml`, culture `gundabad`) ends at level 26, which is tier 5. So no
Snow Orc reaches the never-rout floor, blackshields included, where the whole tree stood before this change.
That is what the one rule gives; whether the Snow Orcs should have a floor of their own is the maintainer's
to decide. A hero counts as the top tier, so a Gundabad lord never routs.

**What a weight does not do.** The design note on the issue says a weight governs speed, stamina and how well
the troop survives missiles. Stamina is built, and since #1671 slice 2 every weight but extra heavy and colossal has a stamina row. Speed is not: no trait changes movement speed, and Stamina's
bands are the only thing that slows a soldier. Missiles are built in part: the heavy row's ward needs a shield
in the hand, and the light row carries no penalty. The issue also planned a Gundabad culture row in
`configs/stamina.json`; it was not added, because the main tree's race `pale_uruk` already has a pool of 1.2
there and a culture row would multiply onto it.

### Formations by role

- **The player's troops.** In a single-player field battle or siege that the player leads as general, each
  troop with a role spawns in the formation `playerFormations` names for its function. Heroes and troops
  with no role keep the engine's formation. The Order of Battle screen then keeps this split: it does not
  deal the troops out again, does not load the saved layout, and does not save the role cards over it
  when the deployment ends. The saved layout is left as it was, so the player's own layout is still
  there after a role battle, and last battle's captains and filters are not restored in a role battle
  (the player assigns them again). `Role Formations For Your Troops` in the mod options turns all of
  this off. Three prefixes do this (Patch179: the deal, the load and the save); they share one answer for
  each screen, so a fault in the check puts all three back to vanilla.
- **AI teams.** A doctrine may carry `roleFormations`. Gundabad routes shock and berserker troops to
  HeavyInfantry, and the InfantryMass tactic sends that block ahead of the main infantry. A doctrine
  without the field behaves as before.
- **Limits.** As a sergeant in another lord's army the engine's split stands. When the player delegates
  command, the AI's own split folds the role formations. Role formations stand down in co-op. The order
  bar cards keep their numbers, because one formation can hold two functions. The scope is the player's
  team, not his own party: `Mission.GetAgentTeam` puts every origin under his command, or in his army,
  on his team. When the player serves in an AI lord's army, that army's troops are on the player's team,
  so they get no function routing and no shock vanguard.
  Stamina copies a hero's role multipliers once, when it enrols him (see [stamina.md](stamina.md)); a hero
  enrolled as a captain before he is named general keeps the captain's multipliers. The commander and
  captain rows carry no stamina trait today, so nothing differs.

- **The functions of #1671.** The player's table has a row for each new function a troop can have, except the beast, which has none: the engine's own class places it. In a field battle pike takes the spear slot's formation (LightCavalry), shieldbearer and dual wielder Infantry, hybrid archer and longbowman Ranged, outrider Cavalry, and mounted skirmisher Cavalry (the cataphract, merged into shock cavalry in #1691, was HeavyCavalry until 2026-12-01, night). In a siege: pike Skirmisher (the spear's siege slot), shieldbearer and dual wielder Infantry, hybrid archer and longbowman Ranged, outrider and mounted skirmisher Infantry (as melee cavalry). `PlayerFormationConfigTests` pins a field and a siege row for every function except commander, captain, beast and beast rider; the beast has neither row and the beast rider a field row only, and a second test pins the field slot of every mounted function (below). A creature rider who was a lancer formed up in HeavyCavalry in the field and HeavyInfantry in a siege; as a beast rider he takes HeavyCavalry in the field and, with no siege row, the engine's class in a siege (unseen in a game, a siege above all).

- **A formation of their own for the heavy mounted (2026-12-01, night).** The maintainer agreed to this plan for the player's own army. In a field battle HeavyCavalry is the slot of the charioteers, the machinery and the beast riders (`beast_rider` has the field row HeavyCavalry). Shock Cavalry (`shock_cavalry`) moved to Cavalry, with Melee Cavalry, the outriders and the mounted skirmishers. A troll (`beast`) keeps no row, so the engine's class places it with the infantry. The siege table did not change: `beast_rider` has no siege row, and the engine's own class places it, as before. `TroopRolesConfigProvider.ReadSlots` reads each table alone and `PlayerFormationService.SlotFor` returns null for a function a table lacks, so a field row with no siege row needed no change to the loader.
- **The class rule.** The Order of Battle screen (when the player is general) disables Begin while a class held by the party rosters' healthy troops that are not heroes is neither the main class of a formation nor the largest other class of a formation whose main class is its pair (Infantry with Ranged, Cavalry with HorseArcher); in a siege a missing Cavalry or HorseArcher class does not block (`OrderOfBattleVM.RefreshMissingFormations`, `OrderOfBattleFormationItemVM.RefreshFormation`, read from the installed 1.5.7 DLLs on 2026-12-01). TAOM's rule is stricter than the engine needs and is kept on purpose: a troop forms up among its own engine class. Four Gundabad warg archers (`gundabad_scout`, `gundabad_raiders_boss`, `gundabad_despoiler_of_the_vale`, `gundabad_scout_merc`) are beast riders with `default_group` HorseArcher, and a cavalry slot would take them out of that class. `SpawnAssignmentRules.SlotFor(troopClass, roleSlot)` (`SpawnAssignmentRules.cs` line 30) returns no slot when the troop's class is HorseArcher and the slot is Cavalry, LightCavalry or HeavyCavalry, and the slot otherwise. `SpawnAssignmentHooks.Adjust` calls it right after the table lookup (line 98), and a null slot takes the engine's formation, as a troop with no role does. The four warg archers stay in HorseArcher and every other beast rider goes to HeavyCavalry. The rule is narrower than "a slot may move a troop only inside its own class family" on purpose: a probe over the shipped data found foot spear and pike troops in LightCavalry (167 spear and 24 pike troops) and 9 foot skirmishers in the Skirmisher slot, and the wider rule would have sent them back to the infantry. The cost per spawning agent is one property read and up to four enum compares, with no allocation, no string lookup and no log line. A hero and a troop with no role are untouched.
- **The Python gate.** `test_every_troops_field_slot_is_in_its_own_engine_class_family_except_a_horse_archer_class_beast_rider` (`tools/tests/test_troop_roles.py`) folds Skirmisher to Ranged, HeavyInfantry to Infantry and LightCavalry and HeavyCavalry to Cavalry, and fails a troop whose field slot folds outside its `default_group` family. It allows two older cases that the shipped data has (foot spear and pike troops in LightCavalry, and Infantry class skirmishers in the Skirmisher slot) and the horse archer class beast riders, which it collects and asserts equal to the four warg archers, with the list in the failure message so a new one is seen.
- **The Order of Battle prefixes** (`Patch179_DistributeAllTroops`, `Patch179_LoadSavedLayout`, `Patch179_SaveLayout`, 24, 28 and 24 lines) only ask `SpawnAssignmentHooks.PlayerFormationsActive` and skip the engine's redistribution or layout step. A grep of `Patch179_DistributeAllTroops` for `SlotFor`, `FunctionOf` and `FormationClass` found nothing; `LoadSavedLayout` and `SaveLayout` were not read in full. The new beast rider slot needs nothing there. The cards come from where the agents spawn.

A formation's start position follows its slot: Infantry, Skirmisher and HeavyInfantry at the front,
Ranged at the rear, Cavalry and HeavyCavalry on the left, HorseArcher and LightCavalry on the right.
The engine has one exception (`DefaultFormationDeploymentPlan.GetFormationDefaultFlankAux`, lines
133-144): a formation that holds no troops and is not mounted starts at the rear, and when the team
has significant mounted troops and either cannot spawn with horses or has no foot troops in its plan,
every formation starts at the front, except one with no troops, a LightCavalry one or a HorseArcher one,
which start at the rear. In a field battle the shipped table puts the foot spear troops in the
LightCavalry slot, so in the ordinary case they start on the right flank; in a siege they take the
Skirmisher slot, at the front.

### The encyclopedia

A troop's page shows "Role" with its weight and function, and the hover lists one line for each trait. Under it, a troop whose culture gives its role a tier has a coloured row, "Legendary role", "Rare role" or "Uncommon role", a troop with the assassin mark reads "Assassin" in the row (with the tier after it when he has one), and a kingdom's page lists the culture's roles by tier ("Culture specialties (#1670)": what the player sees). Each card of the troop tree shows the troop's role code (#1671, "Four tiers, nine functions, role codes and the kingdom screen (#1671)").

### Conditions, might and resist (#1652)

Slice 1 of [#1652](https://github.com/haterade22/TAOM/issues/1652). A row may add traits only while a battle's static
conditions hold, and two new traits change the damage of a blow. Nothing here needs a line in `Main/IoC.cs` or
`Main/SubModule.cs`.

**Conditional entries.** A weight, function, culture or race row may carry `conditional`, an array of
`{ "when": { ... }, "traits": { ... } }`. A row without it loads as before. A culture's entry may also carry
`"functions": ["shock", ...]`, which limits it to those functions; the entries of the other three rows never carry it.

| `when` key | Values | Holds when |
|---|---|---|
| `light` | `"day"`, `"night"` | the mission's light is that |
| `weather` | `"clear"`, `"rain"`, `"snow"`, `"fog"` | the mission's weather is that |
| `ground` | one name or a list of names | the mission's ground is any of them: `plain`, `steppe`, `desert`, `forest`, `snow`, `swamp`, `mountain` |
| `siege` | `true`, `false` | the battle is (or is not) a siege |

Several keys in one `when` must all hold. An unknown key, an unknown value, an empty `when`, a missing or empty `traits`, a bad
trait, or `functions` on an entry that is not a culture's skips that one entry with one load-time warning and counts it in
`SkippedRows`; the row still loads, and a row that is itself skipped takes its entries with it. The dynamic keys (`outnumbered`, `winning`, `leaderDead`, `still`, `shieldWall`, `braced`, `inBody`, `healthBelow`) are read since slice 3 (next section);
`braced` was built on 2026-11-29. An override is never conditional (a `conditional` on one skips the override). The shipped file's
conditional entries are the home-ground and sun-and-shadow rows of slice 2, the `siege` rows of Gondor and Sturgia, the `outnumbered` rows (Gundabad's Last Stand, the dwarves, Arthedain, Cardolan), the `winning`
row of Umbar, the `braced` rows of the spear and the pike, the wall rows of Gondor and Isengard, and the shieldbearer's
shield wall (#1690 slice 4, [role-effects.md](role-effects.md#the-shield-wall-slice-4)).

**Filters and the functions of #1671.** A `functions` filter is matched by exact function (`ConditionalRow.AppliesTo`), so a troop that the worksheet of 2026-12-01 moved into a specialised function left every row that named only its old one, and nothing on a page shows a culture's conditional row. The second review of #1671 found 57 such troops in 12 cultures; 49 had moved to a specialised form of the same role. The filters were widened by family on 2026-12-01: a row for archers names bowman, longbowman and hybrid_archer (Dale's rows keep crossbowman too); a row for the shield line names line, spear, pike and shieldbearer; a row for riders that named melee_cavalry or shock_cavalry also names outrider and mounted_skirmisher; and Cardolan's plain row names shock_cavalry and melee_cavalry, so its three knights, cuirassiers now, keep it. Gundabad's Last Stand row (guard, berserker until #1691, shieldbearer, berserker since) holds the same troops. A comparison of the generated file on trunk with the widened data showed no troop with a row it did not have before.

`python tools/troop_roles.py --check` now fails when a filter names a source function and leaves out a specialised function that a troop of the culture or its bandit pair has (`FUNCTION_SOURCES` and `conditional_filter_problems` in `tools/troop_roles.py`). It cannot see a move between two functions a kit gives, or a move to a role of another kind. Eight troops made the second kind of move and stay outside their culture's row, which the maintainer accepted on 2026-12-01: `gondor_lam_vet_swordman`, `gondor_loss_axebearer`, `gondor_loss_lumberman_merc`, `gondor_loss_vet_axebearer`, `gondor_loss_vet_guard` and `gondor_met_glaiveman` (shock now), `gondor_pel_skirmisher` (skirmisher now) and `eredluin_axeman` (shock now). `ShippedConditionalRowsResolveTests` pins troops of each family and three of the eight.

**Bandit rows (#1673).** A bandit culture carries the conditional entries of its parent, in the same order, as it carries its specialties: the maintainer's choice of 2026-12-01. Six of the eight bandit rows already did. `erebor_warriors` took Erebor's outnumbered row and `mirkwood_stalkers` took Mirkwood's night row. One troop changes today: `mirkwood_stalkers_boss`, a light archer, has 5% more missile damage at night; `erebor_warriors_boss` is an archer too, and the outnumbered row is for the shield line. `python tools/troop_roles.py --check` fails for a bandit row whose entries differ from its parent's.

**What else a move costs.** A troop has one function row, so the worksheet's moves also changed traits, and the maintainer was told on 2026-12-01: 11 troops that went from spear to shieldbearer had no set spear and no reach (since #1691 the `spear` variant gives both back); 11 that went from shock_cavalry to outrider have no lance charge row; `dragon_wrath_ash_shieldguard` (guard to shieldbearer) had no rally aura (since #1691 the `elite` variant gives it one); the five mounted skirmishers have no charge row; and four Harad riders (`harad_pz_dune_cataphract`, `harad_pz_camel_rider`, `harad_pz_camel_marauder`, `harad_reg_scout_cav`) left shock_cavalry, which had Harad's 1.15 factor on trunk and is rare for Harad now, for functions that Harad gives no tier (since #1691 `harad_pz_dune_cataphract` is shock cavalry again).

**Merge order.** `TroopRoleResolver` takes the mission's conditions as an input (`in MissionConditions`). The traits of a troop are
its weight row plus its function row, scaled by its culture row, plus its race row; then, in a mission, each matching conditional
entry of the weight row, the function row, the culture row and the race row, in that order, added with the ordinary merge rule
(percents add, a charge's speeds are the later row's); then the troop's override replaces the traits it names. The culture's scale
never reaches a conditional trait. A culture's entry with no `functions` applies to every function and to a troop with no role that has a race row or an
override (a troop with no row at all gets no profile); one with `functions` applies only to a troop whose function it names (a hero's function is Commander or Captain). A weight entry applies
to a troop with that weight and a function entry to a troop with that function, so neither reaches a hero (no weight) or a troop with
no role. `MissionConditions.Neutral` (None on every axis, not in a mission) matches no entry, `siege: false` included: the
encyclopedia resolves with it, so a troop's page shows the role the troop has unconditionally and no conditional row, with one exception: the shieldbearer's shield wall, which `TroopRoleDescriber.TraitLines` reads from the function row (`TroopRoleResolver.ShieldWallMissilePercent`).

**The conditions.** Read once when the gate opens (`MissionConditionsReader`, main thread) and set on the runtime before the cache is
warmed and before the gate is live; `Clear` resets them to neutral when the mission ends. `SetConditions` also clears the cache, and a
profile built while a mission ended is never kept, so no profile resolved under one mission's conditions is read in the next.

| Axis | Source | Rule |
|---|---|---|
| Light | `Scene.TimeOfDay` (decompiled `TaleWorlds.Engine.Scene.cs:30`) | day from `conditions.dayFrom` (default 6) up to `conditions.nightFrom` (default 20), night otherwise; an hour outside 0 to 24 or not a number is none |
| Weather | `Scene.GetRainDensity()` (`Scene.cs:868`), `GetSnowDensity()` (`:878`), `GetFog()` (`:783`) | snow if its density reaches `conditions.snowFrom`, else rain at `rainFrom` (both default 0.1, an estimate), else fog at `fogFrom`, else clear; fog has no default, so with no `fogFrom` in the data it is never reported (a clear noon battle read `fog=1.00`, run `20261129-015912`, so the engine's value is not a share of fogginess); one density that is not a number makes the axis none |
| Siege | `Mission.IsSiegeBattle` (`Mission.cs:1377`, set in `MissionCombatantsLogic.EarlyStart`, line 111) | true or false |
| Ground | `grounds.scenes`, then `Mission.TerrainType` | the longest scene-name start in the table that fits `Mission.SceneName` (`Mission.cs:1067`, case ignored); else the mission's terrain when `Mission.HasValidTerrainType` (`:1077`), else none |

`Scene.IsDayTime` is not used: it is `floor(TimeOfDay) >= 2 && < 22` (`Scene.cs:42-50`), so 20:00 to 21:59 count as day and so does
the dark from 02:00 to 05:59. `Mission.TerrainType` answers Water for an invalid terrain (`Mission.cs:1079-1087`), so it is read only
when the terrain is valid. The terrain map: Plain and RuralArea to plain; Steppe to steppe; Desert and Dune to desert; Forest to
forest; Snow to snow; Swamp to swamp; Mountain, Canyon and Cliff to mountain; every other terrain (fords, lakes, rivers, bridges,
seas, beaches, restrictions) to none. A terrain the engine adds later is none until it is given a row, and a test fails until it has
one. Rain beats fog because a fog density is nonzero on many mornings.

What the reader sees in a Custom Battle. `BannerlordMissions.CreateAtmosphereInfoForMission` (`BannerlordMissions.cs:83-105`) maps the
five times of day (6, 12, 15, 18, 22) to the atmosphere names `TOD_06_00_SemiCloudy`, `TOD_12_00_SemiCloudy`, `TOD_04_00_SemiCloudy`, `TOD_03_00_SemiCloudy` and `TOD_01_00_SemiCloudy` (`BannerlordMissions.cs:92-96`), and
sets only the season in its time information. `OpenCustomBattleMission` (`:109`) builds `new MissionInitializerRecord(scene)` with
that atmosphere and never sets a terrain, so `TerrainType` keeps its default of -1 (`MissionInitializerRecord.cs:8`): a Custom Battle
has no valid terrain, and its ground comes from the scene-name table or is none. Its scene name is the chosen map's id. A campaign
battle takes its terrain from the map face under the party (`SandBoxMissions.cs:52`) and its atmosphere from the weather model. What
the native `GetTimeOfDay` answers for those atmosphere names is not in the managed code and is not verified: the conditions line shows
it.

**The line.** One INFO line at the gate: `[TroopRoles] conditions: light=<day|night|none> weather=<clear|rain|snow|fog|none>
ground=<name|none> siege=<true|false> hour=<h.h> scene=<name> rain=<d.dd> snow=<d.dd> fog=<d.dd>`. The three densities are there so a
threshold can be tuned from a run. The `taom.troop-roles.armed` pass line ends with the same four values:
`armed=true profiles=<n> light=<..> weather=<..> ground=<..> siege=<true|false>`.

**might and resist.** `might { meleePercent, missilePercent }` changes the damage of the attacker's melee blow or missile by that
percent. `resist { cutPercent, piercePercent, bluntPercent, missilePercent }` makes the victim take that percent less damage of the
blow's damage type, and of any missile; a missile takes both, one after the other. Both may be negative (a weakness, or orcs in
daylight): might from -90 to 300 and resist from -300 to 90 for each value of one row, where every other trait must still be 0 or
more. Rows add their percents, and the sum is held to the same range when the profile is built. They join the same seam as the
other damage traits (`ApplyDamageAmplifications`): the damage is multiplied by `1 + might / 100` and by `1 - resist / 100` for each
percent that applies, after the charge, bonus and weakness factors, each factor never below zero, and the damage is never below zero;
a damage that is not a number passes through. The blow's type is `AttackCollisionData.DamageType` (decompiled
`AttackCollisionData.cs:112`, an int of `DamageTypes`: cut 0, pierce 1, blunt 2, `Mission.cs:5522` casts it). A mount that is hit takes
no resist, and a mount that strikes counts as its rider (as for the other traits). Blows blocked by a shield, fall damage and a horse
charge are declined as for the other damage traits. The knockdown, knock-back, dismount, stagger and fear resistances are slice 4 ("Resistances to knocks, stagger and fear (#1652)" below) and poison is slice 9 (`resist.poisonPercent`, "Bane weapons and poisoned missiles (#1652)"). The encyclopedia shows a line for each side of might and each of resist that the unconditional profile has, for example
"Might: +25% melee damage", "Might: 30% less melee damage", "Resists cutting blows: 20% less damage" and "Weak to missiles: takes 50%
more damage".

**Check lines.** `taom.troop-roles.damage` ends `... weak=<n> might=<n> resist=<n> dynamic=<n> bane=<n> ram=<n> mountweak=<n>` (blows whose damage might or resist changed, since slice 3 the blows a dynamic rule changed, since slice 8 the blows a bane changed, and since #1670 slice 3 the horse charges a ram raised and the missiles at a mount a weakness raised). The
command trial's verdict line has `might=<n> resist=<n> dynamic=<n>` after `weak=<n>`.

**Rally sources spread over frames.** `RallyPulseScheduler` gives the n-th source added an offset of `n mod 10` tenths of a second off
its first wait, so sources added together first pulse in different frames across the first second (the first one a full second after
it is added, the tenth after 0.1 s); afterwards each pulses once a second. A first pulse carries only the time since the source was
added. The cap of 8 queries a frame and the interval are unchanged. This replaces the statement under Performance that sources pulse
in the same frame.

**Cost, as the standing rule asks.**

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Read the conditions | once per mission | 4 native scene reads, 3 managed property reads, one pass over the scene table | one reading | main |
| Match a conditional entry | once per distinct character per mission (cache miss), up to the entries on 4 rows | no agent | one merged trait row for each matching entry | the thread that missed: the main thread at the gate and at agent build, rarely another |
| `might` in a blow | per damage-model call (10 to 13 a second in the three measured battles of 300) | the attacker's profile, already read | none | damage threads |
| `resist` in a blow | the same | the victim's profile, already read | none | damage threads |
| Two new counters | per blow that might or resist changed | one interlocked add each | none | damage threads |
| Rally spread | the same pulses as before | no change in the number of queries | none | main |

The per-hit additions are a null test each and, when a trait is there, one switch on an int and at most three multiplications. They are
estimates from reading the code, not measurements. The measurement owed is a battle of 1000 soldiers, for `calls=` over `seconds=` in
the damage line, and the rally line's `slowest_ms=`, which should fall from 1.911 ms (run `20261129-011026`) toward the cost of one
source plus the first-run cost, with `total_ms=` about as before. Run `20261129-015912` fell short of that: `total_ms=` fell from 20.1 to 15.6, but `slowest_ms=` rose from 1.911 to 2.580,
so the slowest frame is an outlier that spreading the sources did not remove. Since slice 3 the rally line says when it ran, `slowest_at=<s.s>`, the seconds after the gate opened (below).

### The team board, dynamic conditions and Last Stand (#1652)

Slice 3 of [#1652](https://github.com/haterade22/TAOM/issues/1652). Three pieces: a board that holds each team's numbers and flags and is refreshed twice a second, seven more `when` keys that read it and the blow at each use, and one more trait, `holdNerve`, that keeps a troop from panicking. Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`. Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the board and the Last Stand resist; hold nerve has no game run (the runs owed are at the end of this section).

**The team board.** `TeamBattleBoard` holds one row for each `Team.TeamIndex`. `TeamBattleTicker` writes the rows every 0.5 s on the main thread, from `TroopRolesMissionLogic.OnMissionTick`, while the gate is open and the mission is in battle mode (the condition the rally aura uses). Any thread reads a row with `Volatile.Read` on plain floats and ints: no lock, no allocation, no engine call. A team index travels in a 10-bit field above -1 (`CompressionMission.cs:166`, `TeamCompressionInfo = new CompressionInfo.Integer(-1, 10)`), so the board holds 1024 rows and ignores an index outside them. Each row has:

| Field | Meaning |
|---|---|
| `Ratio` | Enemy soldiers over own soldiers. Every team hostile to this one counts as enemy, every other team (an allied army included, itself first) as own. No enemy gives 0. No own soldiers, or a count that is negative or not a number, gives NaN, which no rule reads as a ratio |
| `OwnRemovedShare`, `EnemyRemovedShare` | The share, 0 to 1, of this team's side and of the opposing side that the engine has removed so far (`Mission.GetRemovedAgentRatioForSide`) |
| `Winning` | The enemy's removed share minus the team's own is at least `board.winningMargin` (default 0.1). An even start is not winning, and a margin of 0 or less never is |
| `LeaderDead` | The team's general has been killed or struck down (a general who routs has not fallen). Set from an event, not by the ticker (below) |

**What the soldier count holds.** The count of a team is the length of `Team.ActiveAgents` (`Team.cs:114`). An agent enters it in `Agent.SetTeam` (`Agent.cs:2211-2220`, which calls `Team.AddAgentToTeam`, `Team.cs:655`) and leaves it in `Mission.OnAgentRemoved` (`Mission.cs:3008`, `affectedAgent.Team?.DeactivateAgent(affectedAgent)`). So it holds every spawned soldier, hero and the player who is still on the field; it leaves out a mount, which has no team (lesson "Mounts carry no Team", `adapters-taleworlds-api.md`), and a soldier who has not spawned. A soldier who is routing still counts until the engine removes him. A battle with reinforcement waves does not read as lost because the rest of an army is still to come: the ticker adds, once for each side that has a team in the group, the troops that side has not spawned yet, `DefaultBattleMissionAgentSpawnLogic.NumberOfRemainingDefenderTroops` and `...AttackerTroops` (`DefaultBattleMissionAgentSpawnLogic.cs:68`, `:70`, the `RemainingSpawnNumber` of the side's active phase, which the spawner lowers as it spawns, `:715-740`). That is the side's total strength where the engine offers it. A mission with no such spawner has no reserve, and the ratio then reads the field only. The removed share needs no reserve term: the engine divides the removed count by the side's whole strength, `_initialAgentCountPerSide`, which `SetInitialAgentCountForSide` sets from the sum of every phase's `TotalSpawnNumber` (`DefaultBattleMissionAgentSpawnLogic.cs:403-404`, `:467-468`; `Mission.cs:2509-2522`), and it counts one removal for each agent that has a team and a battle side (`Mission.cs:3029-3031`).

`Team.QuerySystem.MemberCount` was read and not used. It sums `Formation.CountOfUnits` over the team's formations (`TeamQuerySystem.cs:231-239`), so it leaves out a hero or the player who is in no formation, and it comes from a `QueryData<int>` built with a lifetime of 2 s (the `2f` at `TeamQuerySystem.cs:239`; `QueryData<T>.Value` re-evaluates only once the lifetime has passed), so it can be two seconds old.

**The leader's death.** `TroopRolesMissionLogic.OnAgentRemoved` hands the removed agent and his `AgentState` to `TeamBattleTicker.NoteRemoved`. When the state is `Killed` or `Unconscious` (the engine also reports a rout here, and a routed general has not fallen; review of 2026-11-29), the gate is open and `agent.Team.GeneralAgent` is that agent, it calls `Board.MarkLeaderDead(teamIndex)`: one interlocked write of a pending flag per team and one of a flag that says some team is pending. The next tick applies the marks (`ApplyPending`) before it writes the rows, once for each team, and counts the death. The reason is the thread. `Mission.OnAgentRemoved` calls the behaviors' `OnAgentRemoved` (`Mission.cs:3000-3015`), and the engine's thread table lists it under "Either: native decides, and off-main is observed" (`docs/reference/engine/mission-frame-threads-and-native-costs.md`, line 141): a v1.4.8 player log caught it off the main thread (#634). So the callback reads the agent's own team and general and writes nothing else. A mount has no team, so a dead horse marks nothing. Nothing takes the flag back: a general who falls stays fallen for the mission.

**Dynamic `when` keys.** Every `conditional` entry may use them beside the static keys (a `when` may mix both). `braced: true` holds when the troop's formation stands in the Square or the Circle arrangement (`Formation.ArrangementOrder`, the read `shieldWall` makes): the stances the set-spears behaviour, its ring and the Culture Doctrine's braced walls order, and ones the player can order himself. The shipped `spear` function row uses it: in a square a spearman takes 10 percent less pierce damage (a lance thrust). The first row gave blunt resist and no rout; the reviews of 2026-11-29 showed that the blunt resist could never meet a horse's charge, because the damage hook declines a charge collision for every trait, and that no rout for every spearman in any square, a player's too, is a large change with no game run. Every Square and every Circle counts, whoever ordered it: the two brace behaviours, the spear ring, the engine's own defensive ring, the Culture Doctrine's walls and foot charge, the Fords lanes and the player.

| Key | Value | Holds when | Where the input comes from |
|---|---|---|---|
| `outnumbered` | a number above 0 | the team's `Ratio` is at or above it | the board row of the troop's team |
| `winning` | `true` or `false` | the team's `Winning` equals it | the board row |
| `leaderDead` | `true` or `false` | the team's `LeaderDead` equals it | the board row |
| `still` | `true` | the troop's own speed is under 0.5 m/s | the blow's `AttackerAgentMovementVelocity` or `VictimAgentMovementVelocity` (`AttackInformation.cs:347`, `:281`), read as `chargeImpact` reads it: the forward speed of a rider, the length on foot |
| `shieldWall` | `true` | the troop's formation is in the shield wall | the blow's `AttackerFormation` or `VictimFormation` (`AttackInformation.cs:364`, `:370`, `:295`, `:301`), then `Formation.ArrangementOrder.OrderEnum` (`Formation.cs:394`, a property of a struct; `ArrangementOrder.cs:30`, a readonly field) |
| `inBody` | a whole number of 1 or more | the formation holds at least that many units | the same formation, `Formation.CountOfUnits` (`Formation.cs:192`, `Arrangement.UnitCount + _detachedUnits.Count`; `LineFormation.cs:188`, a list count) |
| `healthBelow` | a fraction above 0, up to 1 | the troop's hit points over his limit are under it | the blow's `AttackerHitPointRate` or `VictimHitPointRate` (`AttackInformation.cs:343`, `:277`), the rate before the blow |

`still` and `shieldWall` take `true` only: a `false` would name every other state, so the loader refuses it. A key with a bad value skips its entry with a warning and counts it, like any other bad entry.

The team of a blow is not a field of `AttackInformation`. The hook reads `AttackerAgent.Team` (`Agent.cs:905`, an auto-property) or, for a horse's blow, `AttackerFormation.Team` (`Formation.cs:90`, a readonly field), then `Team.TeamIndex` (`Team.cs:120`, which is `MBTeam.Index`, a field of a struct). A troop with no team, a team the board has not read and an index outside the board are the same answer: no team value, so a rule that names one does not hold. This includes `winning: false` and `leaderDead: false`, which hold only for a team the board has read. A NaN ratio, speed or health never satisfies a rule. When a horse strikes, `AttackerHitPointRate` is the horse's health (`AttackInformation.cs:343` takes it from the attacking agent), so the rider's health is left unread and a `healthBelow` rule does not hold for that blow.

All of this is managed code with no native call and no scan of other agents. `Formation.ArrangementOrder` and `CountOfUnits` read plain fields and list counts; `SetArrangementOrder` replaces the arrangement struct (`Formation.cs:742-754`) and a unit joins or leaves a list, so a reader on a damage thread can see a value one change old. A count or an enum read does not throw on that, but which thread makes those changes was not read, and the engine gives no thread guarantee for these reads, so this is read from the source and not proven by a run.

**How a rule applies.** An entry with at least one dynamic key becomes a `DynamicRule` on the profile instead of being added to the traits. Its static keys are tested once, when the profile is resolved: a miss drops the rule then, so a night rule on a day mission is never asked at a blow. An entry with static keys only is added as in slice 1. `TroopTraits.HasDynamic` is true only when a profile has a rule, and every hook path tests it before it reads any input; a profile without one takes the slice 1 path unchanged. The rules of a profile keep the order of their rows: weight, function, culture, race.

At a blow, the rules of the attacker's profile are asked of the attacker's inputs, and the rules of the victim's profile of the victim's. A rule that holds adds its `might` percent to the attacker's baked `might` percent and its `resist` percents to the victim's, before the clamp that slice 1 uses: the sum is held to -90 to 300 for might and -300 to 90 for resist, then the factor is `1 + percent / 100` (for resist `1 - percent / 100`), never below 0. A rule's `might` applies on the attacker only and its `resist` on the victim only, whichever profile carries it. A mount that is hit takes no resist, and a mount that strikes counts as its rider.

**Which traits a dynamic entry may carry.** `might`, `resist` (its four damage percents only: a dynamic entry that names a knockdown, knock-back, dismount, stagger or fear percent is skipped, see "Resistances to knocks, stagger and fear (#1652)") and `holdNerve: true`, and at least one of them. Any other trait (`chargeImpact`, `bonusVs`, `weakTo`, `missileWard`, `armorPiercing`, `rallyAura`, `stamina`, `marksman`, `auras`, `poison`) skips the entry at load with a warning and counts as a skipped row. The reason is the mechanism: those traits are read once per profile (stamina at enrolment, a rally source at registration), rolled in a hook with its own chance, or folded into a charge curve, and none of them asks "does this hold now" at each use. The check is by reflection over `TraitSet`, so a trait added later is refused in a dynamic entry until it is given such a mechanism.

**Last Stand (`holdNerve`).** A new bool trait, `"holdNerve": true`. In a row without a condition it means the troop never panics. In a dynamic entry it holds only while the entry's conditions hold. The seam is `CanPanicDueToMorale` in `TaomBattleMoraleModel` and `TaomCustomBattleMoraleModel`, one more term beside the race ability's `RaceAbilityHooks.HoldsNerve`: `!TroopRoleHooks.HoldsNerve(agent)`. The engine asks it from `CommonAIComponent.OnTickParallel` (`CommonAIComponent.cs:78`, a parallel tick, so on a worker thread), only when the agent is AI-controlled, is not retreating and has morale under 0.01 (`:84`), through `CanPanic()` (`:86`, `:174-176`). When the answer is "cannot panic", the engine sets his morale to 0.01 and goes on (`:84-93`), so he keeps fighting and a rout does not spread from him. He is asked again only when his morale falls below 0.01 again. The hook reads the agent's profile, his team index, his formation and, only for a rule that has `still`, his speed (`Agent.MovementVelocity`, a native call, `Agent.cs:712`); his health is a managed field (`Agent.cs:1501`). It writes nothing except an interlocked count of true answers. A troop with no nerve trait costs one flag test.

```json
{ "when": { "outnumbered": 2.0 }, "functions": ["shieldbearer"],
  "traits": { "resist": { "cutPercent": 15, "piercePercent": 15, "bluntPercent": 15 }, "holdNerve": true } }
```

On a culture row, that entry makes the culture's shieldbearers resist 15 percent of every melee type and never rout while their side is outnumbered two to one. In the encyclopedia, an unconditional `holdNerve` gets one line, "Never routs" (`taom_troop_trait_nerve`); a dynamic one gets none, like every conditional row but the shieldbearer's shield wall.

**Where it does nothing.** `holdNerve` does nothing for a culture that never routs (`neverRout`, or a tier at or above `neverRoutFromTier`): `CanPanicDueToMorale` is already false there, and the check line still counts the asks the troop-role term answered, which are ahead of the culture's term in the expression. It does nothing for the player's own soldier (a player-controlled agent is skipped at `CommonAIComponent.cs:80`), and nothing for a mount. A rally aura gives nothing to a soldier who can never panic, as before. A dynamic rule whose team value is unknown (no team, a team with no soldiers, a mission whose spawner is missing for the reserve) simply does not hold. A mission whose gate is shut has no board, no rule and no nerve.

**Check lines.**

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.board` | `ticks=<n> teams=<n> max_ratio=<x.xx> leader_deaths=<n>` when ticks is above 0 | `reason=no-ticks` |
| `taom.troop-roles.nerve` | `held=<n>` when above 0 | `reason=none` |

`max_ratio` is the largest finite ratio any team showed, and 0.00 when none was. `held` counts the asks that were answered true: one troop can count several times, each time his morale falls to the floor again. `taom.troop-roles.damage` ends `... resist=<n> dynamic=<n>`, where `dynamic` is the blows whose might or resist factor a dynamic rule changed; the blow counts in `might` or `resist` too. The command trial's verdict line has `dynamic=<n>` after `resist=<n>`.

**Cost, as the standing rule asks.**

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Board tick | twice a second, in battle mode, gate open | per team `ActiveAgents.Count`, `Side`, `TeamIndex`; one native `IsEnemyOf` for each ordered pair of teams (12 for four teams); two `GetRemovedAgentRatioForSide`; two reserve reads; one `Publish` of about six stores. No agent | nothing after the first tick (the scratch arrays grow only past 8 teams) | main |
| Board read | at each use of a team rule | six `Volatile.Read` | none | any |
| Dynamic inputs in a blow | each damage-model call, only when the attacker's or the victim's profile has a rule | about 8 managed reads for a side: the agent or formation for the team, `TeamIndex`, the arrangement's enum, two list counts, one float of the blow | none (readonly structs) | damage threads |
| Rule evaluation | each rule of such a profile, each blow | up to seven comparisons | none | damage threads |
| Dynamic count | each blow a rule changed | one interlocked add | none | damage threads |
| Leader mark | each agent removal while the gate is open | `agent.Team`, `GeneralAgent`, one reference compare; an interlocked write only for a general | none | any |
| Nerve ask | each time the engine finds a troop under 0.01 morale, not retreating | one cache read by reference and one flag test for a troop with no nerve trait; with a rule, the board read, the formation reads and, for `still`, one native velocity read | none | worker |

Measured: nothing yet for these pieces. The damage-hook rate (10 to 13 calls a second in battles of 300) bounds the per-blow cost: at that rate a dynamic profile adds about 200 managed reads a second. The estimate to confirm is the board tick, whose only native part is `IsEnemyOf`; the board line's `ticks=` against the damage line's `seconds=` should show two ticks a second, and a battle of 1000 soldiers (still owed from slice 1) is the run that would show any frame cost. No timer is in the tick.

**Game runs owed.** A battle of 100 against 400 with a Last Stand entry on the small side: `board max_ratio=` above the entry's number, `nerve held=` above 0, `damage dynamic=` above 0 if the entry carries a resist. A general's death: `board leader_deaths=` above 0. A battle with reinforcement waves: `max_ratio=` stays near the field ratio and does not jump at the first tick.

### Resistances to knocks, stagger and fear (#1652)

Slice 4 of [#1652](https://github.com/haterade22/TAOM/issues/1652). Five more fields on the `resist` row make a troop harder (or, below zero, easier) to knock down, knock back, dismount, stagger and frighten. They are baked values: read once when the profile is built, applied in the seams below. Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`. Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the knock and stagger resistances; fear resist has no game run (the checks owed are at the end of this section).

| Field | Meaning | Where it is applied |
|---|---|---|
| `knockdownPercent` | Percent more resistance to a knockdown | `GetKnockDownResistance` in the two TAOM agent stat models |
| `knockbackPercent` | Percent more resistance to a knock-back | `GetKnockBackResistance` in the same two models |
| `dismountPercent` | Percent more resistance to being dismounted | `GetDismountResistance` in the same two models |
| `staggerPercent` | Percent more stagger threshold | `CalculateStaggerThresholdDamage` in `TaomCombatMechanicsModel` and `TaomCustomBattleDamageModel` |
| `fearPercent` | Percent less of the dread aura's drain, of the drain that `suppress` and `demoralize` leave (#1690), and of the morale lost when the side's general falls (sway) | `DreadPulseRunner`, through `DreadFearHooks.FactorOf`; `RoleEffectRunner`; `SwayRunner.Shake` |

```json
"shieldbearer": { "resist": { "knockdownPercent": 40, "staggerPercent": 25, "fearPercent": 30 } }
```

On a culture entry (the culture's scale never reaches an entry):

```json
{ "when": { "light": "night" }, "functions": ["shieldbearer"], "traits": { "resist": { "knockbackPercent": 50, "dismountPercent": 20, "fearPercent": 10 } } }
```

**The range.** Each field is a number from -90 to 300, for each row and for the sum of rows (the builder holds the sum to it, and a value that is not a number counts as zero). It is the range of `might`, not of the damage percents of `resist` (-300 to 90), because these four values are multiplied by `1 + percent / 100` as might multiplies damage: below -90 would leave less than a tenth, and -100 or less would make a resistance zero or a threshold negative. A resistance of 100 or more is not a division by anything here. Fear is `1 - percent / 100` held to 0 to 2, so 100 or more is no drain, never a gain. The same range serves all five fields so the validator and the completeness test stay one rule.

**The arithmetic.** The engine floors a man on foot when a blow's damage reaches `max health x Max(0, resistance - penetration)` (`MissionCombatMechanicsHelper.cs:346-347`: `float num = victimMaxHealth * Math.Max(0f, victimResistance - attackPenetration); return inflictedDamage >= num;`), and the stat model's number is that resistance. A role raises it: `resistance x (1 + percent / 100)`, the way a Race Ability's percent does (`RaceAbilityService.Times`). So +100 doubles it, and the attacker's penetration is still taken off after. The stagger test is the other way round: a blow does not flinch the man when `InflictedDamage <= threshold` (`MissionCombatMechanicsHelper.cs:21-22`), so a higher threshold is harder to stagger, and `TaomCombatMechanicsModel` already multiplies it by the race's `staggerThresholdMultiplier`. Both come from `TroopRoleService.ScaleResistance` and `ScaleStaggerThreshold`.

Every gate is a positive requirement, so a value that is not a number is left as it was: a percent that is NaN is no change; a resistance or a threshold that is not above zero and below `TroopRoleService.UnboundedResistance` (1e30) is returned as it was. That last limit is the non-human case. The engine answers `float.MaxValue` for an agent that is not human (`SandboxAgentStatCalculateModel.cs:314`, `:333`, `:343`; the Custom Battle model's `CustomBattleAgentStatCalculateModel.cs:131`, `:150`, `:161`), and a percent must neither turn it into a finite number nor overflow it, so it stays `float.MaxValue`. The percent is held to the row's range again inside the service, which keeps the factor between a tenth and four.

**Which agent is asked.** The engine asks the victim, and only a human (`Mission.cs:5616`, `if (victimAgent.IsHuman)`, for a melee blow; `:5918` onward is the same shape for a missile):

| Victim | What the engine asks | Lines |
|---|---|---|
| A man on a horse | `DecideAgentDismountedByBlow(attacker, rider)`: his dismount resistance first, and when that does not unhorse him, his knockdown resistance (`DecideWeaponKnockDown`); either unhorses him | `Mission.cs:5621`, `MissionCombatMechanicsHelper.cs:39-40`, `:338` |
| A man on foot | Knock-back, then knockdown | `Mission.cs:5628`, `:5632`; `MissionCombatMechanicsHelper.cs:70-71`, `:338` |
| A horse | Only `DecideMountRearedByBlow`, which reads no resistance | `Mission.cs:5638` |
| A horse hit by a charging horse | `ChargeDamageCallback` asks knock-back and knockdown of the victim, mount or not, and the knockdown answer for a non-human is `float.MaxValue` | `Mission.cs:6114`, `:6122` |

So the agent is always the rider or the foot soldier, whose character is the role's; the rider's resistance is the mounted soldier's own, and a knock-back percent never matters for a rider, because the engine never asks him. A mount has no character, so it gets no profile and no role resistance (and the engine's number for it, `float.MaxValue`, is not scaled). A non-human that does have a character gets the engine's `float.MaxValue` back unchanged. A stagger that raises the threshold also stops the dismount, the knockdown and the knock-back of that blow, because a weapon hit that is shrugged off is declined by all three (`MissionCombatMechanicsHelper.cs:32`, `:55`, `:79`; a horse charge and a kick or bash knock back regardless): it is the widest of the five.

TAOM's own charge knockdown reads the same stat-model number (`CombatMechanicsHooks.BuildChargeKnockdownContext`, `victimKnockDownResistance`, used at `ChargeKnockdownService.cs:92`), so a role's knockdown percent reaches TAOM's horse charge rules by that route. It does not reach Hammerhand's shield bashes and kicks (`BuildShieldBashContext` takes a race ability factor and the career counter, never `GetKnockDownResistance`), nor TAOM's forced knockdowns (the troll brute-force ring, the elephant-like creature attacks, Sauron's slam), which never ask.

**Order in the model.** After the race ability's step (the role term wraps it) and, for knockdown in the campaign, inside the career counter, which stays outermost. In `TaomCombatMechanicsModel` and `TaomCustomBattleDamageModel`, the stagger term wraps the combat mechanics' own step. One added expression in each override; the table at the end of this section has the class sizes.

**Fear.** `DreadPulseRunner` multiplies the target's drain by `DreadFearHooks.FactorOf(target.Character)`. Dread Aura holds an internal static `Func<BasicCharacterObject, float>`, `FearFactorOf`, which `TroopRolesModule.InitializeStatics` sets to `TroopRoleHooks.FearFactor`, as `StaminaHooks.RoleMultipliers` and `FormationRoutingHooks.FunctionOf` are set. So Dread Aura names no Troop Roles type. The factor is 1 for a troop with no fear percent, else `1 - percent / 100` held to 0 to 2; an answer outside 0 to 2 or not a number from the delegate is read as 1. This hook scales the aura's pulse only. Two other readers ask the service for the same factor themselves: the chieftain pass when a general falls (`SwayRunner`), and the drain of `suppress` and `demoralize` (`RoleEffectRunner`, #1690). Vanilla's per-death morale loss is not scaled: `BattleMoraleModel.CalculateMoraleChangeToCharacter` is also the morale a soldier gains from a kill, and its caller applies the sign, so an override there would shrink the gain as well ([dread-aura.md](dread-aura.md), "Career counter"; the comment in `DreadPulseRunner`). The signature strikes' and hero abilities' fear bursts (`MoraleShock`) are not scaled either. The count of fear-scaled drains is of pulse targets whose factor was not 1, before the aura's falloff and floor are applied, so a count of 5 does not mean 5 drains were above zero.

**One owner for each value.** Race-level knockdown and stagger are `raceModifiers.knockdownResistanceMultiplier` and `raceModifiers.staggerThresholdMultiplier` in `combat_mechanics/combat_mechanics_config.json`, and race-level fear is `raceResist` in `dread_aura/dread_aura_config.json`. A `races` row of `troop_roles.json` (and an entry of its `conditional` list) that names `knockdownPercent`, `staggerPercent` or `fearPercent` other than 0 is skipped with a warning that names the file where the value belongs, and counts in `SkippedRows`. The provider knows the section it reads, so the check is `TraitValidator.Problem(set, raceRow: true)`. Weight, function, culture-conditional and override rows take all five. `knockbackPercent` and `dismountPercent` have no race-level home today (a Race Ability carries them as a live effect, not as a standing race value), so a races row may carry them.

**A dynamic entry carries the damage percents only.** An entry with a dynamic key (`outnumbered`, `winning` and the rest) may carry `might`, the four damage percents of `resist` and `holdNerve`. A `resist` that names any of the five new fields (other than 0) skips the entry at load with a warning, counted as a skipped row; the row it sits on still loads. The reason is the mechanism: the five are read where the profile is built, and the stat models and the dread pulse ask no per-blow condition inputs. A static entry (`light`, `weather`, `ground`, `siege`) may carry all five, because it is baked at the gate. Resolving a dynamic rule builds its `resist` from the damage fields only, so a field that reached a rule by another road would still be ignored.

**Encyclopedia.** `TroopRoleDescriber.TraitLines` gives one line for each of the five that the unconditional profile has, after the damage resist lines: "Resists being knocked down: +25%" and "Easily knocked down: 25% less resistance" for a negative value, and the same for knock-back, unhorsed and staggering; "Resists fear: dread drains 35% less of his morale" and "Weak to fear: dread drains 35% more of his morale". A fear resistance beyond 100 is shown as 100. The keys are `taom_troop_trait_resist_knockdown`, `_knockback`, `_dismount`, `_stagger` and `_fear`, each with a `_weak` twin.

**Check line and trial facts.**

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.resist` | `knock=<n> stagger=<n> fear=<n>` when any is above 0 | `reason=none` |

`knock` counts the asks of the three stat-model seams that a troop's resistance changed (one counter for the three), `stagger` the thresholds it changed, `fear` the dread pulse targets whose factor was not 1. A count is an ask, not a decision: the engine can ask and not use the number. The roles battle's verdict line carries `knock=<n> stagger=<n> fear=<n>` after `dynamic=<n>`.

**Cost, as the standing rule asks.**

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Build the trait | once per distinct character per mission, when the profile is built | the resist row of the merged set: five bounds, one object when any is above 0 | one small object | the thread that missed the cache |
| Knock, knock-back, dismount hook | each time a stat model is asked: each melee or missile hit on a human whose blow was not declined by the engine's own tests, up to two asks for one man (a rider: dismount, then knockdown; a man on foot: knock-back, then knockdown) | one static read, one volatile flag, one cache read by reference (a concurrent dictionary lookup), one null test; with a resistance, two comparisons and a multiplication, and one interlocked add when the value changed | none | damage threads and any thread the engine asks from |
| Stagger hook | each blow whose victim survives it (`Health - damage >= 1`), the same rate as the damage hook, 10 to 13 a second in the three measured battles of 300 | the same | none | the same |
| Fear factor | each dread pulse, for each target within the aura's radius (5 m) of a wraith: a handful of soldiers a pulse, for the Nine and Sauron only | one delegate call, one cache read, one null test; with a resistance, one division and one interlocked add | none | main |
| Counters | when a value changed | one interlocked add each | none | any |

These are estimates from reading the code, not measurements. The numbers to confirm are `calls=` over `seconds=` in the damage line (the rate the stagger hook shares), and the `resist` line's three counts: a battle with a troop that has the fields should show each above 0. No timer is in the hooks.

Class sizes under the entry point gate (ADR-002, counted from the class declaration to its closing brace, limit 150): `TaomAgentStatCalculateModel` 125, `TaomCustomBattleAgentStatCalculateModel` 57, `TaomCombatMechanicsModel` 128 (the file is 149 lines, and its own invariant test caps the file at 149), `TaomCustomBattleDamageModel` 110.

**Game runs owed.** A Gundabad shieldbearer row with `knockdownPercent` and `staggerPercent` in a battle: `resist` passes with `knock=` and `stagger=` above 0, and a person watches that a guarded soldier stays up more often than a line soldier of the same level. A Nazgul in the field against a troop with `fearPercent`: `fear=` above 0 and the troop's morale falls slower than a neighbour's. A rider with `dismountPercent`: a dismounting blow that unhorses a plain rider does not unhorse him as often.

### Morale sway and Slay the Chieftain (#1652)

Slices 5 and 6 of [#1652](https://github.com/haterade22/TAOM/issues/1652). A culture may carry a `sway` block that changes what a death does to morale, pushes morale slowly by the state of the battle, and reacts when its side's general falls. The maintainer's words (2026-11-28): "Orcs dont really care if Orcs are dying around them, but they do care if they are winning the battle, have more soldiers than the other side." Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the per-death scaling and the drift; the chieftain pass and the rage have no game run (the runs owed are at the end of this section). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`.

**The gate.** The sway acts under `Enable Troop Roles` and the mission gate (`TroopRoleRuntime.Live`) and nothing else. The Culture Doctrine's switches play no part, and `Enable Culture Doctrine` is off by default, so a player with default settings gets the sway. The morale models call `TroopRoleHooks.IncapacitatedMorale` and never `_morale`, and the runner names no Culture Doctrine type; `SwayWiringTests` pins both. The data is in `troop_roles.json`, not `culture_doctrines.json`.

**The data.** One optional `sway` block on a `cultures` row. Every field is optional; a culture with no block, behaves as before in every path below. On 2026-12-03 the shipped file has a block on 39 culture rows (counted by script over `cultures` in `troop_roles.json`; "Current Values").

```json
"cultures": {
  "<fear-led culture>": { "sway": { "casualtyLoss": 0.4, "killGain": 1.0, "numbers": 1.0, "winning": 1.0, "leaderLoss": 25 } },
  "<raging culture>":   { "sway": { "casualtyLoss": 0.7, "killGain": 1.5, "numbers": 0.5, "winning": 0.5, "leaderRage": { "seconds": 60, "meleePercent": 25 } } }
}
```

| Field | Range | Missing | Meaning |
|---|---|---|---|
| `casualtyLoss` | 0 to 3 | 1 | Multiplies the morale the dying soldier's friends lose. Below 1 the culture cares less about its own dead |
| `killGain` | 0 to 3 | 1 | Multiplies the morale the killer and his side gain |
| `numbers` | 0 to 3 | 0 | Weight of the numbers: on the per-death loss, and on the drift |
| `winning` | 0 to 3 | 0 | Weight of the casualty balance in the drift |
| `leaderLoss` | 0 to 100 | 0 | Morale each soldier loses when his team's general falls (slice 6) |
| `leaderRage` | `seconds` 1 to 300, `meleePercent` 1 to 100, both required | none | Melee damage percent for that many seconds after the general falls (slice 6) |

`SwayConfigReader` checks the block at load. A field that is not a finite number in its range, a member it does not know, a block that is not an object, a rage that lacks one of its two fields, and a block that names both `leaderLoss` and `leaderRage` (even `leaderLoss: 0`) skip the whole block with one warning and count one in `SkippedRows`. The culture row itself still loads. A block on a culture row that is itself skipped goes with it. The provider cuts `sway` out of the row before its strict read of the culture, so the key is never an unknown member. A data file whose only rows are sway rows still opens the feature (`HasAnyRows`).

The profile of every troop of a culture with a block carries it (`TroopRoleProfile.Sway`), also a troop with no role, race row or override: such a troop gets a profile with no role and `TroopTraits.None`, which the encyclopedia shows no line for (`!HasRole`). A culture with no block still resolves to the shared `TroopRoleProfile.None` where it did before. The hooks read the sway from the cache they already read: one reference test for a troop with no sway.

**Per death (slice 5).** The seam is `BattleMoraleModel.CalculateMaxMoraleChangeDueToAgentIncapacitated`, overridden in `TaomBattleMoraleModel` and `TaomCustomBattleMoraleModel` with one expression each over `base`.

| Fact | Where |
|---|---|
| Signature: `(float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) CalculateMaxMoraleChangeDueToAgentIncapacitated(Agent affectedAgent, AgentState affectedAgentState, Agent affectorAgent, in KillingBlow killingBlow)`. It returns a tuple, not out parameters | `BattleMoraleModel.cs:25` |
| One caller: `var (num, num2) = MissionGameModels.Current.BattleMoraleModel.CalculateMaxMoraleChangeDueToAgentIncapacitated(affectedAgent, agentState, affectorAgent, in killingBlow);` for a human killed or unconscious (`if (affectedAgent == null \|\| !affectedAgent.IsHuman \|\| (agentState != AgentState.Killed && agentState != AgentState.Unconscious)) return;`) | `AgentMoraleInteractionLogic.cs:42`, `:46` |
| The killer is then mapped to himself, to his rider if he is a mount, else null: `affectorAgent = (affectorAgent.IsHuman ? affectorAgent : (affectorAgent.IsMount ? affectorAgent.RiderAgent : null));` | `:49-52` |
| The loss goes to up to ten soldiers: first those within 4 m who are friends of the dying man (`agent.IsFriendOf(affectedAgent)`), then random members of his formation at any distance | `:53`, `:81-85`, `:118-124` |
| The gain goes to the killer if he is an active AI human and an enemy, then to enemies of the dying man within 4 m, then to the killer's neighbours and formation | `:86-106` |
| Each loss is applied as `0f - CalculateMoraleChangeToCharacter(item, loss)` and each gain as `CalculateMoraleChangeToCharacter(item2, gain)`: the caller applies the sign and that model divides by `Max(1, GetMoraleResistance)` | `:108-117`, `SandboxBattleMoraleModel.cs:59-62` |
| The Sandbox answer is `(Max(loss, 0), Max(gain, 0))`; the Custom Battle model computes the same pair on its own | `SandboxBattleMoraleModel.cs:19`, `CustomBattleMoraleModel.cs:48` |
| Both read `affectorAgent.Formation` with no null test (`SandboxBattleMoraleModel.cs:216`, `CustomBattleMoraleModel.cs:42`), so a null killer throws in the engine's own code before this override runs; the guard here is for the code after `base` | |

So the seam hands over the dying agent, his state, the killer and the blow. `TroopRoleHooks.IncapacitatedMorale` takes the dying soldier's character and team index and the killer's character, for a killer that is not null; for a mount it takes the rider's character (`affector.RiderAgent`), because the engine gives the gain to the rider (review of 2026-11-29; before it a horse's kill was not scaled). It never overrides `CalculateMoraleChangeToCharacter`: that method gets one positive number for a loss and for a gain, so an override would scale both (lesson "A morale drain only works where the morale model lets the agent panic", and [dread-aura.md](dread-aura.md)).

After `base`: the loss is multiplied by the dying soldier's culture's `casualtyLoss` and by the numbers factor of his team, the gain by the killer's culture's `killGain`. The numbers factor is `clamp(ratio ^ (numbers / 2), 0.5, 2)`, where `ratio` is the board's (enemy soldiers over own) for the dying soldier's team, which is the same as `own / enemy ^ (-numbers / 2)`:

| Ratio (enemy over own) | Factor at `numbers` 1 | At `numbers` 2 |
|---|---|---|
| 0.25 (four to one ahead) | 0.50 | 0.50 (clamped) |
| 0.5 | 0.71 | 0.50 |
| 1 | 1.00 | 1.00 |
| 2 | 1.41 | 2.00 |
| 4 | 2.00 | 2.00 (clamped) |

`numbers` 0 gives 1, and so does a row that is missing, a ratio that is not a number (a team with no soldiers) and a team index the board has not published. A hook that changed a loss or a gain counts one in `sway_deaths`.

The loss goes to the dying soldier's friends, so the recipients are mostly his own culture, but not always: an allied army's soldiers in the 4 m ring, and formation mates of another culture, lose by the dying man's culture's multiplier. This is the cost of a seam that sees only the dying agent, and it is accepted.

**The drift (slice 5).** A slow push on morale from the state of the battle, for a culture whose `numbers` or `winning` is above 0. Per second:

```
drift = clamp( winning x (enemyRemovedShare - ownRemovedShare)
             + numbers x clamp(log2(own / enemy), -1, 1) x 0.5,  -1, 1 )
```

The shares and the ratio come from the soldier's team's row of the board (`TeamReading`; `own / enemy` is one over the board's ratio). A term whose input is not a number is left out, and a team the board has not read drifts nowhere. The change written is `drift x seconds since his last visit`, with the seconds capped at 4 (`SwayMath.Apply`). It never takes a soldier below 5 and never raises one above the ceiling, `board.driftCeiling` (default 100, range 50 to 100); a soldier already beyond a bound (a rally put him above a ceiling of 80) is left alone by a push toward it. A rise never lowers a morale above the ceiling and a fall never raises one under 5. The floor is far above the panic line (`MoraleThresholdForPanicking` 0.01, `CommonAIComponent.cs:11`, `:84`), so the drift alone routs nobody.

*The ceiling (#1652 slice 7).* Until 2026-11-29 the upper bound was the soldier's own `InitialMorale` (`CommonAIComponent.cs:35`, set at spawn from 35 plus his skills and clamped to 15 to 100, `:72`). A soldier starts at that value, so a positive drift could only restore what he had lost, and the sum came out negative even for a side that won at even numbers (run `20261129-043111`: `drift_sum=-633.3` for a side that finished 102 of 151 against 42). The maintainer wants a side that wins, or outnumbers, to have better morale. The bound is now `board.driftCeiling`, 100 by default: the engine's own top, because `CommonAIComponent.Morale` clamps every write to 0 to 100 (`_morale = MBMath.ClampFloat(value, 0f, 100f)`, `CommonAIComponent.cs:39-47`), so a higher number could not be kept. A culture or a battle that should not climb that far sets a lower ceiling, down to 50. Higher morale causes no rout. A soldier panics only when his morale falls under 0.01 (`CommonAIComponent.cs:84`), so what a higher morale does is put him further from that threshold, and from the band under half his initial morale where the engine's own recovery of 0.4 a second begins (`:74`, `:95-98`): a winning soldier takes more of the losses a battle deals him before he breaks. The ceiling applies to the drift only; a rally still stops at its own ceiling, and the engine's own recovery is unchanged. `SwayMath.Apply(morale, ceiling, drift, seconds)` returns the morale as it was for a ceiling that is not above the floor or not a number; `board.driftCeiling` out of range or not a number reverts to 100 with one warning and one skipped-row count.

*Vanilla recovery.* Each soldier recovers 0.4 morale a second (`MoraleRecoveryPerSecond`, `CommonAIComponent.cs:15`), but only while his morale is under half his initial morale (`_recoveryMorale = _initialMorale * 0.5f`, `:74`) and he is not panicked: `if (!IsPanicked && !_panicTriggered && _morale < _recoveryMorale) Morale = Math.Min(_morale + 0.4f * dt, _recoveryMorale);` (`:95-98`). So a soldier starts at his initial morale (`:75`) and a negative drift acts on him in full until half of it. Under half, a drift weaker than 0.4 a second does nothing visible, because recovery wins; a drift between 0.4 and 1 a second wins over recovery and takes him slowly down to the floor of 5. A positive drift above half the initial morale has nothing to compete with.

*The walker.* `SwayWalker` is pure. A team's pass starts once every 2 seconds (the first pass 2 seconds after the walker first sees the team) and visits each soldier of the team once, by index in `Team.ActiveAgents`; at most 64 visits a frame over all teams together. The team served first changes each frame. A soldier's `elapsed` is the time since his team's last pass started, at most 4 s. The runner reads each team's soldier count afresh every frame; a cursor beyond a team that has shrunk ends the pass, and one that has grown is walked to its new end. The engine removes a soldier from `ActiveAgents` with `List.Remove` (`Team.cs:667-669`), which shifts the rest, so a soldier can be missed or visited twice in one pass: harmless for a push that is applied again 2 seconds later. No agent is held across frames, only a cursor.

The real numbers of the design (computed from the constants, not measured):

| Case | Result |
|---|---|
| Frames to walk a team of 1000 | 16 (1000 / 64, rounded up): 0.27 s at 60 frames a second, 0.53 s at 30 |
| Visits a second the cap allows | 64 times the frame rate: 3840 at 60, 1920 at 30, 640 at 10 |
| Soldiers it covers in each 2-second pass | Twice that: 7680, 3840 and 1280 |
| Visits a second in the measured battles (240 to 300 soldiers) | About 120 to 150: each soldier once in 2 s |
| A battle of 1000 | About 500 visits a second, at most 64 in one frame |
| Above the capacity (a slow frame rate) | The passes lengthen, `elapsed` rises to its cap of 4 s and a soldier's push is applied less often; nothing is dropped and no frame does more |

Both teams start their first passes in the same frame, so a battle of 300 shows bursts of 64 visits for about 5 frames every 2 seconds, not a steady trickle. The measurement is `drift_slowest_ms` (below).

**Slay the Chieftain (slice 6).** `TeamBattleTicker.NoteRemoved` marks a team's general dead from `OnAgentRemoved`, and the next board tick (twice a second) applies the mark (`ApplyPending`). The sway runner sees `Board.IsLeaderDead(team)` on the next frame and, once for the team (`RecordFall` returns true only the first time):

- records the mission time of the fall on the board (`FellAt`), which a rage reads;
- when the data names a `leaderLoss` anywhere, queues one pass over **that team only**: the dead general's own team, not allied teams. The lore is that an orc host breaks when its leader falls; an allied army has another leader. The pass is the walker's second kind of visit and shares the 64-visit budget, so a team of 1000 is shaken over 16 frames (a quarter of a second at 60 frames a second), not in one spike.

A soldier whose culture has `leaderLoss` loses that much morale times his fear factor, `TroopRoleService.FearFactor(fearPercent)`: the same function the dread pulse uses for slice 4, but not the hook `TroopRoleHooks.FearFactor`, which counts a dread target in the `fear=` count. The result is never below 1, and a morale at or under 1 is not touched, so the event alone routs nobody (panic is under 0.01). The engine's own contagion carries it on: a soldier who does rout gives up to ten friends a loss, in his formation at any distance (lesson "A morale effect that routs a troop is not local"). This is accepted. The soldier goes through `DreadAgentGate.CanAffect` and is skipped while panicked or retreating, as in the drift.

A culture with `leaderRage` has no pass. From the fall for its `seconds`, a blow in melee by a soldier of that culture whose team's general fell adds `meleePercent` to his might percent (`SwayDamageServiceTests`: the percents add, then the range of one row applies). A missile gets nothing. The attacker's team is the one the damage hook already reads for dynamic inputs (a mount's blow reads its rider's formation's team). The board holds the time of the fall, not a rage-until time: the seconds are per culture and a team can hold several, so each soldier tests `now - fell < his own seconds` on his own profile. The rage is therefore per culture, and in a mixed army only that culture's soldiers rage. The clock is the mission time the runner writes to the board once a frame (`Board.Now`), so a damage thread reads two volatile floats and makes no engine call. A blow that the rage changed counts in `rage_blows`, beside `scaled=`; it does not count in `might=`.

*The player's own general.* If the player is the general of his team (a field battle he leads) and falls, nothing is special-cased. The board marks his team like any other, the rage clock starts, and the pass shakes his own troops by their cultures' `leaderLoss`. The maintainer's note is that the player's death ends the battle for him in most missions. What this feature does then was not read or run: if the mission closes first, `Finish` writes the check lines once and the pass is cut short.

**Where it does nothing.**

- A troop that can never panic (`neverRout`, a tier at or above `neverRoutFromTier` when that feature is on, a `holdNerve` rule) has its morale number moved by every rule here and never routs: `CanPanic()` answers false and the engine sets his morale to 0.01 and goes on (`CommonAIComponent.cs:84-93`). The code does not special-case it.
- The player, a mount, a soldier no AI controls here (co-op: the peer that does not own him), a dead soldier, a soldier who is panicked or retreating: not touched by the drift or the pass (`DreadAgentGate.CanAffect`, `IsPanicked`, `IsRetreating`).
- A culture with `numbers` and `winning` both 0 has no drift. A culture with no block has nothing.
- A null killer, or a mount with no rider: the gain is the engine's own. A mount's kill is its rider's. A soldier whose character is null: no sway.
- A mission whose gate is shut (arena, tournament, multiplayer, the switch off) has no hook, no runner and no clock.
- A team whose general was never named has no fall to see; one who falls before the gate opens is not seen.

**Check line and trial facts.**

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.sway` | `deaths=<n> drift_visits=<n> drift_sum=<x.x> leader_passes=<n> shaken=<n> rage_blows=<n> drift_slowest_ms=<x.xxx> drift_total_ms=<x.x>` when any of `deaths`, `drift_visits`, `leader_passes` or `rage_blows` is above 0 | `reason=no-sway` when no culture in the data has a sway row, else `reason=none` |

`deaths` counts per-death calls a sway row changed (one death moves up to ten soldiers), `drift_visits` the soldiers whose morale the drift changed, `drift_sum` the signed sum of those changes in morale points, `leader_passes` the chieftain passes, `shaken` the soldiers who lost morale in one, `rage_blows` the blows a rage changed. `drift_slowest_ms` and `drift_total_ms` time the sway work of every frame that visited a soldier, the way the rally line does (`slowest_ms`, `total_ms`): drift and chieftain visits together, in milliseconds. A leader pass or a rage with no deaths and no drift also passes, so that a culture with only `leaderLoss` does not read `none` after its general fell. The roles battle's verdict line carries `sway_deaths=<n> drift_visits=<n> shaken=<n> rage_blows=<n>` after `fear=<n>`. The manifest block for `tools/ingame_checks/1649.toml` is the main session's.

**Cost, as the standing rule asks.**

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Per-death hook | each death of a human the engine counts (a battle of 300 has a few hundred, one or two a second) | one gate read, the dying and the killer's profile (two cache reads by reference), for a numbers weight one board read and one `Math.Pow`; one interlocked add when it changed a number | none | any thread the engine calls `OnAgentRemoved` from |
| Runner frame, no row in the data | every frame of the battle | one bool test | none | main |
| Runner frame, with a row, nothing due | every frame | `Teams.Count`, each team's `ActiveAgents.Count`, one volatile read of `IsLeaderDead` for each team, one volatile write of the clock, the walker's per-team test | none | main |
| A drift or chieftain visit | at most 64 a frame, each soldier about once in 2 s | `CanAffect` (an `IsActive`, an `IsHuman`, an `IsMount`, an `IsAIControlled`, a component read and a morale read), the profile read, six volatile reads of the board row, one `Math.Log`, one morale write when it changed | none | main |
| Chieftain pass | once for each team whose general falls, when the data names a `leaderLoss` | one visit for each soldier of the team, inside the same 64 a frame | none | main |
| Rage in a blow | each damage-model call (10 to 14 a second measured) | for a profile with no sway, one reference test; for one with a sway, a flag; only for a culture that rages and a melee blow, the team and two volatile reads | none | damage threads |
| Timing | each frame that visited a soldier | two `Stopwatch.GetTimestamp` calls | none | main |

None of this is measured: the numbers are read from the code. The measurement is `drift_slowest_ms` and `drift_total_ms` in the sway line, and `calls=` over `seconds=` in the damage line for the rage. The first frame's timing includes the first run of the code. A battle of 1000 is still owed from slice 1.

**Game runs owed.** Give two cultures the example blocks and fight them against each other in a Custom Battle (`python tools/run_command_trial.py --steps roles_battle`, with the data rows in place). The sway line should pass with `deaths` and `drift_visits` above 0 and `drift_sum` of either sign. In a 100 against 400 battle the small side should read a negative `drift_sum` for a culture with `numbers` above 0. Kill a general: `board leader_deaths=1` and `leader_passes=1`, `shaken` near the soldiers of the `leaderLoss` culture on that team, none of the other team. For a rage culture, `rage_blows` stays 0 until the general falls and then rises, only on his team. A control battle with the sway rows removed writes `reason=no-sway`. A person watches that morale moves, that a shaken host does not break the instant its general falls, and that the drift does not make soldiers rout on its own.

### The support role and auras (#1652)

Slice 7 of [#1652](https://github.com/haterade22/TAOM/issues/1652). A troop, or the soldier who carries a culture's banner, can give the allies around him a boost that follows him and stops the moment he dies, routs or panics. The maintainer's words (2026-11-28): "Drums is an amazing concept and can be expanded on as a battle mechanic or actually a new role: Aura/Blesser. Dedicated troops that improve specific aspects of battle/combat/etc. Like flags in game also. We have units be able to provide boosts. Some factions it adds up continuously so you would want to kill them faster or risk end battle snowball." Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the banner aura (the charge aura of the two Gundabad cultures, "Current Values"). No troop has the support function yet, so a support troop's own auras have no game run. Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`.

**The function.** `support` is the twelfth troop function (`TroopRoleFunction.Support`, the name `support` in both data files). A kit shows no sign of a drummer, so `tools/troop_roles.py` never gives it: a troop gets it from an override, `"function": "support"`, as a berserker and a shieldbearer do. The function carries no trait of its own; what a support troop does is its `auras`. It stands with the line in the player's formations (the `support` slot of `playerFormations`, which the data names). The encyclopedia calls it "Support" ("Light Support").

**The trait.** `auras` is a list of one to four rows, so one source can give several things. A row may sit in a weight, function, race or static conditional row or in a troop's override, and an override that names `auras` replaces the list whole.

| Member | Required | Meaning |
|---|---|---|
| `kind` | yes | `morale`, `melee`, `charge` or `staminaRegen` |
| `radius` | yes | Metres, 1 to 15 (the nearby-agent query walks every agent in the mission past 15 m, lesson "Before stating an engine call has no limit") |
| `value` | yes | The strength, above 0 and up to the top of its kind (below) |
| `growthPerMinute` | no | Strength added for each minute the source has been a source, 0 to the top of the kind; none when missing |
| `cap` | no | The most the strength grows to, from `value` up to the top of the kind; the top of the kind when missing |
| `stepSeconds` | no | The strength changes at most once in this many seconds, 5 to 300; 30 when missing |
| `ceiling` | morale only | No ally is raised above this morale, 1 to 100; 80 when missing |

| Kind | `value` is | Top | What it does to an ally in reach |
|---|---|---|---|
| `morale` | Morale a second | 20 | Written to the ally's morale as the rally does, up to the row's ceiling |
| `melee` | Percent more melee damage | 100 | Added to the ally's `might` percent for each melee blow he strikes |
| `charge` | Percent added to the charge-impact damage percent | 200 | Added to the damage percent of an ally that has a `chargeImpact` trait; it grows with his speed as that trait does, and does nothing for one that has none |
| `staminaRegen` | Percent faster stamina recovery | 200 | Multiplies the recovery rate of the ally at rest by 1 plus the percent over 100 |

`attackSpeed` is not built: its stat-refresh cost is not measured. A row that names it is refused at load with a message that says so. A bad row (kind, radius, value, growth, cap, step or ceiling out of range or not a number, an unknown member, more than four rows, an empty list, a `ceiling` on a kind other than morale) skips the whole trait row, with one warning, and counts one skipped row. In a dynamic conditional entry (`outnumbered`, `winning` and the rest) `auras` is refused like every trait that is not asked at each use; a static entry (`light`, `weather`, `ground`, `siege`) may carry them. A culture's `scale` multiplies the `value`, `growthPerMinute` and `cap` of a weight or function row's aura, as it does a rally's rate, and never the radius, step or ceiling; a value that the scale pushes past the top of its kind is held to it. `rallyAura` stays valid and behaves as before: the builder folds it into the same list as a morale aura with no growth (`TroopTraits.SourceAuras`, the rally first), and the public data key is unchanged.

```json
"overrides": {
  "a_drummer": { "function": "support", "traits": { "auras": [
    { "kind": "morale", "radius": 12, "value": 0.5, "growthPerMinute": 0.25, "cap": 3, "stepSeconds": 30, "ceiling": 85 },
    { "kind": "staminaRegen", "radius": 10, "value": 25 }
  ] } }
}
```

**Growth.** strength(t) = min(cap, value + growthPerMinute x minutes), where t is the time the soldier has been a source in a battle and the time is rounded down to whole steps (`AuraMath.Strength`). With 2, 6 a minute and a step of 30 s the strength is 2 until 30 s, 5 from 30 s, 8 from 60 s. With no growth it is the value. The clock starts when the soldier becomes a source or when the battle starts, whichever is later, so deployment does not count, and a bearer who loses the standard and another man who picks it up starts again from the value. This is the "kill the source" mechanic: a source who dies, routs or panics stops pulsing at once, and his boosts expire within 1.5 s of his last pulse.

**Who is a source.**

1. A soldier whose profile has aura rows (a support troop by override, or any row that carries `auras`), or a rally trait. He is registered when he is built or named general, as the rally sources were.
2. A banner bearer, while he carries the standard. A culture row may carry `"bannerAura": [ ...aura rows... ]`; every soldier of that culture who carries a banner gives those rows, beside his own. The bearer's culture is his character's, and a culture's `scale` never reaches the list. A bad list is skipped whole with one warning and one count, and the culture row stays, as a bad `sway` block does.

How the pulse learns that a soldier carries the standard (engine facts, `v1.5.7`): he carries it when `Agent.Banner` is not null (`Agent.cs:834`, `Equipment?.GetBanner()`, which reads the extra weapon slot, `MissionEquipment.cs:620-630`). The engine tells three ways that a man may have taken one up, and a fourth thing, a loss, it tells no way.

| Event | Where | What TAOM does |
|---|---|---|
| `BannerBearerLogic.OnBannerBearerAgentUpdated(agent, true)` | raised at the end of `UpdateAgent` (`BannerBearerLogic.cs:527`, `:757`): a man made a bearer at deployment | `BannerBearerWatch` nominates him |
| `Mission.OnItemPickUp(agent, item)` | `Mission.cs:1561`, raised by `Agent.cs:3571` after the item is in his equipment: a man picks the standard up from the ground, which is how it passes from a fallen bearer to the next man (`BannerBearerLogic.OnItemPickup`, `:690`, then `OnBannerEntityPickedUp`, `:314`) | `BannerBearerWatch` nominates him when the item is a banner (`BannerBearerLogic.IsBannerItem`) |
| A soldier built with the standard | A reinforcement bearer (`SpawnBannerBearer`, `:760`, raises no event; the agent comes through `Mission.SpawnAgent` with the banner already in his spawn equipment, `Mission.cs:4148`) and a bearer already carrying it when the gate opens | `AuraPulse.TryRegister` reads `agent.Banner` |
| A loss: he dies, routs (`OnAgentRemoved` forgets the banner of a routed agent, `:717`), panics (`OnAgentPanicked` queues a drop of it, `:725`) or is taken off at deployment | no event of ours | At his next pulse he carries nothing and has no aura of his own: he is marked and let go at the next round |

The nomination is a queue that any thread may write; the main thread admits the nominees in `AuraPulse.Tick`. A nominee whose culture has no banner aura is dropped at once. The aura follows the standard: the old bearer falls, the standard lies on the ground, the engine sends the best-placed soldier within 9 m to pick it up (`FormationBannerController.UpdateBannerSearchers`, `BannerBearerLogic.cs:165`, `BannerSearchDistance`, `:74`; it runs on a 3 s timer and when a banner's state changes), his pickup nominates him, and one pulse later he is a source with a growth clock of his own. A bearer is counted once, in `sources` and in `bearers`, however often he takes the standard up. A hero can pick a standard up (nothing in `CanAgentPickUpAnyBanner` refuses him); the engine never makes one a bearer at deployment (`CanAgentBecomeBannerBearer` refuses heroes and the player, `SandboxBattleBannerBearersModel.cs`).

**What the engine's banner already gives.** Read these before a `bannerAura` row is written, so the same thing is not stacked twice. The banner item's own `effect` (one of `DefaultBannerEffects`, `DefaultBannerEffects.cs:33-57`, and a level) acts on the bearer's formation while a bearer is on his feet (`BannerBearerLogic.GetActiveBanner`, `CanBannerBearerProvideEffectToFormation`: the bearer's formation, or the bearer's whole team when the player carries it, `SandboxBattleBannerBearersModel.cs:30`):

| Engine effect | Where it acts |
|---|---|
| `IncreasedMeleeDamage`, `IncreasedMeleeDamageAgainstMountedTroops`, `IncreasedRangedDamage`, `IncreasedChargeDamage`, `DecreasedChargeDamage` | The damage model: `CustomAgentApplyDamageModel.cs:30-52`, `SandboxAgentApplyDamageModel.cs:162-269` |
| `DecreasedRangedAccuracyPenalty`, `IncreasedTroopMovementSpeed` | The agent stat models: `SandboxAgentStatCalculateModel.cs:1008`, `:1203`; `CustomBattleAgentStatCalculateModel.cs:408-410` |
| `DecreasedMoraleShock` | The morale lost by a soldier of the bearer's formation when a friend dies or panics (`SandboxBattleMoraleModel.cs:35-47`, `:211-214`; `CustomBattleMoraleModel.cs:37-41`, `:62-65`) |
| `IncreasedMoraleShockByMeleeTroops` | The morale gained by a side when an infantry soldier of the bearer's formation kills in melee (`SandboxBattleMoraleModel.cs:216-220`, `CustomBattleMoraleModel.cs:43-46`) |

The engine's banner never gives morale over time and never changes stamina, so a `morale` or `staminaRegen` row on a banner duplicates nothing. A `melee` row stacks with an `IncreasedMeleeDamage` banner, and a `charge` row with `IncreasedChargeDamage`: the banner item a culture carries is `CultureBanners` in `banner_bearers_config.json` ([banner-bearers.md](banner-bearers.md)), so check its effect in `SandBoxCore/ModuleData/items/banners.xml` first. The size of an effect for a banner level is in the native `BannerHelper` and was not read.

**One pulse, shared limits.** `AuraPulse` replaces `RallyPulse`. A source is one entry in one `RallyPulseScheduler` (`AuraSourceBook`), so the cap of 8 nearby-ally queries a frame, the one-second interval and the tenth-of-a-second spread hold for rally and aura sources together, and the 15 m cap stays. At each pulse the source's rows (his own, then the standard's) are loaded into an `AuraPulsePlan`, which grows each strength once and takes the widest radius; ONE `GetNearbyAllyAgents` at that radius serves all of them, and an ally is tested against a row's own radius by a squared distance only when some row reaches less far than the query. "Ally" is every team not hostile to the source's, an allied army included, and the query returns its own centre, which is skipped by reference: no aura reaches the soldier who gives it. A source is let go at the next round when he is dead, routed, panicked, no longer the occupant of his slot (`AgentSlotIdentity.IsCurrentOccupant`), or carries nothing and has no aura of his own. A panicked soldier is dropped too: before slice 7 a routing guard went on rallying until he left the field.

**Morale rows.** Direct `ChangeMorale`, as the rally does, behind `DreadAgentGate.CanAffect` (a live AI-controlled human with a morale component, which in co-op is the test that this peer owns him) and never for a panicked soldier. The "already rallied this round" rule is shared by the rally and every morale row: one morale source gives to an ally in a round, and the first to reach him decides. A stronger source that arrives second gives him nothing that round (`TroopRoleService.MoraleGain`); two sources never stack, and two morale rows of one soldier do not either. Morale given by an aura row is counted on the aura line, by a rally trait on the rally line.

**Melee and charge rows.** The pulse writes "melee +x% until now + 1.5 s" for each ally in reach into a per-mission table (`AuraBoostTable<Agent>`, on the runtime: `TroopRoleRuntime.Boosts`); the damage hook reads the attacker's entry, so no hit asks a query. The table has three lanes (melee, charge, stamina recovery) of 2048 slots each, one for each agent index the engine can send: an agent index travels in 11 bits above -1 (`CompressionMission.AgentCompressionInfo = new CompressionInfo.Integer(-1, 11)`, `CompressionMission.cs:161`), so none passes 2046. Each slot holds the agent object it was written for, and a read for any other object finds nothing, so an index the engine hands to the next agent never lets him inherit a boost (lesson "Mission-scope agent handles"). A slot has a version that counts writes, odd while it is being written, and a reader that sees an odd version or two different ones gives nothing, so a read on a damage thread never returns the old tenant's value for the new one (the test hammers one slot from two agents). When two sources reach one ally in a round the stronger value wins and they do not add; a write in a later round replaces the value, so a dead source's stronger boost does not outlive its 1.5 s. The table is armed for a kind when a source that gives it is registered, and the damage hook tests one bool for melee and one for charge before it reads anything; with no such source in the mission it costs those two tests. A boost expires by the board's clock (`Board.Now`), which the pulse writes each frame while any kind is armed, even after the last source is gone, so the last boost runs out; a pulse that stands down empties the table, because its clock stops. At a blow (`TroopRoleHooks.ScaleDamage`, after the blocked-blow, fall and horse-charge declines): the attacker is the soldier, or his rider when a horse strikes; the melee percent joins his `might` percent for a melee blow (as a rage does, the sum held to -90 to 300 before it becomes a factor); the charge percent joins the damage percent of his `chargeImpact` trait, so it needs the trait and grows along its speed curve. A missile takes neither. A damage that is not a number passes through. A blow a boost changed counts in `melee_blows` or `charge_blows`.

**Stamina recovery rows.** Stamina owns recovery, so it asks. `StaminaHooks.RegenBoost` is a static `Func<Agent, float>` that `TroopRolesModule.InitializeStatics` sets; Stamina names no Troop Roles type (`StaminaFeature_NamesNoTroopRolesType` pins it). `StaminaTicker.Sample` asks it for each soldier at rest, and the answer joins `StaminaSample.RegenBoost`; `StaminaService.Step` multiplies the recovery rate by it (`StaminaService.cs:202`), held to above 0 and at most 5 (`StaminaService.RegenBoostFactor`). It scales recovery only: not the pool, not the cost of an action, not the pause after one, and nothing while the soldier runs. With the Stamina switch off (`Enable Combat Stamina`, off by default) no soldier has a pool, the ticker never looks at anyone, and this kind does nothing.

**Check lines and trial facts.** `taom.troop-roles.rally` is unchanged. The new line:

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.aura` | `sources=<n> bearers=<n> pulses=<n> morale=<x.x> melee_blows=<n> charge_blows=<n> stamina_boosts=<n> max_strength=<x.x> slowest_ms=<x.xxx> total_ms=<x.x>` when `sources` is above 0 | `reason=no-sources` |

`sources` counts the aura sources that are not plain rally rows (a soldier with an aura row of his own, a banner bearer), each once; `bearers` those that carried a standard; `pulses` the pulses of a source with an aura row; `morale` the morale the aura rows gave (the rally's is on its own line); `melee_blows` and `charge_blows` the blows a boost changed (a charge boost under the charge trait's minimum speed changes nothing and does not count); `stamina_boosts` the looks at a soldier at rest in which a recovery aura changed his rate (a look is not a recovery: Stamina's own pause and bands still apply to it); `max_strength` the highest grown strength an aura row of the data reached. `slowest_ms` and `total_ms` are the pulse's own, the same numbers the rally line carries, because one pulse serves both. The line fails when the pulse stood down after a throw (`sources`, `bearers`, `pulses` and `morale` only), as the rally's does. The roles battle's verdict line has `aura_sources=<n> aura_melee=<n> aura_charge=<n>` after `rage_blows=<n>`. The manifest block for `tools/ingame_checks/1649.toml` is the main session's.

**Cost, as the standing rule asks.** Measured baseline: 10 to 14 damage-model calls a second in battles of 240 to 300 soldiers; the rally with 9 sources totalled 16 to 24 ms over two minutes and with 31 sources 33 to 44 ms, its slowest frame 1.8 to 2.6 ms at the first pulse. Everything below is read from the code, not measured.

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Nominations | A queue write for each banner pickup or deployment bearer; the main thread tries to take one each frame | One `ConcurrentQueue` operation; an empty queue is one volatile read | A queue segment now and then | Any, and main |
| One source's pulse | Once a second for each source, at most 8 sources a frame with the rally's | The profile (a cache read); the standard (`Agent.Banner`, a managed read); the plan (one pass over at most 16 rows, one `Math.Floor` each); ONE nearby query at the widest radius, one native call for every 40 allies under the engine's process-wide lock, and for every agent returned one more lock and a dictionary lookup (`DotNetObject.cs:128-141`) | A plan, a list and the sets are reused; the round's prune makes two delegates and two closures a second (`AuraSourceBook.Prune`, `RallyPulseScheduler.RemoveWhere`) | Main |
| An ally in reach, a morale row | Each pulse | `DreadAgentGate.CanAffect` (`IsActive`, `IsHuman`, `IsMount`, `IsAIControlled`, a component, a morale read), `IsPanicked`, one set lookup, one write when it gave | None | Main |
| An ally in reach, a melee, charge or stamina row | Each pulse | `IsActive`, `IsHuman`, `IsMount`, one `Position` read (a pointer read, only when some row reaches less far than the query), one table write: two version writes, a barrier and four stores | None | Main |
| A round | Once a second | The prune: one pass over the sources (`IsActive`, one `FindAgentWithIndex`, the panic flag); a clear of the rallied set | The delegate and closure above | Main |
| The damage hook, no melee or charge source in the mission | Each damage-model call | Two volatile bool reads | None | Damage threads |
| The damage hook, a source exists | The same | The attacker's agent (or his rider), its index, the board's clock (one volatile read) and up to two table reads of about seven loads | None | Damage threads |
| Stamina's ask | Each sweep (0.25 s) for each soldier at rest, only with the Stamina switch on | One delegate call; with no stamina source one volatile bool; otherwise one table read | None | Main |
| The table | Once per process, and a clear at each mission end | Five arrays of 6144 entries, about 144 KB (the owner array 48 KB) | 144 KB once | Main |

At 10 to 14 calls a second the damage hook's added cost is about 30 table reads a second in the worst case. The pulse's cost is the rally's pulse plus a few array writes for each ally in reach of each source: with 31 sources of radius 12 m in a battle of 300, the rally's own 33 to 44 ms over two minutes is the figure to compare with, and the numbers to read from a run are `slowest_ms` and `total_ms` on the aura line against the rally line of a control run with no aura row. The aura and rally lines share one clock: with aura sources they read the cost of both. A battle of 1000 soldiers is still owed.

**Where it does nothing.**

- A `staminaRegen` row, with the Stamina switch off (the default), or for a soldier Stamina does not track (a mount, an exempt people, a soldier another peer owns in co-op).
- A `charge` row, for an ally that has no `chargeImpact` trait, and for a charge below the trait's minimum speed.
- A `melee` or `charge` row, for a mount (his blows are his rider's) and for a blow that is a missile, a fall, a blocked blow or a horse charge.
- A `morale` row, for the player, a mount, a soldier no AI controls here, a panicked soldier and a soldier whose morale is already at the row's ceiling; for a soldier who can never panic it gives a morale number and no change in what he does, as for the rally ("Morale by tier").
- Any row, for the source himself, for a team hostile to the source, and for a mission whose gate is shut (an arena, a tournament, multiplayer, the switch off).
- A source whose pulse is delayed more than 0.5 s past its second (more than eight sources due in a frame, or a long frame) lets its boosts lapse for a moment: the window is 1.5 s.
- A culture with a `bannerAura` whose banners carry no aura of their own and whose bearers all fall: no source until a soldier picks the standard up.
- `attackSpeed`: refused at load.

**Game runs owed.** A battle in which a culture has a `bannerAura` and one soldier of another has a support override: `aura result=pass` with `sources` and `bearers` above 0, and `max_strength` above the value of a row that grows after a few minutes. Kill the bearer: `bearers` rises when a second soldier picks the standard up. A `melee` row: `melee_blows` above 0 on the damage line's `scaled`. A `charge` row with a charging troop: `charge_blows` above 0. A `staminaRegen` row with `Enable Combat Stamina` on: `stamina_boosts` above 0. A control run with the rows removed: `aura result=skip reason=no-sources`, and the rally line as before.

### Bane weapons and poisoned missiles (#1652)

Slices 8 and 9 of [#1652](https://github.com/haterade22/TAOM/issues/1652). A weapon gives bonus damage against listed races (an elven blade against orcs), and a missile of a troop with the `poison` trait poisons the man it hits. The maintainer's words (2026-11-28): "Bane Weapons - Love it. For some reason Orcs, Goblins just excel at archery, their arrows can be poisoned also." Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the poison; the bane weapons have no game run. The shipped data has a `banes` block and `poison` rows on three races ("Current Values"). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`; `TroopRolesModule` declares one more mission behavior.

#### Bane weapons (slice 8)

**The data.** A top-level `banes` array in `troop_roles.json`, one rule per entry:

```json
"banes": [
  { "itemCultures": ["rivendell", "mirkwood", "lothlorien"], "weaponClasses": ["Arrow"], "races": { "orc": 20, "uruk": 20, "uruk_hai": 20, "goblin": 20 } },
  { "items": ["glamdring_sword"], "races": { "orc": 60, "uruk": 60, "uruk_hai": 60, "goblin": 60 } }
]
```

A rule can name `wielderCultures`: it then works only for an attacker of one of those cultures (a hero's own culture, through `CharacterCulture.IdOf`), and an empty or missing list means anyone. The shipped arrow rule names the four elven cultures, because Gondor and Umbar archers carry elven arrows (`troops_gondor.xml`, `troops_umbar.xml`) and the rule matched the arrow alone before the review of 2026-11-29. The blade rule has no wielder list, so a player who buys a listed blade gets its bane. A rule matches a weapon when the weapon's item id is in `items`, or when its item culture is in `itemCultures` and its weapon class is in `weaponClasses` (an empty or missing `weaponClasses` means every class). The class list narrows the culture selector only: an item named in `items` matches whatever class its current usage has. `races` maps a victim race name to the percent of extra damage, 1 to 300. When several rules match one item and race, the highest percent wins; they do not add. The ids are data: no C# names a culture, an item or a race (`TroopRolesCode_NamesNoCultureTroopOrRaceId` fails the build otherwise). `glamdring_sword` is in `LOTRAOM_weapons.xml`, and the three elven cultures are the `culture` attribute of 27 arrows (`wm_elven_arrow_v1_a` and its siblings, class `Arrow`) and 32 bows in the Armory, read on 2026-11-29.

**Checks at load** (`BaneConfigReader`). A rule with no `items` and no `itemCultures`, a blank id, a weapon class that is not one (`WeakToRule.TryParseMask`), no race, a blank race name, a percent that is not a finite number from 1 to 300 or a member the rule does not know is skipped with one warning and counted in `SkippedRows`; the other rules load. A `banes` that is not an array is skipped whole. A race name cannot be checked at load, because the engine's race registry is empty then (the comment at the top of `TroopRoleResolver`). `TroopRoleResolver.BaneBook` resolves each name through the resolver's own race lookup on first use, which is when a mission's gate opens (`TroopRoleRuntime.SetConditions` asks for the table on the main thread). A rule that names a race that is not one, or whose id does not fit the 64-bit mask, is left out whole, logged once as a warning by the runtime and added to `SkippedRows`. A file whose only rows are banes still opens the feature (`HasAnyRows`).

**What a missile's weapon is.** The hook sees the missile's own weapon, not the bow. `Mission.OnAgentShootMissile` takes `weapon = shooterAgent.Equipment[weaponIndex].AmmoWeapon;` for a launcher shot (`Mission.cs:4994`) and the item itself for a thrown weapon (`:4990`); `new Missile(this, num, missileEntity, shooterAgent, weapon, null)` keeps it; `MissileHitCallback` starts with `MissionWeapon attackerWeapon = missile.Weapon;` (`:5779`), passes it on (`:5908`) and `GetAttackCollisionResults` builds `new AttackInformation(attackerAgent, victimAgent, hitObject, in attackCollisionData, in attackerWeapon)` (`:6530`; `AttackInformation.cs:186` stores it as `AttackerWeapon`). So for a bow the hook reads the arrow item, and its weapon class is `Arrow`. The decision: the bane belongs to the item the engine hands over. Reading the bow would cost a native read of the shooter's wielded slot on each blow, and the shooter can have changed weapons by the time the arrow lands. So a launcher's bane is written against its ammunition, as in the example (the elven arrows by culture and class). A melee blow reads the weapon in the attacker's hand (the rider's, when a horse strikes); a bare hand has no item and no class, so it never matches.

**The race id.** A race id is the position of its name in `FaceGen.GetRaceNames()`, the merged `skins.xml` order (`docs/modding/id-cheatsheet.md`, "race ids"; `RaceManager.InitializeRaceMappings` writes `idToName[i]` and `nameToId[raceName] = i`). The run `20261129-053905` logged `Initializing RaceManager with 15 races` and `Race table: 0=human, 1=dwarf, 2=uruk, 3=nazghul, 4=orc, 5=uruk_hai, 6=berserker, 7=cave_troll, 8=hill_troll, 9=pale_uruk, 10=dg_uruk, 11=goblin, 12=elf, 13=saruman, 14=sauron`. The mask holds ids 0 to 63. An id outside that range cannot be named by a rule (the rule is left out) and fails the mask test for a victim (`MayApply`), so a mod that adds fifty more races loses the bane for the ones past 63 and breaks nothing else.

**The hot path** (`TroopRoleHooks.BaneOf`, `BaneTable<TItem>`). In this order, so that almost every blow leaves at the first or second test:

1. `Banes.Any`: one volatile read and a count. No rules, return.
2. The victim: a mount returns (a mount's race is not its rider's), and so does a victim with no character. Then `victim.Race` against the mask of every race any rule names (`MayApply`): a miss returns. The weapon item has not been read.
3. Only now `attack.AttackerWeapon.Item` and the class bit of `CurrentUsageItem`. The table looks the item up in a `ConcurrentDictionary` keyed by the item object (`ReferenceIdentity`), never by its id. The entry is built the first time the table sees an item: its id and culture are matched against every rule once, and the answer is kept as a small float array of percents by race id (one more for each distinct class set a rule names), or as one shared empty entry for an item no rule matches. The one string compared after that is the attacker's culture id, and only for a part of a rule that names `wielderCultures`. The rules are per process. The item cache is per mission: the mission's end empties it (`BaneTable.ForgetItems`), because the engine builds new item objects for each game and an old entry would only keep its item alive. It holds one entry for each distinct weapon item that has hit a victim of a bane race since then.

The percent joins `TroopRoleService.ScaleDamage` as one more factor, after might and resist and before the final clamp: `damage x charge x bonus x weak x might x resist x (1 + bane / 100)`. The service ignores it for a mount victim as well, and a percent that is not a positive finite number is none. A bane alone keeps a blow in the arithmetic: the hook's early exit also tests `bane == 0f`. A damage that is not a number passes through, and a blow the bane changed is never below zero. The bane applies in a campaign battle and in a Custom Battle, because the hook is shared by both damage models.

**Telemetry.** `DamageRules.Bane` counts a blow the bane changed, beside `scaled=` and the other rules. The damage line now ends `... resist=<n> dynamic=<n> bane=<n>`, and the roles battle's verdict line has `bane=<n>` right after `dynamic=<n>`.

#### Poisoned missiles (slice 9)

**The data.** A new attacker trait and a new victim field:

```json
"functions": { "bowman": { "poison": { "damagePerSecond": 1.0, "seconds": 8 } } },
"cultures": { "<culture id>": { "conditional": [
  { "when": { "light": "night" }, "functions": ["bowman"], "traits": { "poison": { "damagePerSecond": 1.5, "seconds": 10 } } } ] } },
"races": { "cave_troll": { "resist": { "poisonPercent": 60 } } }
```

`poison { damagePerSecond, seconds }`: both numbers are finite, the rate from 0.1 to 20 and the seconds from 1 to 60, and a missing member fails the range, so the row is skipped. `resist.poisonPercent` follows the damage percents of `resist`: -300 to +90, a value below zero is a weakness, and it scales the rate by `1 - percent / 100` (never below zero, at most four times). Poison is an attacker trait like `might`: weight, function, race and override rows take it, and so does a static conditional entry, a culture's too (`light`, `weather`, `ground`, `siege`). A dynamic entry (`outnumbered`, `winning` and the rest) is refused with a warning and counted: the trait is read when a missile hits, and the dynamic keys are asked at a blow of the damage model, not at the hit callback. `poisonPercent` is a baked value, so a dynamic entry that names it is refused too (`TraitValidator.DynamicProblem`). A `races` row may carry it, because no other file owns a race's poison resistance (the three it may not carry are slice 4's).

Merge: two rows that give poison add their rates, each scaled by its side's factor (a culture's `scale` reaches a weight or function row's rate and never a conditional entry's), and the longer of the two times stands; an override that names `poison` replaces the base's whole. The builder holds the rate to 20 and the seconds to 1 to 60 and builds no trait for a rate that is not above zero. The trait is kept apart from the damage traits: `HasAttackerTraits` ignores it, so a troop whose only trait is poison never enters `ScaleDamage`, and `PoisonPercent` is a float of its own on `TroopTraits`, so a victim with only a poison resistance never enters the damage path either.

**Where a hit is seen.** `MissionBehavior.OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)` (`MissionBehavior.cs:77`). The engine raises it from `Mission.OnAgentHit` (`Mission.cs:5672`, `missionBehavior.OnScoreHit(affectedAgent, affectorAgent, affectorWeapon.CurrentUsageItem, isBlocked, isSiegeEngineHit, in b, in collisionData, damagedHp, hitDistance, shotDifficulty);`). A real hit reaches it from `Agent.HandleBlow` after the health is set: `Health = num2;` (`Agent.cs:5513`) then `Mission.OnAgentHit(this, agent, in b, in collisionData, isBlocked: false, num);` (`:5527`), where `num` is the health the blow removed, capped at the victim's health and zero for an immortal agent. A blocked blow reaches it with `isBlocked: true` and `0f` (`Mission.cs:5550`). So `damagedHp` is the real figure (lesson "Health removed by a blow comes from OnScoreHit, not OnAgentHit"). The missile flag is `collisionData.IsMissile` (`AttackCollisionData.cs:86`), the one the damage hook reads, and the shooter is `affectorAgent`.

Which thread: not known. The thread table puts `OnAgentHit` under "Either: native decides, and off-main is observed" (`mission-frame-threads-and-native-costs.md:141`), and `MissileHitCallback` is `[MBCallback(null, false)]` (`Mission.cs:5774`), declared not multi-thread callable, which says nothing about main. So the callback only reads managed fields and posts into a lock-protected inbox of 128 places; the main thread moves it into the entries and writes the health. `TroopRoleHitLogic` is the behavior: a second `MissionLogic` in the module, because `TroopRolesMissionLogic` stands at 148 lines and the entry point gate fails a class at 150, so it takes no override. It adds no line to that class.

**Which hits poison** (`PoisonRules.Applies`, then three reads of the engine). The attacker's profile has the trait; the hit is a missile that was not blocked (`isBlocked` and `AttackBlockedWithShield` both false) and removed health (`damagedHp` is a number above zero); the victim is not a mount; the missile did not come from a siege engine (`isSiegeEngineHit`); and then the victim is a human (`IsHuman`), has at least one health left (a fatal hit poisons nobody), the shooter is his enemy (`IsEnemyOf`; the player's arrows can reach a friend) and the blow is not one TAOM wrote itself (`CustomAttacksUtils.IsRegisteringSyntheticBlow`, lesson "Mark TAOM's own blows"). A melee hit leaves at the second test.

**The state** (`PoisonStore<Agent>`, on the runtime). Allocated once per process, about 18 KB, and emptied at the mission's end with every agent let go: an inbox of 128 hits, 128 entries (agent, agent index, seconds left, rate, carried fraction, time of the last tick) and a table of 2048 ints indexed by agent index that holds the slot plus one (zero for none). The engine's agent index travels in 11 bits above -1 (`CompressionMission.AgentCompressionInfo`, `AuraBoostTable`), so no index passes 2046. A hit for an agent that is already in the table keeps the higher rate and the longer of the time left and the hit's seconds (a weaker hit never shortens a stronger poison); the entry is found by the index and verified by object reference, so an index the engine hands to the next agent never inherits poison: the new agent takes the place and starts from his own hit. When all 128 are in use a new victim replaces the entry with the least time left, and the replaced entry counts as `dropped`. A hit that finds the inbox full is refused and counts as `dropped` too (unit tested only: the main thread empties the inbox every frame, so no run is expected to fill it).

**The tick** (`PoisonRunner`, from `TeamBattleTicker.TickHits`, main thread, before the agent tick of the frame). It runs on every live frame whatever the mission's mode since #1690: hits land in the Stealth mode too, in which a hideout assault is fought to its end and a sneak-in until its main camp fight, and the tick of before never ran in it. Every frame, with nothing poisoned and nothing waiting: two volatile reads. With hits waiting: they move into the entries. Once a second: one pass over at most 128 entries. For each entry the elapsed time is the time since its own last tick, at most 2 s. The victim must pass `AgentSlotIdentity.IsCurrentOccupant`, `DreadAgentGate.CanAffect` and be mortal; one who is gone, or who has under one health (he is dying), is freed. The damage owed is `rate x (1 - resist / 100) x min(elapsed, seconds left)` plus the fraction carried from the last tick, and the health is `Agent.Health = Max(1, Agent.Health - whole points)`. The setter (`Agent.cs:1501-1524`) is managed:

```csharp
float num = ((!value.ApproximatelyEqualsTo(0f)) ? TaleWorlds.Library.MathF.Ceiling(value) : 0);
if (!_health.ApproximatelyEqualsTo(num))
{
    float health = _health;
    _health = num;
    if (GameNetwork.IsServerOrRecorder) { SyncHealthToClients(); }
    this.OnAgentHealthChanged?.Invoke(this, health, _health);
    if (RiderAgent != null) { RiderAgent.OnMountHealthChanged?.Invoke(RiderAgent, this, health, _health); }
}
```

It stores the health, tells the clients of a networked mission, and raises `OnAgentHealthChanged` (and the rider's `OnMountHealthChanged`). It registers no blow, plays no hit reaction and gives no kill credit; `Agent.Die` is called by `HandleBlow` (`if (Health < 1f) { ... Die(b, overrideKillInfo); }`) and never by the setter. No managed subscriber of `OnAgentHealthChanged` was found in the decompiled engine files or in TAOM. The setter **rounds a value up**: `Ceiling(99.5)` is 100, so a poison of half a point a second would never lower anything. The store therefore writes whole points only and carries the fraction (an entry with a rate of 1.5 takes 1, then 2, then 1 again). `health=` counts what the engine kept: the health before the write less the health read back after it.

**Poison never kills, and never routs by itself.** No write takes a victim under one health, no blow is registered (no `RegisterBlow`, no `TakeDamage`), so no kill credit is owed and no morale event runs. The next real blow kills him, and its owner gets the credit. The reasons: a tick that killed would need an owner for `Agent.Die` (`LongDefeatEffectsAdapter.ApplyPoison` explains what a made-up owner costs: an index that may belong to another agent by then), and a poison that quietly cleared an army would be a battle won by a status effect nobody sees. A routing soldier is not special: poison does not look at morale.

**Who is poisoned.** `DreadAgentGate.CanAffect`: a live AI-controlled human that has a morale component. That is the rally's gate and the sway's. It leaves out, in co-op, every soldier another peer owns (a puppet is `Controller` `None`), and the player while he drives his own agent. A test of `IsMainAgent` beside it leaves the player's agent out also while the AI drives him (the Seat of Seeing, The Long Defeat; #1690). So a poisoned arrow does nothing to the player's own agent in this slice. Poisoning him is a decision for the maintainer, because the setter does work on him.

**Co-op.** The peer that owns an AI soldier is the one that ticks his poison: the write sits behind `CanAffect`, the AI-controller invariant of the Dread Aura, and a hit posted for a puppet is freed at its first tick without a write. Whether a health written through the setter reaches the other peers is UNVERIFIED. The setter's `SyncHealthToClients` runs only under `GameNetwork.IsServerOrRecorder`, which a co-op session is not (`GameNetwork.IsSessionActive` is false there), and a search of the Coop sources (`E:/repos/BannerlordCoop/source`, `Missions/` and `GameInterface/`, 2026-11-29) found no patch on `Agent.Health` or `OnAgentHealthChanged`: its damage router forwards blows to the owner of the victim. A co-op run must check that the owner's soldier loses health, what the other peer shows for him, and that his death by the next blow is mirrored.

**What the player sees.** Nothing but the health bar of the soldier (and the same bar of his own men, once the player is poisonable). There is no slow, no tint, no icon and no message in this slice; a cue is a follow-up. The encyclopedia gets one line for an attacker with the trait ("Poisoned missiles: 2.5 damage a second for 10 s", `taom_troop_trait_poison`) and one for a victim with a poison resistance or weakness ("Resists poison: 40% less damage", "Weak to poison: takes 60% more damage", `taom_troop_trait_resist_poison` and `_weak`). A conditional entry's poison is never shown, as for every conditional row but the shieldbearer's shield wall.

**Check line and trial facts.**

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.poison` | `hits=<n> victims=<n> ticks=<n> health=<x.x> dropped=<n>` when `hits` is above 0 | `reason=none` |

`hits` is the poisoning missile hits the callback accepted; `victims` the distinct entries started (a refresh starts nobody); `ticks` the entry ticks that lowered a health; `health` the total health removed, one decimal; `dropped` the hits that replaced a live entry because the table was full, or were refused because the inbox was. The roles battle's verdict line carries `poison_hits=<n> poison_health=<x.x>` right after `aura_charge=<n>`.

**Cost, as the standing rule asks.** Measured baseline: 10 to 14 damage-model calls a second in battles of 240 to 300 soldiers. The hit callback's own rate was not measured; every hit that takes health reaches it, so it is of the same order. Everything below is read from the code, not measured.

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Bane, no rule in the data | each damage-model call | one volatile read, one count | none | damage threads |
| Bane, a rule in the data | each damage-model call | the victim's mount flag, character and race (three managed reads), one shift and mask | none | damage threads |
| Bane, a victim of a bane race | the same, for that victim | the weapon item and its usage (two managed reads), one `ConcurrentDictionary` lookup by identity hash, two array reads | none | damage threads |
| First sight of an item | once for each distinct item that has hit a victim of a bane race, per mission (the mission's end empties the item cache) | the id and culture against every rule (hash set lookups) | one entry: a float array of at most 64 for each distinct class set, or none | damage threads |
| Bane count | each blow the bane changed | one interlocked add | none | damage threads |
| Hit callback, a melee hit | each hit that took health | two tests (the gate, the missile flag) | none | the engine's, not known |
| Hit callback, a missile | each missile hit that took health | the two victim and attacker null tests and one profile read by reference; for a poisoner also the mount, human, health and enemy reads and one `Post` (one lock, six stores, one interlocked add) | none | the engine's, not known |
| Idle frame | every live frame, whatever the mode | two volatile reads | none | main |
| Frame with hits waiting | a frame after a poisoning hit | one lock, a copy of at most 128 hits, then the index lookups | none | main |
| The tick | once a second, only while someone is poisoned | at most 128 entries: one native `FindAgentWithIndex`, the `CanAffect` reads (`IsActive`, `IsHuman`, `IsMount`, `IsAIControlled`, a component, a morale), one profile read, two health reads and, when a whole point is owed, one setter call and its event | none | main |
| The table | once per process | 128 entries, 2048 index slots and two arrays of 128 hits, about 18 KB | 18 KB once | any |

At 128 victims the tick is about 128 native lookups and 1500 managed reads a second, once a second; it is an estimate, and a battle with fewer poisoned men costs proportionally less. No timer is in the tick (the line formats were fixed beforehand). The measurement owed is a battle of 1000 soldiers with a poisoning side against the same battle with the trait removed: `calls=` over `seconds=` in the damage line for the bane, and the whole-frame time for the tick. If a run shows a cost, a `Stopwatch` around `PoisonStore.Tick` is the next step.

**Where it does nothing.**

- A bane for a mount victim, for a victim of a race no rule names, for a bare hand, and for a weapon no rule matches.
- A bane against a blow the damage traits decline: blocked by a shield, fall damage, a horse charge.
- A poison from a melee hit, a blocked missile, a hit that removed no health (immortal, or a cutscene), a hit on a mount, a siege engine's bolt, a hit that killed, a hit on a friend and a blow TAOM wrote itself.
- A poison on the player, and in co-op on any soldier another peer owns.
- A victim who is not mortal, who died or whose agent index now belongs to another agent: his entry is freed at its next tick.
- A mission whose gate is shut (an arena, a tournament, multiplayer, the switch off).

**Game runs owed.** A battle with an elven bane row and orcs on the other side: `damage ... bane=` above 0, and the same battle with the row removed shows `bane=0`. A battle with orc archers that carry the trait: `poison result=pass` with `hits=`, `victims=` and `ticks=` above 0 and a `health=` that is a few points for each victim, and a person watches that a poisoned soldier's health bar falls over a few seconds, that he does not die of it and that the next arrow kills him. The same battle with the trait removed: `poison result=skip reason=none`. In co-op, the checks of the co-op paragraph. A battle of 1000.

### Spears that matter: set spear and reach (#1652)

Slice 10 of [#1652](https://github.com/haterade22/TAOM/issues/1652). Two attacker traits that give a spear a part in the melee. The maintainer's words (2026-11-28): "Absolutely on braced spears ... in game the AI doesn't brace their spears when being charged by a horse. Would love to improve that system so that spears matter in a melee (they lose to swords in battle, but also suck against cavalry so you tend to say.. why bring them?)." Status: unit tested; game runs passed on 2026-11-29 (the run table under "The command trial step") for the set spear and the reach. The shipped `spear` function row has both ("Current Values"). Nothing here needs a line in `Main/IoC.cs` or `Main/SubModule.cs`.

#### What the two probes proved, and why this slice gives a rule and no AI input

The brace probe ("The brace probe", runs `20261129-094335` and `20261129-101020`) answered the question the first design rested on. The engine's own AI braces a pike or a spear when the soldier has no shield, the polearm has the bracing usage and he stands still, and it does so before contact with no help from TAOM. A toggle sent through the AI input callback did not hold him in the brace at contact: five of twelve spearmen went to `polearm_block_long_shield_swing_thrust`, and 16 toggles did not bring them back. A soldier with a shield can never brace, because the bracing usage is flagged `requires_no_shield`. So an input design would fix nothing the engine does not already do, and could not reach the man who needs it most. This slice touches no AI input. It gives a still spearman, shield or not, a rule of his own: the two traits below read the blow, never the stance.

#### `setSpear`: a still spearman against a charge

```json
"setSpear": { "mountedPercent": 40, "rearChance": 0.35, "maxOwnSpeed": 0.5, "minClosingSpeed": 3 }
```

`mountedPercent` is the extra damage in percent (1 to 300), `rearChance` the chance to make the mount rear (0 to 1), `maxOwnSpeed` the speed in metres a second under which the spearman counts as still (0 to 20, default 0.5, the speed under which the dynamic `still` key holds) and `minClosingSpeed` the forward speed the target must reach (0 to 20, default 3). A blow gets the damage bonus when all of these hold:

| Condition | Where it is read |
|---|---|
| A melee thrust, not a missile | `collision.IsMissile` false, `collision.StrikeType` is `Thrust` (`TroopBlow.Melee`, `Thrust`) |
| The wielded weapon's class is a one-handed, two-handed or low-grip polearm | `1 << (int)WeaponClass` against the three bits (`SpearRules.IsPolearm`), the mask pattern `WeakToRule` uses; a thrown javelin or a sword is not one |
| The attacker is on foot | `AttackInformation.DoesAttackerHaveMountAgent` false |
| His own speed is at or under `maxOwnSpeed` | `AttackInformation.AttackerAgentMovementVelocity.Length`, the field `BlowOf` already reads for a charge; no native call |
| The victim is a mount, or a man on a mount | `IsVictimAgentMount` or `DoesVictimHaveMountAgent` |
| The victim's forward speed is at or over `minClosingSpeed` | `AttackInformation.VictimAgentMovementVelocity.y`, signed |

**Which velocity is the rider's.** `AttackInformation.cs:281` stores `VictimAgentMovementVelocity = victimAgent.MovementVelocity;`, the velocity of the agent that was hit: the rider's own field when the blow lands on the man, the horse's when it lands on the horse. For a rider the engine reads its `y` as the speed along the mount's heading: `MissionCombatMechanicsHelper.cs:410`, `zero = agentMovementVelocity.y * agentMountMovementDirection;`, taken when `DoesVictimHaveMountAgent`. So the trait reads `y` and not the length: a rider wheeling across the line is not charging it, and one backing away has a negative `y` and gets nothing. What the native side puts in a rider's `MovementVelocity` was not decompiled: that it equals the mount's speed is the engine's own assumption at that line, and a game run must show `set_blows=` above 0 against riders.

**The damage.** One more factor in `TroopRoleService.ScaleDamage`, after the bane and before the final clamp: `damage x charge x bonus x weak x might x resist x bane x (1 + mountedPercent / 100) x nonTip`. It stacks with `bonusVs.mountedPercent` by multiplication, never by addition: with the shipped spear row's `bonusVs` of 30 and a `setSpear` of 40 a spearman does 1.30 x 1.40 = 1.82 times the damage against a charging rider. The damage traits decline a blow a shield took, a fall and a horse charge, as before. A row needs a `mountedPercent` of at least 1: the loader skips a row with a rear chance and no percent (`TraitValidator`, `SpearLimits.MountedMin`).

**The rear.** The engine's rule (`MissionCombatMechanicsHelper.cs:98-106`) needs all of these, in one expression at line 101: `attackerWeapon.WeaponFlags.HasAnyFlag(WeaponFlags.WideGrip)`, `attackerWeapon.WeaponLength > 120`, `blow.StrikeType == StrikeType.Thrust`, `collisionData.ThrustTipHit`, `attackerAgent != null && !attackerAgent.HasMount`, `victimAgent.GetAgentFlags().HasAnyFlag(AgentFlag.CanRear)`, `victimAgent.MovementVelocity.y > 5f`, `Vec3.DotProduct(blow.Direction, victimAgent.Frame.rotation.f) < -0.35f` and `Vec2.DotProduct(blow.GlobalPosition.AsVec2 - victimAgent.Position.AsVec2, victimAgent.GetMovementDirection()) > 0f`. Then line 103: `return (float)collisionData.InflictedDamage >= ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.MakesRearAttackDamageThreshold) * damageMultiplierOfCombatDifficulty;`. The threshold is 15.0 (`Native/ModuleData/managed_core_parameters.xml`, `MakesRearAttackDamageThreshold`), times the difficulty multiplier of line 100. A spear that is short, weak or without `WideGrip` fails one of the three, and which of them each spear fails was not read per item here.

Both TAOM damage models override `DecideMountRearedByBlow` with one added expression: `base.DecideMountRearedByBlow(...) || TroopRoleHooks.SetSpearRears(...)`. The engine's rule answers first, so a roll is never drawn for a blow it already rears. The hook returns true when the set-spear conditions above hold for a thrust that hit with the tip (`ThrustTipHit`), the horse is the victim and can rear, the blow meets its front, and a roll is under `rearChance`. It drops three of the engine's tests, `WideGrip`, the length and the damage threshold, and keeps the others: the speed test is the row's `minClosingSpeed` in place of the engine's 5, and the two facing tests of line 101 are kept (`SpearRules.FacesTheSpear`, the same two dot products), so a thrust into a flank or a rump does not rear a horse. That is a choice made here, not in the brief; the cost is one native call and two pointer reads that only a roll-eligible blow pays.

- **Who is the victim.** `Mission.cs:5638`, in `CreateMeleeBlow` (`:5553`), inside `if (collisionData.IsColliderAgent)`: `else if (victimAgent.IsMount && MissionGameModels.Current.AgentApplyDamageModel.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon.CurrentUsageItem, in blow))`, the `else` of `if (victimAgent.IsHuman)`. It is the only caller. So `victimAgent` is the horse, and a blow on the rider goes down the human branch and asks `DecideAgentDismountedByBlow` (`:5621`) instead: set spear's rear is a blow on the horse. The missile path (`:5918-5943`) never asks for a rear.
- **The signatures** (v1.5.7, `AgentApplyDamageModel.cs:102`): `public abstract bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow);`. `SandboxAgentApplyDamageModel.cs:861-864` and `CustomAgentApplyDamageModel.cs:403-405` both return the helper's answer.
- **Which mounts can rear.** The engine's flag, `AgentFlag.CanRear` (`AgentFlag.cs:11`), set by the monster's `<Flags CanRear="true">`; the hook adds no list of its own and no C# names one. Read from the installed Armory on 2026-11-29: the warg, the fell warg, the mumakil, the elephant, the dire wolf and the spider all say `CanRear="true"` (`Monsters/LOTR/lotr_monster_*.xml`), so a set spear can rear any of them; the elk and the war ram inherit the horse's flags through `base_monster="horse"` (`docs/modding/items-mounts-and-harness.md`, line 249) and the horse has it. The chariot says `CanRear="false"` and never rears. A creature bandit's spawn clears the flag (`CreatureBanditRules.cs:173-178`), so a riderless creature of that feature never rears. A troll is not a mount at all: the hill troll's monster is `monster_usage="human"` with `IsHumanoid` and no `Mountable`, so `IsMount` is false and the rear is never asked. Whether a mumak should rear for a one-handed spear is a decision for the maintainer; the data lever is the monster's flag, not this feature.

#### `reach`: a thrust that pushes

```json
"reach": { "knockbackPenetration": 0.08, "nonTipPercent": 100 }
```

`knockbackPenetration` (0 to 1) is added to the engine's knock-back penetration for a melee polearm thrust that hit with the tip; `nonTipPercent` (0 to 500) softens the engine's factor for a thrust that missed with it.

**The push.** The engine decides a knock-back in `MissionCombatMechanicsHelper.cs:50-74`: for a weapon blow that is not shrugged off it asks `CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData)` (`:67`), then reads `GetKnockBackPenetration(...)` (`:69`) and the victim's `GetKnockBackResistance` (`:70`), and decides with `DecideCombatEffect` (`:344-348`): `float num = victimMaxHealth * Math.Max(0f, victimResistance - attackPenetration); return inflictedDamage >= num;`. `CanWeaponKnockback` allows a weapon blow only on the head to the shoulders (`MBMath.IsBetween((int)collisionData.VictimHitBodyPart, 0, 6)`, which is head, neck, chest, abdomen and the two shoulders: the upper bound is exclusive), only from a weapon without `CanKnockDown`, and then for a missile or a crush-through; a thrust only `blow.WeaponRecord.WeaponFlags.HasAnyFlag(WeaponFlags.WideGrip)` (`SandboxAgentApplyDamageModel.cs:557-572`, `CustomAgentApplyDamageModel.cs:172-187`). `GetKnockBackPenetration` is `0f` in Custom Battle (`CustomAgentApplyDamageModel.cs:226-229`) and, in a campaign, the Keep at Bay perk of a polearm thrust (`SandboxAgentApplyDamageModel.cs:627-635`). The knock-back resistance of a man in Custom Battle is `0.15 + skill x 0.001` (`CustomBattleAgentStatCalculateModel.cs:123-132`); the campaign's skill effect was not read.

**The seam.** Both abstract methods hand over the attacker, the weapon, the blow and the collision data (`AgentApplyDamageModel.cs:60` and `:108`), which is everything the rule needs, and their only caller is the helper (lines 67 and 69). So both TAOM damage models override both: `CanWeaponKnockback` is `base(...) || TroopRoleHooks.ReachAllowsKnockback(...)`, and `GetKnockBackPenetration` is `TroopRoleHooks.ReachPenetration(..., base.GetKnockBackPenetration(...))`. The engine then runs its own `DecideCombatEffect` with the added penetration, the victim's resistance of slice 4 included. The other seam, `DecideAgentKnockedBackByBlow`, would have meant one edit a model instead of two, but `DecideCombatEffect` is private: the hook would copy it and four of the engine's preconditions (shrug-off, charge, alternative attack, body part). Two overrides copy nothing but the body-part test (parts 0 to 5), which keeps a reach on the body parts the engine's own permission covers; an arm or a leg stays outside it. The `CanKnockDown` refusal is not copied: every shipped spear carries that flag (see "Why reach never fired, and the fix").

A 0.08 penetration means a man of 100 health whose resistance is 0.15 (Custom Battle, skill 0) is pushed back by 7 damage (`100 x (0.15 - 0.08)`), where a thrust of a `WideGrip` weapon without `CanKnockDown` needs 15 (no shipped spear is such a weapon) and any other polearm thrust cannot push him at all.

**A victim is never a mount.** The helper's three callers in `Mission.cs` are `:5628` (a melee blow, inside `victimAgent.IsHuman` with `mountAgent == null`), `:5934` (a missile, a human on foot) and `:6114` (the horse-charge callback, with a null weapon, which fails the helper's `attackerWeapon != null` test before `CanWeaponKnockback`). A mount and a man on a mount are never asked.

**The non-tip thrust.** The engine multiplies a thrust that missed with the tip by `NonTipThrustHitDamageMultiplier` (0.15, `managed_core_parameters.xml`): `MissionCombatMechanicsHelper.cs:691-695`, `else if (strikeType == StrikeType.Thrust && !collisionData.ThrustTipHit && !collisionData.AttackBlockedWithShield) { num6 = ...NonTipThrustHitDamageMultiplier ...} baseMagnitude *= num6;`, after the `hitWithAnotherBone` branch (`:687-690`) that uses `ThrustHitWithArmDamageMultiplier` instead. That is the blow's magnitude, before the armour: `ComputeBlowDamage` turns it into the int `InflictedDamage` (`ComputeRawDamage`, `DefaultStrikeMagnitudeModel.cs:33-57` and `SandboxStrikeMagnitudeModel.cs:175-200`, the same formula), and `Mission.GetAttackCollisionResults` (`Mission.cs:6533-6538`) hands that int to `CalculateDamage`, whose first step after the ward is `ApplyDamageAmplifications` (`AgentApplyDamageModel.cs:15`). So the 0.15 is already in `baseDamage` at the seam, in magnitude, and the reach's factor `1 + nonTipPercent / 100` multiplies the damage after armour. At 100 percent a non-tip thrust does twice the damage it did, so the engine's 0.15 of the magnitude becomes about 0.30 of the damage; it is not exactly 0.30 of the magnitude, because the armour step (`max(0, x - armour x 0.33)` for a pierce) is not linear. `BlowOf` reads the engine's own non-tip case: a thrust that missed with the tip and was not a hit with another bone (`IsCollisionBoneDifferentThanWeaponAttachBone`, a managed integer test), after the damage traits have declined a shield-blocked blow. It applies to any victim, a mount included.

**What the first three runs showed.** The builder's first reading was wrong, and it is kept here as the record: it said the engine already lets a polearm thrust push a man back because polearms carry `WideGrip`. The engine never lets a spear thrust push a man back: every spear usage carries `CanKnockDown`, which `CanWeaponKnockback` refuses before it tests `WideGrip` (`CustomAgentApplyDamageModel.cs:174`, `SandboxAgentApplyDamageModel.cs:559`). So the reach's permission hook is what makes the push possible, and the penetration lowers the damage it needs. Three game runs showed `reach_knockbacks=0`, and the temporary counters of the run `20261129-112138` found why: the engine asked `GetKnockBackPenetration` 42 times and never with a polearm weapon, because in the `roles_battle` roster the spear troops carry a sword as well, meet riders, and the engine asks about a push only for a hit on a man on foot, so no polearm thrust on a man on foot reached the seam. Reach was therefore unproven, not shown broken, until the `roles_spears` step ("The roles_spears step" below) fielded spearmen with nothing else in hand against men on foot.

#### Both traits

- **Baked only.** Weight, function, culture (static `when` only), race and override rows may carry them. An entry with a dynamic key (`outnumbered`, `winning`, `still`...) is refused with a warning and counted as a skipped row: `TraitValidator.DynamicProblem` refuses every trait it does not list by reflection, so neither needed a line.
- **Validation** at load, each a finite number: `mountedPercent` 1 to 300, `rearChance` 0 to 1, both speeds 0 to 20, `knockbackPenetration` 0 to 1, `nonTipPercent` 0 to 500. A row that fails is skipped whole, and a member the row does not know skips it. A `setSpear` row with no `mountedPercent` fails the range, as a `poison` row without a rate does.
- **Merge.** Percents and the penetration add across rows, each scaled by its side's culture factor; chances add; speeds are never scaled and, when two rows both name `setSpear`, the later layer's stand (the function row's over the weight row's, as a charge's speeds do). At build the percent is held to 300 (0 to 300), the chance to 1, the speeds to 0 to 20 (a speed that is not a number takes its default), the penetration to 1 and the non-tip percent to 500; a row that comes to nothing builds no trait. An override that names a trait replaces the base's whole.
- **What a shield carrier gains.** Everything: neither trait asks for a stance or for the absence of a shield. A one-handed spear behind a shield, which can never brace, now does the extra damage and has its rear chance while he stands, and pushes a man back on a tip hit. What he does not get is the engine's brace. A shieldless pikeman the engine braces keeps it and gains the same on top: his braced blow tests `collisionData.StrikeType == 1 && attacker.IsDoingPassiveAttack` in the engine (`MissionCombatMechanicsHelper.cs:131`), so it is a thrust and the damage bonus applies to it; whether its collision data carries `ThrustTipHit` was not read, so whether a braced blow rolls a rear is UNVERIFIED and is a game run's to show.

#### Telemetry, check line and trial facts

| Id | Pass | Skip |
|---|---|---|
| `taom.troop-roles.spear` | `set_blows=<n> rear_rolls=<n> rears=<n> reach_thrusts=<n> reach_asks=<n> reach_knockbacks=<n> nontip_blows=<n> ai_braces=<n>` when `set_blows`, `reach_knockbacks` or `ai_braces` is above 0 | `reason=no-spear-blows` or `reason=none-fired`, then the same eight counts |

A skip carries the counts too: `[Check] id=taom.troop-roles.spear result=skip reason=<no-spear-blows|none-fired> set_blows=<n> ... nontip_blows=<n>`. `none-fired` means a reach troop thrust or the engine asked for his penetration (`reach_thrusts` or `reach_asks` above 0) and nothing fired; `no-spear-blows` means neither. A pass is `[Check] id=taom.troop-roles.spear result=pass set_blows=<n> ... nontip_blows=<n>`. Rear rolls and non-tip blows alone no longer pass the line.

`set_blows` is the blows a set spear raised, `rear_rolls` the rolls drawn once every condition held, `rears` the rolls that reared, `reach_thrusts` the melee polearm thrusts of a troop with a reach on a human on foot (counted in the damage hook, so a shield-blocked thrust, a fall and a horse charge are left out, and a thrust that missed with the tip counts), `reach_asks` the times the engine asked `GetKnockBackPenetration` for a troop with a reach and a polearm, before the thrust and tip tests, `reach_knockbacks` the knock-back decisions in which a reach raised the penetration, and `nontip_blows` the non-tip thrusts a reach raised. `reach_knockbacks` counts decisions the seam entered, not men pushed: nothing at the seam sees the engine's answer, and a count of pushes would need the same decision made twice. The roles battle's verdict line carries `set_blows=<n> rears=<n> reach_knockbacks=<n>` right after `poison_health=<x.x>`. The damage line is unchanged.

Encyclopedia lines (the English text of each key):

| Key | English |
|---|---|
| `taom_troop_trait_set_spear` | Set spear: +{PERCENT}% damage to a charging rider or mount while standing still, and a {CHANCE}% chance to make the mount rear |
| `taom_troop_trait_set_spear_damage` | Set spear: +{PERCENT}% damage to a charging rider or mount while standing still |
| `taom_troop_trait_set_spear_rear` | Set spear: a {CHANCE}% chance to make a charging mount rear while standing still |
| `taom_troop_trait_reach` | Reach: polearm thrusts push an enemy back |
| `taom_troop_trait_reach_nontip` | Reach: a polearm thrust that misses with the tip does {PERCENT}% more damage |

A conditional entry's traits are never shown, as for every conditional row but the shieldbearer's shield wall.

#### Cost, as the standing rule asks

Measured baseline: 10 to 14 damage-model calls a second in battles of 240 to 300 soldiers. Everything below is read from the code, not measured.

| Piece | Runs | Touches | Allocates | Thread |
|---|---|---|---|---|
| Damage hook, a troop with neither trait | each damage-model call | nothing new: `HasAttackerTraits` is false for him, so the early exit is the old one | none | damage threads |
| Damage hook, a holder | each melee blow he lands that enters the arithmetic | three more reads in `BlowOf` (the attacker's mount flag, the victim's velocity `y`, one integer bone test), then at most ten compares in the two factors | none | damage threads |
| A changed blow's count | each blow a spear rule changed | one interlocked add each | none | damage threads |
| `reach_thrusts` count | each blow of a troop with a reach that enters the damage hook (after the shield and fall tests) | the weapon's class (one more read of the usage item), the collision's missile and strike type, three victim flags; one interlocked add when it counts | none | damage threads |
| `CanWeaponKnockback` hook | each weapon or missile hit on a man on foot that the engine does not shrug off | one static read, one volatile flag, the weapon's class and flags (managed fields), the collision's missile, tip and body part; the profile cache by reference only for a melee polearm thrust that hit the tip on an allowed spot | none | the engine's blow thread, not known |
| `GetKnockBackPenetration` hook | only when the permission was granted | the same reads; for a polearm weapon also one profile-cache read and an interlocked add when the troop has a reach (`reach_asks`), a second profile-cache read for a thrust that hit with the tip, and one more add when the reach raised the penetration | none | the same |
| `DecideMountRearedByBlow` hook | each melee blow on a mount (the engine's own rule first) | the managed tests; for a holder with a rear chance on a polearm tip thrust: the horse's flags (a pointer read), three native calls (both velocities, the horse's rotation frame), two pointer reads, one random number, one interlocked add per roll | none | the same |
| The model overrides | each call of the three virtuals | one extra managed call each | none | the same |

The two knock-back seams are the dearest piece in count, because every hit on a man on foot reaches `CanWeaponKnockback`: its rate is of the order of the damage-model calls, 10 to 14 a second in the measured battles, for a few managed reads each. The rear hook runs for a hit on a horse only. The measurement owed is a battle of 1000 soldiers with the spear rows on against the same battle with them off, read as whole-frame time; if a run shows a cost, a `Stopwatch` around the three hooks is the next step. Nothing logs and nothing takes the IoC container on a hit.

#### What it does not do

- The two traits by themselves do not make an AI formation stand still; "The AI sets its spears" below does that for a formation with enough spearmen. A moving formation's soldiers are above `maxOwnSpeed` and get nothing; holding the line is the Culture Doctrine's braced stance, a formation order. These traits reward a line that holds and do not order it.
- It does not brace a shield carrier, send any AI input or change the engine's own brace.
- It does not cover a thrown spear (a missile) or a blow that writes its own damage (the list under "Traits"). A set spear is a foot soldier's: a mounted spearman's charge is `chargeImpact`'s. A reach names no stance and excludes no rider, so a polearm thrust from a horse pushes too.
- `reach_knockbacks` is not a count of men pushed.
- A mumak or a warg the engine lets rear, rears: see "Which mounts can rear".

#### Game runs owed

A battle in which spearmen with the rows hold their ground against a cavalry charge: `taom.troop-roles.spear` passes with `set_blows=` and `rear_rolls=` above 0, about a third of the rolls rear, and a person watches a charging horse rear, a rider thrown into the line and a man on foot pushed back by a tip thrust (and never a horse by `reach`). The same battle with the rows removed writes `reason=none`. A shield carrier and a shieldless pikeman each, to see the braced blow's `rear_rolls`. A mumak against the line. A battle of 1000 for the cost.

#### Why reach never fired, and the fix (2026-11-29)

| | |
|---|---|
| Symptom | `reach_knockbacks=0` in four runs, while set spear worked |
| Root cause | Every spear usage carries `WeaponFlags.CanKnockDown`. The engine's `CanWeaponKnockback` refuses a knock-back to a weapon with that flag (`CustomAgentApplyDamageModel.cs:174`), and the reach hook had copied the refusal, so it never said yes |
| Evidence | Run `20261129-115603` (`roles_spears`): `reach_thrusts=26 reach_asks=0`. Run `20261129-120123`, with temporary counters at the permission seam: 279 polearm asks, 279 with the flag |
| Fix | `TroopRoleHooks.ReachAllowsOf` no longer tests the flag |
| Regression test | `SpearHooksTests.ReachAllows_AWeaponWithTheKnockDownFlag_StillPushes`, red before the fix |
| Proof | Run `20261129-120912`: `reach_thrusts=30 reach_asks=30 reach_knockbacks=30`, and the spear check line passes |

`reach_knockbacks` counts the decisions in which reach raised the penetration, not the men pushed: the seam does not see the engine's answer. Whether the push changes who wins is not shown: the spearmen ended with 53 of 61 in the first run and 38 of 61 in the run with the fix, and two battles decide nothing. In these battles the AI thrust with the spear in 26 to 55 of 120 to 279 polearm blows and swung in the rest, so a rule on thrusts reaches a small share of a spearman's blows. The unit tests had passed because their stand-in weapon carried no flag.

#### The AI sets its spears

The maintainer asked for the AI part on 2026-11-29, after the review. The probes had ruled out an input on each soldier (above), so the AI part works one level up: on the formation.

**What it does.** A formation that the AI commands, that is on foot and that has enough spearmen stops where it stands, forms a square and holds that ground while enemy cavalry rides at it. It lets go three seconds after the threat ends, and the formation's other behaviours take over again. Standing still is what the rest of this section needs: the engine's AI braces a spearman without a shield only when he stands still, and the `setSpear` trait reads a still spearman. A formation under the player's own orders is never changed. A formation the player has handed to the AI is the AI's.

**The seam.** `BehaviorSetSpears` (`Main/Features/TroopRoles/Hooks/Behaviors/`) is a formation behaviour, built on `TaomBehaviorBase` as the Culture Doctrine's behaviours are. The engine picks, twice a second for each formation, the behaviour with the highest weight times its weight factor (`FormationAI.FindBestBehavior`, `FormationAI.cs:169-210`). Every vanilla tactic sets the factor of each behaviour it does not name to zero (`FormationAI.ResetBehaviorWeights` calls the virtual `BehaviorComponent.ResetBehavior`), so a behaviour that waits for a tactic to name it would never run under a vanilla tactic. This one overrides `ResetBehavior` and keeps its factor at one; its own weight is its switch. So it works under every tactic, vanilla or TAOM, and with the Culture Doctrine off. The engine's all-out charge gives `BehaviorCharge` a factor of 10000 (`TacticCharge.cs:20-22`), so the square's weight is 100000: a formation that horse ride at sets its spears whatever its side's tactic is, and goes back to the tactic when the horse are gone. The first build used 10, which could never win under that tactic (the engine lens of 2026-11-29).

**The weight** (`SpearBraceRules`, pure, unit tested). Zero unless these hold, tested in this order (the count of spearmen comes before the two scans, so a formation with few spears pays no scan):

| Condition | Where it is read |
|---|---|
| The Troop Roles gate is live | `TroopRoleRuntime.Live`, one volatile read |
| The AI commands the formation and it has soldiers | `Formation.IsAIControlled`, `CountOfUnits` |
| It is on foot | `FormationQuerySystem.IsCavalryFormation` and `IsRangedCavalryFormation` both false |
| Horse ride at it now, or did in the last 3 seconds | `EnemyScan.Pick` and `WallStances.Braced`, the test the Culture Doctrine's braced walls use: an enemy melee cavalry formation of at least 5 riders and a tenth of our number that is within 15 m, or moves at over 2 m/s toward us and arrives within 15 s |
| At least 30 percent of its soldiers, and at least 8, have the `setSpear` trait | a count of the formation's soldiers through the profile cache, taken at most once in 5 seconds for every AI foot formation |

When all hold the weight is 100000 for the square and 5 for the screen (below). No code names a function or a culture: a spearman is a soldier whose profile has `setSpear`, so the data decides.

**What it orders.** For the square: the arrangement Square and fire at will (the screen orders a ring or a Line; below). While it runs: a Move order to the ground the charge found the formation on (a Stop order never forms a formation up; the trap sheet's "Stop order" row) and facing the enemy.

**The states.** The behaviour holds the engine's values (positions, the guarded formation) and gives the orders. Which orders a change of mode needs is `SpearBraceMachine`'s decision (`Main/Features/TroopRoles/Domain/`, pure, unit tested): it keeps the mode that runs, whether a ring stands and how large, and whether this activation counted its screen, and each step returns a set of acts (`SpearBraceActs`: go wide, hold or forget the ground, square, line, try a ring, fix it, size it, and the three counts) that the behaviour's `Do` carries out in the order the enum declares.

**How a formation gets it.** `SpearBraceInstaller.Ensure` adds one `BehaviorSetSpears` and one `BehaviorShelterInRing` to every formation of every team, empty ones too, at the board's first run of the battle and again when the number of teams changes. A formation keeps one `FormationAI` and one behaviour list for its life (`Formation.cs:2874`, `FormationAI.cs:41`), so a formation that fills later has it already. The add runs from the mission tick on the main thread. That is safe: the engine waits for the async AI tick at the start of each frame (`Mission.OnPreTick` calls `WaitTickCompletion`, `Mission.cs:3540-3542`) and starts the next one after the mission behaviours have ticked (`Mission.cs:3753`, `:3780`), so no AI tick walks a behaviour list while one is added to. The MCM option is read there, once, and never by a behaviour.

**The player sees** the line "Stand fast and set your spears against the horse" where the engine prints a formation's behaviour (`str_formation_ai_sergeant_instruction_behavior_text.BehaviorSetSpears`). For archers inside a ring the line is "Shelter inside the ring of spears and keep shooting", and after F6 "... are sheltering inside the ring of spears." The engine keys both texts on the behaviour's type name (`BehaviorComponent.GetBehaviorString`, `MissionOrderVM`), which is why the archers have a behaviour type of their own, `BehaviorShelterInRing`.

**Cost.**

| Work | When | Reads | Allocates | Thread |
|---|---|---|---|---|
| The weight of one formation | twice a second for each formation with soldiers | one volatile read, three property reads, then one walk of the enemy formations (at most 10 for each enemy team: a few cached reads each) | none | the team AI tick (the async AI thread in play) |
| The count of the formation's spearmen | at most once in 5 seconds for each AI foot formation, charge or not | one profile-cache read for each soldier of that formation | none (the delegate is made once with the behaviour) | the same |
| Orders while set | twice a second for a formation that is set | the engine's own order writes | none | the same |
| The hand-out | once a battle, and when a team is added | two type tests for each behaviour of each formation | two small objects for each formation, once (the spear behaviour and the shelter behaviour) | main |

Not measured in milliseconds: the work is on the AI thread, off the frame, and no counter times it. The walk of the enemy formations is the same one the Culture Doctrine's walls make.

**Game evidence.** Before the trial step `roles_screen` existed, two experiment runs swapped the armies of `roles_spears` in the worktree for the run and put them back after: 60 Rohan riders for the player, ordered to charge, against 60 Gundabad Spearmen under the AI.

| Run | Result |
|---|---|
| `20261129-142604` | `ai_braces=3`. Riders 61 to 47, spearmen 60 to 58. `set_blows=0`, `bonus=82` |
| `20261129-143052` | `ai_braces=2`. Riders 61 to 25, spearmen 60 to 57. `set_blows=8`, `bonus=213`, `reach_knockbacks=5` |
| `20261129-170045` (the screen; 60 riders against 40 spearmen and 30 archers under the AI) | `ai_screens=2`, `ai_braces=3`. Riders 61 to 33, the AI side 70 to 70. `set_blows=9`, `bonus=98`, one rear |

The third run shows the screen and the square working together: the AI side lost nobody. That is one battle on open ground with one seed, so it does not say the numbers are right; a result this one-sided is a reason for the maintainer to play it. The `braced` row of the spear function did not count in that run (`dynamic=0`): the spearmen took almost no blows, so the row has no game evidence yet.

A temporary counter in the second run showed why set blows are few once the square has formed: of 69 looks at a spear thrust on a rider, 10 passed, 16 failed only because the rider was slower than 3 m/s, 7 only because the spearman moved faster than 0.5 m/s, and 36 failed both (mean speeds 2.1 m/s for the riders, 0.9 m/s for the spearmen). So the set-spear bonus counts at the charge's first contact and stops when the riders stand in the melee, which is what the trait says. The numbers were not changed.

**The screen (2026-11-29).** The maintainer's point: the engine's cavalry goes for the nearest enemy formation (`Formation.CacheClosestEnemyFormation`, `Formation.cs:1494-1516`, which `BehaviorCharge`, `BehaviorTacticalCharge` and the flank behaviours target; skirmishing cavalry takes the nearest one of a size that matters), so spearmen who stand behind the line are never charged and the square never forms where it is needed. The behaviour therefore has a second mode. When enemy melee cavalry of a size that matters is within 100 m of a friendly ranged formation on foot, and the spear formation is within 80 m of those friends, it marches to a point 10 m in front of them toward the horse (halfway when the horse are nearer than 20 m; the first build stood 15 m off) and stands there in a line, facing the horse. Its weight is then 5, so a side whose tactic is the all-out charge does not screen. It screens archers of its own team only; an allied army has its own spearmen. Two spear formations of one team go to the same point: nothing reserves a friend (whether an AI team fields two such formations was not checked). When the horse turn on the spears themselves the mode changes to the square with no gap, and back when the charge has passed. A formation that screens keeps to it until the distances pass 1.25 times the two limits. It never chases cavalry: men on foot do not catch horse. Cost: for a spear formation, one walk of its own team's formations and, for each ranged one, one of the enemy's, twice a second on the AI thread; a formation with few spears pays only the count once in five seconds. An AI ranged formation on foot walks its own team's formations twice a second (in `BehaviorShelterInRing`) to see whether a ring stands round it, and one that no ring shelters also pays the spear count once in five seconds. A ring is sized again only when a count changes: one loop of a few ranks, no allocation.

**Archers inside the square: tried and taken out (2026-11-29).** The maintainer asked that the square form round the archers, with the archers inside ("but in front works fine too"). A first build did that with the Square arrangement opened to its widest form order. It cannot work, and it was removed before any commit:

- The engine's Square order makes a `RectilinearSchiltronFormation` (`ArrangementOrder.cs:121`). `FormOrder.OnApplyToArrangement` handles that type before the general square branch and calls its `Form()` (`FormOrder.cs:95-97`), which always takes the maximum rank count (`RectilinearSchiltronFormation.cs:25-30`). So Wide, Wider, Deep and Custom all give the same tightest block.
- With the square's spacing of 0 and a unit diameter of 0.76 m, 40 men stand 7 to a side in two rings: a square 5.3 m wide with a hollow of about 2.3 m. 100 men make a solid block 7.6 m wide. Thirty archers do not fit in either.
- Nothing in `Formation` or `FormationAI` keeps two formations apart, so the archers would be ordered into the spearmen's own places.

What could hold archers is the Circle arrangement: `CircularFormation` does read the form order, and a custom width gives a ring of that diameter (`FormOrder.cs`, the `CircularFormation` branch: circumference is pi times the width). A ring of spearmen round the archers needs: a ring size from the archers' count, enough spearmen to close it, the `braced` key and the status to count a ring as well as a square, and game runs to see that the men stand still enough for the set spear and that the archers can shoot out. The maintainer then said: "if we can ring them in the middle of the formation, great, but if we can't then let's do in front. A few in game tests should prove one way or another." The ring was built and tested; the next paragraph has it.

**The ring (2026-11-29, chosen by game tests).** A screen now has two forms. When the spearmen can close a ring round the archers they guard, the screen is that ring, sized and placed as the engine's own `BehaviorDefensiveRing` does it (`BehaviorDefensiveRing.cs:46-57`), which the first build did not copy (the review of that evening, below):

- **Size.** Half the diagonal of the archers' square block, then ranks of spearmen outward, each holding its circumference over the spacing, until every spearman has a place; the custom form width is twice that radius, because a circle's circumference is pi times its custom width (`FormOrder.cs:116`). The spearmen's spacings are their own, read in the Circle (unit diameter, interval, rank distance; `SpearBraceRules.TryRingRadius`). The archers' block is sized at line spacing whatever arrangement they hold: their tight square has an interval of zero (`ArrangementOrder.cs:68-69`) and is smaller, and a size read from their live spacing changed when they went into the square (the review of 2026-11-30). The spearmen counted are the soldiers in the arrangement (`Formation.Arrangement.UnitCount`), as the engine's ring counts them (`BehaviorDefensiveRing.cs:48`): `CountOfUnits` adds the detached soldiers (`Formation.cs:192`), who stand in no ring. The archers are counted with `CountOfUnits`, as the engine does (`:46`). The ring forms only when the spearmen close its first rank round the block; with fewer, the screen is the line in front. It is sized again when either count changes, and ends when it can no longer close (the spearmen then square up where they stand if a charge is on, or stand in a line).
- **Place.** A circle's order position is its front rank, one radius ahead of its centre (`CircularFormation.cs:145`). The centre is where the archers stood when the ring formed and the facing is toward the horse, both fixed while the ring stands, so the spearmen are ordered to the centre plus the facing times the radius. The first build ordered the ring to the archers' own position, so the archers stood in its front rank.
- **The archers.** A behaviour of their own, `BehaviorShelterInRing`, takes them into the middle: an AI ranged formation on foot whose guards run a ring round it forms the tight Square block with its middle on the ring's centre, facing the ring's way, at a screen's weight. A square's order position is its front side (`SquareFormation.cs:157`), so the archers are ordered half their depth ahead of the centre. A formation that runs a ring never shelters in another, and a spear formation does not ring archers that another formation rings already. When the behaviour ends, both formations get the Line arrangement back and the spearmen the Wide form order, but only while the AI still holds them: the engine cancels a behaviour with no such test (`BehaviorComponent.cs:117` tests it only on activation), and an order then would overwrite the player's own.

When the horse charge, the ring holds as it stands, at the square's weight; nothing moves at the moment of the charge. With too few spearmen the screen is the line in front, and when a charge comes before any screen (the riders are already on them) the spearmen square up where they stand, as before. A ring counts as braced for the `braced` condition key, as a square does. The archers inside run `BehaviorShelterInRing`: it weighs what a screen weighs while spearmen of their own team run a ring round them, and nothing otherwise; it puts them in the Square in the ring's middle and gives them a line again when it ends, unless the player has taken them back. Its status reads `Sheltering`.

The square also forms when the horse charge the guarded archers and not the spearmen (`friendsCharged`), but only once the spearmen hold their post (`SpearBraceRules.HoldsPost`): a ring, or a line within 10 m of its point, set or not, so a line does not switch between square and line while the horse ride at the archers. Every enemy horse formation of a size that matters counts, not only the nearest one, which may be riding away while another charges. A ring keeps the archers it was formed round; it does not switch to other archers or drop them while the horse pull back.

Before the build the design went to an outside model for a critique (`docs/reviews/raw/gemini-consult-spear-ring-2026-11-29.md`, not in git). It argued against a ring formed at the moment of the charge (no time; both formations hit in mid-move), against a ring of one rank (horses pass between men 1.52 m apart) and warned that archers inside a ring lose their line of sight. The build took the first point (the ring forms early, as the screen, and holds) and left the others to the tests.

**The A/B runs (step `roles_screen`: 60 Rohan riders for the player, ordered to charge, against 40 Gundabad Spearmen and 30 Gundabad archers under the AI; 100 s; build `a5638ff95` plus the uncommitted change, the ring behind a trial switch for these runs).**

| Run | What the AI did | Archers alive of 30 | Riders lost of 61 | AI side lost of 70 |
|---|---|---|---|---|
| `20261129-203412` | line in front, then square | 27 | 33 | 4 |
| `20261129-203722` | square in place (no screen phase) | 28 | 43 | 2 |
| `20261129-204009` | switch on, no screen phase: square in place | 28 | 23 | 2 |
| `20261129-204642` | switch on, no screen phase: square in place | 28 | 40 | 2 |
| `20261129-204316` | ring | 29 | 18 | 4 |
| `20261129-204946` | ring | 30 | 42 | 0 |
| `20261129-205253` | ring | 30 | 20 | 0 |
| `20261129-205621` | ring | 30 | 43 | 0 |

With a ring 119 of 120 archers lived; with the line or the square in place 111 of 120. The riders' losses overlap in every row (18 to 43), so the runs say nothing about which form kills more. All eight are one kind of battle, a frontal charge on open ground; a charge from two sides, enemy archers and a mixed enemy were not run. The runs do not show whether the archers shoot as well from inside the ring: no counter splits their hits, and the two pictures taken show the field from far off. That is a person's look, and it is owed.

**The runs on the engine-based ring (2026-11-30, the same step and armies; `ai_rings=` counts the screens that were a ring).** The first four ran the ring rebuilt from `BehaviorDefensiveRing` (build stamp `20261130-034155Z`); the last four ran it after the second review wave (archers' block centred, hole at line spacing, one host, the post rule for a set line; build stamp `20261130-035453Z`). Both builds are `a5638ff95` plus the uncommitted change.

| Run | Build | Rings | Braces | Archers alive of 30 | Riders lost of 61 | AI side lost of 70 |
|---|---|---|---|---|---|---|
| `20261129-214215` | first | 2 | 3 | 30 | 20 | 2 |
| `20261129-214508` | first | 2 | 3 | 30 | 26 | 0 |
| `20261129-214750` | first | 2 | 3 | 28 | 27 | 2 |
| `20261129-215033` | first | 1 | 3 | 30 | 27 | 2 |
| `20261129-215509` | final | 1 | 3 | 28 | 30 | 2 |
| `20261129-215751` | final | 1 | 2 | 30 | 36 | 0 |
| `20261129-220031` | final | 1 | 3 | 30 | 42 | 0 |
| `20261129-220309` | final | 1 | 3 | 29 | 39 | 2 |

Every run formed a ring, and none squared up before a screen: the fault of the first build is gone. The archers lived as before: 235 of 240 in these eight runs, 119 of 120 in the four ring runs of the first build. The riders lost more on the final build (30 to 42 against 20 to 27), but four runs a side with overlapping ranges in the earlier table do not prove a change. The picture each run takes shows the player's own view, not the ring, so where the archers stand inside it is still a person's look.

**It gives way to the Culture Doctrine's walls and the engine's own ring.** While `BehaviorBracedDefend`, `BehaviorBracedAdvance` or the engine's `BehaviorDefensiveRing` (vanilla `TacticDefensiveRing`, the Culture Doctrine's `ArcherRing`) is armed for a formation the weight is zero: those walls brace by themselves, and a wall that holds a choke must never go square (`BraceDecision.Defend`). While such a wall is armed for the formation (a weight factor above zero), running or not, the behaviour keeps out, so it never takes the formation before the wall does. In a siege the behaviour is not handed out (`Mission.IsSiegeBattle`); a sally-out is another mission type and does get it.

**Owed.**

- Done 2026-11-29: the trial step `roles_screen` puts the spearmen and the archers on the AI side (`python tools/run_command_trial.py --steps roles_screen`; it passes when the AI screened or braced, and its line reports `ai_screens`, `ai_braces`, `set_blows` and the archers left).
- A person's look at a `roles_screen` run: the archers inside the ring shoot out over the spearmen as well as from a line (no counter splits their hits), and the ring stands round them, not on them.
- A person's look: the square forms before contact and opens again after the horse leave; a mixed infantry line (30 percent spearmen) does not stop too often against small cavalry groups.
- Not run: a formation the player delegated to the AI, a siege (the weight is zero without cavalry), a campaign battle, co-op (which peer orders an AI formation was not checked).

**Cut from the issue's plan.**

- The `braced` condition key of slice 3 was left out at first and built on the maintainer's word of 2026-11-29 ("Dynamic `when` keys" above).
- Slice 10 planned an AI input claim that makes a spearman switch his weapon to its bracing usage, with a rule for a braced formation as the fallback. The probe runs showed that the engine's AI braces by itself when a soldier has no shield, a polearm with a bracing usage, and stands still, and that the shipped Gundabad spear has no bracing usage. So slice 10 built a rule with no AI input: a spearman who stands still gets the set-spear trait, shield or no shield. The maintainer then asked for the AI part (2026-11-29), and it was built on the formation, not on the soldier: "The AI sets its spears" above.

**The pulse line after the review.** `first_ms=` on the rally line is the first frame on which a source pulsed. It was 3 to 7 ms with one source in the runs of 2026-11-29, whatever the roster, and it includes the first run of the pulse code. `slowest_ms=` no longer counts that frame. `nearby=` is the sum of the allies the nearby-ally queries returned; divided by the pulse counts it gives the mean size of a query.

**The run after the review (`20261129-131827`, `roles_battle`, 150 Gundabad against 150 Rohirrim, 92.7 s, build `0113ea73d.dirty` of 19:17 UTC, PASS).**

- The pulse: `first_ms=4.300`, `slowest_ms=0.770` at 4.6 s, `total_ms=49.4` for 736 rally pulses and 337 aura pulses, `nearby=38277`. So the first pulsing frame is the 3 to 7 ms outlier of the earlier runs, and the steady peak is under 1 ms. A query returned about 36 allies on average (38277 over 1073 pulses), and the total less the first frame is about 42 microseconds a pulse. The earlier rows of the run table had the first frame inside `slowest_ms`, so they do not compare with this one. Why the first frame is slow is not measured; the first run of the pulse code is the likely cause.
- The bane path: `bane=173`. The shipped rules cannot fire in this roster (no elf), so for this run only the deployed copy of `troop_roles.json` had a test rule: the two Rohan swords of `rohan_edoras_veteran_swordsman`, wielders of culture `vlandia`, +15 percent against `pale_uruk`. That proves the hook, the item cache, the wielder filter and the counter in a battle. It does not prove the shipped elven rows; `tools/tests/test_bane_reach.py` holds their reach. The deployed file was restored from its backup after the run (compared byte for byte).
- Unchanged and passing: ward, knockdown, pierce, formations, general, board, resist, sway, aura (5 bearers, strength to 8.0), poison (22 hits), spear (`reach_knockbacks=12`). `nerve` skipped again (`reason=none`).

**The parry probe (run `20261129-164947`).** The outside review could not say whether the engine asks for a knockdown on a blow that a weapon parried, which would let a role charge knock a man down through his parry. A temporary counter in `ChargeKnockdown` answered it: 137 asks in a battle of 150 against 150, every one with the collision result `StrikeAgent`, none `Blocked`, `Parried` or `ChamberBlocked`. So the engine does not ask about a parried blow. Five of the 137 carried no damage; the hook now declines such a blow.

**Threads.** Troop Roles starts no thread. Its code runs where the engine calls it: the mission tick on the main thread (the pulse, the board, the sway, the poison, every write of morale, health or an order), the async team AI tick (the set-spears behaviour), and the engine's workers for agent ticks and blows (the damage hooks, the morale model, the knock resistances). A thread gives time that does not come out of the frame, and takes safety: two threads can touch one list at once, which is why the hooks read flat data resolved beforehand and why the sway walker guards its read of a team's list. The number of the engine's workers was not read from the engine (`TWParallel` hands the work to a native driver).

**Game runs still owed for #1652** (one list; the sections above have the detail): the conditions line for each Custom Battle time option and one campaign night battle (every run so far read `light=day`, so the night half of sun and shadow has no run); an orc army by day and by night with one seed; a bane with the shipped elven rows (elves against orcs; the mechanism passed in run `20261129-131827` with a test rule); the chieftain pass and the rage; hold nerve; fear resist; home ground; a siege; a campaign battle; co-op.

## Architecture

### Design Challenge

- The engine passes characters, not agents, to the armour hook, and a deleted agent's index is reused. The
  profile cache is therefore keyed by the character object, by reference.
- The damage hooks run off the main thread for every blow of a battle. They may not allocate, log or
  resolve a service.
- `Mission.GetAgentTroopClass_Override` receives only the side and the character, so it cannot tell the
  player's team from an allied AI team. The formation slot is decided in the spawn model.
- The engine's reinforcement helper counts troops in an array of four indexed by troop class
  (`MissionReinforcementsHelper.cs:54,76`), so a class of 4 to 7 would index past it. The spawn models run
  the engine's method with routing switched off and write the routed formation afterwards.
- `SandboxBattleSpawnModel` applies the player's saved layout to every side. The spawn models restore an
  AI team's doctrine route after the engine answers.

### Solution Approach

One feature module, `TroopRolesModule`. A resolver merges the rows into an immutable profile per
character, a cache holds it for the mission, and static hooks read it from the existing damage, morale
and stamina paths. Other features never reference Troop Roles: Stamina and the Culture Doctrine expose a
static hook each, which the module sets.

Four GameModels are added by hand in `Main/SubModule.cs`, because a model that derives from a SandBox type
cannot be declared in a feature module (the test process has no SandBox.dll).

### Component Diagram

```
troop_roles.json + troop_roles_generated.json
        |
  TroopRolesConfigProvider (load, validate)
        |
  TroopRoleResolver -> TroopRoleProfile (weight, function, traits)
        |
  TroopRoleRuntime (cache by character, gate, telemetry)
     /        |            \                 \
TroopRoleHooks   TroopRolesMissionLogic   SpawnAssignmentHooks   TroopRoleDescriber
(damage, armour,  (gate, aura pulse,       (the two spawn         (encyclopedia text)
 stamina, nerve,   generals, check lines)   models)
 boosts)
```

## Configuration

### Config File: `Main/_Module/ModuleData/troop_roles/troop_roles.json`

Hand-kept. A key that starts with `_` is a note.

| Field | Description |
|---|---|
| `classifier` | `armourByTier` (the usual armour total for tiers 0 to 10), `lightBelow`, `heavyFrom`: read by the tool only. The `mountRoles` rows whose function is `machinery` or `charioteer` are read by the game too: they name the war machine mount items (#1670 review L5-1). The rows whose function is `beast_rider` (#1671) are read by the tool only |
| `weights`, `functions` | One trait row for each weight and each function, `support` included (#1652 slice 7); 26 function rows since #1671 slice 2 (24 functions and the two hero rows), the nine new rows of #1671 and `charioteer` among them |
| `specialtyTiers` | The factor of each tier, `uncommon` (1.15), `rare` (1.3) and `legendary` (1.5), a number from 1 to 3 (#1670, #1671; "Culture specialties (#1670)"). The key `specialist` is refused |
| `assassins` | The assassin mark (#1670 slice 2): `traits`, the trait row added to each listed troop, `rangedTraits`, the missile part added only to a listed troop whose function shoots, and `troops`, the list of troop ids ("The assassin mark (#1670 slice 2)") |
| `cultures` | `scale`, and `functions` and `weights` multipliers, for the strength values of that culture's troops. An optional `specialties` member (#1670): a function name, a weight name or `assassin` to a tier, whose factor replaces the culture's own multiplier for that role (for `assassin`, the factor of the mark's rows); a row names a role in one of the two, never both. The strength values are `damagePercent`, `knockdownChance`, `mountedPercent`, `beastPercent`, race percents, `chance`, `share`, `moralePerSecond`, the might and resist percents, an aura's value, growth and cap, setSpear's percent and `rearChance`, reach's penetration and `nonTipPercent`, marksman's `reloadPercent`, `accuracyPercent` and `rangePercent`, `ramCharge`'s `damagePercent`, `shieldBreak`'s `damagePercent`, the poison rate, and the step and cap of `bleed`, `sunder`, `suppress` and `demoralize` and the chance of `stun` (#1690) (`TraitMerge.cs`). Speeds, radius, ceiling, `weakTo`, `mountWeakness` (where two rows name it the larger stands), poison seconds and the seconds of an effect are not scaled. A stamina value above 1 is scaled by the factor and a value of 1 or below is not (`TraitMerge.StaminaScaled`, #1671 slice 2). An optional `sway` block (#1652 slices 5 and 6): morale by the casualties, the numbers and the leader's fall ("Morale sway and Slay the Chieftain (#1652)"). An optional `bannerAura` list (#1652 slice 7): the aura rows a bearer of that culture's banner gives ("The support role and auras (#1652)") |
| `races` | A trait row for a race. For a race in `classifier.racesWithoutRole` (none today: the trolls are beasts) it is all its troops have; for any other race it adds to the role's traits, and it reaches the lords and a player hero of that race too |
| `conditions` | Thresholds for the static battle conditions: `dayFrom`, `nightFrom`, `rainFrom`, `snowFrom`, `fogFrom` |
| `grounds` | `scenes`: a scene-name start to a ground (plain, steppe, desert, forest, snow, swamp, mountain) |
| `conditional` (on a weight, function, culture or race row) | A list of `{ when, functions?, traits }` entries: traits that count only while `when` holds |
| `overrides` | Per troop: `weight`, `function`, or whole traits under `traits`. A `function` that is one of the eight hand-assigned roles must pass its kit rule ("Four tiers, nine functions, role codes and the kingdom screen (#1671)") |
| `playerFormations` | `enabled`, and a `field` and a `siege` table from function to formation name |
| `board` | `winningMargin`: the gap in removed share from which a side is winning, a fraction above 0 and up to 1, default 0.1 (#1652). `driftCeiling`: the top of the morale drift, a number from 50 to 100, default 100 (#1652 slice 7) |
| `banes` | A list of rules: a weapon (by item id, or by item culture and weapon class) deals the listed races a percent more damage; fields `items`, `itemCultures`, `weaponClasses`, `wielderCultures`, `races` (#1652 slice 8, "Bane weapons and poisoned missiles") |

### Config File: `Main/_Module/ModuleData/troop_roles/troop_roles_generated.json`

Written by `python tools/troop_roles.py --apply`. Never edit it. `python tools/troop_roles.py --check`
and the tool's tests fail when a kit and this file disagree. The command prints the number of troops with
a role.

### Current Values

The numbers are start values, chosen before any game run.

| Row | Values |
|---|---|
| light | stamina pool 1.15, recovery 1.25 (1.1 before #1671 slice 2) |
| medium | stamina pool 1.0, recovery 1.05; knockdown resist 10%, stagger resist 8% (no row before #1671 slice 2) |
| heavy | stamina pool 0.9, recovery 0.9; missile ward 10%; knockdown resist 20%, stagger resist 15% |
| line | missile ward 15% |
| shock | dents armour 5% a hit to 25% for 8 s, and a 5% stun with a mace (#1690); shield break +40% (#1675); charge +25% damage and 15% knockdown between 2 and 4.5 m/s (3 to 6 gave no knockdown in 191 rolls in run `20261128-233329`: a soldier on foot does not reach 6 m/s) |
| berserker | charge +40% and 30% knockdown between 2 and 4.5 m/s; armour piercing 25%; stamina pool 1.2; shield break +40% (#1675); bleed 1 health a second a hit to 5 for 6 s (#1690) |
| spear | +30% against riders, mounts and beasts (one bonus: a mumak that is a mount and a beast takes 30%, not 60%); bleed 0.5 health a second a hit to 1 for 6 s, and a rider's mount 30% slower a hit to 45% for 5 s (#1690), the pike's row too |
| crossbowman | armour piercing 10% |
| bowman | armour piercing 5%; reloads 8% faster (the maintainer, 2026-11-30: less piercing than a crossbow, a slightly faster reload) |
| horse archer | stamina pool 1.15, recovery 1.1; reloads 10% faster (the maintainer, 2026-11-30: no accuracy bonus) |
| melee cavalry | +10% melee damage; 30% harder to unhorse |
| extra heavy (weight) | knockdown resist 100%, stagger resist 30%; no stamina row |
| colossal (weight) | knockdown resist 100%, stagger resist 50%; no stamina row |
| beast (the trolls and the hidden-rider creatures since #1671) | knock-back resist 50%, fear resist 50% |
| war beast troops (override on the four mumak and war elephant troops, which are beast riders since #1671) | charge +30% damage between 2 and 4.5 m/s, no knockdown roll: the trample and the rider's weapon |
| shock cavalry | charge +30% between 5 and 10 m/s; the `heavy` variant (#1691, a heavy rider) adds dismount resist 30% |
| beast rider (#1671) | charge +30% between 5 and 10 m/s, no knockdown roll; fear resist 50% (no knock-back or dismount resist) |
| outrider, dual wielder (#1671) | stamina pool 1.1, recovery 1.1 |
| skirmisher, mounted skirmisher (#1671, #1681) | stamina pool 1.1, recovery 1.1; missile might +10% (the thrown weapons are their only missiles); a hit takes 30% of a rider's mount's speed for 4 s (#1690) |
| pike (#1671) | the spear row with set spear +50% and rear chance 0.45 |
| shieldbearer (#1671, #1691) | missile ward 40%; knockdown resist 30%; 25% less missile damage in the order Shield Wall (#1690 slice 4). The `elite` variant (tier 7 and up) adds missile ward 10%, rally 1.5 morale a second within 8 m to a ceiling of 70, knock-back resist 30% and fear resist 25%. The `spear` variant (a polearm as the main weapon) adds +30% against riders, mounts and beasts, set spear +40% with a 35% chance to rear the mount, and reach (knock-back penetration 0.08, 100% off the tip) |
| hybrid archer (#1671, #1681) | armour piercing 8%; reloads 4% faster; melee might +5% |
| longbowman (#1671, #1680) | armour piercing 5%; reloads 8% faster; range 8% (the AI's missile range, with a ranged weapon in hand, up to the bow's speed limit; 10.4 for a rare and 12 for a legendary marksman) |
| charioteer (#1670 slice 3 as `machinery`, #1671 slice 2) | charge +30% between 5 and 10 m/s for the crewman's weapon; ram +100% on the horse charge; mount weakness +200% from missiles, never scaled; missile might +5% (#1681: thrown damage from the chariot) |
| machinery (#1671 slice 2) | the charioteer row without its missile might (mount weakness +200% from missiles, never scaled) |
| commander, captain | rally 2.0 within 12 m to 80; rally 1.0 within 8 m to 70 |
| specialtyTiers (#1670, #1671) | uncommon x1.15, rare x1.3, legendary x1.5; each culture's specialties are in the table under "Culture specialties (#1670)" and in the culture table below |
| assassins (#1670 slice 2) | might +15% melee and missile, armour piercing 0.15, reload 10% faster, times the tier factor of the troop's culture for `assassin` (one when it names none); 84 troops, 33 of them shooters ("The assassin mark (#1670 slice 2)") |
| cave_troll, hill_troll | +50% damage taken from polearm thrusts |
| heavy (#1652) | knockdown resist 20%, stagger resist 15% |
| berserker (#1652) | stagger resist 30%, fear resist 50% |
| spear (#1652) | set spear: +40% against a charging rider or mount and a 35% chance to rear the mount; reach: knock-back penetration 0.08, a thrust that misses the tip does twice the engine's reduced damage (`nonTipPercent` 100: the engine's 0.15 becomes about 0.30, not full damage) |
| orc, goblin, pale_uruk (race) | by day -10% melee and missile damage, by night +10% melee; missiles poison for 1.5 health a second for 8 seconds |
| orc, goblin, pale_uruk, uruk, uruk_hai, dg_uruk (race), and the two troops of the race `berserker` by overrides (#1690) | demoralize 1 morale a second a melee hit to 4 for 6 s |
| bowman, longbowman, crossbowman, horse archer, hybrid archer, and the four warg archers by overrides (#1690) | suppressing fire 1.5 morale a second a missile to 4.5 for 6 s |
| cave_troll, hill_troll (race) | by day -10% melee and missile damage, by night +10% melee |
| gundabad, gundabad_raiders, goblin, mistymountainorcs, feral_orcs, mordor, dolguldur (sway) | a death costs half the morale, a kill gives 1.2 times, numbers 1.5, winning 1.0, 35 morale lost when the general falls |
| vlandia (sway) | numbers 0.3, winning 0.5; when the general falls, +15% melee damage for 30 seconds |
| gundabad, gundabad_raiders | banner aura: +5% charge damage within 10 m, +3 a minute to 20, in steps of 30 seconds; on snow or mountain +8% melee and missile damage; shieldbearers and berserkers outnumbered 2 to 1 take 15% less cut, pierce and blunt damage and do not rout |
| rivendell, lindon, lothlorien, mirkwood | in forest +8% melee and missile damage |
| erebor, eredluin | on mountain 10% less cut, pierce and blunt damage taken |
| vlandia cavalry functions | on plain or steppe +10% melee damage |
| banes | elven arrows shot by a troop of an elven culture, and 13 elven blades in any hand: +15% against orc, goblin, pale_uruk, uruk, uruk_hai, dg_uruk and berserker |
| spear, braced | in a square: 10% less pierce damage taken |

**Why the beast rows have these numbers** (analysis and two review waves of 2026-11-30, from the code and the data; no game run):

Since #1671 the war beast troops are beast riders, not beasts, and the beast row (knock-back and fear 50) is the trolls' and the three brood husks' alone; "Beast and beast rider" in "Four tiers, nine functions, role codes and the kingdom screen (#1671)" gives the new rows. The rest of this list was written for the beast function and holds for the troll and for the war beast troop's charge, except the knock-back resistance, which a war beast troop lost.

- **Where the charge is.** On the four war beast troops (`harad_elephant_rider`, `harad_mumakil_rider` and their Fords of War twins), as a trait override on each, and not on the beast function. A troll has none (the maintainer, 2026-11-30): Troll Strikes replaces the damage of a troll's swing with its own fixed roll in `ApplyDamageScaling`, after the trait (`TrollStrikeService.StrikeDamage`, 50 to 70), a knockdown roll on a troll would answer before Troll Strikes' own rule in `DecideAgentKnockedDownByBlow`, and a troll already has its behaviour tree attacks. On the function row the charge would also put a false line on every troll's page and give trolls 30 percent the day Troll Strikes is switched off.
- **What the charge acts on.** The trample: `ElephantLikeAttackTaskBase.Execute` asks `TroopRoleHooks.TrampleCharge` once a trample and multiplies the damage of each victim that did not block with a shield (50 to 100 for each victim, so up to 65 to 130). The hook answers for a beast rider whose weight is extra heavy or colossal and who has a charge, and for no other rider, so the war ram, the elks and the moose trample as before, and so does a beast rider on a smaller mount who holds a charge for his own weapon (until #1671 the gate was any beast troop with a charge); a hero or the player on a war beast is a commander or a captain and gets none. And the weapon of the beast's rider, through the damage model. A trample that grew counts once in `calls=` and `charge=` of the damage line, at the start of the trample, so one that then reaches nobody or only shields still counts.
- **What it does not act on.** The tusk swing, outside a Fords of War match. A banner's charge aura is for weapon blows and is not added to the trample.
- **In a Fords of War match** every creature attack goes through the damage model (`FordsScriptedBlows`), where the rider's charge already acts on the trample and on the tusk swing. The hook answers 1 there, so the trample takes the charge once in every mode. Two rules differ in a Fords match, because the model sees the blow and not the task: a victim that blocked with a shield takes the charge too (on damage the block already cut to a quarter), and a banner's charge aura is added.
- **The speeds are the shock function's, not shock cavalry's.** The seat-hold tables of [mumakil.md](mumakil.md) (2026-11-19) show a mumak at up to 5 and up to 6.5 m/s, so as shock cavalry (5 to 10 m/s) its troop got little of that charge. Between 2 and 4.5 m/s every war beast reaches the whole percent at its own run.
- **No knockdown roll.** The trample floors its victims itself, and the riders had no roll as shock cavalry.
- **No stamina row on the two weights.** Stamina multiplies the race row by the role row and holds the result between 0.7 and 1.6 (`StaminaService.Profile`). The troll races have their own row in `configs/stamina.json` (pool 1.5, recovery 0.7), so the first extra heavy row (0.85) cut a troll's pool to 1.275, which nobody chose; its recovery stayed at the floor of 0.7. For a war beast the row acted on the rider, a man who sits.
- **Knockdown resist 100.** The knockdown roll of a role charge is multiplied by one less the victim's percent over a hundred (`TroopRoleService.KnockdownShare`). At 40 a Gundabad berserker (chance 0.3, culture 1.3) floored a troll with 23 percent of his blows at full speed; at 100 no running man floors one. The engine's own rule floors a man when the damage is at least his full health times his resistance less the blow's penetration (`MissionCombatMechanicsHelper.DecideCombatEffect`), and 100 doubles the resistance it reads; the weight rule of a horse charge (`ChargeKnockdownService`) reads the same resistance. The engine counts a troll as human (`IsHumanoid="true"` on both troll monsters in the Armory's `monsters.xml`), so its resistance is a finite number and the percent acts. A creature attack that asks for a knockdown itself (the war ram's head-butt) sets the flag with no resistance read (`CustomAttacksUtils.ComposeBlowFlags`).
- **No dismount resist.** TAOM never lets a blow unseat the rider of a creature mount: `Patch48_SpiderHitDismountGuard` takes the dismount flag off every blow on him. A percent on the beast row did nothing for him and put "Resists being unhorsed" on a troll's page.
- **The Gundabad banner.** Its charge aura reaches allies that have a charge. The Gundabad mountain troll has none, so the aura does nothing for it; it did nothing real while the troll had the charge either, because Troll Strikes replaced that damage.
- **Not known:** how often a rider's weapon reaches a man from the back of a mumak, and the speed of a war beast at the moment its trample lands (the hook reads the rider's forward speed of the last tick).

**Every culture (2026-11-29, on the maintainer's word; start values, none tuned in a game).** The rows above for the orc cultures, the elves, the dwarves and Rohan are older; this table is the current state.

| Culture id | Morale (sway) | Other rows |
|---|---|---|
| `gundabad` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | specialties line, shock, shieldbearer, berserker, beast_rider, beast, medium U, heavy, assassin; banner aura charge +5% within 10 m, +3 a minute to 20; ground snow or mountain: might melee +8% missile +8%; outnumbered 2 to 1 (shieldbearer, berserker): 15% less damage taken, no rout; ground steppe: might melee +4% missile +4% |
| `gundabad_raiders` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | specialties line, shock, shieldbearer, berserker, beast_rider, beast, medium U, heavy, assassin; banner aura charge +5% within 10 m, +3 a minute to 20; ground snow or mountain: might melee +8% missile +8%; outnumbered 2 to 1 (shieldbearer, berserker): 15% less damage taken, no rout; ground steppe: might melee +4% missile +4% |
| `goblin` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | specialties line, shock, bowman, beast_rider U, light; ground mountain: might melee +6% missile +6% |
| `bluecraig` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | ground mountain: might melee +6% missile +6% |
| `mistymountainorcs` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | ground mountain: might melee +6% missile +6% |
| `feral_orcs` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | none |
| `mordor` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | specialties line U, shock, spear, shieldbearer U, bowman, crossbowman U, beast_rider, beast L, heavy L, assassin L; ground desert or swamp: might melee +6% missile +6% |
| `dolguldur` | death 0.5, kill 1.2, numbers 1.5, winning 1, general lost 35 | specialties line, shieldbearer, bowman, beast_rider, medium U, heavy L, assassin L; ground forest: might melee +6% missile +6% |
| `isengard` | death 0.8, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties line U, shock, spear, pike L, berserker L, crossbowman, beast_rider, light U, medium U, heavy L, assassin U; shieldWall (line, spear, pike, shieldbearer): 8% less damage taken |
| `rivendell` | death 1.3, kill 1, numbers 0.3, winning 0.5, general lost 25 | specialties line L, shock, shieldbearer L, bowman, shock_cavalry, melee_cavalry, outrider, horse_archer, heavy L; ground forest: might melee +8% missile +8%; night (bowman, longbowman, hybrid_archer): might missile +5% |
| `lindon` | death 1.3, kill 1, numbers 0.3, winning 0.5, general lost 25 | specialties line, shock, spear, shieldbearer, medium, heavy L; ground forest: might melee +8% missile +8%; night (bowman, longbowman, hybrid_archer): might missile +5% |
| `lothlorien` | death 1.3, kill 1, numbers 0.3, winning 0.5, general lost 25 | specialties line, shock, spear, bowman, longbowman, hybrid_archer L, shock_cavalry U, horse_archer, light U, medium, heavy L; ground forest: might melee +10% missile +10%; night (bowman, longbowman, hybrid_archer): might missile +5% |
| `mirkwood` | death 1.3, kill 1, numbers 0.3, winning 0.5, general lost 25 | specialties line U, shock U, spear U, shieldbearer, bowman L, longbowman L, medium L, heavy U, assassin; ground forest: might melee +10% missile +10%; night (bowman, longbowman, hybrid_archer): might missile +5% |
| `mirkwood_stalkers` | death 1.3, kill 1, numbers 0.3, winning 0.5, general lost 25 | specialties line U, shock U, spear U, shieldbearer, bowman L, longbowman L, medium L, heavy U, assassin; ground forest: might melee +10% missile +10%; night (bowman, longbowman, hybrid_archer): might missile +5% |
| `erebor` | death 0.6, kill 1, numbers 0.3, winning 0.5, general lost 15 | specialties line, shock U, spear, shieldbearer, crossbowman U, beast_rider, charioteer L, medium U, heavy L, assassin U; ground mountain or snow: 10% less damage taken; ground steppe: 5% less damage taken; outnumbered 1.5 to 1 (line, spear, pike, shieldbearer): 10% less damage taken, no rout |
| `eredluin` | death 0.6, kill 1, numbers 0.3, winning 0.5, general lost 15 | specialties line, shock U, spear, shieldbearer L, hybrid_archer U, heavy L; ground mountain or snow: 10% less damage taken; ground steppe: 5% less damage taken; outnumbered 1.5 to 1 (line, spear, pike, shieldbearer): 10% less damage taken, no rout |
| `erebor_warriors` | death 0.6, kill 1, numbers 0.3, winning 0.5, general lost 15 | specialties line, shock U, spear, shieldbearer, crossbowman U, beast_rider, charioteer L, medium U, heavy L, assassin U; ground mountain or snow: 10% less damage taken; ground steppe: 5% less damage taken; outnumbered 1.5 to 1 (line, spear, pike, shieldbearer): 10% less damage taken, no rout |
| `gondor` | death 0.8, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties shock, spear U, shieldbearer U, longbowman, crossbowman U, hybrid_archer L, melee_cavalry, shock_cavalry L, outrider U, medium U, heavy, assassin L; siege: 8% less damage taken; shieldWall (line, spear, pike, shieldbearer): 8% less damage taken |
| `arthedain` | death 0.8, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties shock U, spear U, bowman, hybrid_archer L, shock_cavalry U, medium U, heavy; ground forest (bowman, longbowman, hybrid_archer): might missile +6%; outnumbered 1.5 to 1: might melee +8% |
| `cardolan` | death 0.9, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties shock, pike U, melee_cavalry, medium U, heavy U; ground plain (shock_cavalry, melee_cavalry): might melee +6%; outnumbered 1.5 to 1: might melee +6% |
| `rhudaur` | death 1.2, kill 1.2, numbers 1, winning 0.8, general lost 30 | functions shock x1.15; ground mountain or forest: might melee +6% |
| `umbar` | death 1, kill 1.2, numbers 0.8, winning 1, general lost 25 | specialties line, shock L, bowman U, crossbowman U, heavy U; winning: might melee +6% |
| `vlandia` | death 1, kill 1, numbers 0.3, winning 0.5, rage +15% melee for 30 s | specialties spear U, shock_cavalry L, melee_cavalry L, outrider, horse_archer; banner aura charge +5% within 10 m, +3 a minute to 20; ground plain or steppe (melee_cavalry, shock_cavalry, horse_archer, outrider, mounted_skirmisher): might melee +10% |
| `sturgia` | death 0.9, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties shock U, spear, pike L, shieldbearer U, bowman, longbowman L, crossbowman, shock_cavalry, melee_cavalry, outrider U, light U, medium U; ground plain or snow (bowman, crossbowman, longbowman, hybrid_archer): might missile +8%; siege (bowman, crossbowman, longbowman, hybrid_archer): might missile +6% |
| `southrhovanion` | death 0.9, kill 1.1, numbers 0.5, winning 0.5, general lost 20 | ground plain or steppe (shock_cavalry, horse_archer, outrider, mounted_skirmisher): might melee +8% |
| `dorwinion` | death 1.1, kill 1, numbers 0.8, winning 0.5, general lost 20 | specialties shock_cavalry U; ground plain: might melee +5% missile +5% |
| `anduinvale` | death 0.8, kill 1.2, numbers 0.3, winning 0.5, rage +15% melee for 30 s | specialties shock, beast L, light U, medium U, heavy; ground forest or mountain: might melee +8% |
| `angaladh` | death 0.9, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties line U, shock, spear U, shieldbearer, bowman, light, medium U; ground forest: might melee +8% missile +8% |
| `khuzait` | death 0.9, kill 1.1, numbers 0.8, winning 0.8, general lost 25 | specialties line U, spear U, pike U, shieldbearer U, shock_cavalry L, melee_cavalry, outrider U, horse_archer, charioteer L, medium U, heavy; ground steppe or plain (melee_cavalry, shock_cavalry, horse_archer, charioteer, outrider, mounted_skirmisher): might melee +8% missile +8% |
| `aserai` | death 1, kill 1.2, numbers 0.8, winning 0.8, general lost 30 | specialties line U, shock U, bowman L, shock_cavalry, beast_rider L, light U, medium, assassin L; ground desert: might melee +8% missile +8% |
| `shaghana` | death 1, kill 1.1, numbers 0.8, winning 0.8, general lost 25 | specialties shock U, bowman, shock_cavalry U, heavy U; ground desert or steppe: might melee +6% missile +6% |
| `empire` | death 1.2, kill 1.3, numbers 1.2, winning 1, general lost 30 | specialties shock, berserker, light L, medium U, heavy U; ground mountain or forest: might melee +8% |
| `battania` | death 0.9, kill 1.1, numbers 0.8, winning 0.8, general lost 25 | functions shock_cavalry x1.1; ground steppe or plain: might melee +6% missile +6% |
| `abanissa` | death 1, kill 1.2, numbers 0.8, winning 0.8, general lost 30 | ground desert: might melee +8% missile +8% |
| `dunland_raiders` | death 1.2, kill 1.3, numbers 1.2, winning 1, general lost 30 | specialties shock, berserker, light L, medium U, heavy U; ground mountain or forest: might melee +8% |
| `gondor_soldiers` | death 0.8, kill 1, numbers 0.5, winning 0.5, general lost 20 | specialties shock, spear U, shieldbearer U, longbowman, crossbowman U, hybrid_archer L, melee_cavalry, shock_cavalry L, outrider U, medium U, heavy, assassin L; siege: 8% less damage taken; shieldWall (line, spear, pike, shieldbearer): 8% less damage taken |
| `harad_raiders` | death 1, kill 1.2, numbers 0.8, winning 0.8, general lost 30 | specialties line U, shock U, bowman L, shock_cavalry, beast_rider L, light U, medium, assassin L; ground desert: might melee +8% missile +8% |
| `rhun_raiders` | death 0.9, kill 1.1, numbers 0.8, winning 0.8, general lost 25 | specialties line U, spear U, pike U, shieldbearer U, shock_cavalry L, melee_cavalry, outrider U, horse_archer, charioteer L, medium U, heavy; ground steppe or plain (melee_cavalry, shock_cavalry, horse_archer, charioteer, outrider, mounted_skirmisher): might melee +8% missile +8% |
| `umbar_corsairs` | death 1, kill 1.2, numbers 0.8, winning 1, general lost 25 | specialties line, shock L, bowman U, crossbowman U, heavy U; winning: might melee +6% |

In the sway column, death and kill multiply what a death costs the dying soldier's side and what a kill gives the killer's; numbers and winning are the weights of the slow drift; general lost is the morale each soldier loses when the general falls. The six vanilla ids are Rohan (`vlandia`), Dale (`sturgia`), the Easterlings (`khuzait`), the Haradrim (`aserai`), the Dunlendings (`empire`) and Khand (`battania`). A bandit culture carries its parent people's row (`--check` fails when it does not). The table is written from the data file (`python` over `troop_roles.json`, 2026-11-29; the specialties column redone on 2026-12-01 after the maintainer's worksheet: L is legendary, U uncommon and every other specialty rare); the file wins where they differ.

**Overrides.** 367 rows since #1691 (371 after the worksheet of 2026-12-01, 60 before): 131 name a weight only, 8 only traits, 1 a weight and a trait, and the other 227 name a function: 70 shieldbearer, 33 melee_cavalry, 26 shock, 24 pike, 24 longbowman, 14 hybrid_archer, 11 outrider, 7 berserker, 6 line, 5 mounted_skirmisher, 4 beast, 2 spear, 1 skirmisher. Count them with `python -c "import json,collections;d=json.load(open('Main/_Module/ModuleData/troop_roles/troop_roles.json',encoding='utf-8'))['overrides'];print(collections.Counter(r.get('function') for r in d.values()))"`; `None` is the 140 rows that name no function. The guards by kingdom are under "Guard and line review (#1670 slice 5)" for the 40 of slice 5. A troop named a berserker is one, at any level. A shieldbearer is a foot troop with a shield in every battle set, whatever his main weapon, so the change costs him no trait and his missile ward can work; a troop whose role a race or a mount fixes is never made one. The 47 rows that said `guard` say `shieldbearer` since #1691; the 9 cataphract rows are gone (4 deleted, 5 keep `"weight": "heavy"`). A thrown weapon in his kit does not bar him, and neither does a bow or a crossbow in some of his battle sets; a launcher in every battle set does, as for a pike or an outrider (`NON_SHOOTING_ROLES`). The guard had no such rule (the maintainer's choice of 2026-12-01, #1673); no troop needs it now. Today none of the 70 shieldbearers carries a bow or a crossbow and five carry a thrown weapon beside the shield. A role belongs to the troop: a promoted soldier takes the role of his new troop, whatever his old one was (the maintainer, 2026-11-29).

**Poison and the sun (the maintainer, 2026-11-29).** The race rows reach every soldier of the race: troops, lords and a player hero. That is intended.

### MCM: `Battle Balance / Troop Roles`

| Setting | Default | Effect |
|---|---|---|
| Enable Troop Roles | on | The traits, the rally aura, the stamina multipliers, the encyclopedia line and tier row, the kingdom page's specialist roles, the role codes on the troop tree and the Troops section of the kingdom selection screen (#1671) |
| Role Formations For Your Troops | on | The player's formations by role and the Order of Battle change; needs the first switch |
| AI Spearmen Stand Against A Charge | on | AI formations with enough spearmen stop and form a square while enemy cavalry rides at them; read once a battle; needs the first switch |
| Enable Role Effects | on | The bleed of Berserkers and the slight one of spearmen and pikemen, the slowed mounts of the riders that spearmen, pikemen and skirmishers hit, the dented armour and the stun of Shock Infantry, the drain on morale of archers and orcs, the innate of each career, and their lines on the troop page and the career screen (#1690, [role-effects.md](role-effects.md)); read when a battle starts; needs the first switch |

Morale by tier and the AI shock vanguard follow the Culture Doctrine's switches, not these, and `Enable Culture
Doctrine` is off by default. A player with default settings therefore gets the traits, the role formations and
the encyclopedia line, and gets neither morale by tier nor the vanguard until that switch is on.

## Key Files

| File | Purpose |
|------|---------|
| `tools/troop_roles.py` | Derives each troop's role from its kit; `--apply`, `--check`, `--report <troop file token>` |
| `Main/Features/TroopRoles/TroopRolesConfigProvider.cs` | Loads and validates the two data files |
| `Main/Features/TroopRoles/TroopRoleResolver.cs` | Merges the rows into a profile; `SpecialtiesOf` gives a culture's specialties |
| `Main/Features/TroopRoles/SpecialtyConfigReader.cs`, `Domain/TroopRoleTier.cs` | Culture specialties (#1670): the reader of `specialtyTiers` and of a culture's `specialties` member, and the tier |
| `Main/Features/TroopRoles/AssassinConfigReader.cs` | The assassin mark (#1670 slice 2): the reader of the `assassins` block, its `traits` and `rangedTraits` rows and its list |
| `Main/Features/TroopRoles/WarMachineMountReader.cs` | The war machine mounts (#1670 review L5-1): the `classifier.mountRoles` item ids whose function is `machinery` or `charioteer` |
| `Main/Features/TroopRoles/TroopRoleService.cs` | The arithmetic of every trait |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs` | The static hooks the models call |
| `Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs` | The gate, the rally pulse, the generals and the check lines |
| `Main/Features/TroopRoles/RallyPulseScheduler.cs`, `AuraSourceBook.cs`, `Hooks/AuraPulse.cs` | The pulse's clock (one scheduler for the rally and the auras), the book of sources with its nomination queue, and the pulse's engine side (#1652 slice 7; `AuraPulse` replaces `RallyPulse`) |
| `Main/Features/TroopRoles/PlayerFormationService.cs`, `SpawnAssignmentRules.cs` | The formation decision |
| `Main/Features/TroopRoles/Models/` | The two spawn models and the two strike magnitude models |
| `Client/Features/TroopRoles/Hooks/Patch179_*.cs` | The three Order of Battle prefixes and `RoleScreenDecision`, their shared answer |
| `Client/Features/TroopRoles/UI/EncyclopediaTroopRoleMixin.cs`, `TroopRoleDescriber.cs` | The encyclopedia line, and the tier row under it (#1670) |
| `Client/Features/TroopRoles/UI/EncyclopediaKingdomSpecialtyMixin.cs`, `TroopRoleSpecialtyRowVM.cs`, `Main/Features/TroopRoles/TroopRoleSpecialtyLine.cs` | The kingdom page's "Specialist roles" (#1670): the mixin, its row, and the describer's row |
| `Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml`, `TAOMEncyclopediaFactionPage.xml` | The Role line and the tier row; the "Specialist roles" section in the description list |
| `Client/Features/TroopRoles/UI/EncyclopediaUnitRoleCodeMixin.cs`, `Main/_Module/GUI/PreFabs/Encyclopedia/EncyclopediaSubPages/EncyclopediaUnitTreeNodeItem.xml`, `Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml` (the page players see for a troop) | The role code, the assassin mark and their hover on a troop tree card (#1671) |
| `Main/Features/FactionUI/FactionScreen/FactionTroopRoles.cs`, `IFactionTroopRoles.cs`, `FactionTroopRoleRow.cs`, `Main/Features/FactionUI/UI/FactionScreen/TroopRoleItemVM.cs`, `Main/_Module/GUI/PreFabs/FactionUI/TAOMFactionScreen.xml` | The Troops section of the kingdom selection screen: the lookup, its seam, a row, the row view model and the prefab (#1671) |
| `Main/Features/TroopRoles/TroopRoleChecks.cs`, `TroopRoleTelemetry.cs` | The check lines and their counters |
| `Main/Adapters/TroopTier.cs` | The engine's troop tier from a character's level |
| `Main/Features/TroopRoles/RolesTrialRows.cs`, `RolesTrialRules.cs` | The command trial's roles steps: their rows, the roles battle's pass rule and its facts |
| `Main/Features/TroopRoles/ScreenTrialRules.cs`, `Client/Features/TroopRoles/Trial/CommandTrialScript.RolesScreen.cs` | The `roles_screen` step: its times, its pass rule and its facts, and the step's script |
| `Main/Features/SeatOfSeeing/Domain/SeatTrialRoster.cs` | The two armies of each roles step and their cultures |
| `Client/Features/TroopRoles/Trial/` | The step's handler and its host (the reads of the mission) |
| `Main/Features/TroopRoles/Domain/MissionConditions.cs`, `MissionConditionRules.cs`, `ConditionNames.cs`, `ConditionsConfig.cs` | The condition values, the pure decisions behind them (light, weather, ground), their names and their bands |
| `Main/Features/TroopRoles/Domain/ConditionalRow.cs` | A conditional entry and its `when` |
| `Main/Features/TroopRoles/ConditionalRowsReader.cs`, `ConditionsConfigReader.cs` | The loader's reading of a conditional entry and of the `conditions` and `grounds` blocks |
| `Main/Features/TroopRoles/Hooks/MissionConditionsReader.cs` | Reads the mission's conditions off the engine once, at the gate |
| `Main/Features/TroopRoles/Domain/TeamBattleMath.cs`, `TeamReading.cs` | The board's arithmetic (ratio, shares, winning, a team's strengths) and one row as a reader sees it |
| `Main/Features/TroopRoles/Hooks/TeamBattleBoard.cs`, `TeamBattleTicker.cs` | The board's store (any thread reads) and the 2 Hz ticker that fills it and notes a general's removal |
| `Main/Features/TroopRoles/Domain/DynamicCondition.cs`, `DynamicRule.cs` | The seven dynamic keys, their inputs and the pure test of a rule; a rule on a profile |
| `Main/Features/TroopRoles/DynamicParts.cs`, `BoardConfigReader.cs` | The loader's reading of the dynamic `when` keys and of the `board` block |
| `Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs`, `TaomCustomBattleMoraleModel.cs` | `CanPanicDueToMorale` asks `TroopRoleHooks.HoldsNerve` (Last Stand) |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.ShockResist.cs` | The hooks of the five resistances: knockdown, knock-back, dismount, stagger and the fear factor (#1652 slice 4) |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Machinery.cs` | `RamCharge`: the horse charge branch of the damage hook (#1670 slice 3); its summary lists the later steps of both damage models |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.ShieldBreak.cs` | `ShieldDamage`: the shield damage step of both damage models (#1675), and `IsMeleeUsage` |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Trample.cs` | `TrampleCharge`: the factor a war beast's trample takes from its rider's charge (#1649). The shared trample task (`ElephantLikeAttackTaskBase.Execute`) asks it once a trample; only a beast rider of extra heavy or colossal weight with a charge gets more than 1, and nobody in a Fords of War match |
| `Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs`, `Main/Features/CultureDoctrine/Models/TaomCustomBattleAgentStatCalculateModel.cs` | `GetKnockDownResistance`, `GetKnockBackResistance` and `GetDismountResistance` ask `TroopRoleHooks` after the race ability's step |
| `Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs`, `TaomCustomBattleDamageModel.cs` | `CalculateStaggerThresholdDamage` asks `TroopRoleHooks.StaggerThreshold` after the combat mechanics' step |
| `Main/Features/DreadAura/Hooks/DreadFearHooks.cs`, `DreadPulseRunner.cs` | The fear factor seam Dread Aura exposes, which this module sets, and the pulse that multiplies the drain by it |
| `Main/Features/TroopRoles/OutnumberedTrialRules.cs` | The outnumbered step's pass rule, times and facts |
| `Client/Features/TroopRoles/Trial/CommandTrialScript.RolesOutnumbered.cs` | The outnumbered step's handler |
| `Main/Features/TroopRoles/SpearsTrialRules.cs`, `Client/Features/TroopRoles/Trial/CommandTrialScript.RolesSpears.cs` | The roles_spears step's pass rule, times and facts, and its handler |
| `Main/Features/TroopRoles/Domain/SwayTrait.cs`, `SwayMath.cs`, `SwayWalker.cs` | A culture's sway row; the arithmetic of the per-death loss and gain, the drift, the shake and the rage window; the capped round-robin planner of the soldiers a frame visits (#1652 slices 5 and 6) |
| `Main/Features/TroopRoles/SwayConfigReader.cs` | The loader's reading and validation of a culture's `sway` block |
| `Main/Features/TroopRoles/Hooks/SwayRunner.cs` | The drift and the chieftain pass: the engine side, main thread, called every frame by `TeamBattleTicker` |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Sway.cs` | The per-death hook the two morale models call, and the rage a damage blow reads |
| `Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs`, `TaomCustomBattleMoraleModel.cs` | Also `CalculateMaxMoraleChangeDueToAgentIncapacitated`, one expression over `base` (#1652 slice 5) |
| `Main/Features/TroopRoles/Domain/AuraKind.cs`, `AuraRow.cs`, `AuraTrait.cs`, `AuraLimits.cs`, `AuraMath.cs`, `AuraValidator.cs`, `AuraBuilder.cs` | The aura kinds and their names, a row of the data, the built trait, the ranges, the growth arithmetic, the check of a list of rows and the builder that folds the rally in (#1652 slice 7) |
| `Main/Features/TroopRoles/Domain/AuraBoostTable.cs` | The timed boosts of the melee, charge and stamina auras: three lanes of 2048 slots keyed by agent index beside the agent object |
| `Main/Features/TroopRoles/AuraPulsePlan.cs` | The rows of one pulse, their grown strengths and the one radius of the query |
| `Main/Features/TroopRoles/Hooks/BannerBearerWatch.cs` | Listens to the engine's banner events and nominates the soldiers who may carry a standard |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Aura.cs` | The damage hook's read of the melee and charge boosts, and the stamina recovery hook |
| `Main/Features/Stamina/Hooks/StaminaHooks.cs`, `Hooks/StaminaTicker.cs`, `StaminaService.cs`, `Domain/StaminaAction.cs` | `RegenBoost`, the hook Troop Roles sets; the sample that carries it; the factor on the recovery rate (#1652 slice 7) |
| `Main/Features/TroopRoles/Domain/BaneRuleRow.cs`, `BaneBook.cs`, `BaneTable.cs`, `Main/Features/TroopRoles/BaneConfigReader.cs` | A rule of the `banes` block, the rules with their race names resolved (once per process), the cache of weapon items and the race mask the hot path asks, and the loader's reading of the block (#1652 slice 8) |
| `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Bane.cs` | The damage hook's read of the bane: the bool, the victim's race and mask, then the weapon item |
| `Main/Features/TroopRoles/Domain/PoisonTrait.cs`, `PoisonStore.cs` | The poison trait and its limits, the pure rules (`PoisonRules.Applies`, `ResistFactor`), the world the tick asks, and the store of 128 victims with its inbox (#1652 slice 9) |
| `Main/Features/TroopRoles/Hooks/TroopRoleHitLogic.cs`, `TroopRoleHooks.Poison.cs`, `PoisonRunner.cs` | The engine's hit callback, the hook that posts a poisoning hit, and the once-a-second health tick (main thread, called by `TeamBattleTicker`) |
| `Main/Features/TroopRoles/Domain/EffectTraits.cs`, `EffectStackTable.cs`, `PaidStacks.cs`, `SlowStacks.cs`, `RoleEffectStore.cs`, `Hooks/TroopRoleHooks.Effects.cs`, `Hooks/RoleEffectRunner.cs` | The role effects of #1690: [role-effects.md](role-effects.md) has their own table |
| `Main/Features/TroopRoles/Domain/SpearTrait.cs`, `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Spear.cs` | The set spear and reach traits with their limits and the pure rules (`SpearRules`); the three seams the damage models ask: the rear, the knock-back permission and the knock-back penetration (#1652 slice 10) |
| `Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs`, `TaomCustomBattleDamageModel.cs` | Also `DecideMountRearedByBlow`, `CanWeaponKnockback` and `GetKnockBackPenetration`, each the engine's own answer plus one call (#1652 slice 10) |
| `Main/Features/TroopRoles/BraceProbeTrialRules.cs`, `BraceProbeInputRules.cs` | The brace probe's pass rule, times and facts; the bit arithmetic of its AI input and the retry rule (#1652 slice 10) |
| `Client/Features/TroopRoles/Trial/BraceProbeLogic.cs`, `BraceProbeInputComponent.cs`, `CommandTrialHost.Brace.cs`, `CommandTrialScript.Brace.cs` | The probe soldiers, their claims and blow count; the component that runs on the AI thread; the host and the step's handler |
| `tools/ingame_checks/1649.toml`, `tools/ingame_checks/1670.toml` | The check manifests; the `[[human]]` items of #1670 and #1671 are in the second (no #1671 manifest: no new log line proves anything of it) |

## Dependencies

- `IRaceManager` (Adapters): race names to race ids.
- `StaminaHooks.RoleMultipliers` (Stamina) and `FormationRoutingHooks.FunctionOf` (Culture Doctrine): the
  two hooks this feature sets.
- `DreadAgentGate` (Dread Aura): which agents an aura may change.
- `DreadFearHooks.FearFactorOf` (Dread Aura): the fear factor of a dread target, a third hook this feature sets (#1652 slice 4).
- `DreadAgentGate.CanAffect` (Dread Aura) is also the gate of the sway's morale writes (#1652 slices 5 and 6) and of the aura pulse's morale rows (#1652 slice 7).
- `StaminaHooks.RegenBoost` (Stamina): the fourth hook this feature sets, for the stamina recovery aura (#1652 slice 7).
- `DreadAgentGate.CanAffect` (Dread Aura) is also the gate of the poison tick (#1652 slice 9), with `AgentSlotIdentity.IsCurrentOccupant` (Advanced Combat) and `CustomAttacksUtils.IsRegisteringSyntheticBlow` for the hit hook.
- `BannerBearerLogic` and `Mission.OnItemPickUp` (the engine): the events the bearer watch listens to; [banner-bearers.md](banner-bearers.md) says how TAOM raises the standards.

## Tests

- `TAOM.Tests/Features/TroopRoles/`: the resolver, the service, the cache, the hooks, the rally schedule,
  the formation rules, the check lines, the describer, the shipped data and the wiring pins. Run them with
  `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter "FullyQualifiedName~TroopRoles"`.
- Slice 3 (#1652): `TeamBattleMathTests`, `TeamBattleBoardTests`, `DynamicConditionTests`, `DynamicWhenConfigTests`, `DynamicRuleResolverTests`, `DynamicServiceTests`, `DynamicHooksTests`,
  `DynamicTelemetryTests`, `TroopRoleDescriberNerveTests`, `FogDefaultTests` and the source pins of `TeamBattleWiringTests`.
- Slice 4 (#1652): `ShockResistTraitTests`, `ShockResistServiceTests`, `ShockResistHooksTests`, `ShockResistWiringTests`, `TroopRoleDescriberShockResistTests`, the resist-row tests of `TraitSetCompletenessTests` (one field at a time), `DreadFearHooksTests` in the Dread Aura folder, and for the outnumbered step `RolesOutnumberedRulesTests` and `CommandTrialOutnumberedStepsTests`.
- Slices 5 and 6 (#1652): `SwayConfigTests`, `SwayMathTests`, `SwayWalkerTests`, `SwayResolverTests`, `SwayDamageServiceTests`, `TeamBattleBoardSwayTests`, `SwayHooksTests`, `SwayChecksTests` (the line and the counters) and the source pins of `SwayWiringTests`.
- Slice 7 (#1652): `AuraMathTests`, `AuraTraitTests`, `AuraConfigTests`, `AuraResolverTests`, `SupportFunctionTests`, `AuraBoostTableTests`, `AuraPulsePlanTests`, `AuraSourceBookTests`, `AuraDamageServiceTests`, `AuraChecksTests`, `TroopRoleDescriberAuraTests`, `TroopRoleRuntimeBoostTests`, `DriftCeilingConfigTests` and the source pins of `AuraWiringTests`; `TAOM.Tests/Features/Stamina/StaminaRegenBoostTests.cs`.
- Slices 8 and 9 (#1652): `BaneConfigTests`, `BaneTableTests`, `BaneDamageServiceTests`, `PoisonTraitTests`, `PoisonStoreTests`, `PoisonRulesTests`, `PoisonChecksTests`, `TroopRoleDescriberPoisonTests` and the source pins and runtime tests of `BanePoisonWiringTests`; the poison fields in `TraitSetCompletenessTests`.
- `TAOM.Tests/Features/CultureDoctrine/CultureMoraleTierTests.cs`, `TAOM.Tests/Adapters/TroopTierTests.cs`,
  `TAOM.Tests/Features/Stamina/StaminaRoleTests.cs`.
- Slice 10 (#1652): `BraceProbeTrialRulesTests`, `BraceProbeInputRulesTests`, `CommandTrialBraceStepsTests`, `BraceProbeRosterTests` (the roster, the troop data and the cannot-share rules) and the source pins of `BraceProbeWiringTests`; `BraceProbeStepTests` in `tools/tests/test_run_command_trial.py`.
- Slice 10, spears that matter (#1652): `SpearTraitTests` (the loader, merge, builder and resolver), `SpearRulesTests` (every condition broken alone, the rear, the push, the non-tip factor), `SpearHooksTests` (the blow reading and the three seams), `SpearChecksTests`, `TroopRoleDescriberSpearTests` and the source pins of `SpearWiringTests`; the spear rows in `TraitSetCompletenessTests`; `CollisionDataFixture` takes a strike type, a tip hit, a body part and an attack bone.
- `tools/tests/test_troop_roles.py`: the classifier, the generated file and the shipped tables; `SpecialtyCheckTests` there for the specialty gate (each rule broken alone, the pairs, the run with no game install).
- The assassin mark (#1670 slice 2): `AssassinConfigTests` (the loader, one test per rule), `AssassinResolverTests` (the add, the tier factor, the override order, a hero), `TroopRoleDescriberAssassinTests` (the marker row, its colour, the kingdom row), `ShippedAssassinsResolveTests` (the list exactly as the design gives it, the row, one troop of each kind) and the two gates in `TroopRolesDataGateTests`; `AssassinCheckTests` in `tools/tests/test_troop_roles.py` for the tool's checks.
- War machines (#1670 slice 3): `MachineryTraitTests` (the name, the loader, the validator, the merge, the builder, the service, the counts and the source pins of the ram branch and the decline), `MachineryHooksTests` (the ram and the weakness through the damage hook, one test per guard), `ShippedMachineryResolveTests` (the nine chariots, all charioteers since 2026-12-01 night and no machinery troop, all at weakness 200, the specialties, the slots and the steppe entry), and in `tools/tests/test_troop_roles.py` the weightless mount rows.
- The shield breaker (#1675): `ShieldBreakTraitTests` (the loader, the validator, the merge, the builder, the service, the shipped rows, the shipped trolls and the pin of both damage models), `ShieldBreakHooksTests` (the hook with a melee weapon, a missile, a mount, a closed gate, a damage that is no number, and the count), the shield cases of `TroopRoleChecksTests` and `TroopRoleDescriberTests`, `CustomBattleDamageModelTests` (the order of the hooks in `CalculateShieldDamage`), and in `tools/tests/test_troop_duel.py` the blow on a shield, the factor, the scaled merge and the shipped literals.
- The longbowman's range (#1680): `MarksmanTraitTests` (the loader, the validator's 0 to 50, the member-level merge, the whole-row replace, the builder's bounds, `RangeShift`, `Gained` and `ReachFactor`, each with its NaN rows), `MarksmanHooksTests` (a bow in hand: the range's sum falls and the shot's sum stays; a melee weapon in hand; a value already in the second AI error; the stack with an accuracy percent), `MarksmanWiringTests` (the move inside the block of the ranged-in-hand test, the walk's call of the stat update, the range read before and after it with its arguments in order, and the shipped rows: only the longbowman row has the member, and the archer and horse archer rows are what they were (the hybrid archer row changed with #1681)), `ShippedLongbowRangeTests` (the resolved percent of eight longbowmen under their cultures, 8 for every shipped longbowman and 0 for every troop of another function), the range cases of `TroopRoleChecksTests`, `TroopRoleTelemetryTests` and `TroopRoleDescriberSpearTests`, and in `tools/tests/test_troop_duel.py` the scaled merge, the bounds against `MarksmanMath.cs`, the shipped literals, and that the spread of a launcher takes no range percent.
- The role effects (#1690): the test classes that [role-effects.md](role-effects.md) "Tests" lists.
- The three weights, stamina under a tier, Charioteer and Machinery (#1671 slice 2): the stamina tests of `TroopRoleResolverTests` (a rare light tier, a legendary heavy tier that leaves 0.9, no tier, a berserker row scaled by its own factor, a function penalty not scaled), `TroopRoleDescriberTests` (the scaled stamina line, the names Machinery and Charioteer, a charioteer ram and weakness), `MachineryTraitTests`, `TroopRoleCodeTests` (MA and CH), `SupportFunctionTests`, `TroopRolesConfigProviderTests`, `ShippedMachineryResolveTests`, `PlayerFormationConfigTests` (a slot for 22 functions); in `tools/tests/test_troop_roles.py` the charioteer function, the mount rows, the override refusal and a charioteer specialty.
- Culture specialties (#1670): `SpecialtyConfigTests` (the loader, one test per rule), `SpecialtyResolverTests` (the replace rule, the unscaled rows, the tiers on the profile, a hero, `SpecialtiesOf`), and in `ShippedTroopRolesResolveTests` the shipped table, the pairs and the numbers that moved, resolved through the provider and the resolver. The pages (slice 1b): `TroopRoleDescriberTierTests` (the tier names, keys and colours, `TierOf`, the marker, the hover lines, `SpecialtyLines`, and every shipped culture's rows through the provider and the resolver), the tier row pins in `TroopRoleEncyclopediaWiringTests` and the kingdom page pins of `TroopRoleKingdomPageWiringTests`.
- Four tiers, nine functions, role codes and the kingdom screen (#1671): `TroopRoleDescriberTests`, `TroopRoleDescriberTierTests` (the three tier names, keys and colours, the order, Isengard's three rows), `TroopRoleCodeTests` (the codes, the colours, the hover, the source pins of the mixin), `SpecialtyConfigTests` (the `specialist` key refused), `BeastRoleTests` and `BeastChargeTests` (the beast rider mounts, the trample gate, the four shipped war beast troops through it), `AssassinResolverTests` (the shooting functions), `PlayerFormationConfigTests` (a slot for every function but four), `MarksmanHooksTests`, `ShippedTroopRolesResolveTests` and `ShippedAssassinsResolveTests` (the shipped data), `FactionTroopRolesTests`, `FactionScreenCatalogTests` and `FactionScreenPrefabBindingTests` (the Troops section), `ReflectionSiteBindingTests` and `ClientIsolationGateTests` (the card mixin); in `tools/tests/test_troop_roles.py` the eight sanity rules, the beast rider mount rows and the weightless mount row on a character outside `troops/`. A weightless mount row on a character outside `troops/` takes its weight from the kit; only the characters of the two exempt files (`fords_of_war/`, the tournament templates) take no role, with a NOTE line.
- The worksheet of 2026-12-01 (#1671): `ShippedTroopRolesResolveTests` (the 32 culture rows, the Bear-warden), `ShippedAssassinsResolveTests` (84 troops), `ShippedMachineryResolveTests`, `TroopRoleDescriberTierTests`, `TroopRoleDescriberAssassinTests` and `RolesTrialRulesTests`, with their pins changed to the data; in `tools/tests/test_troop_roles.py` the guard rule (a shield in half the sets) and the beast override with a weight.
- The thousand-soldier steps (#1649): `FrameTallyTests` (`TAOM.Tests/Features/SeatOfSeeing/`), `ThousandTrialRulesTests`, `ThousandRosterTests`, `CommandTrialThousandStepsTests`, the switch tests in `TroopRoleSettingsProviderTests`, `LargeBattlesSettingsProviderTests` and `CommandTrialRunTests`, and `ThousandStepsTests` in `tools/tests/test_run_command_trial.py`.
- The AI part of slice 10 (#1652): `SpearBraceRulesTests` (every condition of the weight broken alone, the share rule at its edges, the ring's size from the engine's formula, the post), `SpearBraceMachineTests` (every step of the states: the acts of each mode, a ring formed, sized again and ended, a cancel with and without the AI's hold, a new activation) and the source pins of `SpearBraceWiringTests` (the two behaviours and the installer); for the `roles_screen` step `ScreenTrialRulesTests`, `ScreenRosterTests`, `CommandTrialScreenStepsTests` and `RolesScreenStepTests` in `tools/tests/test_run_command_trial.py`.
- `tools/tests/test_bane_reach.py`: the shipped bane rules reach only the troops they were written for (a culture-selected rule names its wielders; an item rule for everyone names only items that elven troops alone carry; every wielder culture is a real one).
- Co-op: `TroopRolesMissionLogic` is in the Mission behaviors table of [coop-interop.md](coop-interop.md).

## How to verify in game

**Preconditions:** `Enable Troop Roles` on (the default). No new campaign is needed. Read the verdict with
`python tools/ingame_verdict.py --issue 1649`.

1. Fight a Custom Battle with Gundabad on one side. `taom.troop-roles.armed` passes at the first tick, and
   at the end `taom.troop-roles.damage`, `.ward`, `.knockdown`, `.pierce`, `.rally` and `.general` each
   pass or skip with a reason.
2. Lead a field battle with 20 or more troops that have roles. `taom.troop-roles.formations` passes with
   `placed=` above 0. A person checks that the Order of Battle screen opens with the role formations and
   that ending the deployment raises no error.
3. Open a troop's encyclopedia page. A person checks the "Role" line, its hover and the layout.
4. Fight an AI Gundabad army. `routed_back=` in the formations line is above 0, and a person checks that
   the shock block charges ahead of the main infantry.

5. With a Last Stand entry in the data, fight a battle in which that side is outnumbered. `taom.troop-roles.board` passes with `max_ratio=` above the entry's `outnumbered`, and `taom.troop-roles.nerve` passes with `held=` above 0. A person checks that a held troop at the floor of his morale keeps fighting and does not run.
6. Kill a general. `taom.troop-roles.board` shows `leader_deaths=` above 0.
7. With a troop that has the slice 4 fields in the data, fight a battle in which it is knocked about, staggered or frightened. `taom.troop-roles.resist` passes with each count above 0 for the field the data names; a person checks the troop stays up and holds morale better than a neighbour without the field.
8. `python tools/run_command_trial.py --steps roles_outnumbered` plays the outnumbered battle unattended ("The outnumbered step" below).
9. With sway rows in the data for a culture on the field, fight a Custom Battle. `taom.troop-roles.sway` passes with `deaths=` and `drift_visits=` above 0, and `drift_slowest_ms=` is the cost of the worst frame ("Morale sway and Slay the Chieftain (#1652)": the runs owed).
10. Kill a general of a side whose culture has `leaderLoss` or `leaderRage`: `sway` shows `leader_passes=1` and `shaken=` or `rage_blows=` above 0, and `board` shows `leader_deaths=1`.
11. With aura rows or a `bannerAura` in the data, fight a battle: `taom.troop-roles.aura` passes with `sources=` above 0 (and `bearers=` above 0 for a banner aura), and a control battle without the rows writes `reason=no-sources` ("The support role and auras (#1652)": the runs owed).
12. With a `banes` rule for a weapon that is on the field and a victim race that is too, fight a battle: `taom.troop-roles.damage` ends `bane=` above 0; a control battle with the rule removed ends `bane=0` ("Bane weapons and poisoned missiles (#1652)": the runs owed).
13. With a `poison` row on a troop that shoots, fight a battle: `taom.troop-roles.poison` passes with `hits=`, `victims=` and `ticks=` above 0, and a control battle without the row writes `reason=none`. A person watches a poisoned soldier's health bar fall over a few seconds, and that the next arrow kills him.
14. With a `setSpear` and a `reach` row on the spear function, fight a battle in which spearmen hold their ground against a cavalry charge: `taom.troop-roles.spear` passes with `set_blows=` and `rear_rolls=` above 0, and a control battle without the rows writes `reason=none` ("Spears that matter (#1652)": the runs owed).

15. With a `marksman` row on a function that is on the field (the bowman and the horse archer have one), fight a battle: `taom.troop-roles.marksman` passes with `passes=` above 0, the number of stat updates the trait changed. A person checks on a bowman's and a horse archer's encyclopedia page the line "Quick hands". No shipped row gives an accuracy percent since 2026-11-30 (the horse archer row lost it), so "Steady aim" is on no page and no check of the spread is owed.

16. OWED, never run in a game: the beast role. Fight spearmen against a troll on foot (a Mordor or Gundabad army, or a wild troll band): the damage line's `bonus=` is above 0. Fight them against a mumak or a war elephant troop of Harad: `bonus=` is above 0 for hits on the animal and on its rider. A person checks that the encyclopedia page of a troll and of the war elephant troop reads "Extra Heavy Beast" (the troll) and "Extra Heavy Beast Rider" (the elephant troop), and the mumak troop's "Colossal Beast Rider" (#1671), that a mumak and an elephant of the player's army stand with the cavalry and a troll with the infantry, that a melee cavalryman is unhorsed less often, and that a bowman's reload is a little faster. For the war beast's charge (2026-11-30): in a battle where a mumak or a war elephant of Harad fights while it moves, and no other troop with a charge fights, the damage line's `charge=` is above 0. That count rises for a trample and for a blow of the rider's weapon alike, and for a trample that reached nobody, so it shows that the charge acted and not on which blow: a person checks that men under a running beast's trample take more damage than under a standing one. A person checks that a shock or berserker troop no longer floors a troll with a running blow, that a running troll's blow still throws a man down in the heavy fall, that a troll's page shows no charge line and a mumak rider's page does, and that a horse archer reloads a little faster.

17. OWED, never seen in a game: the specialty pages (#1670 slice 1b, values of the worksheet of 2026-12-01). A person checks on the encyclopedia: the page of `orthanc_chosen` (Isengard, Medium Melee Infantry) shows "Uncommon role" in green under the Role line, `gondor_ith_veteran` (Gondor, Medium Melee Infantry) "Uncommon role" in green too (Gondor names medium uncommon), `urukhai_pikeman` "Legendary role" in orange, and `gondor_bel_infantry` (Gondor, Light Melee Infantry, no tier for either part) no such row and no gap where it would be; both colours read clearly on the stone panel; the 24 px row pushes the equipment icons down and does not overlap the portrait; hovering the row shows text that starts with "Legendary: ...", "Rare: ..." or "Uncommon: ..." and then the trait lines (two hint widgets share one hint view model, which has no precedent in TAOM). On the kingdom pages: Isengard's shows "Specialist roles" with an orange, a purple and a green row above its description, in that order, after the realm title; a long row wraps inside the 712 px column; Khand's shows no section. With `Enable Troop Roles` off, neither the row nor the section shows. A translated tier or role name may be longer than the English: the lead's length report covers it.
18. OWED, never seen in a game: the assassin mark (#1670 slice 2, values of the worksheet of 2026-12-01). A person checks on the encyclopedia: `mordor_num_cavalry` (Mordor, a medium lancer, no tier for the function or the weight) shows "Assassin" alone in orange under the Role line; `gondor_da_swan_knight` (Gondor, a heavy shock cavalry rider) shows "Assassin, Legendary role"; `gondor_ithilien_ranger` (Gondor, a light hybrid archer) shows "Assassin, Legendary role" in orange, and its hover lists "Might: +30% melee damage", "Might: +22% missile damage", "Armour piercing: ignores 34% of the armour of the man hit" and "Quick hands: reloads 21% faster" (22.5 shows as 22 and 34.5 as 34; the values of #1681); `urukhai_nazg_hai` and `urukhai_berserker` show "Assassin, Legendary role". Gondor's kingdom page ends its legendary row with "Assassin", and Dol Guldur's shows "Legendary: Heavy troops, Assassin". In a battle the mark changes no count line of its own: its might counts under `might=`, its piercing under `pierced=` and a shooter's reload under the marksman line, with the role's own numbers. A listed troop whose function does not shoot (`urukhai_berserker`) shows a melee might line and no missile might or reload line; `wainrider_war_chariot` shows a missile might line of 8% from the `charioteer` row (#1681), not from the mark, and no reload line. The marksman count does not tell a listed bowman's pass from an unlisted one's, so a person watches a listed bowman reload beside an unlisted one.
19. OWED, never run in a game: the war machines (#1670 slice 3). Fight Rhun's chariots against foot troops: `taom.troop-roles.damage` passes with `ram=` above 0, and `charge=` does not grow by the same count. Fight archers against the chariots: `mountweak=` above 0. A person watches a chariot's horse charge and its animals' losses under arrows, once in a campaign battle and once in a Custom Battle (a Custom Battle charge's magnitude is 2.5 times a campaign one), and that a crewman who takes a free horse after his chariot falls rides it as a plain horse. On the encyclopedia, `wainrider_warlord_chariot` shows "Heavy Charioteer" (`wainrider_war_chariot` is light since the worksheet) with the ram line ("to whatever it runs down") and the weakness line. Since #1671 slice 2 the Iron Hills ram chariots had their own function; since 2026-12-01 (night) they are charioteers: check 30. `tools/ingame_checks/1670.toml` holds the two count checks and these person checks.
20. OWED, never seen in a game: the renamed labels (#1671). A person checks on the encyclopedia that the Role line reads Melee Infantry (`line`), Archer (`bowman`), Shock Cavalry (`shock_cavalry`; Lancer until #1691), Melee Cavalry (`melee_cavalry`; Cuirassier until #1691) and Charioteer (`machinery` until #1671 slice 2, `charioteer` since) where it read Line Infantry, Bowman, Shock Cavalry, Melee Cavalry and War Machine, and that the Mod Options hints for Troop Roles and Role Formations name the same words. The new English defaults wait for the lead's language pass.
21. OWED, never seen in a game: the tiers (#1671, values of the worksheet of 2026-12-01). A person checks that a troop of a culture with an uncommon role (an Isengard melee infantry troop such as `orthanc_chosen`) shows "Uncommon role" in green, that the kingdom page of Isengard lists Legendary, Rare and Uncommon rows in that order ("Legendary: Berserker, Pike Infantry, Heavy troops" first, no row for shieldbearers), and that no tier anywhere is named Specialist (the kingdom page's heading "Specialist roles" stays).
22. OWED, never seen in a game: the beast rider (#1671). A person checks that the page of a war elephant troop, a mumak troop and a Gundabad warg rider reads "Beast Rider" with the charge line and a fear resist line, and that the troll's page still reads "Beast" with the knock-back and fear lines. In a battle where only a Harad mumak or war elephant fights while it moves, the damage line's `charge=` is above 0 (check 16). A person watches that a war ram, an elk, a warg or a spider does what it did before: its trample or bite deals no more damage than it did.
23. OWED, never run in a game: a Fords of War match. The scripted blows go through the damage model there (`FordsScriptedBlows`), so a mumak or elephant twin's rider profile applies to them. The eight other Fords creature riders have no role, so a Fords warg or spider bite takes no beast rider charge, as in a campaign battle. A person checks that the bites of the two look alike.
24. OWED, never seen in a game: the four Gundabad warg archers (`gundabad_scout`, `gundabad_raiders_boss`, `gundabad_despoiler_of_the_vale`, `gundabad_scout_merc`). A person checks that each reloads as fast as before (a "Quick hands" line of 10%) and that the page reads "Beast Rider". Where a beast rider stands in the player's army in a siege (no siege row, the engine's class) is unchecked; the field slot is check 33.
25. OWED, never seen in a game: the hand-assigned roles of the worksheet of 2026-12-01. The pages of `urukhai_pikeman` and `urukhai_veteranpikeman` read "Pike Infantry" and "Legendary role" with the set spear line at 75% (the pike row's 50 times the legendary 1.5; the rear chance is 0.675; `Resolve_IsengardPikeman_LegendaryPikeScalesTheSetSpear` pins both). Other pages read the new names: `gundabad_veteran_spear_warrior` "Pike Infantry", `rohan_westemnet_elite_rider` "Outrider", `gondor_da_swan_knight` "Shock Cavalry", `harad_pz_camel_rider` "Mounted Skirmisher", `arthedain_ranger` "Hybrid Archer", `arthedain_steel_bowman` "Marksman" and `erebor_noble_shield_guard` "Shieldbearer". No troop reads Dual Wielder.
26. OWED, never seen in a game: the role code on a troop tree card (#1671). A person checks, on the themed troop page's tree of a kingdom (the page players see), that each card shows its code at the top left in place of the type icon (MI, SI, SP, AR, SC and the others of the code table), in pure white, green, purple or orange by the tier the troop's culture gives his function; that a marked assassin has a second "A"; that hovering the code shows the role name, for a marked assassin the line "Assassin" ("Rare: Assassin" when the kingdom gives the mark a tier), and then the tier and trait lines; that the code and the mark do not overlap the portrait or the name for the longest code (HYA) and the two codes together; and that with `Enable Troop Roles` off, and for a troop with no role, the card shows the engine's type icon.
27. OWED, never seen in a game: the Troops section of the kingdom selection screen (#1671). A person checks, on Rohan, Mordor and Isengard (the longest columns by estimate), that the heading and one row for each tier appear after the Difficulty line, in the order Legendary, Rare, Uncommon, with the tier name coloured and the role names in body colour; that a long row wraps inside the column and the scrollbar reaches the end of the column and the column stops above the Home button, whose hover label stays readable; that choosing another kingdom puts both columns back at the top; that Blue Craig and the Orcs of the Misty Mountains, playable kingdoms with no tier, show no section (Khand is not playable; Dunland names tiers since the worksheet); and that with `Enable Troop Roles` off no section shows. The kingdom-to-culture map (`PowerCulture`, else `GameFaction`) was not checked against the 18 kingdoms' real cultures.
28. OWED, never seen in a game: the light and medium weight rows (#1671 slice 2). With `Enable Combat Stamina` on, a person fights with a light troop and a medium troop of the same kingdom and checks that the light troop recovers stamina visibly faster than the medium one, and that the medium troop is no slower than before (its pool is 1.0 and its recovery 1.05, where it had no row). On the encyclopedia, a light troop's stamina line shows recovery 125% and a medium troop's resist lines show knockdown 10% and stagger 8%. The line text was not read from a render. The effect of 10% knockdown and 8% stagger resist on a medium troop in a melee is unmeasured.
29. OWED, never seen in a game: stamina under a tier (#1671 slice 2). A person opens the page of a Vlandian light horse archer and of a Vlandian medium horse archer (rare) and checks that the stamina line shows the scaled values as whole percentages (`TroopRoleDescriber.AddStamina` rounds them): about 137% of the usual pool and 141% of the usual recovery rate for the light troop (1.37425 and 1.4125), about 120% and 119% for the medium one (1.195 and 1.1865; a value at a half may round either way), and that a heavy troop of a culture with a tier on its weight still shows 90% and 90%. The line shows the role's own number: `StaminaService` then holds the product of race, culture and role between 0.7 and 1.6, so a light troop of an elf race, whose race recovery is already high, gets less in a battle than its page says. The maintainer chose on 2026-12-01 to keep the cap and the line as they are (#1673): the cap is the Stamina feature's limit on stacked bonuses, and a light elf still recovers faster than a medium one (1.6 against 1.47). 22 of the 112 elf troops with a role reach the cap, all 15 light ones and 7 medium ones. The table of shipped changes is under "The three weights, stamina under a tier, Charioteer and Machinery (#1671 slice 2)".
30. OWED, never seen in a game: the ram chariots are Charioteers (#1671 slice 2, changed on 2026-12-01, night). A person checks on the encyclopedia that `wainrider_warlord_chariot` and `ironpass_ram_chariot` both read "Heavy Charioteer" with the code CH and a weakness line of 200%, and that the Rhun and Erebor kingdom pages list Charioteer in their legendary rows and no Machinery. No troop reads Machinery. The two English words of slice 2 wait for the lead's language pass.
31. Dropped on 2026-12-01: the 300% weakness of Machinery was a misreading of "prone to breaking", and the weakness is 200 again, as the charioteer's. The check has no replacement: "prone to breaking" and "hard to control" have no trait ("Prone to breaking (not specified)").
32. OWED, never seen in a game: the Bear-warden (the worksheet of 2026-12-01). The page of `anduinvale_bear_warden` reads "Assassin, Legendary role" and "Extra Heavy Beast" (code BE), with the knock-back, fear, knockdown and stagger resist lines and no charge line; in a battle the Bear-warden stands with the infantry, a spear thrust at him takes the beast bonus, and a charge does not knock him down. The values are from the resolver (`AnduinValeBearWarden_AManWhoIsAnExtraHeavyBeastByHand_ResolvesAsOneWithTheMark`), not from a page.

33. OWED, never seen in a game: the formations of the heavy mounted (2026-12-01, night). With a Gundabad or Isengard army the Order of Battle screen shows the warg riders and any chariots on the Heavy Cavalry card, the Shock Cavalry of a Rohan army on the Cavalry card and the four warg archers on the Horse Archer card, and Begin is not blocked. The slot name on the screen stays the engine name, Heavy Cavalry.

34. OWED, never seen in a game: the shield breaker (#1675). In a custom battle of Shock Infantry or Berserkers against troops with shields, `taom.troop-roles.shield` passes with `blows=` above 0, and shields break sooner than in the same battle with Enable Troop Roles off. The hover of the Role line on the page of a Shock Infantry troop shows the "Shield breaker" line: +40% for `dg_uruk_warrior`, +46% for a Rhudaur shock troop, +60% for `isengard_orc_berserker`. `tools/ingame_checks/1675.toml` holds the check and the two human items.

35. OWED, never seen in a game: the longbowman's range (#1680). Fight a custom battle with Dale or Rhun longbowmen on the field: `taom.troop-roles.range` passes with `gain=` within about half a point of `expected=` and near `percent=` (12 for Dale, 8 for Rhun; a pass with a smaller gain proves only that the range grew), and the longbowmen halt and loose from farther out than in the same battle with Enable Troop Roles off. A skip is no evidence: `reason=none` means no longbowman had his bow in hand at the first tick (then compare `formation_max` of the `taom.marshals-word.range-arc` line in the two battles), and `reason=speed-cap` means the soldier read is on his bow's speed floor, as every elven longbowman is. The hover of the Role line shows "Long shot: shoots from up to N% farther away" with 12 on `dale_longbowman` and `mirkwood_sentinels`, 10 on `gondor_mt_sharpshooter` and `lorien_longbowman` and 8 on `black_sun_longbowman` and `imladris_marksman`, and no such line on an archer, a hybrid archer or a horse archer. In a formation that mixes longbowmen with archers of the same tier, a person watches whether the archers stand idle at the opening. `tools/ingame_checks/1680.toml` holds the line and the human items, with the decision owed on the elven longbowmen.

36. OWED, never seen in a game: the role effects (#1690). The steps and the seven check lines are in [role-effects.md](role-effects.md), "How to verify in game"; `python tools/ingame_verdict.py --issue 1690` judges them.

`calls=` divided by `seconds=` in the damage line is the damage-model call rate of that battle.

### The command trial step

`python tools/run_command_trial.py --steps roles_battle` plays checks 1 and 2 above in a custom battle with nobody at the keyboard (#1649), apart from what a person looks at. The wrapper, its idle gate and how a run is judged are in [unattended game runs](../reference/unattended-game-runs.md), "A custom battle check for your own work". Run it from the checkout that holds the change, after `./build.ps1`, with no game running. The step runs alone or with `enter` and beside no other step, because it fields armies of its own.

**The armies.** The trial's hero commands 150 Gundabad troops that cover the roles: 40 `gundabad_grunt` and 20 `gundabad_sword_warrior` (shock), 30 `gundabad_brute` (line), 30 `gundabad_veteran_spear_warrior` (pike since the worksheet of 2026-12-01), 10 `gundabad_veteran_berserker`, 8 `gundabad_bolgs_ironfang` (shieldbearer), 8 `gundabad_archer` (bowman) and 4 `gundabad_tracker` (a beast rider since #1671; it was shock cavalry). The enemy is 150 Rohirrim of level 21: 50 `rohan_eastemnet_elite_lancer` (a medium lancer, shock cavalry, with a charge row), 45 `rohan_eastfold_veteran_bowman` and 55 `rohan_edoras_veteran_swordsman`. The mix lets riders meet spears, arrows meet shields and shock troops charge; the line says whether each happened. The ids are in `SeatTrialRoster`, and the start is refused when the game lacks one of them or one of the two cultures.

**The switches.** `Enable Troop Roles` and `Role Formations For Your Troops` read as on for the whole run, whatever the player saved (`TroopRoleSettingsProvider.TrialOn`, set when the trial arms and cleared when it writes its done file). The settings file is never written. The switch stays on while the mission closes, so the end-of-mission check lines read the settings the step ran on.

**What it does.**

1. Waits for the battle, then takes `hud_roles_start.png` 4 s after it begins. It should show the player's troops standing in separate formations by role.
2. Gives the Charge order to every formation of the player's team. The enemy's AI attacks on its own.
3. Reads the Troop Roles counts and the live soldiers of each side once a second. It stops 150 s after the charge, or when either side has lost 70 percent of the soldiers it started with.
4. Takes `hud_roles_fight.png` once 40 blows have changed their damage, or 60 s after the charge if they have not.
5. Writes the verdict line.

**The line.** `[SeatTrial] step=roles_battle result=<PASS|FAIL> live=<true|false> calls=<n> scaled=<n> charge=<n> bonus=<n> weak=<n> ward_rolls=<n> warded=<n> kd_rolls=<n> knockdowns=<n> pierced=<n> rally_allies=<n> placed=<n> commanders=<n> seconds=<s>`, then `watched=`, `ended=loss|budget`, `allies_start=`, `allies_left=`, `enemies_start=`, `enemies_left=`, `pictures=` and `rally_slowest_ms=` (the longest the rally work took in one frame, in milliseconds) and `rally_slowest_at=` (the mission seconds after the gate opened at which that frame ran, one decimal). The line also has `dynamic=<n>` after `resist=<n>`, `bane=<n>` after `dynamic=<n>` (#1652 slice 8), `knock=<n> stagger=<n> fear=<n>` after `bane=<n>` (#1652 slice 4), and `sway_deaths=<n> drift_visits=<n> shaken=<n> rage_blows=<n>` after `fear=<n>` (#1652 slices 5 and 6), and `poison_hits=<n> poison_health=<x.x>` after `aura_charge=<n>` (#1652 slice 9). The counts are the ones the mission-end check lines write, read while the battle runs:

| Fact | Meaning |
|---|---|
| `live` | The gate of the mission was open |
| `calls` | Blows that reached the damage hook |
| `scaled` | Blows whose damage a trait changed; `charge`, `bonus`, `weak`, `might`, `resist` and `dynamic` count the rule that did it |
| `ward_rolls`, `warded` | Missile hits on a soldier with a ward chance and a shield in hand, and the ones the ward stopped |
| `kd_rolls`, `knockdowns` | Charge knockdown rolls and the ones that knocked a soldier down |
| `pierced` | Blows that ignored a share of armour |
| `rally_allies`, `commanders` | Allies a rally raised, and heroes named general of a side |
| `placed` | Troops the spawn model moved to another formation by role. A troop whose role formation is the one the engine chose anyway is not counted |
| `seconds` | Mission seconds the gate was open |

**The pass rule.** The step passes when the gate was live, `calls` and `scaled` are above 0, `placed` is above 0 (the player's troops were placed by role), `warded` is no more than `ward_rolls` and `knockdowns` no more than `kd_rolls`, and `seconds` is a positive number. A count below 0 or a time that is no number fails. A failed step names the first requirement it missed as `why=<live|calls|scaled|placed|warded|knockdowns|seconds>` at the start of its facts. A battle that shows no ward, no knockdown, no pierce or no rally still passes: those facts are reported, not required, and the mission-end check lines skip with a reason for them.

The feature writes the `taom.troop-roles.*` check lines itself when the mission closes. The wrapper fails a run when one of them says `result=fail`, so the lines are not repeated by the step.

**Pictures.** Both are saved as PNG next to the log in the run folder. The first shows the formations apart before the charge. The second shows the melee. The camera is the hero's view. Only the formations get the Charge order, so the fight can be out of frame; `--steps enter,roles_battle` gives the Seat's higher view.

#### The outnumbered step (#1652)

`python tools/run_command_trial.py --steps roles_outnumbered` proves, in a custom battle with nobody at the keyboard, that the team board reads the player's side as outnumbered and that a dynamic rule then changes blows. The roles battle above fields 150 against 150, so its `dynamic=` stays 0. The step is known by name and is not in the list a run with no step list arms. It runs alone or beside `enter`, and the two roles steps cannot share a battle: `SeatTrialSteps.TryChoose` and the wrapper's `normalised_steps` both refuse a list that names both, because each fields armies of its own.

**The armies.** The trial's hero commands 60 Gundabad troops that the shipped Last Stand entry covers: 30 `gundabad_bolgs_ironfang` (shieldbearer) and 30 `gundabad_veteran_berserker` (berserker). The enemy is 180 Rohirrim of the roles battle's own ids, on foot so the small side can survive a melee for a while: 130 `rohan_edoras_veteran_swordsman` and 50 `rohan_eastfold_veteran_bowman`. That is three to one. The ids are in `SeatTrialRoster` (`OutnumberedPlayer`, `OutnumberedEnemy`), and the start is refused when the game lacks one of them or one of the two cultures. The shipped entry is the one under `cultures.gundabad.conditional` with `when: { outnumbered: 2.0 }`, the functions shieldbearer and berserker, a `resist` of 15 percent on cut, pierce and blunt, and `holdNerve`.

**What it does.**

1. Waits for the battle, then 4 s for the formations to stand.
2. Gives the Charge order to every formation of the player's team.
3. Reads the Troop Roles counts, the live soldiers of each side and the board's ratio for the player's team once a second. It stops 120 s after the charge, or when the player's side has lost 80 percent of its soldiers or the enemy 70 percent.
4. Takes `hud_roles_outnumbered.png` once 40 blows have reached the damage hook, or 45 s after the charge if they have not.
5. Writes the verdict line.

**The line.** `[SeatTrial] step=roles_outnumbered result=<PASS|FAIL> live=<bool> calls=<n> dynamic=<n> might=<n> resist=<n> player_ratio=<x.xx> board_ticks=<n> held=<n> seconds=<s.s> watched=<s.s> ended=<loss|budget> allies_start=<n> allies_left=<n> enemies_start=<n> enemies_left=<n> pictures=<n>`. A failed step starts its facts with `why=<first unmet requirement>`.

| Fact | Meaning |
|---|---|
| `live` | The gate of the mission was open |
| `calls` | Blows that reached the damage hook |
| `dynamic` | Blows whose damage a dynamic rule changed; `might` and `resist` count the blows each factor changed |
| `player_ratio` | The highest ratio of enemy soldiers to own that the board gave the player's team in the reads of the watch; the reads that are not a number are left out, and `nan` means every read was one. It comes from `TeamBattleBoard.RatioOf`, a read of the board the ticker fills twice a second |
| `board_ticks` | Runs of the board's ticker |
| `held` | Times a soldier at the floor of his morale was kept from routing by a hold-nerve rule |
| `seconds` | Mission seconds the gate was open |

**The pass rule.** The step passes when the gate was live, `calls` is above 0, `board_ticks` is above 0, `player_ratio` is at least 2.0 and `dynamic` is above 0, in that order. A count below 0 and a ratio that is no number fail it. `held` is reported and not required, for a reason in the data: both troop types are tier 7 (level 36), and the Gundabad doctrine's `neverRoutFromTier` is 6, so the culture's own rule already says "cannot panic" for them. The expression asks the role's term first (`TaomBattleMoraleModel.cs:38-39`: the race ability, then `TroopRoleHooks.HoldsNerve`, then the base model, then the culture), so a soldier whose morale reaches the floor while the side is outnumbered counts as held, and a battle where none reaches it counts none. Either way these troops do not rout, with the rule or without it, so a rout or no rout in this battle shows nothing about Last Stand's hold-nerve; the run proves the board's ratio and the resist.

**Pictures.** One, `hud_roles_outnumbered.png`, next to the log in the run folder, during the melee. The camera is the hero's view; `--steps enter,roles_outnumbered` gives the Seat's higher view.

**What a pass does not prove.** That the resist changed enough blows to matter (the count is of blows whose factor changed, not their size), that the held rule works, and the engine's own morale. The stand-in tests run the script against a fake world, so the facts themselves are the game's to show.

**Runs.** Each real run goes in this table with its run folder (`E:\Temp\command-trial-runs\<stamp>`), the `[BuildStamp]` build and its verdict line.

| Date | Run folder | Build | Line |
|---|---|---|---|
| 2026-11-28 | `20261128-233329` | `0113ea73d.dirty`, built 20261129-053248 UTC | PASS `calls=1193 scaled=80 charge=65 bonus=15 weak=0 ward_rolls=11 warded=2 kd_rolls=191 knockdowns=0 pierced=74 rally_allies=2250 placed=208 commanders=1 seconds=123.8`. Two findings: `placed` counted each troop twice (the engine asks a troop's formation for the deployment plan and again for the spawn), and no charge knocked a man down with the 3 to 6 m/s band |
| 2026-11-28 | `20261128-234203` | `0113ea73d.dirty`, built 20261129-054133 UTC | PASS `calls=1465 scaled=194 charge=155 bonus=39 weak=0 ward_rolls=69 warded=14 kd_rolls=126 knockdowns=2 pierced=61 rally_allies=2450 placed=104 commanders=1 seconds=110.7`, after the count-once fix and the 2 to 4.5 m/s band. All eight `taom.troop-roles.*` check lines pass. `placed=104` is the 70 shock and berserker, 30 spear and 4 warg riders of the roster |
| 2026-11-29 | `20261129-011026` | `0113ea73d.dirty`, built 20261129-071000 UTC | PASS `calls=1412 scaled=167 charge=118 bonus=49 weak=0 ward_rolls=28 warded=8 kd_rolls=130 knockdowns=2 pierced=52 rally_allies=2137 placed=104 commanders=1 seconds=118.8 ... rally_slowest_ms=1.911`, on the code after the review of 2026-11-29. All eight check lines pass; the rally line reads `sources=9 pulses=886 allies=2137 morale=3299.7 slowest_ms=1.911 total_ms=20.1` |
| 2026-11-29 | `20261129-015912` | `0113ea73d.dirty`, built 20261129-075852 UTC | PASS, with the conditions of #1652 live. The gate read `light=day weather=fog ground=none siege=false hour=12.0 scene=battle_terrain_a rain=0.00 snow=0.00 fog=1.00`. `calls=1237 scaled=567 charge=122 bonus=39 weak=0 might=538 resist=0`: the daylight row of the pale Uruks changed 538 blows. Rally `sources=9 pulses=876 allies=2081 morale=3225.5 slowest_ms=2.580 total_ms=15.6`. Two findings: a clear noon scene reports fog 1.00, so the fog threshold of 0.1 read it as fog (fog is now switched off in the data); and the slowest rally frame did not fall after the sources were spread (1.911 ms before, 2.580 ms now), while the total fell from 20.1 to 15.6 ms, so the slowest frame is one outlier and not the nine sources together |
| 2026-11-29 | `20261129-025158` | `0113ea73d.dirty`, built 20261129-085042 UTC | PASS, with the team board live. `light=day weather=clear` with `fog=1.00` still reported (fog is off by default now). `board result=pass ticks=219 teams=2 max_ratio=2.33 leader_deaths=0`; `nerve result=skip reason=none` and `dynamic=0`, because the Gundabad side was never outnumbered two to one (the 2.33 was the losing Rohan side's ratio), so Last Stand is not proven by this roster. `might=520` of 1207 calls, knockdowns 3 of 147. Rally `slowest_ms=2.482 slowest_at=4.4 total_ms=19.0`: the slowest frame came 4.4 s into the battle, and the trial saves its first picture 4 s after the armies deploy, so the outlier is probably that frame and not the aura's own work (not proven) |
| 2026-11-29 | `20261129-034225` | `0113ea73d.dirty`, built 20261129-094159 UTC | `roles_outnumbered` PASS: `calls=1526 dynamic=706 might=364 resist=706 player_ratio=7.67 board_ticks=205 held=0`, 61 against 180. The Last Stand row changed 706 blows on the outnumbered guards and berserkers: the first game proof of a rule with a condition that changes during a battle. `resist result=pass knock=8 stagger=711 fear=0`; `nerve` skipped (nobody fell to the panic floor). Rally with 31 sources: `pulses=2694 allies=974 slowest_ms=1.859 slowest_at=4.4 total_ms=32.9` |
| 2026-11-29 | `20261129-034523` | the same build | `roles_battle` PASS: `calls=1625 scaled=534 charge=82 bonus=54 might=504 resist=0 dynamic=0 knock=9 stagger=74 fear=0`, ward 17 of 68, knockdowns 3 of 116, `placed=104`. `board ticks=235 max_ratio=1.20 leader_deaths=1`. Rally `slowest_ms=2.342 slowest_at=4.4 total_ms=23.8`. The Gundabad side ended with 49 of 151 against 41 of 150, a closer fight than runs 4 and 5 (112 and 98 left): the heavy weight row now resists knockdown and stagger for every culture's heavy troops, and one general fell |
| 2026-11-29 | `20261129-042804` | `0113ea73d.dirty`, the build with the morale sway | `roles_outnumbered` PASS: `player_ratio=2.95 dynamic=231 resist=231`, 61 against 180, ended 35 against 54. `sway result=pass deaths=151 drift_visits=4841 drift_sum=-3335.0 leader_passes=0 shaken=0 rage_blows=0 drift_slowest_ms=1.087 drift_total_ms=5.7`: the outnumbered orcs lost morale to the drift, as their numbers weight says. `resist knock=15 stagger=554`. Rally, 31 sources: `total_ms=44.4 slowest_ms=1.957 slowest_at=4.5` |
| 2026-11-29 | `20261129-043111` | the same build | `roles_battle` PASS: `sway_deaths=157 drift_visits=6776`, `sway ... drift_sum=-633.3 ... drift_slowest_ms=1.144 drift_total_ms=9.8`, `might=559`, knockdowns 1 of 119, ended 102 of 151 against 42. The drift sum is negative for a side that won at even numbers: a soldier's morale is capped at his starting value, so the drift can take morale away and can only give back what was lost |
| 2026-11-29 | `20261129-053544` | `0113ea73d.dirty`, the build with auras | `roles_battle` PASS: `aura result=pass sources=5 bearers=5 pulses=493 morale=0.0 melee_blows=0 charge_blows=94 stamina_boosts=0 max_strength=9.5 slowest_ms=3.665 total_ms=34.3`: five banner bearers carried Gundabad's charge aura, and it grew from 5 to 9.5 in under two minutes. `sway ... drift_sum=1686.5 ... drift_total_ms=7.6`: with the drift ceiling at 100 the winning side gains morale. Ended 98 of 151 against 45 |
| 2026-11-29 | `20261129-053905` | the same build | `roles_outnumbered` PASS: `player_ratio=2.95 dynamic=319`, `aura ... sources=2 bearers=2 charge_blows=27 max_strength=9.5`, `sway ... drift_sum=-1780.1 ... drift_total_ms=6.0`, rally and aura pulse `total_ms=38.7 slowest_ms=2.362`. Ended 46 of 61 against 54 of 180 |
| 2026-11-29 | `20261129-090241` | `0113ea73d.dirty`, the build with bane and poison | `roles_battle` PASS: `poison result=pass hits=17 victims=14 ticks=98 health=145.0 dropped=0` from eight pale Uruk archers; `bane=0` (no elf is in this battle, so bane weapons are not proven by it). Pulse `total_ms=43.3 slowest_ms=3.044`, drift `drift_sum=1317.6 drift_total_ms=10.2`. Ended 84 of 151 against 41 |
| 2026-11-29 | `20261129-090558` | the same build | `roles_outnumbered` PASS: `player_ratio=2.98 dynamic=376`, `poison hits=1 victims=1 ticks=0`, pulse with 31 rally sources and 2 bearers `total_ms=60.2 slowest_ms=4.503 slowest_at=4.4`. The pulse total has risen over the runs of this roster (32.9, 44.4, 38.7, 60.2 ms): the cause is not found, and it is the cost to examine first |

The slowest rally frame came 4.4 s after the gate in four runs with different rosters and picture times, which is when the battle leaves deployment and the sources pulse for the first time, so it is most likely the first run of that code (not proven). The first five runs had 300 soldiers and 10 to 13 damage-hook calls a second (`calls` over `seconds`). No run had a troll (`weak=0`) or an AI Gundabad team (`routed_back=0`), and the trial opens no Order of Battle screen and no encyclopedia page.

#### The roles_spears step (#1652 slice 10, a measurement)

`python tools/run_command_trial.py --steps roles_spears` measures the `reach` trait in a custom battle with nobody at the keyboard. The roles battle never showed `reach_knockbacks` above 0 (see "What the first three runs showed" under `reach`), because no polearm thrust on a man on foot reached the knock-back seam in it. This step fields spearmen who carry nothing else, against men on foot. The step is known by name and is not in the list a run with no step list arms. It runs alone or beside `enter`, and never beside another roles step, because it fields armies of its own.

**The armies.** The trial's hero commands 60 `gundabad_spear_warrior` (Pale Uruk Spearman): one battle set, one `taom_ph_gundabad_spear_a02_t4` in `Item0`, no shield, no sidearm and no mount (`troops/troops_gundabad.xml`); its function in `troop_roles_generated.json` is `spear`. The enemy is 60 `rohan_edoras_veteran_swordsman`, on foot, an id the roles battle already fields. The ids are in `SeatTrialRoster`, and the start is refused when the game lacks one of them or one of the two cultures.

**What it does.**

1. Waits for the battle, then 4 s for the formations to stand.
2. Gives the Charge order to every formation of the player's team.
3. Reads the Troop Roles counts and the live soldiers of each side once a second. It stops 90 s after the charge, or when either side has lost 70 percent of its soldiers.
4. Takes `hud_roles_spears.png` once 40 blows have reached the damage hook, or 45 s after the charge if they have not.
5. Writes the verdict line.

**The line.** `[SeatTrial] step=roles_spears result=<PASS|FAIL> live=<bool> calls=<n> reach_thrusts=<n> reach_asks=<n> reach_knockbacks=<n> nontip_blows=<n> set_blows=<n> seconds=<s.s> watched=<s.s> ended=<loss|budget> allies_start=<n> allies_left=<n> enemies_start=<n> enemies_left=<n> pictures=<n>`. A failed step starts its facts with `why=<first unmet requirement>`.

| Fact | Meaning |
|---|---|
| `live` | The gate of the mission was open |
| `calls` | Blows that reached the damage hook |
| `reach_thrusts` | Melee polearm thrusts by a troop whose profile has a reach, on a human on foot, counted in the damage hook after its shield and fall tests; a thrust that missed with the tip counts too |
| `reach_asks` | Times the engine asked `GetKnockBackPenetration` for a troop with a reach and a polearm, counted before the thrust and tip tests |
| `reach_knockbacks` | The asks in which the reach raised the penetration (decisions, not men pushed) |
| `nontip_blows` | Thrusts that missed with the tip and whose damage the reach raised |
| `set_blows` | Blows a set spear raised; 0 here, since the step fields no rider |
| `seconds` | Mission seconds the gate was open |

**The pass rule.** The step passes when it ran: the gate was live, `calls` is above 0 and `reach_thrusts` is above 0, in that order. A count below 0 fails it. `reach_knockbacks` and `reach_asks` are reported and not required, so a run that shows `reach_thrusts` above 0 and `reach_knockbacks=0` is a measurement that the reach did not fire, not a pass of the trait. Reading it: `reach_thrusts` 0 means no polearm thrust landed on a man on foot (the roster, not the trait); thrusts above 0 and asks 0 means the engine never asked for a polearm push; asks above 0 and knockbacks 0 means the tip thrust test failed for every ask.

**Pictures.** One, `hud_roles_spears.png`, next to the log in the run folder, during the melee. The camera is the hero's view; `--steps enter,roles_spears` gives the Seat's higher view.

**What a pass does not prove.** That a push happened: `reach_knockbacks` counts decisions at the seam, and nothing at the seam sees the engine's answer. The stand-in tests run the script against a fake world, so the facts themselves are the game's to show. No real run is recorded here yet.

#### The brace probe (#1652 slice 10, an experiment)

`python tools/run_command_trial.py --steps brace_probe` (and its spear sibling `--steps brace_probe_spear`, below) runs an engine experiment for the braced-spear design, in a custom battle with nobody at the keyboard. It answers one question: when the AI input asks a foot soldier with a pike to brace, does the engine keep him braced? It builds no feature and changes no gameplay outside the trial. The input component, the claim on the soldier's AI input callback and the blow counter exist only for the trial's own army, from the arming to the end of a six-second hold. The step is known by name, not in the list a run with no step list arms, and runs alone or beside `enter`; `SeatTrialSteps.TryChoose` and the wrapper's `normalised_steps` refuse it beside any other step, the other roles steps and its sibling included, because it fields armies of its own. Like the roles steps it turns the two Troop Roles switches on in memory for the run (`NamedIn`); the probe does not depend on them, and a run's `taom.troop-roles.*` check lines are judged as in any run.

**The armies.** The trial's hero commands 40 `gundabad_guardian_of_the_tower` (Pale Uruk War-Pike). Its only battle set is one `isengard_pike_b` and nothing else, so it has no shield and no mount, and the pike is crafted from the `Pike` template, which lists `TwoHandedPolearm_Bracing`; the Armory lists the pike's blade and handle under that description (`weapon_descriptions.xslt`), so the pike carries the `polearm_bracing` usage (`Agent.CanPerformBrace` asks for a weapon with a no-mount passive usage, and no mount and no shield). The other pike troop, `gundabad_veteran_spear_warrior`, has three battle sets: one with `isengard_pike_a`, two with `taom_ph_gundabad_spear_a03_t5` and a sword. Whether that placeholder braces was not read, and each soldier gets one set at random, so the war-pike's single set is the cleaner probe. The enemy is 40 `rohan_eastemnet_elite_lancer`, the cavalry of the roles battle. The ids are in `SeatTrialRoster` (`BracePlayer`, `BraceEnemy`), and the start is refused when the game lacks one of them or one of the two cultures.

**The spear sibling, `brace_probe_spear`.** The first run (table below) showed that the pikemen were already braced before the probe touched them, so the toggle was never sent and the case that matters stayed open: a spear whose first usage is a plain thrust and whose bracing usage is an alternative one. The step is the same experiment, in the same rows list, with the same handler (`CommandTrialScript.RolesSteps` maps both names to `BraceProbe()`), the same rules and the same enemy; only the roster differs, chosen by step name in `SeatTrialRoster.PlayerFor` (`BracePlayerSpear`). It runs alone or beside `enter`, never beside its sibling or any other step.

- **Troop:** 40 `gundabad_spear_warrior` (Pale Uruk Spearman, `troops_gundabad.xml`). Its only battle set holds `Item0` = `taom_ph_gundabad_spear_a02_t4` and no other weapon slot, no shield, no horse. `gundabad_guard` (Pale Uruk Impaler) carries the same single item, so either would do; the spearman is the plainer choice. No other culture was needed.
- **Item:** `taom_ph_gundabad_spear_a02_t4` (`placeholder_weapons/ph_items.xml`), template `TwoHandedPolearm`, a placeholder blade and the Armory handle `wm_gundabad_spear_a02_handle`. The blade is listed (`ph_weapon_descriptions.xslt`) under `OneHandedPolearm`, `TwoHandedPolearm`, `TwoHandedPolearm_Couchable` and `TwoHandedPolearm_Bracing`, and not under `TwoHandedPolearm_Thrown`. The handle is listed under the same four in the Armory's `weapon_descriptions.xslt`.
- **Usage order:** `Crafting.cs` (v1.5.7, the loop at line 579) adds one usage per weapon description of the template, in the template's order, for each description whose list holds every piece used. The template's order is `OneHandedPolearm`, `TwoHandedPolearm`, `TwoHandedPolearm_Couchable`, `TwoHandedPolearm_Bracing`, `TwoHandedPolearm_Thrown` (Native `crafting_templates.xml`), so the item carries four usages: a one-handed thrust (first, and not an alternative), the two-handed thrust and swing, the couched lance, and bracing fourth (`polearm_bracing`, flagged `passive_usage`, `requires_no_mount`, `requires_no_shield`). The usage names are the item usage sets the description features name; they are inferred from `item_usage_features` and show in the log's `usage_names` on the first run. Bracing is therefore an alternative usage, but the fourth and not the second, so one toggle may not reach it. That is why the component retries (below). `BraceProbeRosterTests` pins the data and the template order.
- **Why not `wm_gundabad_spear_a01`:** an earlier survey found its blade missing from the bracing list, so it cannot brace.

**What it does.**

1. Waits for the battle, then 4 s. Orders every company of the player's team to hold where it stands, in a line, facing the enemy (no charge). The first order also adds the probe's mission logic.
2. Waits 3 s for the line, then chooses up to 12 probes: the soldiers on foot, human and AI controlled (never the hero) who stand nearest the enemy riders.
3. Reads the distance from the nearest probe to the nearest enemy rider once a second. When it is 40 m or less, it arms the probes: the input component goes on each soldier and `AiInputCallbackClaims` claims his AI input callback under its own owner bit. If the riders do not come within 40 m in 50 s the step fails with `why=never_armed`.
4. Just before the arming, in the same tick and before any component or claim, reads the three pre counts (below): what the AI did alone. For 6 s, while armed, the component asks for the alternative weapon toggle (unless the wielded usage already is the bracing one, which the toggle would switch off) and strips the soldier's move, attack and defend input and his input vector, so that he stands. If a second after a toggle the usage still is not the bracing one, it toggles again, at most 3 toggles a soldier in all (`BraceProbeInputRules.ShouldToggle`); the main thread tells each component its soldier's usage every mission tick, so a toggle that worked is not followed by a retry that would switch it off. Once a second the main thread reads the facts below, keeps the highest of each, and writes one `[BraceProbe]` log line with the counts of that second. `hud_brace_probe.png` is saved 2 s after the arming.
5. Disarms: the components go quiet, every claim goes back and the components leave the agents. A failed step, an aborted script and the mission's end give the claims back as well. Writes the verdict line.

**The line.** `[SeatTrial] step=<brace_probe|brace_probe_spear> result=<PASS|FAIL> probes=<n> can_brace=<n> toggled=<n> pre_usage_is_brace=<n> pre_passive_met=<n> pre_action_passive=<n> usage_is_brace=<n> end_usage_is_brace=<n> passive_met=<n> action_passive=<n> mount_hits=<n> armed_seconds=<s.s> nearest=<m.m> pictures=<n>`. A failed step starts its facts with `why=<reason>`. Each count except the pre counts and `end_usage_is_brace` is the highest of the looks of the hold, so a soldier who braced for a second and then let go still counts.

| Fact | Meaning, and the engine member it reads (v1.5.7) |
|---|---|
| `probes` | Soldiers armed |
| `can_brace` | `Agent.CanPerformBraceCached`: no mount, no shield and a weapon with a no-mount passive usage. Zero means the data or the roster is wrong, not the engine |
| `toggled` | Toggles the components added in all, the retries included, so it lies from 0 to 3 times `probes`. Counted by the components themselves, so it is zero when the engine never called them (see `called` in the log) |
| `pre_usage_is_brace`, `pre_passive_met`, `pre_action_passive` | The same three reads as below, taken once at the arming moment, before the components are attached and before any claim. They separate "the AI did it" from "the probe did it": a pre count equal to its maximum means the AI already stood so with no input of ours |
| `end_usage_is_brace` | `usage_is_brace` at the last look of the hold, where `usage_is_brace` stays the maximum. A maximum above the end count means the usage was dropped |
| `usage_is_brace` | The wielded weapon's current usage is a passive one: `MBItem.GetItemIsPassiveUsage(agent.WieldedWeapon.CurrentUsageItem.ItemUsage)`, the engine's own test in `MissionAgentStatusVM.IsPassiveUsageActiveWithCurrentWeapon`. A pike's other usages are not passive, so on foot this is the bracing usage |
| `passive_met` | `Agent.IsPassiveUsageConditionsAreMet`, the engine's flag that the conditions for the passive usage hold now (the status panel asks it for the brace prompt, and also requires that the player is not in walk mode) |
| `action_passive` | `Agent.GetCurrentActionType(1)` is `ActionCodeType.PassiveUsage` (32); channel 1 is the upper body. The log's `action_passive_ch0` is the same on channel 0, in case the pose plays there |
| `mount_hits` | Blows of a probe on an enemy mount or an enemy on a mount, while the engine said the probe was doing a passive attack (`Agent.IsDoingPassiveAttack`, the test `Mission.cs` and the damage models use). The blow's collision data carries no passive flag, so this is the closest the engine gives. The log's `mount_blows` is every such blow, passive or not |
| `armed_seconds`, `nearest` | Real seconds armed; the smallest distance in metres between a probe and a rider seen over the watch |

The log line each second while armed is `[BraceProbe] t=<s> probes= can_brace= usage_is_brace= passive_met= action_passive= action_passive_ch0= toggled= called= mount_hits= mount_blows= usage_names=`, written at INFO: `called` is how many soldiers' callbacks the engine has run at all, `usage_names` is the comma list of the distinct current item usages of the probes' wielded weapons (at most 4), so the log shows which usage a spear is in before and after each toggle, and the line is the time course the verdict line hides. Mounts that reared are not counted: a mount's rear is readable (`GetCurrentActionType(0) == ActionCodeType.Rear`, `Agent.cs:4823`, and `BlowFlags.MakesRear` marks a blow that makes one), and the probe does not look at mounts' actions; it can be added if the answer needs it.

**The pass rule.** The step passes when at least one probe was armed, the probes were armed for at least 3 s, and every count lies from zero to the number of probes (`toggled` to three times that, the blows from zero), in that order. The brace counts are never a requirement: an AI that never braces is the result. A failed step names `why=no_probes`, `why=never_armed` (the riders never came within 40 m, or the distance was never a number), `why=armed_short`, `why=claim_refused` (no soldier could be armed) or `why=counts`.

**How to read the outcomes.**

| Outcome | Reading |
|---|---|
| `toggled` and `usage_is_brace` stay high in the log lines to the end, `passive_met` and `action_passive` are above 0 | The engine keeps an AI soldier braced once the input asks. Build the input-claim design |
| `toggled` is high, `usage_is_brace` is high in the first lines and 0 later | The toggle works and something drops it at once (native AI, a weapon switch, the movement strip). The lines say how soon. The design needs the component to ask again, or another seam |
| `toggled` is high and `usage_is_brace` is 0 in every line | The engine ignores the toggle written through the AI input callback |
| `called=0` | The engine never ran the callback for these soldiers: the claim did not work for AI soldiers of this kind, and the input seam is closed |
| `toggled=0` with `called` above 0 | The usage was already the bracing one at the arming (see `usage_is_brace` in the first line, and the `pre_` counts), so the AI braces on its own |
| `toggled` above `probes`, `usage_is_brace` still 0 | The retries fired and none reached the bracing usage. The `usage_names` of the lines say where the toggles went: a spear has four usages, so a toggle may step to the next one and not to bracing |
| `can_brace=0` | These soldiers cannot brace: the weapon has no bracing usage, or a shield or a mount is carried. A data finding, fix it before reading anything else |
| `action_passive` above 0 and `mount_hits=0` | The stance shows and no braced blow landed in six seconds. The riders may not have reached the line: read `nearest` and `mount_blows` |

**Runs.**

| Run folder | Step | Verdict facts | Reading |
|---|---|---|---|
| `E:/Temp/command-trial-runs/20261129-094335` | `brace_probe` | `probes=12 can_brace=12 toggled=0 usage_is_brace=12 passive_met=12 action_passive=12 mount_hits=4` | AI pikemen who stand still are already braced, with no toggle sent. The pre counts did not exist yet, so the run could not say how soon after the hold order they braced. The case that matters, a spear with an alternative bracing usage, was not tested: that is `brace_probe_spear` |
| `E:/Temp/command-trial-runs/20261129-101020` | `brace_probe_spear` | `probes=12 can_brace=12 toggled=16 pre_usage_is_brace=12 pre_passive_met=12 pre_action_passive=12 usage_is_brace=12 end_usage_is_brace=7 passive_met=12 action_passive=12 mount_hits=8` | AI spearmen with no shield who stand still are braced before any toggle (`usage_names=polearm_bracing`, the spear's fourth usage, chosen by the engine's own AI). At contact five went to `polearm_block_long_shield_swing_thrust`, and 16 toggles did not bring them back |

**What the two runs settle.** The engine's AI braces by itself when the soldier has no shield, his polearm has the bracing usage and he stands still. The input-claim design is dropped: it is not needed before contact and does not hold a soldier in the brace after it. An AI spearman does not brace when he carries a shield (the usage requires none), when his formation moves, or when his spear has no bracing usage.

**Pictures and what a pass does not prove.** One, `hud_brace_probe.png`, next to the log in the run folder. The camera is the hero's view; `--steps enter,brace_probe` gives the Seat's higher view. A pass proves the probe ran, not that bracing works, and the stand-in tests run the script against a fake world, so each count is the game's to show. `brace_probe_spear` ran in the game once (run `20261129-101020`, above).

### The thousand-soldier steps (frame time)

`python tools/run_command_trial.py --steps roles_thousand` measures the frame time of a large battle with the roles on, and `--steps roles_thousand_off` is its control with the roles off. Run each in a game of its own and compare the two `[SeatTrial] step=` lines; one pair is not enough, because two runs of the same step differ by about a millisecond a frame (see "Performance").

**The armies.** The hero commands 500 Gundabad troops, the ids of the roles battle: 130 `gundabad_grunt`, 70 `gundabad_sword_warrior`, 100 `gundabad_brute`, 100 `gundabad_veteran_spear_warrior`, 34 `gundabad_veteran_berserker`, 26 `gundabad_bolgs_ironfang`, 26 `gundabad_archer` and 14 `gundabad_tracker`. The enemy is 500 Rohirrim: 100 `rohan_eastemnet_elite_lancer`, 150 `rohan_eastfold_veteran_bowman` and 250 `rohan_edoras_veteran_swordsman` (`SeatTrialRoster.ThousandPlayer`, `ThousandEnemy`). The riders are few because a rider takes two engine slots.

**The switches.** Both steps turn [Large Battles](large-battles.md) on at 2,000 slots in memory (`LargeBattlesSettingsProvider.TrialOn`), so all 1,001 soldiers stand at the start whatever the Battle Size option says; the log line `[LargeBattles] battle size 400 -> 1001` shows it. `roles_thousand` turns the roles on as the other roles steps do. `roles_thousand_off` turns every Troop Roles switch off (`TroopRoleSettingsProvider.TrialOff`, which wins over `TrialOn`), so the mission gate reads `eligible=False`. No settings file is written, and `CommandTrialRun.Close` gives every switch back.

**What it does.** It waits 6 s after the deployment ends, takes `hud_roles_thousand.png`, waits 2 s more, orders the charge, and then counts the length of every frame for 120 s or until a side has lost 70 percent. A frame's length is the time between two screen ticks on the trial host's own stopwatch (`ICommandTrialHost.RealSeconds`), not the frame time the engine hands the tick: the first four runs used the engine's value, which stops at 66.7 ms (one fifteenth of a second), so a longer stall was cut short ("Performance"). The first counted frame starts at the screen tick after the charge order, so neither the picture nor the order is a measured frame. The counts and the live soldiers are read once a second. `watched=` is still summed from the engine's frame time.

**The line.** `frames`, `fps`, `frame_mean_ms`, the marks `frame_p50_ms`, `frame_p95_ms` and `frame_p99_ms` (the time that share of the frames stayed under, to a whole millisecond), `frame_slowest_ms`, `frame_slowest_at` (the stopwatch seconds after the charge at which the slowest frame began, to set it beside the log's times), `frames_over_33ms` (frames under 30 a second), `soldiers_peak` and `soldiers_mean` (live soldiers of both sides over the once-a-second reads), then the timed work of the roles (`rally_total_ms`, `drift_total_ms`) and the armies at the end.

**The pass rule** (`ThousandTrialRules.FirstUnmet`). The step is a measurement: no frame time fails it. `roles_thousand` needs the gate open and blows at the damage hook; `roles_thousand_off` needs the gate closed (`why=roles_on` otherwise, because it would measure the same thing twice). Both need frames and a field that held 900 soldiers at one read (`why=field`: the battle size kept part of an army back).

**The large battle** (`--steps roles_full`, #1690) is the same watch over the most that the default slot budget of 2,000 holds: 950 Gundabad troops on foot (250 `gundabad_grunt`, 150 `gundabad_sword_warrior`, 200 `gundabad_veteran_spear_warrior`, 100 `gundabad_spear_warrior`, 70 `gundabad_veteran_berserker`, 60 `gundabad_bolgs_ironfang`, 120 `gundabad_archer`) against 900 Rohirrim (95 `rohan_eastemnet_elite_lancer`, 250 `rohan_eastfold_veteran_bowman`, 255 `rohan_westfold_veteran_2h_axeman`, 300 `rohan_westmarches_veteran_spearman`). Every man but the riders has a [role effect](role-effects.md), so it is the battle in which the effects cost the most. It needs a field of 1,700 soldiers. Its control is the same step with every effect row (`bleed`, `sunder`, `stun`, `suppress`, `demoralize`, `slow`) and the `careers` block taken out of the deployed `troop_roles.json`. With the `careers` block left in, the gate of the effects stays open and each hit still pays for it. The option Enable Role Effects is no control, because a trial reads it as on. The line of the step, and that of `roles_thousand`, says which one a run was: `effects=on` with `effect_hits=` and `effects_total_ms=`, or `effects=off`.

## How to give a culture its roles

1. Run `python tools/troop_roles.py --report <troop file token>` and read the role each troop gets from its
   kit.
2. Add `overrides` rows for the troops that are berserkers or shieldbearers, or whose weight should differ, or that hold one of the hand-assigned functions (each passes the tool's kit rule).
3. Add the culture's row under `cultures` with its multipliers, and its `specialties` member; a bandit culture of the same troop file gets the same member, the same `sway` row and `bannerAura`, and the same `conditional` entries, written the same way (the check compares them as written, because the game refuses an entry with a note key).
4. Run `python tools/troop_roles.py --apply`, then the tool's tests and the C# shipped-data tests.
5. No code changes are needed.

## Performance

- While no mission has opened the gate, a hook costs one static read and one volatile bool. While it is
  open, a blow costs one interlocked add, up to two lock-free cache reads by reference (the attacker's
  profile and the victim's, also for a troop with no row), and the checks of the traits it has.
- The damage hooks do no allocation, logging or service lookup once the cache is warm. A character seen for
  the first time on a blow is resolved on the calling thread, which allocates and takes the cache's lock; the
  gate and every agent build warm the cache, so that is rare. Each event that a check line counts costs one
  to four interlocked adds. The off-main allocation is stated from code reading, not measured: the same
  holds for the "Allocates" column of every cost table in this doc.
- A knockdown decision for a troop with a knockdown chance reads `Agent.MovementVelocity`, a native call.
- The team board costs two ticks a second, a blow of a dynamic profile about 8 managed reads for each side with a rule, and a nerve ask one flag test for a troop with no nerve trait; the table under "The team board, dynamic conditions and Last Stand" has each piece.
- The aura pulse (the rally and, since #1652 slice 7, the auras) pulses each source once a second, with at most 8 nearby-agent queries a frame for all
  sources together, ONE query for each source however many auras it gives, and a radius cap of 15 m. A melee or charge boost costs the damage hook two bool tests while no source of that kind exists and a few array reads otherwise; the table under "The support role and auras (#1652)" has each piece. A query is one native call for every 40 allies it returns,
  under the engine's process-wide nearby-agent lock, and then a few managed reads for each ally. Sources are
  spread over the tenths of a second. Sources that register during deployment are all overdue when the battle starts, so the pulse gives them new
  phases at the battle's first tick (`RallyPulseScheduler.Restart`); before that fix they fell due in groups of 8 in one frame and stayed in step.
- A culture that routes by function adds one function lookup (two string hashes) each time the engine moves
  a unit between formations (`Formation.AddUnit`, `RemoveUnit`).
- Morale by tier adds one tier calculation when the engine asks whether a soldier can panic.
- Morale sway costs a bool test a frame when the data has no sway row. With one it walks at most 64 soldiers a frame, each soldier about once in two seconds, and adds two profile reads to each death and, for a culture that rages, a few reads to a melee blow; the table under "Morale sway and Slay the Chieftain (#1652)" has each piece.
- A bane costs the damage hook one bool test while the data has no rule, and three managed reads and a mask test with one; the weapon item is read only for a victim of a bane race ([cost table](#bane-weapons-and-poisoned-missiles-1652)). A poisoning hit costs the hit callback one lock and a few stores, an idle frame two volatile reads, and the tick at most 128 entries once a second.
- A set spear or a reach adds three reads to `BlowOf` for the holder only. Every hit on a man on foot reaches the `CanWeaponKnockback` hook, which tests managed arguments and reads the profile cache only for a melee polearm thrust that hit with the tip; the rear hook runs for a hit on a horse only ([cost table](#spears-that-matter-set-spear-and-reach-1652)).
- The marksman trait adds one static read, one flag and one cache read to each stat update of a human, and for a troop that has it up to seven multiplications, two reads of the weapon in his hand and one interlocked count. The engine's managed callers update a soldier's stats on events (a weapon, a mount, each shot and reload: `Agent.cs:1733`, `:1749`), not each frame; how often the native side asks was not decompiled. When the gate opens the mission walks its agents once and asks one stat update of each marksman (one run of the stat model for each archer on the field, on that one frame), and none after that. The range percent (#1680) adds one call of a pure function to the stat update of a marksman with a ranged weapon in hand: one compare for a troop with no range percent, and up to six compares, two divides and one multiply for a longbowman. In the walk at the gate it adds two native range reads for each longbowman with a missile weapon in hand, up to the first whose range grew.
- The spawn models run once per spawn batch; the encyclopedia text is built when a page opens.

Measured in three custom battles of 300 soldiers (the runs table): 10 to 13 damage-hook calls a second. In
run `20261129-011026` the rally work of nine sources took 20.1 ms in total over 118.8 s and 886 pulses, and
1.911 ms in its slowest frame. In that run the nine sources pulsed in the same frame, and the first such frame also paid
for the first run of the code. Slice 1 spread the sources over tenths of a second, and run `20261129-015912` showed the total falling (20.1 to 15.6 ms)
with the slowest frame rising (1.911 to 2.580 ms), so the slowest frame is an outlier whose cause is not known. `slowest_at=` on the rally line records when it happened, so the next run can
be compared with the battle's events.

**The battle of 1,000 soldiers** (2026-11-30, branch builds of trunk `14dd08354`, 1,001 soldiers on the field at the start, `battle_terrain_a`, the steps of "The thousand-soldier steps"). Each row is one battle; the frame time is the whole frame, rendering included, from the charge to the end of the watch.

Timed by the step's stopwatch, the picture and the charge order left out (the method the step has now):

| Run folder (`E:/Temp/command-trial-runs/`) | Roles | Mean frame | 95 percent under | 99 percent under | Slowest | Frames over 33 ms | Soldiers alive, mean |
|---|---|---|---|---|---|---|---|
| `20261130-170442` | on | 9.0 ms (112 fps) | 13 ms | 16 ms | 746.3 ms | 6 of 11,964 | 836 |
| `20261130-170940` | off | 9.1 ms (110 fps) | 12 ms | 14 ms | 47.8 ms | 3 of 13,311 | 822 |
| `20261130-171247` | off | 8.5 ms (117 fps) | 11 ms | 13 ms | 42.4 ms | 2 of 12,346 | 836 |
| `20261130-171538` | on | 8.3 ms (120 fps) | 11 ms | 12 ms | 35.8 ms | 1 of 14,441 | 862 |

The two runs with the roles on average 8.65 ms a frame and the two with them off 8.8 ms. Two runs of the same step differ by 0.6 to 0.7 ms, so the frame cost of the roles is smaller than what this test can see. The work the roles time themselves agrees: the aura pulses took 165.4 ms and 252.5 ms in total and the morale sway 28.4 ms and 39.1 ms, over 106.5 s and 120.5 s, which is about 0.2 percent of the battle, or about 0.02 ms of a mean frame. The damage hooks saw 3,995 and 4,575 calls, about 38 a second; their time is not measured by itself.

One frame of 746.3 ms stands in the first run with the roles on. Three more runs with the roles on (a branch build of trunk `94344bab0`) looked for it, with the time of the slowest frame on the line (`frame_slowest_at`, seconds after the charge):

| Run folder | Mean frame | 99 percent under | Slowest | Slowest began | Frames over 33 ms |
|---|---|---|---|---|---|
| `20261130-172759` | 9.4 ms (107 fps) | 15 ms | 78.4 ms | 27.0 s | 8 of 12,871 |
| `20261130-173111` | 8.3 ms (120 fps) | 12 ms | 39.4 ms | 28.5 s | 1 of 14,490 |
| `20261130-173418` | 8.3 ms (120 fps) | 12 ms | 47.9 ms | 21.4 s | 2 of 13,238 |

The long frame did not come back: in five runs with the roles on it stands once, and the maintainer set it aside as a one-time event (2026-11-30). Its cause stays unknown. In these three runs the slowest frame began 21 to 29 s after the charge, about when the two armies meet (the first blow lines of the three logs are within two seconds of it), and it is about as long as the slowest frame of the runs with the roles off (42.4 and 47.8 ms). Those two runs were made before the line carried the time, so nothing shows that their slowest frame fell at first contact too: the lengths are alike, about 40 to 80 ms, and that is all the data says. In both sets the first game start after a build is the slowest run (746.3 ms; 78.4 ms and a mean of 9.4 ms), which is one more reason not to read a single run.

Four earlier runs used the step's first method, the frame time the engine hands the screen tick, with the picture's frame and the charge order's frame inside the count. Their means agree with the table above (roles on 9.5 and 10.2 ms, off 9.0 and 10.7 ms; run folders `20261130-155825`, `-160133`, `-160449`, `-160803`). Two of them reported a slowest frame of exactly 66.7 ms, one fifteenth of a second, and the stopwatch then showed a frame of 746.3 ms, so the engine's value stops at 66.7 ms (the native side was not decompiled). Their slowest-frame numbers are not used.

What this does not show: one machine, one scene, one pair of cultures, eleven battles; no battle past 1,001 soldiers; no siege and no campaign battle; no co-op session. A battle differs from the next (who dies when), so a cost under about a millisecond a frame needs many more runs to measure.

## Changelog

- 2026-11-28: first build (#1649). The classifier tool and the generated roles; the core resolver and
  cache; the damage traits and two strike magnitude models; hero roles; morale by tier; the rally aura;
  stamina by role; formations by role with two spawn models and Patch179; the encyclopedia line; the check
  lines; the troop `gundabad_mountain_troll`.
- 2026-11-29: slice 3 of #1652. The team battle board, seven dynamic `when` keys, the `holdNerve` trait (Last Stand), the `board`, `nerve` check lines, `dynamic=` on the damage line,
  fog off unless the data sets `fogFrom`, and the time of the slowest rally frame (`slowest_at=`).
- 2026-11-29: slice 4 of #1652. Five more fields on the `resist` row (knockdown, knock-back, dismount, stagger, fear), their seams in the two agent stat models, the two damage models and the dread pulse, the `taom.troop-roles.resist` check line, `knock=`, `stagger=` and `fear=` on the roles battle's verdict line, and the `roles_outnumbered` trial step.

- 2026-11-29: slices 5 and 6 of #1652. A culture's `sway` block: per-death loss and gain by culture and numbers (`CalculateMaxMoraleChangeDueToAgentIncapacitated` in the two TAOM morale models), a capped round-robin morale drift, and Slay the Chieftain (one pass over the fallen general's team, or a timed melee rage); the `taom.troop-roles.sway` check line and four more facts on the roles battle's verdict line.

- 2026-11-29: slice 7 of #1652. The `support` function (by override only) and the `auras` trait (morale, melee, charge and stamina recovery for allies in a radius, growing in steps while the source lives), a culture's `bannerAura` for the soldier who carries its standard, one aura pulse for the rally and the auras (`AuraPulse` replaces `RallyPulse`), a per-mission table of timed boosts, `StaminaHooks.RegenBoost`, the `taom.troop-roles.aura` check line and three more facts on the roles battle's verdict line; and the drift's upper bound is now `board.driftCeiling` (100 by default) and no longer the soldier's own initial morale.
- 2026-11-29: slices 8 and 9 of #1652. The `banes` block (a weapon deals listed races a percent more damage: a bool, the victim's race against a 64-bit mask, then a per-item cache keyed by the item object, as one more factor in `ScaleDamage`), the `poison` trait and `resist.poisonPercent` (a poisoning missile hit is posted from `OnScoreHit` into a 128-entry store and ticked once a second on the main thread through `Agent.Health`, never below one), a second mission behavior `TroopRoleHitLogic`, `bane=` on the damage line and the verdict line, the `taom.troop-roles.poison` check line, `poison_hits=` and `poison_health=` on the verdict line, and two encyclopedia lines.
- 2026-11-29: slice 10 of #1652. The `setSpear` trait (a still foot spearman's polearm thrust does more damage to a charging rider or mount and may rear the mount: one more factor in `ScaleDamage` and one added expression in each damage model's `DecideMountRearedByBlow`) and the `reach` trait (a polearm tip thrust adds knock-back penetration and may push, through `CanWeaponKnockback` and `GetKnockBackPenetration`; a thrust that missed with the tip does more damage), the `taom.troop-roles.spear` check line, `set_blows=`, `rears=` and `reach_knockbacks=` on the verdict line, and five encyclopedia lines. No AI input: the two brace probes showed the engine's AI braces a shieldless spearman who stands still, and does not hold the brace through a toggle.
- 2026-11-29: slices 1 and 2 of #1652. The pulse spread of slice 1; the static conditions (light, weather, ground, siege role), the `might` and `resist` traits, `conditional` rows, the home-ground and sun-and-shadow data.
- 2026-11-29: the deep review of #1652 ([RCA](../reviews/rca-troop-roles-phase2-2026-11-29.md)). `wielderCultures` on a bane rule (the elven arrow bane reached Gondor and Umbar archers); the bane item cache emptied at each mission's end; a mount's kill gain goes to its rider's culture; only a killed or struck-down general marks the leader dead; `RallyPulseScheduler.Restart` at the battle's first tick; `first_ms=` and `nearby=` on the rally line, and `slowest_ms=` no longer counts the first pulsing frame, so its values before and after this date do not compare.
- 2026-11-29: the AI part of slice 10, on the maintainer's word. `BehaviorSetSpears`: an AI formation with enough spearmen stands in a square while horse ride at it; the MCM option `AI Spearmen Stand Against A Charge`; `ai_braces=` on the spear line. Also on his word: the sway walker skips a soldier when his team's list shrinks on another thread during the read, and aura rows past the 16 a pulse carries are counted (`rows_dropped=` on the aura line) and logged once a mission.
- 2026-11-29: the outside review (Gemini, two blind runs; [RCA](../reviews/rca-troop-roles-phase2-2026-11-29.md) "Outside review"). A role charge's knockdown chance is lowered by the victim's knockdown resist (the roll answers before the engine's rule that reads the resistance, so the resist never counted against it); the set-spears behaviour weighs nothing while a braced wall of the Culture Doctrine runs the formation and is not handed out in a siege; a stand-down of the board, the sway or the poison clears its state, and a poison stand-down fails the poison line; `slowest_at` is 0 when no second frame pulsed.
- 2026-11-29 (the evening review: three lenses and the outside reviewer): ten guard overrides on spear and shock troops removed and four goblin elites added; `guard` added to two shield-wall rows; the `braced` row is a pierce resist; rows for Khand, Abanissa and five bandit cultures; the square outweighs the all-out charge; the behaviour keeps out while a braced wall is armed.
- 2026-11-29 (evening, on the maintainer's word): the `braced` condition key; the screen mode of the set-spears behaviour; identity rows for every culture, with mountain, snow and steppe for the dwarves; one guard override for each culture and the berserkers by name; a role charge declines a blow that did no damage (the parry probe).
- 2026-11-29 (night): the ring. A screen is a ring round the guarded archers when the spearmen can close one, with the archers in its middle, and a line 10 m in front otherwise; the square also forms when the horse charge the archers; a ring counts as braced. The trial step `roles_screen`. Eight game runs chose the ring.
- 2026-11-30: the ring rebuilt from the engine's own `BehaviorDefensiveRing` after a review (own lenses and two outside runs): its size, its place (a circle's order position is its front rank), a fixed facing, the archers' block centred, a re-size when a count changes, a charge at the archers sets the spears only at their post, one ring for one body of archers, no orders on cancel to a formation the player holds; `ai_rings=` on the `roles_screen` line. Eight more runs.
- 2026-11-30 (the frame time steps, #1649): `roles_thousand` and its control `roles_thousand_off` field 500 against 500 and time every frame of the watch; eight game runs found no difference in the mean frame between the roles on and off. A review found the first method (the engine's frame time) capped at 66.7 ms and with the picture's frame inside it, so the step times frames with a stopwatch; one stall of 746 ms in one run with the roles on did not come back in three more runs, whose lines carry `frame_slowest_at` ("Performance").
- 2026-11-30 (evening, on the maintainer's word): every function has a trait of its own. The new `marksman` trait (reload speed and missile spread, a post-pass in the two agent stat models on values the engine writes afresh at each stat update, so it asks for no stat update of its own after the one each marksman gets when the gate opens), the rows for the bowman, the horse archer and the melee cavalry, the `taom.troop-roles.marksman` check line and two encyclopedia lines. Until then 279 of 1,123 troops had no trait from their function.
- 2026-11-30 (evening, on the maintainer's word): the beast function and the weights extra heavy and colossal. The tool gives a troll (by race) and the mumak and war elephant troops (by mount) the beast role; `bonusVs.beastPercent` replaces the troll races on the spear row, and a rider, a mount and a beast are one bonus. Three trolls of the troop files had no role before; the review found four more troll characters in other files and the tool now reads those too ([RCA](../reviews/rca-troop-roles-beasts-2026-11-30.md)).
- 2026-11-30 (night, on the maintainer's word): the war beast troops have a charge, +30% damage between 2 and 4.5 m/s, and a war beast's trample takes it (`TroopRoleHooks.TrampleCharge`; the hook steps aside in a Fords of War match, where the damage model gives it). As shock cavalry the mumak and war elephant troops had a charge for the rider's weapon only. A troll has no charge. The numbers of the beast rows come from an analysis and two review waves: the two weights lose their stamina rows and go to knockdown resist 100, and the beast row has no dismount resist ("Why the beast rows have these numbers" under "Current Values"; record: [RCA](../reviews/rca-beast-charge-2026-11-30.md)). The horse archer row loses its 15% accuracy and reloads 10% faster.
- 2026-11-30 (later, on the maintainer's word): the three points the ring review left open. The archers inside a ring run a behaviour of their own, `BehaviorShelterInRing`, with its own sergeant line and F6 line. The states of `BehaviorSetSpears` moved into the pure `SpearBraceMachine`. The ring counts the spearmen in the arrangement, not the detached ones. Cost: as before for archers (one walk of the team's formations in each AI tick, now in the shelter behaviour); a ranged formation that is also a spear formation walks them once more. Every formation carries one more behaviour object, and weighs it with a few flag reads in each AI tick. The installer adds the spear behaviour first: with every weight at nothing the engine runs the first behaviour in the list (`FormationAI.cs:172-201`), and that must not be the one whose activation squares a formation up. Game run 20261130-053822 (`roles_screen`, build 9b86934fc with this change): PASS, one ring, the spearmen in `BehaviorSetSpears` (Circle) and the archers in `BehaviorShelterInRing` (Square) from second 30, 30 of 30 archers alive, 17 of 60 riders lost. The archers' two texts were not seen on a screen: the run's side is the AI's.
- 2026-11-30 (night, #1670 slice 1a, on the maintainer's word): culture specialties. A culture row names the roles its kingdom is known for with a tier, specialist (x1.3) or legendary (x1.5), and the tier's factor replaces the culture's own factor for that role. 24 culture rows carry the member; the old functions factors they cover are gone, so Gundabad's shock and berserker numbers stay and the lancers of Rohan, Rhun and Harad, Gundabad's shock cavalry and Isengard's shock troops and berserkers rise. `troop_roles.py --check` refuses a specialty that reaches no troop, a bandit culture whose member differs from its parent's, and a name that is no role. The pages that show the tier are slice 1b.
- 2026-12-01 (#1670 slice 1b, on the maintainer's word): the specialty pages. A troop's encyclopedia page has a row under the Role line, "Legendary role" in orange or "Specialist role" in purple, with the tiered parts first in its hover; a kingdom's page has a "Specialist roles" section, one row for each tier its culture uses (`EncyclopediaKingdomSpecialtyMixin`). Both read `TroopRoleResolver.SpecialtiesOf`, the lookup the battle scales by. Six new keys wait for the lead's language pass.
- 2026-12-01 (#1670 slice 2, on the maintainer's word): the assassin mark. 74 troops the maintainer named keep their roles and add one row, might +15% melee and missile, armour piercing 0.15 and reload 10% faster, times the tier their culture gives the mark: specialist for Gondor, Harad and Mirkwood (x1.3), legendary for Dol Guldur (x1.5), one for the others. The troop page shows "Assassin" in orange under the Role line, and a kingdom page lists it among the specialist roles. The trolls are left out, because Troll Strikes owns a troll's swing damage. `troop_roles.py --check` and a C# gate refuse an id with no generated role, an id named twice and a troll.
- 2026-12-01 (#1670 slice 3, on the maintainer's word): the war machine. The nine chariot troops of Rhun and Erebor take the function `machinery` from their mount (`classifier.mountRoles`, a row with a function and no weight) and keep their kit's weight. Two new traits: `ramCharge` (+100%, at Rhun's and Erebor's specialist 1.3 a horse charge does 2.3 times the engine's damage) and `mountWeakness` (+200%: a missile does 3 times its damage to a chariot's animal; never scaled). The pages read "War Machine" with two trait lines; the damage line gains `ram=` and `mountweak=`. No game run.

- 2026-12-01 (#1670 slice 5, on the maintainer's word): 25 more guards, for 40 in all: 4 in Erebor, 2 each in Isengard, the Blue Mountains, Rivendell, Lindon, Mordor and Dol Guldur, 6 in Gondor and 3 in Rhun. Each was a foot line troop with a shield in every battle set, and the tool changed only those 25 rows. Rivendell and Lindon have guard as a specialist specialty. The merged missile ward is held to 0.75 (`TraitValidator.MissileWardMax`): four heavy guards of Erebor and the Blue Mountains go from 0.88 to 0.75, and no troop without a tier changes. Doc corrections from the slice reviews: the assassin's might in a Fords of War match also reaches a creature mount's scripted blows; a listed troop with no missile weapon still counts on the marksman line; which part of the beast specialty acts on a troll and which on a war beast's rider; the Gundabad wolf rider's melee cavalry specialty acts through might only.
- 2026-12-01 (#1670, the tier 1 review and the outside review): the ram and the mount weakness need the mount to stand on a war machine's item, so a crewman on a plain horse no longer gives it either and a lancer on a free chariot never did. The assassin row is split: every listed troop keeps +15% melee might and armour piercing 0.15 (times his tier), and only the 24 whose function shoots (23 bowmen, one crossbowman) keep +15% missile might and 10% faster reload; the other 50 lose those two, which acted on nothing and printed false lines. A kingdom page names the mark only when it loaded. `troop_roles.py --check` now checks `specialtyTiers`, a guard override's kit (a foot troop that reads line; the 40 shipped guards pass), note keys of a bandit pair, a `cultures` block that is not a table, and the race and mount rows with no game install. The ram line reads "to whatever it runs down". The owed game checks are in `tools/ingame_checks/1670.toml`.
- 2026-12-01 (#1671, on the maintainer's word): four tiers and nine functions. The tiers are uncommon (1.15, green), rare (1.3, purple) and legendary (1.5, orange); `specialist` is renamed `rare` and no factor moves through the rename. Nine functions are coded in full: beast rider, outrider, cataphract, mounted skirmisher, pike, shieldbearer, dual wielder, hybrid archer and longbowman, with five renames (Melee Infantry, Archer, Lancer, Cuirassier, Charioteer). Eight are hand-assigned and empty until the maintainer assigns troops, except Isengard's two pikemen. A creature mount makes its rider a beast rider: 46 troops at first, 49 after the review (the current count is the `beast_rider` rows of `python tools/troop_roles.py --check`), among them the mumak and war elephant troops, which lose the beast row's knock-back resist 50 (it never acted on a rider) and keep their charge, and the four Gundabad warg archers, who keep their reload by an override. The trample charge now needs a beast rider on an extra heavy or colossal mount. Isengard's specialties are the maintainer's list. Each troop tree card shows its role code, and the kingdom selection screen has a Troops section. `troop_roles.py` holds an override of the eight to a kit rule, and, since the review below, a weightless mount row on a character outside `troops/` takes the kit's weight. No game run; checks 20 to 27 are owed.
- 2026-12-01 (#1671, the deep review: four lenses, two outside samples and two refute passes; [RCA](../reviews/rca-role-list-2026-12-01.md)): the role code widgets were copied into the card of `TAOMEncyclopediaUnitPage.xml`, the page the game loads for a troop; the role tool reads a weightless mount row outside `troops/` through the kit read (6 new rows: 3 husk overrides and 3 spider riders), notes its two exempt files, refuses a beast rider or machinery override unless the mount row gives that function, and a beast override unless a race or a mount row fixes the character's role, and parses each file once; a no-weight mount row ridden only by exempt characters no longer counts as ridden, and such characters stay out of the fixed table; the Normal tier colour is pure white; outrider and mounted skirmisher take the field slot Cavalry (the mounted skirmisher was first HorseArcher and moved to Cavalry in the final corrections of 2026-12-01); the hover of a marked assassin has its line; the left column of the kingdom screen stops above the Home button and both columns reset when a kingdom is chosen; a throw in the Troops lookup no longer switches the themed front end off. The in-game look of all of it is owed.
- 2026-12-01 (#1671 slice 2, on the maintainer's word): the three weights, stamina under a tier, and Charioteer and Machinery as two functions. Light recovers stamina at 1.25 (was 1.1) and medium has a row where it had none (stamina 1.0 and 1.05, knockdown resist 10%, stagger resist 8%). A tier or other factor now scales a stamina value above 1 and never a value of 1 or below (`TraitMerge.StaminaScaled`; before, stamina was never scaled and a tier on a light troop changed nothing), which moves the stamina of berserkers and horse archers of the cultures that name a tier for them (table under the slice 2 section). `charioteer` (CH) is the function of the six Rhun chariots and `machinery` (MA, "Machinery") of the three Iron Hills ram chariots, whose mount weakness was set to 300 and put back to 200 on 2026-12-01 (it equals the charioteer's). Khuzait and Rhun raiders name `charioteer` as their rare specialty. Two new English keys wait for the lead's language pass. "Hard to control" for Machinery is owed: no trait can change a mount's handling. No game run; checks 28 to 30 are owed.

- 2026-12-01 (#1671, the maintainer's worksheet and its adjustments): the tiers of 24 kingdoms (32 culture rows) and 311 more hand-assigned troops (overrides 60 to 371), the assassin list 74 to 84 troops (33 shooters), the nine chariots with their own weights, and the Bear-warden as an extra heavy beast. Two tool rules changed: a guard needs a shield in half his battle sets whatever his main weapon (47 guards), and a beast override with a weight is accepted on any troop. Isengard names assassin uncommon now, so its assassins' rows are scaled by 1.15. Tests that pinned the old data were changed to the new values. No game run; the owed checks are 17, 18, 21, 25, 27, 30 and 32 above and the items of `tools/ingame_checks/1670.toml`.
- 2026-12-01 (#1671, final corrections): the mounted skirmisher forms up in Cavalry in the field, so the five mounted skirmishers form up among their own engine class; Machinery's mount weakness is 200 again, on the maintainer's correction: "Prone to breaking means that the machine sometimes doesnt work or breaks down in combat. Machines in this case being like ballista, cannons, whatever else dwarves bring to the fight." (check 31 dropped); the command trial rosters name `rohan_eastemnet_elite_lancer` for the charging riders; the empty `harad_serp_archer` override row is gone (371 rows).

- 2026-12-01 (#1671, the maintainer's four decisions of the night): Dunland's light troops are legendary ("Make Dunland Light Legendary"); the three Iron Hills ram chariots are charioteers ("Rams should be chariots."), so the generated file reads 9 charioteers and no machinery troop and Erebor names `charioteer` legendary; the Bear-warden's role anticipates a bear form that does not exist yet ("Bear-Warden is a future troop that will be able to morph into a bear for combat."); beast riders take HeavyCavalry in the player's field army with the chariots, the lancers and cataphracts move to Cavalry, and a horse archer class troop is never moved to a cavalry slot, so the four Gundabad warg archers stay in HorseArcher. Checks 30 and 33 are owed in a game.
- 2026-12-01 (#1671, the second review): 49 troops that the worksheet moved into a specialised function keep their culture's conditional row again, because each `functions` filter now names the specialised functions of its family (16 culture rows; Cardolan's three knights keep the plain row as cuirassiers); eight troops that changed to another kind of role stay outside, on the maintainer's word ("Go with your recommendations"). `tools/troop_roles.py --check` has a new problem line for a filter that leaves out a troop's specialised function. The tool's parse cache is keyed on the file's content (a rewrite of the same size could serve the old tree and made one test fail in 19 of 300 runs), an override row that is not a table is a problem line, and two messages are corrected. The formations hint says that beast riders and chariots form up in a formation of their own.
- 2026-12-01 (#1673, four decisions of the maintainer): a bandit culture carries its parent's conditional entries, and the check enforces it (two rows changed, one troop gains 5% missile damage at night); a guard may carry a ranged weapon (no rule added); the role decides the assassin's ranged part (no change); the stamina cap and the page line stay as they are. The two formation gates of the role tool now walk every character with a role, also the twelve outside `troops/`, The duel calculator's check pairs are unchanged: a wider function list changed no pair, because the pick takes the closest pairs first (left open in #1673).
- 2026-12-01 (#1675, on the maintainer's word): the `shieldBreak` trait. A melee blow of a Shock Infantry troop or a Berserker does 40% more damage to the shield that blocks it, scaled by the culture's factor and tier, through the shield damage step that both damage models already override. A new check line, `taom.troop-roles.shield`, and a trait line in the hover of a page's Role line. The duel calculator mirrors it: a median of 5 blocked blows to break a shield where it took 7, and the same duel time in 97.5% of pairs. It stacks with the base game's Shield Breaker perk.
- 2026-12-01 (#1680, on the maintainer's word): the longbowman's range. A new member of the `marksman` row, `rangePercent` (8 on the longbowman row; 10.4 for a rare and 12 for a legendary longbowman), moves a share of the AI's shooter error, with a ranged weapon in hand, into the AI error that the engine's missile range does not read. The AI's range grows by the percent up to the bow's speed limit; the spread of a shot, the arrow's speed and its damage are unchanged. 17 of the 24 longbowmen gain AI range by the computation of that day; the six elven ones and `harad_serp_marksman` are at their bow's speed limit and gain nothing, which is a decision owed. A new check line, `taom.troop-roles.range`, reads one longbowman's native range before and after the stat update at the gate, and a new page line reads "Long shot". The duel calculator carries the member and shows no change. No game run ("Longbow range (#1680)").
- 2026-12-01 (#1681, on the maintainer's word): Hybrid Archer reload 4, armour piercing 0.08 and melee might 5; missile might 10 for the Skirmisher and Mounted Skirmisher and 5 for the Charioteer; a thrown axe or javelin in Item3 of seven chariot troops (Swift and Warlord keep the Jagged Throwing Spear), and the Throwing skill of all nine from the role table.
- 2026-12-02 (#1690, on the maintainer's word): the role effects, slice 1. Three traits, `bleed` (Berserker), `sunder` and `stun` (Shock Infantry), the MCM option "Enable Role Effects", four more check lines (`effects`, `bleed`, `sunder`, `stun`; twenty-one at a mission's end now) and three lines on the troop page. [role-effects.md](role-effects.md) has the rules, the numbers and the cost.
- 2026-12-02 (#1691, on the maintainer's word): the guard merged into the shieldbearer (70 troops) and the cataphract into shock cavalry (86 troops); the two enum members, names, codes and language rows are gone. A function row may carry `variants`: `shieldbearer.elite` (tier 7 and up: rally, knock-back and fear resistance, a ward of 0.1 more), `shieldbearer.spear` (a polearm as the main weapon: the rider bonus, set spear, reach) and `shock_cavalry.heavy` (dismount resist 30). The rule is `classifier.variants`, the tool writes the names into the generated rows, and `variant_problems` checks both blocks. Shock Cavalry is legendary in Rhun and Gondor; the display names are Shock Cavalry (SC), Melee Cavalry (MC) and Marksman (MK); overrides 371 to 367; 72 troops change a trait and the other 84 do not.
- 2026-12-03: `erebor_warriors` and `mirkwood_stalkers` take the morale row (`sway`) of Erebor and Mirkwood. Both rows were missing since the morale rows came, so the hideout chief of each people had the engine's plain morale beside kinsmen who have one. Only that one troop of each people is affected, `erebor_warriors_boss` and `mirkwood_stalkers_boss`: no other troop file or character file holds a troop of these cultures. `tools/troop_roles.py --check` now compares the whole row of each bandit pair, note keys aside.

## GitHub Issue

- **Issue:** #1649: [Troop Traits: battle rules per troop, with Gundabad as the first culture](https://github.com/haterade22/TAOM/issues/1649)
- **Status:** Open
- **Follow-up:** #1652 (conditions, morale sway, auras, braced spears).
- **Follow-up:** #1670 (culture specialties, the assassin mark, the war machine).
- **Follow-up:** #1671 (the troop role list, four tiers, role codes and the Troops section of the kingdom screen).
- **Follow-up:** #1673 (bandit rows carry their parent's conditional entries; three decisions that changed no code).
- **Follow-up:** #1675 (the shield breaker trait of Shock Infantry and Berserkers).
- **Follow-up:** #1680 (the longbowman's range percent).
- **Follow-up:** #1690 (the role effects: bleed, dented armour, stun, morale; [role-effects.md](role-effects.md)).
- **Follow-up:** #1691 (the guard merged into the shieldbearer and the cataphract into shock cavalry; role variants).
