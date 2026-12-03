# Balance levers

## What this chapter is

The file chapters say where a number lives and what the engine reads it as. This one says what changing that number actually does: the formula that consumes it, the value TAOM ships, and whether you can reach it from a text editor at all. Everything below is organised by the number you would edit, not by the file it happens to sit in.

Four surfaces carry balance values, and which one a number sits on decides who can change it:

| Surface | Example | Who can change it |
|---|---|---|
| ModuleData XML | a troop's `level=`, an item's `body_armor=` | anyone with a text editor |
| ModuleData JSON | `settlement_food_config.json` | anyone with a text editor |
| C# constant | the wage table, a culture feat's magnitude | needs a code change and a rebuild |
| MCM setting, in game | AI lord party size multiplier | the player, at runtime, no file |

TAOM's MCM surface in `Main/Features/TaomSettings.cs`: 948 lines carry a `[SettingProperty` attribute, four of them in a commented-out block: 472 group labels, 470 value knobs and 2 buttons, in 104 groups. <!-- measured: grep -c "\[SettingProperty" Main/Features/TaomSettings.cs; grep -cE "^\s*\[SettingProperty(Bool|Integer|FloatingInteger|Dropdown|Text)\b" ...; grep -E '^\s*\[SettingPropertyGroup\("' ... | grep -o 'SettingPropertyGroup("[^"]*"' | sort -u | wc -l 2026-11-03 --> Nothing in the repo catalogues them: [`docs/features/mcm.md`](../features/mcm.md) is a layout fix for one patch plus, since #559, the settings-posture rules (every value knob is read live and carries `RequireRestart = false`; a test enforces it), not a settings list. If you need to know whether a knob exists, read `TaomSettings.cs` directly. That is the honest answer, and it has been the honest answer for as long as the file has existed.

## Lever 1: a troop's `level`, and the four numbers it decides

`level=` is the single most load-bearing number on a troop, because four separate systems derive from it: tier, daily wage, recruitment cost and the power a simulated battle scores it at. Nothing else on the troop feeds any of them except a single mounted flag, and that flag does not come from where most people expect.

<!-- engine-ref type="TaleWorlds.CampaignSystem.GameComponents.DefaultCharacterStatsModel" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.GameComponents/DefaultCharacterStatsModel.cs" lines="18-25" -->

| Derived value | Formula | Source |
|---|---|---|
| Tier | `clamp(ceil((level - 5) / 5), 0, MaxCharacterTier)` | `DefaultCharacterStatsModel.cs:18-25` |
| `MaxCharacterTier` | 10 in TAOM, 6 in vanilla | `Main/Features/TroopProgression/Models/TaomCharacterStatsModel.cs:31`, `DefaultCharacterStatsModel.cs:11` |
| Daily wage | a hardcoded table keyed by **tier** | `Main/Features/TroopProgression/TroopCostService.cs:9-36` |
| Recruitment cost | a hardcoded table keyed by **level** | `TroopCostService.cs:38-60` |
| Auto-resolve power, tiers 0 to 6 | `(2 + tier) * (10 + tier) * 0.02`, then `* 1.2` if mounted | `Main/Features/BattleBalance/Models/TaomMilitaryPowerModel.cs:19-55`, `DefaultMilitaryPowerModel.cs:244-253` |
| Auto-resolve power, tiers 7 to 10 | one flat MCM value per tier, 2.91 / 3.26 / 3.61 / 3.96, then the same mounted multiplier | `Main/Features/TaomSettings.cs:412-430` |

**Which model produces that last number.** A simulated map battle asks one model for one number per soldier. `DefaultCombatSimulationModel.SimulateHit` calls `MilitaryPowerModel.GetTroopPower` once for the striker and once for the struck, and every other term in the hit is a ratio of those two (`DefaultCombatSimulationModel.cs:18-22`). TAOM owns that model slot: `TaomMilitaryPowerModel` is registered at `Main/SubModule.cs:1217` and overrides `GetDefaultTroopPower`, and it ships switched on, because `EnableCustomTroopPower` defaults to `true` (`Main/Features/TaomSettings.cs:405`). Below tier 7 it reproduces vanilla's formula exactly, so the toggle changes nothing there. Above tier 6 it substitutes four flat numbers, because vanilla's curve was written for a six-tier ladder and TAOM's runs to ten.

Extending vanilla's curve to tiers 7 through 10 would give 3.06, 3.60, 4.18 and 4.80. TAOM ships 2.91, 3.26, 3.61 and 3.96, which flattens the top of the ladder: 5 percent under the formula at tier 7, rising to 18 percent at tier 10. <!-- measured: python -c "v=lambda t:(2+t)*(10+t)*0.02;sh={7:2.91,8:3.26,9:3.61,10:3.96};print([(t,round(v(t),2),sh[t],round(100*(v(t)-sh[t])/v(t),1)) for t in (7,8,9,10)])" 2026-09-05 -->

Two smaller differences hide in there. Vanilla's `GetDefaultTroopPower` applies no mounted bonus at all, so the 1.2 is TAOM's, added by the override (`TaomMilitaryPowerModel.cs:31-35`); vanilla reaches mount a different way, through a terrain-and-side table that is still live because TAOM replaces only the one method (`DefaultMilitaryPowerModel.cs:159-190`). Heroes take a 1.5 multiplier instead of the 1.2 and get their tier from `level / 4 + 1` rather than the ladder above, so the whole of this section is about ordinary troops (`TaomMilitaryPowerModel.cs:25-35`).

**A second power formula exists in the engine and it is not this one.** `CharacterObject.GetPower` returns `(2 + tier) * (8 + tier) * 0.02 * (hero ? 1.5 : mounted ? 1.2 : 1)` (`CharacterObject.cs:603-606`, `856-859`). Nothing in the battle simulation calls it. Its consumers are barter valuation and the influence a donated prisoner is worth (`DefaultValuationModel.cs:15`, `DefaultPrisonerDonationModel.cs:33`). Read that one as the auto-resolve number and every troop comes out low, by 14 percent at tier 4, with the mounted bonus hung on the wrong attribute. <!-- measured: python -c "print(round(100*(1-((2+4)*(8+4)*0.02)/((2+4)*(10+4)*0.02)),1))" 2026-09-05 -->

The two cost tables are keyed differently on purpose, and that is easy to trip over. Wage reads tier, so levels 21 through 25 all pay the same. Recruitment cost reads level through a banded `switch`, so it also steps in fives, but the bands are `<= 6`, `<= 11`, `<= 16` and so on, offset by one from the tier bands.

| Tier | Levels | Wage per day | Recruitment cost at the band top |
|---:|---|---:|---:|
| 0 | 1 to 5 | 1 | 10 at level 1, 20 up to 6 |
| 1 | 6 to 10 | 2 | 50 up to level 11 |
| 2 | 11 to 15 | 3 | 200 up to level 16 |
| 3 | 16 to 20 | 5 | 400 up to level 21 |
| 4 | 21 to 25 | 8 | 600 up to level 26 |
| 5 | 26 to 30 | 12 | 1000 up to level 31 |
| 6 | 31 to 35 | 15 | 1500 up to level 36 |
| 7 | 36 to 40 | 18 | 2100 up to level 41 |
| 8 | 41 to 45 | 20 | 2800 up to level 46 |
| 9 | 46 to 50 | 25 | 3600 up to level 51 |
| 10 | 51 and up | 30 | 4000 above 51 |

Two multipliers sit on top of the wage: `MountedWageMultiplier` 1.3 and `MercenaryWageMultiplier` 1.5, both `const float` at `TroopCostService.cs:5-6`, applied in that order and truncated to an int. Mercenary recruitment doubles (`MercenaryRecruitMultiplier` 2, `TroopCostService.cs:7`).

**"Mounted" does not come from the Horse slot.** For an ordinary troop `IsMounted` is fixed at load time from `default_group`: `BasicCharacterObject.Deserialize` parses that attribute into a `FormationClass` and stores `_isMounted = DefaultFormationClass.IsMounted()` (`BasicCharacterObject.cs:489-496`), which is true only for `Cavalry` and `HorseArcher` (`TroopClassExtensions.cs:15-22`). Only a hero reads equipment instead, from slot 10 (`CharacterObject.cs:318-327`). Both the wage multiplier (`Main/Features/TroopProgression/Models/TaomPartyWageModel.cs:42`) and the auto-resolve multiplier take that flag, so a troop handed a horse and left on `default_group="Infantry"` still pays a foot wage and still fights as foot in simulation. Change the group, not just the roster. The Horse slot is not idle: vanilla's terrain modifier classifies the troop with `HasMount()`, which does read slot 10 (`DefaultMilitaryPowerModel.cs:260-275`, `BasicCharacterObject.cs:247-250`).

That makes [`auto-resolve-diagnostics.md`, "Why this exists"](../features/auto-resolve-diagnostics.md#why-this-exists), which says a simulated battle scores from `troop.level` alone, too absolute. Its own formula already carries the mounted factor, and two further inputs sit above the per-soldier number: the party leader's captain perks (`DefaultMilitaryPowerModel.cs:124-157`) and the terrain-and-side table (`:159-190`). Skills, armour and weapons still reach none of it.

The levels TAOM actually uses across its 25 troop files are 1, 6, 7, 11, 16, 21, 26, 31, 36, 41, 46 and 51, spread over 1064 troop entries. The only off-grid one is `morannon_recruit` at level 7. <!-- measured: python -c "import glob,re,collections;c=collections.Counter();[c.update(int(m) for m in re.findall(r'level=\"(\d+)\"',open(f,encoding='utf-8-sig').read())) for f in glob.glob('Main/_Module/ModuleData/troops/troops_*.xml')];print(sum(c.values()),sorted(c))" 2026-11-03 --> That grid matters for the skill tool as well: `rebalance_troops.py` keys its baselines on `{1, 6, 11, ... 51}` and skips any troop at a level it has no row for, so `morannon_recruit` is outside the curve entirely ([troop-skill-balance.md](../features/troop-skill-balance.md), "The formula").

## Lever 2: a troop's skill values

Where they live and how they are written is [Troops](troops.md). What they buy is here.

**In a real-time battle**, a skill value reaches the agent through `SandboxAgentStatCalculateModel`, the concrete single-player model. Three relationships are worth knowing because they have hard ceilings:

<!-- engine-ref type="SandBox.GameComponents.SandboxAgentStatCalculateModel" file="Modules/SandBox/SandBox.GameComponents/SandboxAgentStatCalculateModel.cs" lines="982-1000" -->

| Skill | What it drives | Ceiling |
|---|---|---|
| The weapon's `RelevantSkill` | Ranged accuracy penalty scales by `max(0, 1 - skill / 500)` on foot | Penalty reaches zero at 500. Points past 500 buy nothing on this term (`SandboxAgentStatCalculateModel.cs:993`) |
| Riding | On a mount the same penalty gains a second factor, `1 - riding / 1800` | 1800, a value no TAOM troop approaches (`SandboxAgentStatCalculateModel.cs:999`) |
| Athletics | Knockback and knockdown resistance | Read through `DefaultSkillEffects`, not a raw divide (`SandboxAgentStatCalculateModel.cs:398-427`) |
| Riding | Dismount resistance | Same shape (`SandboxAgentStatCalculateModel.cs:429-437`) |

A separate, level-driven term is easy to mistake for a skill effect. `BasicCharacterObject.cs:74` defines `SkillFactor` as `min(Level, 32) / 32`, and `Agent.cs:5085-5086` uses it to size the random error in an agent's formation position. It saturates at level 32, so a level 36 troop and a level 51 troop hold a line equally well.

**In a simulated map battle**, skills do nothing at all. The per-soldier number is tier and mount, and what sits above it is the party leader's captain perks and a terrain modifier. No part of that chain reads a skill, which is why the project's main skill tool has never touched an axis auto-resolve can see ([auto-resolve-diagnostics.md, "Why this exists"](../features/auto-resolve-diagnostics.md#why-this-exists)).

**Where the target numbers live.** `tools/rebalance_troops.py` holds the whole curve (#343): `TIER_CURVE` (N, the main weapon's number at each engine tier, 20 to 260), the role table in `calculate_skills` (the main weapon N, a carried sidearm 0.9 N, an uncarried melee class 0.5 N, and so on) and `CULTURE_PCT` (each culture's percent of N on each skill). [troop-skill-balance.md](../features/troop-skill-balance.md#the-role-table-343) prints all three. A culture with no row stops `--apply` (`MissingCultureRow`); before #343 a missing key silently put that whole faction on the bare curve, which is how a Lindon apply nearly stripped 30 troops in one run.

After the role table, two passes run over the whole roster: the purpose order (`tools/troop_purpose.py`: the kit's main weapon holds the troop's top weapon skill) and the monotonicity clamp that raises a child's skill to its parent's over the upgrade graph. No pass reads the troop's name.

**A ranged troop's Bow or Crossbow is its ladder cell.** Since #617 `rebalance_troops.ladder_cells` replaces the role table's value, for every troop carrying a ladder bow in a battle set at a tier its line lists, with the ranged ladder's cell (`tools/ranged_ladders.json`, `ranged_ladder.skill_cell`): a per-tier anchor shifted by the kingdom's rank, militia included. The same cell is what `tools/rebalance_ranged_ladders.py --apply` writes, so the two tools agree.

**Ranged damage and accuracy are item data, not skill.** A hit is `(v_hit / v_launch)^2 x (bow thrust_damage + ammo thrust_damage) x (1 + 0.0011 x Bow)`, crossbows without the skill factor, then the Pierce armour formula (`SandboxStrikeMagnitudeModel.CalculateStrikeMagnitudeForMissile`, `ComputeRawDamage`); the spread is `(100 - accuracy) x (1 - 0.0009 x Bow) x 0.001`, crossbows `0.0005 x Crossbow` (`GetWeaponInaccuracy`). So the lever for "archers hit too hard" or "never miss" is the launcher's `thrust_damage` and `accuracy`: the troops' `ladder_*` items from the ladder spec, the Armory's own bows and ammo from its `donor_stats` / `ammo_stats` (`tools/restat_ranged_donors.py`). TAOM's registered `TaomAgentStatCalculateModel` and `TaomCombatMechanicsModel` leave every formula in that chain to the Sandbox base; they add hero career passives on the final damage (ranged hits included), the refuge defender reduction and the Culture Doctrine AI-error pass (off), so a troop-versus-troop arrow is pure engine outside a career hero's battle (there the leader's `TroopDamage` / `TroopResistance` passives scale their troops' hits, and the Infantry ability's ally buff adds damage and draw speed). In a campaign mission each troop slot also rolls a random `ItemModifier` (vanilla's bow group spans -15 to +7 damage, the crossbow group -10 to +4), so compare base values; a Custom Battle rolls none. Inside a kingdom a crossbow out-hits and out-aims every bow at the same tier (#617). [ranged-ladders.md](../features/ranged-ladders.md).

## Lever 3: armour numbers

Where they live is [Armour items](items-armor.md). What they buy is two independent things: damage reduction, and price.

### Armour into damage

The campaign uses `SandboxStrikeMagnitudeModel`, whose `ComputeRawDamage` is byte for byte the same arithmetic as `DefaultStrikeMagnitudeModel`. TAOM registers no `StrikeMagnitudeModel` override, so this curve is live as vanilla wrote it. <!-- measured: grep -rn "StrikeMagnitudeModel" Main/ returns no match 2026-09-05 -->

<!-- engine-ref type="SandBox.GameComponents.SandboxStrikeMagnitudeModel" file="Modules/SandBox/SandBox.GameComponents/SandboxStrikeMagnitudeModel.cs" lines="220-247" -->

Armour is applied twice in the same expression, once as a curve and once as a flat subtraction, and the damage type decides how the two are blended:

```
scaled     = magnitude * 50 / (50 + armour)
subtracted = max(0, scaled - armour * K)          K: Cut 0.5, Pierce 0.33, Blunt 0.2
result     = B * scaled + (1 - B) * subtracted    B: Blunt 0.6, Pierce 0.25, Cut 0.1
```

`B` is `GetBluntDamageFactorByDamageType` (`DefaultStrikeMagnitudeModel.cs:59-75`, mirrored at `SandboxStrikeMagnitudeModel.cs:249`). Because Cut leans almost entirely on the subtracted term and Blunt almost entirely on the scaled one, the same ten points of armour are worth very different amounts against different weapons. Damage surviving a strike of magnitude 100:

| Armour on the struck part | Cut | Pierce | Blunt |
|---:|---:|---:|---:|
| 0 | 100.0 | 100.0 | 100.0 |
| 33 | 45.4 | 52.1 | 57.6 |
| 43 | 34.4 | 43.1 | 50.3 |
| 60 | 18.5 | 30.6 | 40.7 |

<!-- measured: python -c "bf={'Blunt':0.6,'Cut':0.1,'Pierce':0.25}; sub={'Cut':0.5,'Pierce':0.33,'Blunt':0.2}; f=lambda t,ae:(lambda n2: bf[t]*n2+(1-bf[t])*max(0.0,n2-ae*sub[t]))(100*50.0/(50.0+ae)); print([(ae,{t:round(f(t,ae),1) for t in ('Cut','Pierce','Blunt')}) for ae in (0,33,43,60)])" 2026-09-05 -->

Read that as: moving a chest from 33 to 43 cuts incoming Cut damage by about a quarter and incoming Blunt by about a twelfth. It is not a small change against swords and it is close to nothing against maces, which is the reason a blanket "+10 to everything" pass never lands where the author expected.

### Armour into price

An item with no `value=` attribute has its price computed. With one, the attribute wins verbatim (`ItemObject.cs:477-484`). TAOM registers no `ItemValueModel` override, so vanilla computes it. <!-- measured: grep -rn "ItemValueModel" Main/ returns no match 2026-09-05 -->

<!-- engine-ref type="TaleWorlds.Core.DefaultItemValueModel" file="Core/TaleWorlds.Core/TaleWorlds.Core/DefaultItemValueModel.cs" lines="9-29" -->

```
armourTier = (1.2*head + body + leg + arm) * typeMult * 0.1 - 0.4
             typeMult: Leg 1.6, Hand 1.7, Head 1.2, Cape 1.8, Body 1.0
value      = base * 2.75 ^ clamp(armourTier, -1, 7.5) * (1 + 0.2*(appearance - 1))
             + 100 * max(0, appearance - 1)
             base: 120 for Body, Hand and Leg armour, 100 for everything else
```

`CalculateArmorTier` at `DefaultItemValueModel.cs:9-29`, `CalculateValue` at `:219-252`, `GetEquipmentValueFromTier` at `:264-267`. `appearance` defaults to 0.5 when the attribute is absent (`ItemObject.cs:553-554`), which is below 1 and therefore *lowers* the price.

The exponent is the part that surprises people. All four armour stats on one item sum into a single tier before the power of 2.75, so a chest that also carries `leg_armor` and `arm_armor` prices like a much heavier piece. Keeping an item cheap means keeping it single-stat, not just low.

### The curve TAOM balances against

`tools/rebalance_armor.py` is the source of truth. Since #583 (2026-09-13) the curve is the kingdom-cap model: `KINGDOM_CAPS` (one chest value per kingdom, Erebor 52 down to Thenn 35 since 2026-11-14; a sub-line that shares a folder gets a `LINE_PREFIXES` row), `SLOT_CAP_RATIO` (helmet 1.04, bracer .5, pauldron .28, greaves .45) and `BAND_RATIO` (light .16, medium .35, heavy .68, elite 1.0, lord 1.07; the helmet's light and heavy bands are .24 and .82), a worn item banded by its lowest battle-set wearer. A chest's arm and leg armour and a cape's arm armour exist from the heavy band only and are the item's own share of its primary, capped (`SECONDARY_SHARE_CAP`); hero-only kit is lowered to the lord band and never raised. `SLOT_BASELINES` and `CULTURAL_MODS` (20 culture keys, an additive protection and a multiplicative weight) now serve the civilian tier, the weights, the secondary-stat proportions and the uncapped folders only; editing a capped kingdom's `protection` changes nothing. The tables are in [armor-balance.md](../features/armor-balance.md), sections "The kingdom-cap curve" and "Bands, secondaries, hero kit and worn limits". Seven cultures are hand tuned and are skipped unless you pass `--all`: `PRESERVE_CULTURES` at `tools/rebalance_armor.py:44` lists gondor, mordor, isengard, dol_guldur, gundabad, erebor and iron_hills.

There is a second, older curve. `tools/generate_gondor_armor.py` carries `STAT_TIERS`, imported by the per-culture generators, and it does not import `rebalance_armor`'s tables. The two have never been reconciled and no doc says which wins for a given item. If you are re-stating existing items, use `rebalance_armor.py`; the generators only matter when authoring a new set.

**Item modifiers change the arithmetic.** A legendary roll adds a flat bonus to every nonzero armour stat *independently*, each guarded by `num > 0` (`EquipmentElement.cs:159` for body, `EquipmentElement.cs:218` for arm). A two-stat cape takes the bonus twice; a stat of exactly 0 is immune. Which ladder an item rolls on comes from its `modifier_group`, and the legal values are the 20 group ids in `Native/ModuleData/item_modifiers_groups.xml`: sword, bow, crossbow, arrow, bolt, cheap_weapon, polearm, mace, axe, axe_throwing, knife_throwing, spear_dart_throwing, shield, plate, chain, leather, cloth, cloth_unarmoured, horse, companion. <!-- measured: grep -oE 'id="[^"]+"' Native/ModuleData/item_modifiers_groups.xml | wc -l 2026-09-05 --> This file lives in the game install, not the repo; a module reinstall reverts hand edits, so land a repo-side validator gate with any fix. `legendary_plate` and its siblings are ItemModifier ids from the sibling `item_modifiers.xml`, not group names, and writing one into `modifier_group` resolves to null with no warning.

## Worked example

### A Gondor spearman, from `level` to auto-resolve power

<!-- example file="Main/_Module/ModuleData/troops/troops_gondor.xml" id="gondor_pg_spearman" -->

```xml
  <NPCCharacter
      id="gondor_pg_spearman"
      default_group="Infantry"
      level="21"
      name="{=aom_gondor_pg_spearman_name}[Gondor] Pinnath Gelin Spearman"
      occupation="Soldier"
      culture="Culture.gondor">
    <face>
      <face_key_template value="BodyProperty.fighter_gondor" />
    </face>
    <skills>
      <skill id="Athletics" value="105" />
      <skill id="Riding" value="40" />
      <skill id="OneHanded" value="50" />
      <skill id="TwoHanded" value="50" />
      <skill id="Polearm" value="105" />
      <skill id="Bow" value="40" />
      <skill id="Crossbow" value="40" />
      <skill id="Throwing" value="40" />
    </skills>
    <upgrade_targets>
      <upgrade_target id="NPCCharacter.gondor_pg_vet_spearman" />
      <upgrade_target id="NPCCharacter.gondor_pg_cavalry" />
    </upgrade_targets>
    <Equipments>
      <EquipmentRoster>
        <equipment slot="Item0" id="Item.wm_gondor_spear_b" />
        <equipment slot="Item1" id="Item.sm_gd_shield_b1" />
        <equipment slot="Head" id="Item.sk_gd_pin_spear_helmet_heavy_a" />
        <equipment slot="Body" id="Item.sk_gd_pin_inf_chest_med_a" />
        <equipment slot="Cape" id="Item.sk_gd_ano_pauld_inf_med_a" />
        <equipment slot="Gloves" id="Item.sk_gd_ano_bracer_inf_med_a" />
        <equipment slot="Leg" id="Item.sk_gd_ano_grvs_inf_med_a" />
      </EquipmentRoster>
      <EquipmentRoster>
        <equipment slot="Item0" id="Item.wm_gondor_spear_b" />
        <equipment slot="Item1" id="Item.sm_gd_shield_b2" />
        <equipment slot="Head" id="Item.sk_gd_pin_spear_helmet_heavy_b" />
        <equipment slot="Body" id="Item.sk_gd_pin_inf_chest_med_b" />
        <equipment slot="Cape" id="Item.sk_gd_ano_pauld_inf_med_a" />
        <equipment slot="Gloves" id="Item.sk_gd_ano_bracer_inf_med_a" />
        <equipment slot="Leg" id="Item.sk_gd_ano_grvs_inf_med_a" />
      </EquipmentRoster>
      <EquipmentRoster>
        <equipment slot="Item0" id="Item.wm_gondor_spear_b_pg" />
        <equipment slot="Item1" id="Item.sm_gd_shield_b1" />
        <equipment slot="Head" id="Item.sk_gd_pin_spear_helmet_heavy_a" />
        <equipment slot="Body" id="Item.sk_gd_pin_inf_chest_med_a" />
        <equipment slot="Cape" id="Item.sk_gd_ano_pauld_inf_med_a" />
        <equipment slot="Gloves" id="Item.sk_gd_ano_bracer_inf_med_a" />
        <equipment slot="Leg" id="Item.sk_gd_ano_grvs_inf_med_a" />
      </EquipmentRoster>
      <EquipmentRoster>
        <equipment slot="Item0" id="Item.wm_gondor_spear_b_pg" />
        <equipment slot="Item1" id="Item.sm_gd_shield_b2" />
        <equipment slot="Head" id="Item.sk_gd_pin_spear_helmet_heavy_b" />
        <equipment slot="Body" id="Item.sk_gd_pin_inf_chest_med_b" />
        <equipment slot="Cape" id="Item.sk_gd_ano_pauld_inf_med_a" />
        <equipment slot="Gloves" id="Item.sk_gd_ano_bracer_inf_med_a" />
        <equipment slot="Leg" id="Item.sk_gd_ano_grvs_inf_med_a" />
      </EquipmentRoster>
      <EquipmentSet id="battania_troop_civilian_template_t2" equipmentType="Civilian" />
    </Equipments>
  </NPCCharacter>
```

1. **`level="21"`** gives tier `ceil((21 - 5) / 5) = 4`.
2. **Tier 4** gives a wage of 8 denars per day. No Horse slot, so no 1.3 multiplier; `occupation="Soldier"` is not a mercenary occupation, so no 1.5.
3. **Level 21** falls in the `<= 21` recruitment band, so 400 denars.
4. **Tier 4, and `default_group="Infantry"` so not mounted**, gives auto-resolve power `(2+4) * (10+4) * 0.02 = 1.68`. <!-- measured: python -c "print((2+4)*(10+4)*0.02, (2+5)*(10+5)*0.02*1.2)" 2026-09-05 --> Turning "Enable Custom Troop Power" off in MCM leaves that number where it is, because TAOM only replaces the curve above tier 6.
5. **The skills reproduce the tool exactly.** Tier 4 gives N = 100 (`TIER_CURVE`). Every battle set opens with a spear and carries a shield and nothing else, so Polearm is the main weapon: 100 x 1.03 (Gondor's Polearm +3) = 103, rounded to 105. Athletics on foot is also 100 x 1.03, so 105. OneHanded and TwoHanded are melee classes it does not carry, 0.5 x 100 = 50; Riding on foot, Bow, Crossbow and Throwing are 0.4 x 100 = 40. `rebalance_troops.calculate_skills` returns exactly these eight, and the file says the same ([troop-skill-balance.md](../features/troop-skill-balance.md#the-role-table-343)). The troop's name plays no part.

Its upgrade target `gondor_pg_cavalry` is level 26 on `default_group="Cavalry"`: tier 5, wage `12 * 1.3 = 15`, power `(2+5) * (10+5) * 0.02 * 1.2 = 2.52`. One rung up the tree is worth 50 percent more auto-resolve power and 87 percent more wage, and the group attribute buys both. It fills `slot="Horse"` as well, which is what vanilla's terrain modifier reads, but neither the wage nor the power multiplier looks there.

### One chest, from four numbers to a price

<!-- example file="LOTRLOME_Armory/ModuleData/LOTRLOME_items/gondor/body_armors.xml" id="sk_gd_pin_inf_chest_med_b" -->

```xml
    <Item
        id="sk_gd_pin_inf_chest_med_b"
        name="{=aom_sk_gd_pin_inf_chest_med_b_name}[Gondor] Pinnath Gelin Armour B"
        subtype="body_armor"
        mesh="sk_gd_pin_inf_chest_med_b"
        culture="Culture.gondor"
        is_merchandise="true"
        weight="13.0"
        difficulty="0"
        appearance="3"
        Type="BodyArmor">
        <ItemComponent>
            <Armor body_armor="33" arm_armor="10" has_gender_variations="false" covers_body="true" modifier_group="chain" material_type="Chainmail" />
        </ItemComponent>
        <Flags UseTeamColor="true" />
    </Item>
```

1. **`body_armor="33"` plus `arm_armor="10"`** both feed the tier sum: `(0 + 33 + 0 + 10) * 1.0`, then `* 0.1 - 0.4` gives tier 3.9. The arm stat is not free; it raises the price as much as ten points of body armour would.
2. **No `value=` attribute**, so the engine computes: `120 * 2.75^3.9 * 1.4 + 200`, which is **8883 denars**. <!-- measured: python -c "print(int(120*2.75**((33+10)*0.1-0.4)*(1+0.2*(3-1))+100*(3-1)), round(2.75**((33+10)*0.1-0.4),2))" 2026-09-05 -->
3. **`appearance="3"`** is a price lever of its own: it contributes the `1.4` factor and the flat `+200`. Dropping it to the default 0.5 would price the same protection at 5582. <!-- measured: python -c "print(int(120*2.75**((33+10)*0.1-0.4)*(1+0.2*(0.5-1))+100*max(0,0.5-1)))" 2026-09-05 -->
4. **`modifier_group="chain"`** picks the ladder a loot roll uses. A legendary chain roll adds 9 to each nonzero stat, so this piece can reach 42 body and 19 arm in play. Balance the tier ladder against the rolled number, not the base one.

## Lever 4: party size, which is two different numbers

A lord's roster at spawn and the cap he settles at are separate systems, and confusing them is the usual reason a party-size change appears not to work.

**Spawn roster** comes from `taom_partyTemplates.xml`, 510 `<MBPartyTemplate>` blocks, each a list of `<PartyTemplateStack>` rows with `min_value` and `max_value`. The template's spawn ceiling is the sum of its stacks' `max_value`. Current sums for the base kingdom templates: goblin 320, mordor 267, isengard 260, erebor 225, gondor 200, rivendell 150. <!-- measured: python -c "import xml.etree.ElementTree as ET;r=ET.parse('Main/_Module/ModuleData/taom_partyTemplates.xml').getroot();t=r.findall('.//MBPartyTemplate');print(len(t));print({p.get('id').split('_')[3]:sum(int(s.get('max_value')) for s in p.findall('.//PartyTemplateStack')) for p in t if p.get('id') in ('kingdom_hero_party_goblin_template','kingdom_hero_party_mordor_template','kingdom_hero_party_isengard_template','kingdom_hero_party_erebor_template','kingdom_hero_party_gondor_template','kingdom_hero_party_rivendell_template')})" 2026-11-03 --> [`party-template-sizing.md`](../reference/party-template-sizing.md) still narrates a 3500 target for Mordor and 4500 for goblins. Those numbers were retargeted on 2026-09-01 and the doc was not updated. Sum the file, do not trust the prose. Mechanics of the two attributes are in [Party templates](party-templates.md).

**Steady-state cap** is `TaomPartySizeModel.GetPartyMemberSizeLimit`, and six writers land on the one `ExplainedNumber` vanilla hands back, in this order (`Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs:63-106`):

| Order | Contributor | Shape |
|---:|---|---|
| 1 | Culture party-size feat | `AddFactor`, a percentage, 12 cultures |
| 2 | AI lord scaling (MCM) | multiplier then flat bonus, must run before 6 |
| 3 | Caravan escort cap | result-frame flat bonus, must run before 6 |
| 4 | Career `PartySize` passive | `ApplyFlat`, a result-frame add authored as a body count, keyed on `party.LeaderHero`; runs after the last `AddFactor` (#768) |
| 5 | Eye of Sauron host bonus | result-frame add that lifts the hunter's limit to its own head count |
| 6 | TroopWeight elite tax | result-frame subtraction of the weight surplus |

A seventh call, `ApplyCastlePatrolSize` (`TaomPartySizeModel.cs:59`), runs first, straight after the base call: vanilla answers 0 for a castle patrol, and the hook replaces that number before the culture feats apply their factors (#888).

The 12 cultures at contributor 1 are Mordor, Gundabad, Goblin, Blue Craig, Misty Mountain Orcs, Dol Guldur, Isengard, Gondor, Dunland, Rhun, Harad and Khand (`Main/Features/CulturalFeats/CulturalFeatsService.cs:247-274`). Their magnitudes are C#, not XML: `taom_spcultures.xml` only binds the feat id, and the number is the third argument to `FeatObject.Initialize` (Mordor's party size feat is `0.05f` at `Main/Features/CulturalFeats/TaomCulturalFeats.cs:913-916`). Changing a feat's strength is a code change.

Contributor 6 is the elite tax. `ComputeSizePenalty` subtracts `weightedCount - rawCount`, clamped at 0 below and at `baseLimit - 1` above (`Main/Features/TroopWeight/TroopWeightService.cs:204-219`). Weights come from `Main/_Module/ModuleData/TroopWeights/troop_weights.xml`, which holds **218 live `<TroopWeight>` rows: 131 at weight 2.0, 79 at 3.0, six at 4.0, one at 12.0 and one at 20.0** (since #585, 2026-09-13, every listed troop at level 41 or above pays 3.0; the spider rows at 4.0, the elephant at 12.0 and the Mumakil at 20.0 are mount packages that price the creature plus its crew, per the file's header comment, and `hill_troll` at 4.0 is a monster unit). A raw grep for `<TroopWeight ` returns 219 because one `cave_troll` row sits inside a comment block. <!-- measured: python -c "import xml.etree.ElementTree as ET,collections;r=ET.parse('Main/_Module/ModuleData/TroopWeights/troop_weights.xml').getroot();w=[x.get('weight') for x in r.findall('.//TroopWeight')];print(len(w),sorted(collections.Counter(w).items()))" re-measured 2026-11-15 --> [`troop-weight-system.md`](../features/troop-weight-system.md) now carries the same measured breakdown (corrected 2026-09-06); [`gamemodels-services.md:440`](../reviews/lessons/gamemodels-services.md) holds a 2026-08-14 count of "87 live weighted ids, 75 at 2.0" and remains stale. An unlisted troop weighs 1.0, stated in the file's own header comment on line 3, and there is no other default anywhere.

The five spider rows at 4.0, the elephant at 12.0 and the Mumakil at 20.0 are the mount packages: the file's header comment says they price the creature plus its crew rather than the rider's tier. `hill_troll` at 4.0 sits under its own monster-unit comment. Nothing records what these numbers were sized against.

**MCM only.** Seven knobs under the "AI Party Size" group are the biggest party-size lever in the mod, and none of them is reachable from any file. All five numeric ones ship at vanilla: `AiLordPartyScale` 1.0, `AiLordPartyFlatBonus` 0, `AiGarrisonScale` 1.0, `AiPartyFoodRelief` 0, `AiPartyWageRelief` 0 (`Main/Features/AiPartySize/AiPartySizeService.cs:70-72, 90-91`, declared at `Main/Features/TaomSettings.cs:57-95`). The reason there is no JSON twin is written down in [`ai-party-size.md:171-176`](../features/ai-party-size.md): two surfaces for one value have to enforce the same invariants at both or they drift.

## Lever 5: settlement economy

The engine numbers a balancer needs, verified against the installed v1.4.8 DLL. The food half of [`settlement-economy-food-prosperity.md`](../reference/engine/settlement-economy-food-prosperity.md) was re-verified against 1.4.8 on 2026-09-06 and agrees with this table; its prosperity half is still v1.4.5 and unrefreshed:

<!-- engine-ref type="TaleWorlds.CampaignSystem.GameComponents.DefaultSettlementFoodModel" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.GameComponents/DefaultSettlementFoodModel.cs" lines="28-78" -->

| Quantity | Value | Source |
|---|---|---|
| Prosperity eaten per food | 40 | `DefaultSettlementFoodModel.cs:32`, used at `:47` |
| Garrison men per food | 20 | `:34`, used at `:48` |
| Food stock cap | 300 town, plus 150 for a castle, **before buildings** | `:30`, `:36` |
| Food stock cap, fully built | 800 town (Warehouse `+100/300/500`), 750 castle (Granary `+100/200/300`) | `Town.cs:460-469`, `DefaultBuildingTypes.cs:220-222,275-277` |
| Base production | 15 town, 10 castle | `:65` |
| Per village production | `(hearthLevel + 1) * 6` | `:72` |
| Village hearth level | 2 at hearth 600, 1 at 200, else 0 | `Village.cs:320-331` |
| Town prosperity level | High at 5000, Mid at 2000, else Low | `Town.cs:738-749` |

The first five rows above are exposed as knobs in `Main/_Module/ModuleData/settlement_food/settlement_food_config.json`, seven of them once the town and castle variants are counted separately, plus `flatFoodBonus` and `hinterlandFoodPerProsperity` with no vanilla equivalent: **nine keys in all**. <!-- measured: grep -o '"[a-zA-Z]*"' Main/_Module/ModuleData/settlement_food/settlement_food_config.json | sort -u | wc -l 2026-09-06 --> The last two rows, hearth level and prosperity level, are engine thresholds with no knob. The knob names and shapes are in [Balance configs](configs-balance.md).

**This file no longer ships at vanilla, and that reversal is the point of the 2026-09-06 pass (#546).** It shipped fully vanilla until then, which meant the knobs existed and relieved nothing while 70 of 72 towns started food-negative. Shipped now: `prosperityFoodDivisor` 45, `townBaseFood` 30, `villageFoodMultiplier` 8, `flatFoodBonus` 5, `hinterlandFoodPerProsperity` 0.02, and `garrisonFoodDivisor` 30 since the larger garrisons of #1688; both storage caps stay vanilla. Any doc or comment still saying the food config is vanilla-by-default is stale.

`hinterlandFoodPerProsperity` is the one knob with no vanilla counterpart and the one with a hard constraint: it adds `prosperity * rate` to production, and it **must stay strictly below `1 / prosperityFoodDivisor`**. At or above that, net food stops falling as a fief grows, the store overflows every day, vanilla converts overflow to prosperity at `+0.1` per point, and prosperity, town gold and garrison caps inflate map-wide with nothing to arrest them. The provider rejects a violating value and `SettlementFoodShippedConfigTests` fails the build. Rationale and the measured before/after: [settlement-food](../features/settlement-food.md).

Prosperity and hearth themselves are per-settlement values in the live map module, retuned with `tools/rebalance_settlement_prosperity.py`. Its floor table is `tools/settlement_economy_floor.json`: town 4800, castle 950, village hearth 500, applied to eight cultures (bluecraig, dolguldur, goblin, gundabad, isengard, lindon, mirkwood, mistymountainorcs). Note where those floors sit against the engine thresholds above. A town at 4800 is just under the 5000 High band, and a village at hearth 500 is level 1, not level 2, so it produces 12 food per day rather than 18. Whether that is deliberate headroom or an accident is not written down anywhere.

Militia is a separate model (`TaomSettlementMilitiaModel`, culture feats only). Settlement fields themselves are [Settlements](settlements.md).

## What you cannot change without touching code

Worth knowing before you go looking for a file that does not exist:

- **Troop wages and recruitment costs.** Both tables are `switch` expressions in `Main/Features/TroopProgression/TroopCostService.cs:9-60`. Nothing in ModuleData reaches them.
- **Culture feat magnitudes.** The XML binds a feat id; the number is the third argument to `Initialize` in `Main/Features/CulturalFeats/TaomCulturalFeats.cs`.
- **The skill baseline curve and the armour curve.** Python constants in `tools/rebalance_troops.py` and `tools/rebalance_armor.py`. They are not read at runtime: they generate XML, and the XML is what ships.
- **The armour damage curve and the item value curve.** Both are vanilla engine models that TAOM does not override, so no file reaches them.
- **The seven AI party size knobs.** MCM only, by design.

One number readers expect on that list is missing on purpose. **Auto-resolve troop power is editable without a rebuild.** TAOM registers `TaomMilitaryPowerModel` (`Main/SubModule.cs:1217`), so tiers 7 to 10, the mounted multiplier and the hero multiplier are all MCM knobs, and switching "Override Vanilla Tiers (T1-T6)" on moves tiers 0 to 6 into `Main/_Module/ModuleData/configs/battle_balance_config.json` as well. That file already carries the whole ladder, and its `T0` to `T6` rows are the vanilla formula written out, so the toggle on its own changes nothing until you edit them. <!-- measured: python -c "import json;d=json.load(open('Main/_Module/ModuleData/configs/battle_balance_config.json'))['TroopPower']['TierPower'];print([(k,v,round((2+int(k[1:]))*(10+int(k[1:]))*0.02,2)) for k,v in d.items()])" 2026-09-05 -->

## Recipes

### Retune one troop's skills

1. Open the troop's file under `Main/_Module/ModuleData/troops/troops_<culture>.xml` and find the `<skills>` block.
2. Change the `value=` numbers you want. Keep the eight-skill shape the rest of the file uses.
3. Check the upgrade edges: if this troop has a parent, the parent must not out-skill it. The monotonicity gate is checked by the validator, not by the game.
4. If the change is meant to survive the next curve pass, put it in `SKIP_TROOP_IDS` in `tools/rebalance_troops.py` or the next `--apply` will overwrite it, and `test_the_shipped_skills_are_a_fixed_point_of_the_writer` fails until then.

Check: `python tools/validate_moduledata.py`
Takes effect: full game restart
Code: No code changes needed

### Retune a whole culture's troop skills

1. Read the current state first: `python tools/analyze_troop_balance.py --stdout`, then open `tools/reports/troop-balance/REPORT.html`.
2. Edit `CULTURE_PCT['<culture>']` in `tools/rebalance_troops.py` for identity (keep the order `CultureTableTests` pins: Elves, then Dwarves, then Men, the orcs under Men), or `TIER_CURVE` for the whole power curve (then the ranged ladder's `stats.skill` too, `LadderSpecTests`). The feature doc's culture table must match (`test_the_feature_doc_prints_the_table_the_code_holds`).
3. Preview: `python tools/rebalance_troops.py --dry-run`. Read the downward changes first; a big drop usually means the modifier is too weak, not that the troops were over-tuned.
4. Apply: `python tools/rebalance_troops.py --apply`.
5. Read `git diff --stat` **per file**, not just the total. A file that moved an order of magnitude more than expected is the tool doing something you did not ask for. That is how a missing culture key was caught mid-apply, at 478 lines against an expected 30, before a missing row became an error ([troop-skill-balance.md](../features/troop-skill-balance.md), "How to review balance").

Check: `python tools/validate_moduledata.py` and confirm no `UPGRADE_SKILL_REGRESSION` rows
Takes effect: full game restart
Code: No code changes needed

### Resize lord parties

1. Decide which number you are moving. The spawn roster is the party template; the cap a lord holds is the MCM knob. Moving one without the other produces the two classic failures: raise the template alone and parties shed within a day, raise the cap alone and nothing spawns big enough to fill it.
2. For the spawn roster, edit `CULTURE_TARGETS` at the top of `tools/rebalance_party_template_maxes.py`, then `python tools/rebalance_party_template_maxes.py` for the dry run and `--apply` to write. The tool holds `min_value` fixed and scales each stack's spread, which is what keeps `max >= min` for every stack.
3. For the cap, set "AI Lord Party Size Multiplier" and "AI Lord Party Size Flat Bonus" in MCM. Move "Garrison Size Multiplier" with them: vanilla will not target a settlement unless the attacker is over twice the defender's strength, and garrison plus militia is that strength, so a high garrison multiplier with vanilla-sized lord parties stops AI sieges happening at all.
4. Existing parties keep the roster they already have. The template only decides what a party is handed at spawn.

Check: `python tools/validate_moduledata.py`, then `taom.print_party_size` in the in-game console
Takes effect: full game restart
Code: No code changes needed

### Change a wage or a recruitment cost

1. Open `Main/Features/TroopProgression/TroopCostService.cs`.
2. Wages are the tier `switch` at lines 9 to 36. Recruitment costs are the level `switch` at lines 38 to 60. The three multipliers are `const float` at lines 5 to 7.
3. Update the tests that pin the tables in `TAOM.Tests` in the same change; they exist precisely so a silent table edit cannot ship.
4. Remember the two keys differ: a wage edit moves five levels at once, a cost edit moves a band whose boundaries are offset by one from the tier bands.

Check: `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=`
Takes effect: full game restart
Code: Code changes required in `Main/Features/TroopProgression/TroopCostService.cs`

## Gotchas

- **The validator does not check ranges.** `tools/validate_moduledata.py` checks references and a handful of named invariants. Only three JSON schemas exist under `tools/schemas/` (`taom_npccharacter.json`, `taom_spcultures.json`, `taom_equipmentsets.json`), and none of them covers `taom_partyTemplates.xml`, `troop_weights.xml` or any Armory item file. A body armour of 500 passes every gate in the repo. <!-- measured: ls tools/schemas/ | wc -l 2026-09-05 -->
- **A skill above 500 buys nothing on the ranged accuracy term** and a level above 32 buys nothing on formation position error. `SandboxAgentStatCalculateModel.cs:993`, `BasicCharacterObject.cs:74`.
- **A horse in the roster does not make a troop mounted.** For every nonhero, `IsMounted` comes from `default_group`, so a cavalry roster under `default_group="Infantry"` pays a foot wage and simulates as foot. `BasicCharacterObject.cs:489-496`.
- **Two balance features write to one number and can cancel.** A heavy roster's elite tax can subtract more than a culture party-size feat adds, which is why the evil-culture feats once carried a 20% floor; #818 replaced it with a 10% cap and accepts the cancellation at +5%. `docs/reviews/lessons/gamemodels-services.md:408-425`.
- **An explicit `value=` on an item silences the whole price model.** `ItemObject.cs:477-484`. A hand-set `value="6000"` on a starter weapon is invisible to any armour or tier pass.
- **A `modifier_group` the engine does not know resolves to null with no warning**, and the item then never rolls any modifier. Two shipped examples exist: `modifier_group="mail"` and `modifier_group="false"`. The legal set is the 20 group ids listed above.
- **Party template prose in the docs is stale by a factor of 13.** Sum the file.
- **Troop weight doc counts are stale.** 224 live rows (2026-11-15), not 80, not 87, not 105 and not 133.

### Questions this chapter cannot answer

- **What the full skill-to-stat mapping is.** Only the four relationships above were traced. `Modules/SandBox/SandBox.GameComponents/SandboxAgentStatCalculateModel.cs` is 1670 lines and no TAOM doc summarises it; [`agent-stats-and-driven-properties.md`](../reference/engine/agent-stats-and-driven-properties.md) covers the model plumbing and states no numbers, and its own citations are v1.4.5.
- **Which armour curve wins, `STAT_TIERS` or `SLOT_BASELINES`.** Answered 2026-09-13: neither for a capped kingdom; `KINGDOM_CAPS` in `rebalance_armor.py` does, and the Black Numenorean generator imports it. The eight per-culture generators' private `STAT_TIERS` copies (`generate_dale_armor.py` to `generate_rhun_armor.py`) are still not reconciled with it and would write legacy numbers.
- **What the mount-package troop weights were sized against.** The file's header comment says the spider, elephant and Mumakil rows price a mount package; the sizing is in no doc.
- **Whether a culture whose whole roster is heavy is meant to sit at half the party cap.** The elite tax degenerates into a flat cut for such a roster, Rivendell and Mirkwood are the two, and neither takes a party-size feat. [`troop-weight-system.md`](../features/troop-weight-system.md) raises the question and leaves it open.
- **Whether the settlement prosperity floors were chosen to sit just under the engine bands.** The floor table and the thresholds are both known; the intent is not recorded.

## Numbers in this chapter

| Number | Command | Date |
|---|---|---|
| 948 `[SettingProperty` lines (472 group, 470 value, 2 buttons, 4 commented out; 104 groups) | `grep -c "\[SettingProperty" Main/Features/TaomSettings.cs` and the value-attribute grep in the paragraph above | 2026-11-03 |
| 1064 troop levels across 25 files; levels 1, 6, 7, 11, 16, 21, 26, 31, 36, 41, 46, 51 | `python -c "import glob,re,collections;c=collections.Counter();[c.update(int(m) for m in re.findall(r'level=\"(\d+)\"',open(f,encoding='utf-8-sig').read())) for f in glob.glob('Main/_Module/ModuleData/troops/troops_*.xml')];print(sum(c.values()),sorted(c))"` | 2026-11-03 |
| 31 troop culture rows, 20 armour culture keys | `python -c "import re,sys;sys.path.insert(0,'tools');import rebalance_troops as rb;a=open('tools/rebalance_armor.py',encoding='utf-8').read();print(len(rb.CULTURE_PCT),len(re.findall(r\"^    '[a-z_]+':\",re.search(r'^CULTURAL_MODS = \{(.*?)^\}',a,re.S\|re.M).group(1),re.M)))"` | 2026-11-15 |
| Damage surviving magnitude 100 at armour 0 / 33 / 43 / 60 | `python -c "bf={'Blunt':0.6,'Cut':0.1,'Pierce':0.25}; sub={'Cut':0.5,'Pierce':0.33,'Blunt':0.2}; f=lambda t,ae:(lambda n2: bf[t]*n2+(1-bf[t])*max(0.0,n2-ae*sub[t]))(100*50.0/(50.0+ae)); print([(ae,{t:round(f(t,ae),1) for t in ('Cut','Pierce','Blunt')}) for ae in (0,33,43,60)])"` | 2026-09-05 |
| 8883 denars, tier 3.9, 51.69 tier factor; 5582 at default appearance | `python -c "print(int(120*2.75**((33+10)*0.1-0.4)*(1+0.2*(3-1))+100*(3-1)), round(2.75**((33+10)*0.1-0.4),2))"` and the same with `0.5` for appearance | 2026-09-05 |
| Power 1.68 on foot at tier 4, 2.52 mounted at tier 5 | `python -c "print((2+4)*(10+4)*0.02, (2+5)*(10+5)*0.02*1.2)"` | 2026-09-05 |
| Vanilla tiers 7 to 10 at 3.06 / 3.60 / 4.18 / 4.80 against TAOM's 2.91 / 3.26 / 3.61 / 3.96, 5 to 18 percent lower | `python -c "v=lambda t:(2+t)*(10+t)*0.02;sh={7:2.91,8:3.26,9:3.61,10:3.96};print([(t,round(v(t),2),sh[t],round(100*(v(t)-sh[t])/v(t),1)) for t in (7,8,9,10)])"` | 2026-09-05 |
| 14.3 percent, the gap between `CharacterObject.GetPower` and the real auto-resolve number at tier 4 | `python -c "print(round(100*(1-((2+4)*(8+4)*0.02)/((2+4)*(10+4)*0.02)),1))"` | 2026-09-05 |
| `battle_balance_config.json` rows T0 to T6 equal the vanilla formula | `python -c "import json;d=json.load(open('Main/_Module/ModuleData/configs/battle_balance_config.json'))['TroopPower']['TierPower'];print([(k,v,round((2+int(k[1:]))*(10+int(k[1:]))*0.02,2)) for k,v in d.items()])"` | 2026-09-05 |
| 510 party templates; goblin 320, mordor 267, isengard 260, erebor 225, gondor 200, rivendell 150 | `python -c "import xml.etree.ElementTree as ET;r=ET.parse('Main/_Module/ModuleData/taom_partyTemplates.xml').getroot();t=r.findall('.//MBPartyTemplate');print(len(t))"` plus the per-template max sums | 2026-11-03 |
| 224 live `<TroopWeight>` rows: 137 at 2.0, 79 at 3.0, 6 at 4.0, 1 at 12.0, 1 at 20.0 | `python -c "import xml.etree.ElementTree as ET,collections;r=ET.parse('Main/_Module/ModuleData/TroopWeights/troop_weights.xml').getroot();w=[x.get('weight') for x in r.findall('.//TroopWeight')];print(len(w),sorted(collections.Counter(w).items()))"` | 2026-11-15 |
| 20 item modifier groups | `grep -oE 'id="[^"]+"' Native/ModuleData/item_modifiers_groups.xml \| wc -l` | 2026-09-05 |
| 3 validator schemas | `ls tools/schemas/ \| wc -l` | 2026-09-05 |
| 9 keys in `settlement_food_config.json` | `grep -o '"[a-zA-Z]*"' Main/_Module/ModuleData/settlement_food/settlement_food_config.json \| sort -u \| wc -l` | 2026-09-06 |
| No `StrikeMagnitudeModel` or `ItemValueModel` override in TAOM | `grep -rn "StrikeMagnitudeModel" Main/` and `grep -rn "ItemValueModel" Main/`, both empty | 2026-09-05 |

## Read next

- [troop-skill-balance.md](../features/troop-skill-balance.md)
- [armor-balance.md](../features/armor-balance.md)
- [starting-equipment-tuning.md](../features/starting-equipment-tuning.md)
- [troop-weight-system.md](../features/troop-weight-system.md)
- [auto-resolve-diagnostics.md](../features/auto-resolve-diagnostics.md)
- [troop-progression.md](../features/troop-progression.md)
- [ai-party-size.md](../features/ai-party-size.md)
- [cultural-feats.md](../features/cultural-feats.md)
- [party-template-sizing.md](../reference/party-template-sizing.md)
- [gamemodel-registry.md](../reference/gamemodel-registry.md)
- [settlement-economy-food-prosperity.md](../reference/engine/settlement-economy-food-prosperity.md)
- [lessons: GameModels and Services](../reviews/lessons/gamemodels-services.md)
- [tools README](../../tools/README.md)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/mcm.md](../features/mcm.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/configs-balance.md](./configs-balance.md)
- [docs/modding/party-templates.md](./party-templates.md)
- [docs/modding/README.md](./README.md)
- [docs/modding/recipe-new-mod-from-zero.md](./recipe-new-mod-from-zero.md)
- [docs/modding/settlements.md](./settlements.md)
- [docs/modding/skill-sets.md](./skill-sets.md)
- [docs/modding/troops.md](./troops.md)
- [docs/modding/validation-and-testing.md](./validation-and-testing.md)

<!-- backlinks-end -->
