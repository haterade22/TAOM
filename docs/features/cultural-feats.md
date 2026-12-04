# Custom Culture Feats

## Overview

Each of TAOM's 10 custom cultures now has 3 unique cultural feats (2 bonuses + 1 penalty) that provide gameplay differentiation. This replaces the placeholder Empire feats that all cultures previously shared. Additionally, Dunland (XSLT culture) was reassigned from Empire feats to Battanian feats for better lore fit.

On top of the base feats, **terrain movement-speed feats** give 25 cultures a flat party-speed bonus on their "home" terrain (forest / snow / steppe / desert / plain / swamp) plus a night bonus for Mordor (see the [Terrain Movement-Speed Feats](#terrain-movement-speed-feats) section). **Village volunteer respawn-rate feats** (4 cultures) and **per-settlement notable-count feats** layer on top (see [Village Volunteer Respawn-Rate Feats](#village-volunteer-respawn-rate-feats) and [Per-Settlement Notable-Count Feats](#per-settlement-notable-count-feats)). The feat total was **133** on 2026-12-02, before the seven [garrison traits](#garrison-traits-1688-2026-12-02) that make it 140: 97 (the original 59 base + 18 terrain + 3 party-size + 4 volunteer-respawn + 4 village notable + 9 per-occupation town notable) **+ 8 new-culture feats** (Goblin ×4 + Misty Mountain Orcs ×4, both playable cultures added 2026-05/06) **+ 24 Wave 1 expansion feats** (2026-06-07: economy/raid/morale/loyalty/smithing/food breadth for thinly-covered cultures, namely Dale, Khand, Harad, Rhûn, Umbar, Mordor, Erebor, Lothlorien, Mirkwood, Goblin and Misty Mountain Orcs; all plug into existing `CulturalFeatsService.Apply*` methods, no new GameModels) **+ 1 Blue Craig party-size feat** (2026-08-14: `taom_bluecraig_party_size`, split off Goblin-town's shared feat at the identical 40%, so the split moved nothing in play) **+ 3 production feats** (2026-12-02: Gondor food, Rohan horses, Isengard war goods; Mordor's grain feat became a food-and-war feat, so it adds none; see [fort-production.md](fort-production.md)).

## Why This Exists

- **Vanilla behavior:** Each of Bannerlord's 6 cultures has 3 unique feats affecting economy, military, and production
- **TAOM requirement:** All 10 custom cultures used identical Empire feats — no gameplay differentiation between Erebor Dwarves and Mordor Orcs
- **Without this feature:** Every culture plays identically in terms of garrison wages, army costs, production bonuses

## Architecture

### Design Challenge

`FeatObject` is a sealed class — cannot be subclassed. Feats must be registered via `RegisterPresumedObject()` BEFORE `CultureObject.Deserialize()` reads XML. The vanilla `DefaultCulturalFeats` is created during `Campaign.InitializeDefaultCampaignObjects()` (private method).

### Solution Approach

1. **Harmony postfix** on `Campaign.InitializeDefaultCampaignObjects()`: registers the 140 custom `FeatObject` instances right after vanilla feats
2. **GameModel overrides**: the models check `culture.HasFeat()` for custom feats (the list: `grep -rlE "CultureFeatAdapter|ICulturalFeatsService" Main --include=*Model.cs`)
3. **XML assignment** — each culture's `<cultural_feats>` block references the custom feat string IDs

### Component Diagram

```
TaomCulturalFeats.cs (static singleton, 140 FeatObject instances)
        |
Harmony Postfix: Campaign.InitializeDefaultCampaignObjects()
        |
taom_spcultures.xml (<cultural_feats> references feat IDs)
        |
GameModel overrides (check culture.HasFeat() and apply bonuses)
```

### Party-Culture Resolution — the `ResolvePartyCulture` chokepoint

GameModels that key feats off a **party's** culture (PartySize, PartyMorale, PartySpeed, FoodConsumption, PartyTroopUpgrade, BattleReward) resolve culture through one boundary helper — `CultureFeatAdapter.ResolvePartyCulture(PartyBase)` and its `FromOrNull(PartyBase)` wrapper — never inline. It mirrors vanilla `PartyBaseHelper.HasFeat` precedence, every step null-safe:

```csharp
party.LeaderHero?.Culture
    ?? party.MapFaction?.Culture           // null-safe stand-in for party.Culture
    ?? party.MobileParty?.Owner?.Culture   // null-safe stand-in for party.Owner
    ?? party.Settlement?.Culture;
```

**Why `party.MapFaction?.Culture`, never `party.Culture`:** `PartyBase.Culture` is `MapFaction.Culture` with no null guard (PartyBase.cs:255), and `MapFaction` is null for a faction-less party (e.g. an empty lord party during `Army.OnSiegeStarted` strength calc). `party.Culture` throws the NRE *inside its own getter*, so an `if (party.Culture != null)` guard can't help. This shipped as a campaign-map crash (issue #281, RCA [`rca-culturefeat-partyculture-nre-2026-06-15.md`](../reviews/rca-culturefeat-partyculture-nre-2026-06-15.md)); the chokepoint above is the fix. `Hero.Culture` and `Settlement.Culture` are plain fields, safe once the owner/settlement is non-null. **`PartyBase.Owner` is NOT safe:** its getter is `_customOwner ?? (IsMobile ? MobileParty.Owner : Settlement.Owner)`, and `Settlement.Owner` is `OwnerClan.Leader` with no guard, which throws for a settlement that is neither Village/Town/Hideout (TAOM_Map's `retirement_retreat`; shipped as the v2.0.8.0 new-campaign CTD, crash 0b462fd8). The chokepoint therefore resolves owner via `MobileParty?.Owner` (`=> _partyComponent?.PartyOwner`, null-safe), and an assembly-wide IL test (`PartyOwnerGetterBanTests`) bans `PartyBase.get_Owner` from TAOM.dll outright. Per-hero career passives resolve their hero through the same-shaped `CareerPassiveHero.ResolveId` helper (owner first), except PartySize, which is leader-only (`party.LeaderHero`, #768).

**Uniformity (2026-06-15):** all **9** party-culture feat models route through this chokepoint — PartySize, PartyMorale, PartySpeed, FoodConsumption, PartyTroopUpgrade, BattleReward, and (swept 2026-06-15) ArmyManagement, Raid, and PartyWage (line 49). The last three previously resolved inline as `Owner?.Culture` — null-safe (never the throwing `party.Culture`, so no crash) but precedence-inconsistent, skipping `LeaderHero`. Migrating them makes every party-culture feat resolve identically and matches vanilla `HasFeat`; it also closes the door on a future `?? party.Culture` fallback silently reintroducing the NRE. *Behavior shift:* a hero of culture A leading a party owned by a culture-B clan now gets A's army-influence / raid-damage / wage feats (the leader's culture), not B's. **Deliberately excluded** because they are *not* party-scoped: garrison wage (`TaomPartyWageModel.ResolveGarrisonInputs`, keyed on the fief owner's culture), the settlement-owner feat models (`TaomSettlementLoyaltyModel`, `TaomBuildingConstructionModel`, `TaomSettlementMilitiaModel`), and per-hero `StringId` career passives.

**Base-call protection — `PartyBaseHelper_HasFeat_Patch` (Codex review, 2026-06-15).** The chokepoint protects TAOM's *own* feat checks, but each `TaomXxxModel` calls `base.XxxMethod()` first, and several vanilla base methods (`DefaultArmyManagementCalculationModel.DailyBeingAtArmyInfluenceAward`, `DefaultBattleRewardModel.CalculateRenownGain`, `DefaultPartySpeedCalculatingModel.CalculateFinalSpeed`, `DefaultPartyTroopUpgradeModel.GetGoldCostForUpgrade`) call vanilla `PartyBaseHelper.HasFeat` → the same throwing `party.Culture`, so the NRE could still fire *inside the base call*. A Harmony Prefix on `Helpers.PartyBaseHelper.HasFeat` ([`Hooks/PartyBaseHelper_HasFeat_Patch.cs`](../../Main/Features/CulturalFeats/Hooks/PartyBaseHelper_HasFeat_Patch.cs), `Patch18_CulturalFeats` category) replaces its body with `ResolvePartyCulture(party)?.HasFeat(feat) ?? false` — fixing the vanilla bug at the source for every caller, behaviorally identical to vanilla for non-crashing inputs. The systemic lesson: fixing your own boundary doesn't protect the vanilla `base.X()` you call into. See [the RCA Phase 3e addendum](../reviews/rca-culturefeat-partyculture-nre-2026-06-15.md).

## Configuration

### Config: `Main/_Module/ModuleData/taom_spcultures.xml`

Each culture has a `<cultural_feats>` block; the number of feat IDs varies by culture (2 to 17 on 2026-12-03). Erebor's begins:

```xml
<cultural_feats>
  <feat id="taom_erebor_garrison_wage" />
  <feat id="taom_erebor_animal_production" />
  <feat id="taom_erebor_construction_speed" />
</cultural_feats>
```

### Base Culture Feats (62)

> The two forest feats below (`taom_mirkwood_forest_speed`, `taom_lothlorien_forest_speed`) were reworked into the terrain system — they now apply a **flat +10%** in forest instead of scaling the vanilla forest penalty. See [Terrain Movement-Speed Feats](#terrain-movement-speed-feats).


| Culture | Feat ID | Effect | Bonus | Positive |
|---------|---------|--------|-------|----------|
| Erebor | `taom_erebor_garrison_wage` | -25% garrison wage | -0.25 | Yes |
| Erebor | `taom_erebor_production` | +10% all village production | 0.1 | Yes |
| Erebor | `taom_erebor_construction_speed` | -15% construction speed | -0.15 | No |
| Erebor | `taom_erebor_loyalty` | +1 settlement loyalty/day | 1.0 | Yes |
| Erebor | `taom_erebor_morale` | +5 party morale | 5.0 | Yes |
| Erebor | `taom_erebor_smithing` | -30% smithing energy cost | -0.3 | Yes |
| Rivendell | `taom_rivendell_army_influence` | +35% army influence award | 0.35 | Yes |
| Rivendell | `taom_rivendell_hearth_growth` | +20% village hearth growth | 0.2 | Yes |
| Rivendell | `taom_rivendell_army_influence_cost` | +25% army influence cost | 0.25 | No |
| Rivendell | `taom_rivendell_food_consumption` | -15% food consumption | -0.15 | Yes |
| Rivendell | `taom_rivendell_loyalty` | +0.5 settlement loyalty/day | 0.5 | Yes |
| Mirkwood | `taom_mirkwood_forest_speed` | +10% movement speed in forest (reworked from -60% penalty reduction) | 0.1 | Yes |
| Mirkwood | `taom_mirkwood_militia_production` | +25% veteran militia chance | 0.25 | Yes |
| Mirkwood | `taom_mirkwood_hearth_growth` | -20% hearth growth | -0.2 | No |
| Mirkwood | `taom_mirkwood_food_consumption` | -15% food consumption | -0.15 | Yes |
| Mirkwood | `taom_mirkwood_morale` | +3 party morale | 3.0 | Yes |
| Lothlorien | `taom_lothlorien_forest_speed` | +10% movement speed in forest (reworked from -50% penalty reduction) | 0.1 | Yes |
| Lothlorien | `taom_lothlorien_garrison_wage` | -20% garrison wage | -0.2 | Yes |
| Lothlorien | `taom_lothlorien_construction_speed` | -10% construction speed | -0.1 | No |
| Lothlorien | `taom_lothlorien_food_consumption` | -15% food consumption | -0.15 | Yes |
| Lothlorien | `taom_lothlorien_loyalty` | +0.5 settlement loyalty/day | 0.5 | Yes |
| Lothlorien | `taom_lothlorien_morale` | +3 party morale | 3.0 | Yes |
| Isengard | `taom_isengard_cheaper_recruits` | -15% mounted recruit cost | -0.15 | Yes |
| Isengard | `taom_isengard_garrison_wage` | -20% garrison wage | -0.2 | Yes |
| Isengard | `taom_isengard_decision_penalty` | +25% decision penalty | 0.25 | No |
| Isengard | `taom_isengard_party_size` | +10% party size (was +20%, capped at +5% 2026-10-18 by #818, raised to the 10% cap 2026-11-23) | 0.10 | Yes |
| Isengard | `taom_isengard_construction_speed` | +15% construction speed | 0.15 | Yes |
| Isengard | `taom_isengard_smithing` | -20% smithing energy cost | -0.2 | Yes |
| Isengard | `taom_isengard_raid_damage` | +20% raid damage | 0.2 | Yes |
| Isengard | `taom_isengard_war_production` | +40% war goods (iron, wood) production | 0.4 | Yes |
| Gundabad | `taom_gundabad_army_influence_cost` | -40% army influence cost | -0.4 | Yes |
| Gundabad | `taom_gundabad_grain_production` | +15% grain production | 0.15 | Yes |
| Gundabad | `taom_gundabad_wage` | +10% party wages | 0.1 | No |
| Gundabad | `taom_gundabad_party_size` | +5% party size (was +30%, +20% from 2026-05-31, capped 2026-10-18, #818) | 0.05 | Yes |
| Gundabad | `taom_gundabad_raid_damage` | +25% raid damage | 0.25 | Yes |
| Umbar | `taom_umbar_cheaper_caravans` | -25% caravan cost | 0.75 | Yes |
| Umbar | `taom_umbar_renown` | +8% renown from battles | 0.08 | Yes |
| Umbar | `taom_umbar_wage` | +8% party wages | 0.08 | No |
| Umbar | `taom_umbar_tariff_income` | +15% tariff income | 0.15 | Yes |
| Dol Guldur | `taom_dolguldur_army_influence_cost` | -50% army influence cost | -0.5 | Yes |
| Dol Guldur | `taom_dolguldur_militia_production` | +20% veteran militia chance | 0.2 | Yes |
| Dol Guldur | `taom_dolguldur_construction_speed` | -20% construction speed | -0.2 | No |
| Dol Guldur | `taom_dolguldur_party_size` | +5% party size (was +25%, +20% from 2026-05-31, capped 2026-10-18, #818) | 0.05 | Yes |
| Dol Guldur | `taom_dolguldur_food_consumption` | +10% food consumption | 0.1 | No |
| Gondor | `taom_gondor_garrison_wage` | -20% garrison wage | -0.2 | Yes |
| Gondor | `taom_gondor_army_influence` | +30% army influence award | 0.3 | Yes |
| Gondor | `taom_gondor_hearth_growth` | -15% hearth growth | -0.15 | No |
| Gondor | `taom_gondor_party_size` | +2.5% party size (retuned 2026-05-31; was +10%) | 0.025 | Yes |
| Gondor | `taom_gondor_loyalty` | +1 settlement loyalty/day | 1.0 | Yes |
| Gondor | `taom_gondor_morale` | +5 party morale | 5.0 | Yes |
| Gondor | `taom_gondor_food_production` | +15% food production | 0.15 | Yes |
| Mordor | `taom_mordor_army_influence_cost` | -60% army influence cost | -0.6 | Yes |
| Mordor | `taom_mordor_food_war_production` | +15% food and war goods (iron, wood) production (replaced Nurn Farmlands, grain +20%, 2026-12-02) | 0.15 | Yes |
| Mordor | `taom_mordor_wage` | +20% party wages | 0.2 | No |
| Mordor | `taom_mordor_party_size` | +5% party size (was +30%, cut to +10% 2026-05-31, restored to +20% 2026-08-14, capped 2026-10-18, #818) | 0.05 | Yes |
| Mordor | `taom_mordor_raid_damage` | +25% raid damage | 0.25 | Yes |
| Rohan | `taom_rohan_mounted_cost` | -15% mounted recruit/upgrade cost | -0.15 | Yes |
| Rohan | `taom_rohan_mounted_wage` | -15% mounted troop wages | -0.15 | Yes |
| Rohan | `taom_rohan_infantry_speed` | -10% speed when >50% infantry | -0.1 | No |
| Rohan | `taom_rohan_loyalty` | +0.5 settlement loyalty/day | 0.5 | Yes |
| Rohan | `taom_rohan_morale` | +5 party morale | 5.0 | Yes |
| Rohan | `taom_rohan_horse_production` | +15% horse production | 0.15 | Yes |

A culture cloned from another carries its donor's feat ids rather than new ones. Ered Luin (2026-10-27) carries
six of Erebor's: production, construction speed, loyalty, morale, smithing and snow speed, and not
`taom_erebor_garrison_wage` or `taom_erebor_tariff_income`. Arthedain, Cardolan and Rhudaur carry Gondor's
garrison wage, hearth growth, loyalty, morale and plain speed feats.

### Terrain Movement-Speed Feats

25 cultures gain a flat party movement-speed `AddFactor` bonus while on their "home" terrain. The bonus **stacks on top of** vanilla's terrain modifiers (e.g. vanilla forest is -20% since v1.5.2, -30% before; desert -10%; night -25%). Terrain is read each speed recalc in `TaomPartySpeedModel`, mapped from the sealed `TerrainType` to the TAOM-owned `TerrainKind` enum at the boundary (`TerrainType.Dune` folds into `Desert`); the Mordor night bonus keys off `Campaign.Current.IsNight` and is terrain-independent.

| Terrain | Cultures (culture StringId) | Feat IDs | Bonus |
|---------|------------------------------|----------|-------|
| Forest | Mirkwood, Lothlorien, Rivendell, Lindon (Rivendell's feat) | `taom_mirkwood_forest_speed`, `taom_lothlorien_forest_speed`, `taom_rivendell_forest_speed` | +10% |
| Snow | Erebor (Dwarves), Ered Luin (Erebor's feat), Gundabad, Goblin-town, Blue Craig (Goblin-town's feat), Misty Mountain Orcs | `taom_erebor_snow_speed`, `taom_gundabad_snow_speed`, `taom_goblin_snow_speed`, `taom_mistymountainorcs_snow_speed` | +10% |
| Steppe | Khand (battania), Rhûn (khuzait) | `taom_khand_steppe_speed`, `taom_rhun_steppe_speed` | +10% |
| Desert | Umbar, Harad (aserai), Shaghâna, Âbanissa | `taom_umbar_desert_speed`, `taom_harad_desert_speed`, `taom_shaghana_desert_speed`, `taom_abanissa_desert_speed` | +10% |
| Plain | Gondor, Arthedain, Cardolan and Rhudaur (Gondor's feat), Rohan (vlandia), Dale (sturgia), Dunland (empire), Isengard | `taom_gondor_plain_speed`, `taom_rohan_plain_speed`, `taom_dale_plain_speed`, `taom_dunland_plain_speed`, `taom_isengard_plain_speed` | +10% |
| Plain | Mordor | `taom_mordor_plain_speed` | **+5%** |
| Swamp | Isengard | `taom_isengard_swamp_speed` | +10% |
| Swamp | Mordor | `taom_mordor_swamp_speed` | **+5%** |
| Night (any terrain) | Mordor | `taom_mordor_night_speed` | +10% |

**Mordor** deliberately gets a smaller terrain buff (+5%) offset by its unique night bonus (+10%). The elven forest feats were unified to a flat +10% (previously Mirkwood ~+18% / Lothlorien ~+15% net via penalty reduction).

**Note on `TerrainType.Snow` (terrain, not weather — intentional):** the snow bonus keys off the *terrain* type returned by `GetFaceTerrainType`, not snowy *weather*. Vanilla's snow *slowdown* is weather-derived (`MapWeatherModel` Snowy/Blizzard → synthesised `TerrainType.Snow` + −10%), so on the *vanilla* map `GetFaceTerrainType` rarely returns `Snow`. **On the TAOM map this is not a problem:** the `TAOM_Map` navmesh faces around the snowy regions are author-painted with terrain id `3` (= `TerrainType.Snow`), so `GetFaceTerrainType` returns `Snow` there and the Erebor/Gundabad bonus fires as intended. Keep the snow check terrain-based (do not switch it to weather detection) — it matches how the custom map is authored.

### Village Volunteer Respawn-Rate Feats

Four cultures gain a flat `AddFactor` bonus on the per-notable daily volunteer-production probability returned by `DefaultVolunteerModel.GetDailyVolunteerProductionProbability(Hero notable, int index, Settlement settlement)`. The vanilla value (typically 0.7–0.95) is wrapped in `ExplainedNumber`, our factor is added, and the result is clamped to `[0,1]`. Keyed on `settlement.OwnerClan?.Culture` — economic/recruitment effects follow ownership (a Mordor village produces faster while Mordor owns it; conquest by another culture removes the bonus on the next daily tick). Matches how `TaomSettlementMilitiaModel` resolves the same trade-off.

No vanilla culture has a volunteer-rate feat to mirror, so this is a brand-new hook site. The `ExplainedNumber + AddFactor` pattern matches how vanilla itself applies the Cantons kingdom policy and the CavalryTactics perk inside the same `DefaultVolunteerModel` method.

| Culture (StringId) | Feat ID | Bonus |
|--------------------|---------|-------|
| Dunland (`empire`) | `taom_dunland_volunteer_rate` | +10% |
| Gundabad (`gundabad`) | `taom_gundabad_volunteer_rate` | +20% |
| Dol Guldur (`dolguldur`) | `taom_dolguldur_volunteer_rate` | +20% |
| Mordor (`mordor`) | `taom_mordor_volunteer_rate` | +20% |

### Per-Settlement Notable-Count Feats

`TaomNotableSpawnModel : DefaultNotableSpawnModel` overrides `GetTargetNotableCountForSettlement(Settlement, Occupation)`. Maps the sealed TaleWorlds `Occupation` to TAOM-owned `NotableOccupationKind` at the boundary (ADR-007). Keyed on `settlement.Culture` (settlement identity, NOT `OwnerClan.Culture` — an Isengard town stays Isengard-flavored even when conquered).

Vanilla totals: **town = 5 notables** (2 Merchant + 1 Artisan + 2 Gang Leader), **village = 3** (2 RuralNotable + 1 Headman).

**Town uses per-occupation `AddType.Add` feats** (flat extras above vanilla base) so each culture can tune Merchant / Artisan / Gang Leader independently. A uniform per-(culture, town) multiplier could only ever scale all three together, which collapsed at small bases (`ceil(2 × 1.05)` = `ceil(2 × 1.50)` = 3 for both Merchants and Gang Leaders) and prevented asymmetric distributions like Isengard's "few Merchants, many Gang Leaders." Village stays on the per-(culture, village) `AddFactor` model since the user spec doesn't differentiate village occupations.

**Town target distributions:**

| Culture | Merchant | Artisan | Gang Leader | Total | Rationale |
|---------|----------|---------|-------------|-------|-----------|
| Vanilla | 2 | 1 | 2 | **5** | baseline |
| Mordor | 2 | 1 | 4 (+2) | **7** | modest, evil-but-coordinated |
| Gundabad | 2 | 2 (+1) | 5 (+3) | **9** | growing horde |
| **Isengard** | 4 (+2) | 2 (+1) | **14 (+12)** | **20** | Isengard has only 1 town; recruitment hub vs Rohan's distributed map |
| **Dol Guldur** | 3 (+1) | 2 (+1) | **15 (+13)** | **20** | shadow command center |

**Town feats (Add semantics)** — only registered when non-zero:

| Culture | Merchant | Artisan | Gang Leader |
|---------|----------|---------|-------------|
| Isengard | `taom_isengard_notable_count_town_merchant` (+2) | `..._artisan` (+1) | `..._gang_leader` (+12) |
| Dol Guldur | `taom_dolguldur_notable_count_town_merchant` (+1) | `..._artisan` (+1) | `..._gang_leader` (+13) |
| Mordor | — | — | `taom_mordor_notable_count_town_gang_leader` (+2) |
| Gundabad | — | `taom_gundabad_notable_count_town_artisan` (+1) | `taom_gundabad_notable_count_town_gang_leader` (+3) |

**Village feats (legacy AddFactor + ceiling)** — `taom_{culture}_notable_count_village` at 10% (Isengard/DolGuldur/Gundabad) or 5% (Mordor); all currently produce **3 RuralNotable + 2 Headman = 5** since `ceil(2 × 1.05)` = `ceil(2 × 1.10)` = 3 and `ceil(1 × 1.05)` = `ceil(1 × 1.10)` = 2.

**Template-count expansion for Gang Leaders:** the 14-Isengard and 15-Dol Guldur targets exceed each culture's vanilla 6 Gang Leader templates; without more, the engine clones the same archetype multiple times. Authored 8 new Isengard Gang Leaders (`spc_notable_isengard_gl5` … `gl12`) and 9 new Dol Guldur Gang Leaders (`spc_notable_dolguldur_gl5` … `gl13`), all defined in `characters/npcs_*.xml` AND registered in the culture's `<notable_templates>` block in `taom_spcultures.xml` (the two-layer registration rule). Mordor and Gundabad targets stay within their existing 6 GL templates.

**Known characteristic — duplicate archetype selection at target = pool size.** Vanilla `DefaultHeroCreationModel.GetRandomTemplateByOccupation` samples templates from `culture.NotableTemplates` *with replacement* (it filters by occupation, then weighted-random picks without removing the selected template from the pool). For Isengard (14 GL templates, target 14) and Dol Guldur (15 GL templates, target 15), this means each town's authored GL roster will have expected `≈ N × (1 − (1 − 1/N)^N) ≈ 0.632 N` distinct archetypes — roughly 9 distinct of 14 (Isengard) and 9.5 distinct of 15 (Dol Guldur), with the remaining slots being duplicate names/portraits. This is intentional: the design goal was AI-recruitment density (Rohan-tier town hubs), not encyclopedia name diversity. Adding pool headroom (e.g., 20 templates for 14 targets) or patching vanilla to a no-replacement selector would mitigate, but each costs authoring effort or a Harmony patch on a hot path. Codex flagged this MEDIUM on 2026-05-31 (see `docs/reviews/codex-adversarial-cultural-feats-per-occupation-2026-05-31.md`).

**Why these four cultures also needed a 3rd RuralNotable template** (`spc_notable_{isengard,mordor,dolguldur,gundabad}_23`): with +10% village notable count the RuralNotable target ceils from 2 → 3, but each culture had only 2 RuralNotable templates. Without the 3rd, the engine reuses one — same name, same archetype, twice. The new template duplicates `_22`'s structure with a distinct LOTR-flavored name. This extends the `.claude/rules/xml-data.md` convention ("Rural Notables (2)") to **3 for these four cultures only** — every other culture still has 2.

### XSLT Cultures

The six vanilla-wrapped cultures get their terrain feat appended to their `<cultural_feats>` in `spcultures.xslt`. Dunland/Rohan already had a TAOM override block (feat added inline); Harad/Rhûn/Dale/Khand pass vanilla feats through, so a dedicated `Culture[@id='X']/cultural_feats` template copies the vanilla feats and appends the TAOM feat (preserving vanilla bonuses).

| Culture | Feats Used | Terrain feat appended |
|---------|-----------|-----------------------|
| Dunland (empire) | Battanian feats (inline override) | `taom_dunland_plain_speed` |
| Rohan (vlandia) | Custom C# feats (inline override) | `taom_rohan_plain_speed` |
| Harad (aserai) | Aserai feats (unchanged) | `taom_harad_desert_speed` |
| Rhûn (khuzait) | Khuzait feats (unchanged) | `taom_rhun_steppe_speed` |
| Dale (sturgia) | Sturgian feats (unchanged) | `taom_dale_plain_speed` |
| Khand (battania) | Battanian feats (unchanged) | `taom_khand_steppe_speed` |

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/CulturalFeats/TaomCulturalFeats.cs` | Feat registration + static accessors (140 feats) |
| `Main/Features/CulturalFeats/TerrainKind.cs` | TAOM-owned terrain enum (boundary type for the speed model → service, ADR-007) |
| `Main/Features/CulturalFeats/ICulturalFeatsService.cs` / `CulturalFeatsService.cs` | Per-feat dispatch incl. `ApplyTerrainSpeedFeats` |
| `Main/Features/CulturalFeats/Hooks/Campaign_InitializeDefaultCampaignObjects_Patch.cs` | Harmony postfix for registration timing |
| `Main/Features/CulturalFeats/Models/TaomArmyManagementModel.cs` | Army influence award/cost feats |
| `Main/Features/CulturalFeats/Models/TaomPartySpeedModel.cs` | Terrain movement-speed feats + night + Rohan infantry speed + the player caravan factor (caravan-trade.md) |
| `Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs` | Party size limit feats |
| `Main/Features/CulturalFeats/Models/TaomFoodConsumptionModel.cs` | Food consumption feats; then the leader's career `FoodConsumption` factor (#769 E11) |
| `Main/Features/CulturalFeats/Models/TaomSettlementProsperityModel.cs` | Hearth growth feats |
| `Main/Features/CulturalFeats/Models/TaomSettlementMilitiaModel.cs` | Veteran militia feats |
| `Main/Features/CulturalFeats/Models/TaomBuildingConstructionModel.cs` | Construction speed feats |
| `Main/Features/CulturalFeats/Models/TaomVillageProductionModel.cs` | Production feats |
| `Main/Features/CulturalFeats/Models/TaomCaravanModel.cs` | Caravan cost feat |
| `Main/Features/CulturalFeats/Models/TaomBattleRewardModel.cs` | Renown feat; career `InfluenceGain` factor and `LootGold` share scale at battle end (#769 E11) |
| `Main/Features/CulturalFeats/Models/TaomPartyTroopUpgradeModel.cs` | Recruit cost feat |
| `Main/Features/CulturalFeats/Models/TaomSettlementLoyaltyModel.cs` | Settlement loyalty feats |
| `Main/Features/CulturalFeats/Models/TaomPartyMoraleModel.cs` | Party morale feats |
| `Main/Features/CulturalFeats/Models/TaomSmithingModel.cs` | Smithing energy cost feats |
| `Main/Features/CulturalFeats/Models/TaomClanFinanceModel.cs` | Tariff income feats; the enlistment wage line (display only); the career `DailyGold` count on both projections, also when `applyWithdrawals` is true (#769 E11); the Realms tribute lines from `RealmsCampaign.Tribute.cs` on the gold change, the income tile and the `CalculateClanExpenses` override |
| `Main/Features/CulturalFeats/Models/TaomRaidModel.cs` | Raid damage feats; the raid speed also applies the leader's career `TroopDamage` through `ApplyFactor`, which reads only the army-wide (All-class) pips of that class-filtered type (#769); `GetRaidLootMultiplier` is scaled by the receiving leader's career `RaidLoot` (#769 E11) |
| `Main/Features/TroopProgression/Models/TaomPartyWageModel.cs` | Wage/garrison feat checks (extended); the buyer's career `RecruitCost` in the recruitment cost (#769 E11) |
| `Main/Features/Diplomacy/Models/TaomDiplomacyModel.cs` | Decision penalty feat (extended) |
| `Main/_Module/ModuleData/taom_spcultures.xml` | Culture feat XML assignments (custom cultures) |
| `Main/_Module/ModuleData/spcultures.xslt` | Vanilla-wrapped culture feat overrides + terrain-feat append templates |

## Dependencies

- Harmony 2.x (patching `Campaign.InitializeDefaultCampaignObjects`)
- TaleWorlds.CampaignSystem.dll (`FeatObject`, `CultureObject`, `DefaultXxxModel` classes)

### Wave 1 Expansion Feats (24) — 2026-06-07

The "Wave model" for future feat work: feats are classified by implementation cost and shipped in waves.

- **Q-class** (Quick): plugs into an EXISTING `CulturalFeatsService.Apply*` method via one `HasFeat` check. No new GameModel, service method, or conditional logic. **Wave 1 is all Q-class.**
- **E-class** (Extension): adds a new override method to an EXISTING `Taom*Model` (e.g. post-victory morale on `TaomPartyMoraleModel`). Deferred to Wave 2.
- **N-class** (New model): a brand-new `Taom*Model` overriding a vanilla `Default*Model` not yet wrapped (e.g. prisoner take rate, sight range). Deferred to Wave 3.

Full menu (Wave 1 shipped + Wave 1.5/2/3 proposals): [`docs/research/cultural-feats-roadmap.md`](../research/cultural-feats-roadmap.md).

Wave 1 added 24 feats (105 → 129), targeting cultures that read thin after the #260 faction-map rewrite. Authoring discipline: an **axis-collision audit ran before authoring** (dropped a proposed Goblin party-size feat — Goblin already has "Goblin Swarm +40%"). Reviewed by `/deep-review` (5 agents) + `/review-codex` (0 CRITICAL/HIGH); RCA: [`docs/reviews/rca-cultural-feats-wave1-2026-06-07.md`](../reviews/rca-cultural-feats-wave1-2026-06-07.md).

| Culture | Feat ID | Effect | Bonus | Positive | Service method |
|---------|---------|--------|-------|----------|----------------|
| Mordor | `taom_mordor_smithing` | -15% smithing energy cost | -0.15 | Yes | ApplySmithingFeats |
| Erebor | `taom_erebor_tariff_income` | +5% tariff income | 0.05 | Yes | ApplyTariffIncomeFeats |
| Umbar | `taom_umbar_raid_damage` | +20% raid damage | 0.2 | Yes | ApplyRaidDamageFeats |
| Umbar | `taom_umbar_food_consumption` | -10% party food consumption | -0.1 | Yes | ApplyFoodConsumptionFeats |
| Lothlorien | `taom_lothlorien_volunteer_rate` | -15% village volunteer respawn | -0.15 | No | ApplyVolunteerRespawnFeats |
| Mirkwood | `taom_mirkwood_army_influence_cost` | +15% army influence cost | 0.15 | No | ApplyArmyInfluenceCost |
| Goblin | `taom_goblin_smithing` | -10% smithing energy cost | -0.1 | Yes | ApplySmithingFeats |
| Goblin | `taom_goblin_raid_damage` | +10% raid damage | 0.1 | Yes | ApplyRaidDamageFeats |
| Misty Mtn Orcs | `taom_mistymountainorcs_smithing` | -15% smithing energy cost | -0.15 | Yes | ApplySmithingFeats |
| Misty Mtn Orcs | `taom_mistymountainorcs_raid_damage` | +15% raid damage | 0.15 | Yes | ApplyRaidDamageFeats |
| Misty Mtn Orcs | `taom_mistymountainorcs_construction_speed` | -10% construction speed | -0.1 | No | ApplyConstructionSpeedFeats |
| Dale (sturgia) | `taom_dale_tariff_income` | +10% tariff income | 0.1 | Yes | ApplyTariffIncomeFeats |
| Dale (sturgia) | `taom_dale_renown` | +10% battle renown | 0.1 | Yes | ApplyRenownFeats |
| Dale (sturgia) | `taom_dale_loyalty` | -0.5 settlement loyalty/day | -0.5 | No | ApplyLoyaltyFeats |
| Khand (battania) | `taom_khand_renown` | +8% battle renown | 0.08 | Yes | ApplyRenownFeats |
| Khand (battania) | `taom_khand_tariff_income` | -10% tariff income | -0.1 | No | ApplyTariffIncomeFeats |
| Khand (battania) | `taom_khand_food_consumption` | -10% party food consumption | -0.1 | Yes | ApplyFoodConsumptionFeats |
| Khand (battania) | `taom_khand_party_size` | +5% party size limit | 0.05 | Yes | ApplyPartySizeFeats |
| Harad (aserai) | `taom_harad_morale` | +5 party morale | 5.0 | Yes | ApplyMoraleFeats |
| Harad (aserai) | `taom_harad_food_consumption` | -15% party food consumption | -0.15 | Yes | ApplyFoodConsumptionFeats |
| Harad (aserai) | `taom_harad_raid_damage` | +15% raid damage | 0.15 | Yes | ApplyRaidDamageFeats |
| Harad (aserai) | `taom_harad_army_influence_cost` | +15% army influence cost | 0.15 | No | ApplyArmyInfluenceCost |
| Rhûn (khuzait) | `taom_rhun_loyalty` | -0.5 settlement loyalty/day | -0.5 | No | ApplyLoyaltyFeats |
| Rhûn (khuzait) | `taom_rhun_raid_damage` | +15% raid damage | 0.15 | Yes | ApplyRaidDamageFeats |

**Deferred to Wave 1.5** (need conditional logic / a different model — E-class, not Q): Goblin Sunlight Aversion (daylight-conditional speed), Mirkwood Spider-Tainted Paths (non-forest-conditional speed), Rhûn Cavalry-Only (infantry-% conditional speed), Mirkwood Thranduil's Vaults (garrison wage lives in `TaomPartyWageModel`, not `CulturalFeatsService`).

### Blue Craig Party-Size Split (2026-08-14)

Not a Wave 1 feat: it is the 130th, added on its own.

| Culture | Feat ID | Effect | Bonus | Positive | Service method |
|---------|---------|--------|-------|----------|----------------|
| Blue Craig | `taom_bluecraig_party_size` | +10% party size limit (was +40%, capped 2026-10-18, #818) | 0.1 | Yes | ApplyPartySizeFeats |

Blue Craig is a special case worth knowing before you retune it. It shares Goblin-town's other
five feats verbatim (volunteer rate, snow speed, food consumption, smithing, raid damage) and
owns only its party size, split off `taom_goblin_party_size` on 2026-08-14 at the identical 40%
so the split changed no behaviour; both went to 10% on 2026-10-18 (#818). Both realms are still wired to the shared five in
`taom_spcultures.xml`, so editing a goblin feat moves both.

### Evil-culture party-size cap

Since 2026-10-18 (#818) the evil party-size feats are capped at 10%: Goblin-town, Blue Craig and
Misty Mountain Orcs at +10%, Mordor, Gundabad and Dol Guldur at +5%. Isengard went from +5% to the +10% cap on 2026-11-23 ([faction-balance.md](faction-balance.md) "Isengard's numbers"). In a 200-day balance
simulation the free side lost ground while the evil party-size bonuses stood at 20 to 40% (Gondor's
+2.5% was the only party-size bonus on the free side), and the cap replaced the 20% to 50% floor of
2026-08-14. At +5% the TroopWeight elite tax on an orc roster can cancel the bonus
([troop-weight-system.md](./troop-weight-system.md)), which is accepted.
`EvilPartySizeFeats_BonusAndDescription_MatchSpec` (TaomCulturalFeatsDefinitionTests) pins the
production values and the number in each description, and
`PartySizeFeats_ProductionBonus_PositiveAndAtMostTenPercent` holds all twelve party-size feats to
the 10% maximum (no floor was approved). The faction cards quote the same numbers from
`factions.json`; `FactionMapDataTests.FactionCard_PartySizePercent_MatchesProductionFeat` ties
each card to its feat. The other five party-size feats were not raised: Dunland, Khand, Harad and
Rhûn at +5%, Gondor at +2.5%. Umbar has no party-size feat at all.

The 2026-08-14 floor existed because a small bonus can be swallowed whole. `TaomPartySizeModel`
applies the culture feat and the TroopWeight elite tax to the same `ExplainedNumber`, and an orc
roster's weight surplus (weight-2.0 uruks, wargs and black guards) can subtract more than a small
percentage bonus adds. Mordor sat at +10% from the 2026-05-31 retune until 2026-08-14, the only
in-scope culture under the floor. The cap reverses that trade on purpose.

**Garrisons shrink too.** `TaomPartySizeModel.GetPartyMemberSizeLimit` applies the feats to every
party, and vanilla returns the garrison limit (or the patrol limit) for a garrison or patrol party,
so party-size feats also apply to garrison and patrol limits. Evil town garrisons shrank with the
cap: a Goblin-town town goes from about 560 to 440 (200 base plus 200 town bonus, times 1.4 then
1.1) and a Mordor town from about 480 to 420 (times 1.2 then 1.05), before leadership and buildings.

### Garrison traits (#1688, 2026-12-02)

Seven feats that several cultures share (one `FeatObject` each, as `taom_gondor_garrison_wage` is shared by Gondor, Arthedain, Cardolan and Rhudaur). Six of them make some kingdoms harder or easier to hold: a player reads the card of a realm and sees which ones need more men, more gold or more food for their forts. The seventh, Last Stronghold, makes the homeland of the smallest realms hard to take.

| Feat ID | Name | Text | Effect | Positive |
|---|---|---|---|---|
| `taom_garrison_strong_walls` | Strong Walls | Garrison size limit increased by 15%. | +0.15 factor | Yes |
| `taom_garrison_thin_ranks` | Few Defenders | Garrison size limit reduced by 15%. | -0.15 factor | No |
| `taom_garrison_costly` | Paid Guards | Garrison wages increased by 15%. | +0.15 factor | No |
| `taom_garrison_hungry` | Hungry Garrisons | Garrisons eat 25% more food. | +0.25 of the garrison's food | No |
| `taom_garrison_frugal` | Lean Rations | Garrisons eat 20% less food. | -0.20 of the garrison's food | Yes |
| `taom_garrison_muster` | Ready Muster | Undermanned garrisons gain 1 more recruit a day. | +1 | Yes |
| `taom_garrison_last_stronghold` | Last Stronghold | Forts in the homeland gain 50% more from their walls in simulated assaults, and their people eat 50% less in a siege. | 0.5, used for both | Yes |

| Culture ids | Traits |
|---|---|
| `gondor`, `erebor`, `eredluin` | Strong Walls |
| `umbar` | Strong Walls, Paid Guards |
| `mordor`, `gundabad`, `mistymountainorcs` | Ready Muster, Hungry Garrisons |
| `isengard`, `dolguldur`, `goblin` | Ready Muster, Hungry Garrisons, Last Stronghold |
| `rivendell`, `lindon` | Last Stronghold, Lean Rations |
| `mirkwood` | Few Defenders, Lean Rations |
| `lothlorien`, `cardolan`, `rhudaur`, `southrhovanion`, `anduinvale`, `angaladh`, `bluecraig` | Last Stronghold |
| `arthedain` | Few Defenders |
| `vlandia` (Rohan) | Few Defenders, Ready Muster |
| `sturgia` (Dale) | Ready Muster |
| `khuzait` (Rhun), `dorwinion` | Paid Guards |
| `aserai` (Harad) | Paid Guards, Lean Rations |
| `battania` (Khand) | Lean Rations |
| `empire` (Dunland) | Few Defenders, Lean Rations |
| `shaghana`, `abanissa` | Lean Rations |

**Who has Last Stronghold:** every realm with at most six forts on the first day, and no other (`python tools/sim/siege_ai/siege_clock.py --check` fails when a realm breaks the rule). Until 2026-12-03 eight of them had Few Defenders, which made the smallest realms the first prey, so the new trait took its place there. Blue Craig has free garrisons already and has no other trait. The traits are the last entries of each culture's list in `taom_spcultures.xml` or `spcultures.xslt`, and `tools/promote_borrowed_cultures.py` names them for the cultures it cuts (Blue Craig, Lindon, Ered Luin, Arthedain and its successors, Anduin Vale, Angaladh, Dorwinion, South Rhovanion). The faction cards in `factions.json` carry one bonus row per trait for every card whose `game_faction` is one of these cultures and that has a bonus list.

**Whose culture.** The fort OWNER's: `Settlement.OwnerClan.Culture` for the size limit, the food lines and the muster (`CultureFeatAdapter.FromOwnerOrNull`), and the fort owner's leader culture for the wage (the same read as the other garrison wage feats, `TaomPartyWageModel.ResolveGarrisonInputs`). A captured fort follows its new owner, and a fort whose owner has another culture than its realm follows the owner. Last Stronghold also asks for the homeland: the fort has its owner's culture, and it is not a fort that took that culture after a conquest (`HomelandStronghold.BonusOf`, [culture-conversion.md](culture-conversion.md)). The traits work with `garrison_strength.json` switched off: none of them goes through `GarrisonLines`.

| Trait | Number lives in | Called from |
|---|---|---|
| Strong Walls, Few Defenders | `CulturalFeatsService.ApplyGarrisonLimitFeats`, an `AddFactor` with the culture line | `TaomPartySizeModel.CalculateGarrisonPartySizeLimit`, after the faction power line and before the rank line of [garrison-strength.md](garrison-strength.md) |
| Paid Guards | `WageFeatInputs.CostlyGarrisonBonus`, added by `WageModifierService.ApplyWageModifiers` beside the other garrison wage feats | `TaomPartyWageModel.ResolveGarrisonInputs` (no new line in the class) |
| Hungry Garrisons, Lean Rations | `CulturalFeatsService.ApplyGarrisonFoodFeats`: the garrison's own term, men / men per food, times 0.25 (as consumption) or 0.20 (as relief) | `TaomSettlementFoodModel.CalculateTownFoodStocksChange`, after the free-garrison refund |
| Ready Muster | `CulturalFeatsService.GarrisonMusterBonus` (+1) | `GarrisonMusterLine.Apply`, from `TaomSettlementGarrisonModel.CalculateBaseGarrisonChange`, beside the local levy |
| Last Stronghold | `CulturalFeatsService.StrongholdBonus` (0.5), through `HomelandStronghold.BonusOf` | `TaomCombatSimulationModel.GetSettlementAdvantage`, and `TownRationFacts.From` for the food model and the starvation test ([siege-clock.md](siege-clock.md) section 8) |

- **Wage.** The trait is one more garrison factor before the garrison quarters relief of garrison-strength.md, which reads the sum of factors, so the pay never drops below 20 percent of the base. A realm whose only wage feat is Paid Guards pays 115 percent, then 70 percent after the relief (Umbar has 8 percent more from its older feat, so 123 and 78); Erebor (-25 percent) pays 30 percent.
- **Food.** The count is the one the engine charges (`NumberOfAllMembers`, the base garrison term `men / NumberOfMenOnGarrisonToEatOneFood`, before a governor's Generosity, the Gourmet perk and the waterworks (`AddEffectOfBuildings(BuildingEffectEnum.FoodConsumption)`, `DefaultSettlementFoodModel.cs:62`), which is also what the free-garrison refund uses). It holds in a siege: a hungry garrison starves sooner. A realm in `UpkeepFreeGarrisons` eats nothing and gets neither line, and a fort without a garrison has no term, so no line.
- **Muster.** The line adds the trait's recruits only while the levy's own conditions hold: the garrison has fewer men than `recruitUpToShareOfLimit` times its size limit, the fort's food change is above 0 and `Town.GarrisonAutoRecruitmentIsEnabled` is on (`GarrisonModelBoundary.LevyIsOpen`). The share is the value of `garrison_strength.json`, read also when `enabled` is false. The engine then clamps the daily change by the size room and the wage budget, and skips a besieged fort.

## Tests

| File | Coverage |
|------|----------|
| `TAOM.Tests/Features/CulturalFeats/TaomCulturalFeatsDefinitionTests.cs` | Feat property count (140), uniqueness, culture distribution, field structure, **Wave 1 production-metadata pin** (`Wave1Feats_ProductionMetadata_MatchesSpec`, which source-parses `Initialize(...)` so a production sign-flip can't pass; see Codex review 2026-06-07 MEDIUM), **party-size pins** (`EvilPartySizeFeats_BonusAndDescription_MatchSpec` for the seven evil feats, `PartySizeFeats_ProductionBonus_PositiveAndAtMostTenPercent` for all twelve; both read production source) |
| `TAOM.Tests/Features/FactionMap/FactionMapDataTests.cs` | `FactionCard_PartySizePercent_MatchesProductionFeat`: every "+N% party size" on the twelve faction cards in `factions.json` equals the production feat's EffectBonus |
| `TAOM.Tests/Features/CulturalFeats/GarrisonTraitDataTests.cs` | The shipped table: the literal culture table against `taom_spcultures.xml` and the output of `spcultures.xslt`, the traits at the end of each list, no other culture carrying one, one card row per trait on every card of those cultures with the flag of the trait, and the English rows |
| `TAOM.Tests/Features/CulturalFeats/HomelandStrongholdTests.cs` | Last Stronghold holds in a homeland town and castle, not in a conquered fort, also after it took the owner's culture |
| `TAOM.Tests/Features/GarrisonStrength/GarrisonTraitWiringTests.cs` | The model lines as whole statements and in place, the muster line never reading the switch, and the wage stack (Erebor keeps 30 percent, Paid Guards 70 percent, never under 20 percent) |
| `TAOM.Tests/Features/CulturalFeats/CulturalFeatsServiceTests.cs` | Per-feat dispatch incl. terrain-speed (per-terrain match, Mordor 5% vs 10%, night, null/wrong-terrain no-ops) and one dispatch test per (culture, axis) cell for the Wave 1 feats (per `feedback_per_branch_dispatch_test_enumeration`); `NeedsMountedCount`, which the Rohan infantry penalty now shares as its own gate, so the speed model counts a party's mounts only for a culture with that feat |
| `TAOM.Tests/Features/CulturalFeats/TaomPartySpeedModelTests.cs` | `RequiresGame`: the mount-count helper reads the roster only when asked to, and `CalculateFinalSpeed` asks the service before counting (IL order); the player caravan factor is 0.15 and runs before the Eye of Sauron floor |

GameModel overrides are thin entry points (delegate to `base` + apply feat modifier via the service) and are verified via in-game testing. The `TaomPartySpeedModel.MapTerrain` boundary mapping is verified in-game (it consumes the sealed `TerrainType`).

## How-To

### Add a new feat to an existing culture

1. Add a private field + public static property in `TaomCulturalFeats.cs`
2. Register it in `RegisterAll()` and initialize in `InitializeAll()`
3. Add it to `GetAllFeats()` yield return list
4. Add the feat ID to the culture's `<cultural_feats>` block in `taom_spcultures.xml` (custom cultures) or `spcultures.xslt` (vanilla-wrapped cultures)
5. Add the `HasFeat()` check in the appropriate GameModel override / service method
6. Update the feat count in `AllFeatProperties_ReturnFeatObject_CountIs140`, `RegisterAll_UsesCorrectStringIds`, and `GetAllFeats_YieldsZeroOrFullSet`; add a `[DataRow]` to `FeatProperty_Exists_IsPublicStatic`; bump the culture entry in `EachCulture_HasExpectedFeatCount`. If the feat sets an `EffectBonus` read in a service test, add it to the reflection table in `CulturalFeatsServiceTests.EnsureFeatsInitialised`.
7. **Update the CC faction-map page.** Edit the matching faction's entry in [`Main/_Module/ModuleData/factionmap/factions.json`](../../Main/_Module/ModuleData/factionmap/factions.json) — add the feat to `perks[]` (lore-named flagship positives), `bonuses[]` (concrete game-effect line with the correct `positive: true|false` flag), and `weaknesses[]` (if it's a real negative — Rohan infantry penalty, Isengard relationship +25%, Mordor wages +20%, etc.). Without this, the player's starting-culture page in CC silently lies about what shipped. Standing instruction per `feedback_faction_map_update_with_cultural_feats.md`. The JSON ↔ culture-StringId mapping is in that memory file (e.g., `stewardship_of_gondor` → `gondor`, `kingdom_of_rohan` → `vlandia`).

### Add a new terrain movement-speed feat

1. Add field + accessor + `Register` + `Initialize` (flat `AddFactor` bonus) + `GetAllFeats` yield in `TaomCulturalFeats.cs`
2. Add an `ApplyIfHas(...)` line to the matching `case` in `CulturalFeatsService.ApplyTerrainSpeedFeats`
3. Add the feat ID to the culture's `<cultural_feats>` (XML or XSLT per above)
4. Update tests as in step 6 above

### Add a new culture with feats

1. Follow steps above for the feats
2. Add `[DataRow]` entries in `FeatProperty_Exists_IsPublicStatic`
3. Add the culture entry to `EachCulture_HasExpectedFeatCount`

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/troop-weight-system.md](./troop-weight-system.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/balance-levers.md](../modding/balance-levers.md)
- [docs/modding/cultures.md](../modding/cultures.md)
- [docs/modding/npcs-notables-and-townsfolk.md](../modding/npcs-notables-and-townsfolk.md)
- [docs/modding/recipe-add-a-culture.md](../modding/recipe-add-a-culture.md)
- [docs/reference/party-template-sizing.md](../reference/party-template-sizing.md)
- [docs/research/cultural-feats-roadmap.md](../research/cultural-feats-roadmap.md)
- [docs/reviews/rca-culturefeat-partyculture-nre-2026-06-15.md](../reviews/rca-culturefeat-partyculture-nre-2026-06-15.md)

<!-- backlinks-end -->
## Changelog

- 2026-12-03 (#1688): Last Stronghold for the twelve realms with at most six forts; it took the place of Few Defenders at eight of them. Total 139 → 140.
- 2026-12-02 (#1688): Six garrison traits shared by the cultures in its table (Strong Walls, Few Defenders, Paid Guards, Hungry Garrisons, Lean Rations, Ready Muster). Total 133 → 139. The new texts are English in every language until the next translation pass.
- 2026-10-18 (#818): Evil party-size feats capped at 10%. Goblin-town and Blue Craig went from +40%
  to +10%, Misty Mountain Orcs from +30% to +10%, and Mordor, Isengard, Gundabad and Dol Guldur from
  +20% to +5%. The band test read the service tests' mirror table and never production, so it was
  deleted; `EvilPartySizeFeats_BonusAndDescription_MatchSpec`,
  `PartySizeFeats_ProductionBonus_PositiveAndAtMostTenPercent` and
  `FactionCard_PartySizePercent_MatchesProductionFeat` pin production and the cards instead. The
  seven descriptions changed only their number, so the number was changed in place in all 12
  language rows and translation caches; the 13 `taom_faction_*` card rows got the same per-row edit.
- 2026-08-14: Evil-culture party-size pass. Mordor's `taom_mordor_party_size` went back to +20%,
  reversing the 2026-05-31 cut to +10% recorded in the row below (it was the only in-scope culture
  under the floor). Blue Craig stopped borrowing `taom_goblin_party_size` and got its own
  `taom_bluecraig_party_size` at the identical 40%, so the split changed no behaviour; the other
  five goblin feats stay shared between the two realms. New invariant test
  `ApplyPartySizeFeats_EvilCultures_WithinTwentyToFiftyPercent` pins Mordor, Isengard, Gundabad,
  Dol Guldur, Goblin, Blue Craig and Misty Mountain Orcs to `[0.20, 0.50]`, with Harad, Dunland,
  Khand, Umbar and Rhûn deliberately outside its scope. Total 129 → 130. The new feat's name string
  `taom_feat_bcg_ps` shipped as English in all 12 languages and still owes a translator run.
- 2026-06-15 — Guarded the `PartyBase.Culture` NRE in party-culture feat resolution: the `ResolvePartyCulture` chokepoint plus a `PartyBaseHelper.HasFeat` Prefix that protects the vanilla `base.X()` calls.
- 2026-06-07 — Wave 1 expansion: +24 Q-class feats across 11 thin cultures (total 105 → 129), plus the mandatory review closeout (`/deep-review` + `/review-codex` + RCA + 11-language translation).
- 2026-05-31 — Per-occupation town notable counts (per-(culture, occupation) `Add` semantics, Isengard/Dol Guldur Gang-Leader hubs) and party-size retune + Dunland/Rhûn/Harad party-size + village volunteer respawn-rate + per-settlement notable-count feats (total 77 → 92 → 97).
- 2026-05-28 — Terrain-based cultural movement-speed bonuses: 18 home-terrain party-speed feats (total 59 → 77) via `TaomPartySpeedModel`.
- 2026-05-14 — Phase 9b: extracted the `CulturalFeats` service + added tests (closes #144, #176).
- 2026-04-03 — Removed static `TextObject` field initializers from the CulturalFeats + TroopProgression GameModels to drop the implicit static constructor (#62).
