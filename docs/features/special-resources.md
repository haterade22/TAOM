# Special Resources

**Status:** Shipped. The 2026-04 core was verified in-game (Gondor Castar on the map bar with tooltip and icon). The 2026-09-11 outflow work (#558: one daily breakdown behind every surface, four outflow toasts, per-troop tooltip rows, the zero-upkeep desertion fix, the Black Numenorean rescale, and the three Codex fixes of review 95) is unit-tested and reviewed but still awaits its in-game smoke; the 20 new strings are English in all 12 languages until the translator runs. Since 2026-11-19 (#563) the party screen's prisoner recruit is clamped to the recruit_cost the balance covers; its in-game check is owed.

## Overview

Per-kingdom special resource system: 17 of the 18 kingdoms in `taom_spkingdoms.xml` have a secondary currency required to recruit and maintain elite troops (lindon has none, and its heroes get no map-bar entry; goblin, mistymountainorcs and bluecraig joined War Spoils with the dire wolves, #1081). 11 unique resources mapped to faction groups, with a shared balance within each group. Resources are earned through combat, displayed in the map bar, enforced in the party screen with pending transaction support, and trigger troop desertion when depleted.

## Why This Exists

- **Vanilla behavior:** All troop upgrades cost only gold and XP — no faction flavor
- **TAOM requirement:** Elite troops should feel expensive and faction-specific
- **Without this feature:** Elite armies are trivially affordable, reducing faction identity and strategic tension

## Resources

| Resource | Kingdoms | Theme |
|----------|----------|-------|
| War Spoils | Mordor, Isengard, Gundabad, Dol Guldur, Goblin-town, Misty Mountain Orcs, Blue Craig | Orc plunder from battles |
| Gems | Erebor, Ered Luin | Dwarven mining wealth |
| Castar | Gondor, Arthedain, Cardolan, Rhudaur | Numenorean silver coin (the resource id stays `caster`) |
| Marks | Rohan | Horse-lord currency |
| Elven Wine | Rivendell, Lothlorien, Mirkwood | Elven trade goods |
| Lake Fish | Dale | Laketown trade |
| War Drums | Harad, Shaghana, Abanissa | Tribal war currency |
| Tribal Relics | Khand | Sacred artifacts |
| Dunlending Ale | Dunland | Clan tribute |
| Plunder | Umbar | Corsair loot |
| War Banners | Rhun | Easterling standards |

Factions sharing a resource share the same balance (e.g., switching from Mordor to Isengard keeps your War Spoils).

## Architecture

### Design Challenge

Bannerlord has no concept of per-faction resources beyond gold and influence. The party screen upgrade flow is hardcoded to check only gold costs.

### Solution

- **XML-driven config:** Resource definitions with nested `<Kingdom>` and `<Culture>` child elements for many-to-one mappings
- **Culture fallback:** Resolves via kingdom first, then culture — supports kingdomless players
- **CampaignBehavior:** Hooks 11 events (DailyTickHero, MapEventEnded, RaidCompleted, PrisonerTaken, NewGameCreated, CharacterCreationIsOver, GameLoaded, TournamentFinished, HideoutBattleCompleted, UnitRecruited, GameOver) plus `ScreenManager.OnPushScreen` for the party-screen session
- **Earn policy:** `SpecialResourceEarnPolicy`: participation (not command) decides a battle payout, a raid or extortion event pays the battle credit only when a field party was beaten, and a dedicated server credits nobody. See [Earning Rules](#earning-rules)
- **Harmony Patch26:** 4 patches: InitializeUpgrades (grey out + hint), AddCommand prefix (clamp count), UpgradeTroop postfix (queue spend), DoneLogic postfix (charge the upgrades a Done applied, #1516)
- **Pending transaction:** Upgrades queue during party screen, commit on a successful Done (also one that leaves the screen open, #1516), revert on cancel
- **Desertion:** At 0 balance, 10% of each upkeep-troop type deserts daily (min 1 per type). "Upkeep troop" means a troop whose cost row carries a `daily_upkeep` greater than zero and whose upkeep after the career modifier is still above zero (a pick that cuts it to nothing leaves the troop in no arrears, #767); a row with only a `merchant_cost` (the Elite Emissary's 50 offers, many of them ordinary tree troops such as the Erebor Royal Warden) is not one and never deserts (#558). None deserts from the main party while the cheat menu's Unlimited party switch is on, and the map-bar tooltip then drops its desertion line ([cheat-menu.md](cheat-menu.md))
- **One daily breakdown:** `ISpecialResourceService.GetDailyBreakdown` returns earning (career gain applied), upkeep (career upkeep modifier applied, a non-finite modifier ignored), net and one `TroopUpkeepLine` per upkeep troop type, all built by one private `BuildUpkeepLines` that desertion reads too. The daily tick applies its net; the tooltip, the daily message and the console dump render the same object, so none of them can drift from the deduction. `PartyUpkeepReader` reads the party roster and town count off the engine objects for all three callers (#558)
- **Notifications:** Green chat for earnings. Every outflow speaks too (#558), built by the pure `SpecialResourceMessages` helper with every number in a slot: a daily line (`War Spoils: +0.4 income, -3.8 upkeep (12 left)`, yellow when the net is negative) on any day the party holds upkeep troops; a red overdraft line when the bill exceeded the balance and the floor at zero absorbed the rest; a yellow spend line when a party-screen session commits upgrades; a yellow charge line on a recruit with a `recruit_cost` (one line per unit, because the engine raises `OnUnitRecruitedEvent` once per recruited prisoner or volunteer); and, for a party-screen prisoner recruit the balance cannot fully cover (#563), a yellow `Only enough resources for 2 recruit(s).` (`{=taom_res_recruit_clamped}`) when it is cut to fewer, or the volunteer gate's yellow `Requires 50 War Spoils` (`{=taom_recruit_needs_resource}`) when not one is affordable. The spend and charge lines report what actually left the wallet, measured before and after the write: the storage floors at zero, and an upgrade queued after a prisoner recruit in the same screen, or a co-op guest's stale balance, can still let the nominal cost exceed the balance. The existing yellow one-day-ahead deficit warning (now, like the map-bar flag and desertion itself, only when `HasUpkeepDue` is true, meaning the upkeep after the career modifier is above zero) (fires only when the next tick would push the balance to zero or below, which is the desertion threshold) and the centre-screen desertion alert are unchanged
- **SyncData persistence:** Composite `heroId:resourceId` keys. The load path repairs a non-finite entry to zero (#558) and does NOT clamp to the cap: a per-player cap applied to every key once shrank other resources' balances (#133), so `ClampAll` is no longer called. The load reads into a null local, not the live dictionary: the engine leaves the ref unchanged when the key is missing, so a behavior record without the balances key loads empty storage instead of the previous campaign's balances (defensive: every TAOM build has written the key). **Open gap:** a save older than SpecialResources (before 2026-04-07) has no record for this behavior, the engine's `LoadBehaviorData` never calls its SyncData, and loaded after another campaign in the same process it still inherits that campaign's balances; a reset in the constructor of a behavior built per campaign (the shape FiefGranting, FieldCamp, Refuge and SupplyLines use since #773) awaits Mike's call. The storage is a process-lifetime singleton that a new game never loads into, so `OnNewGameCreated` wipes it (`RestoreData(null)`) along with the service's session state, before the character-creation finalize seeds the new hero (plan 001)
- **Career passive integration:** `SpecialResourceGain` scales every earning source (daily town income, battle, raid, siege, prisoners, tournament, hideout) through one `ScaleEarned`, which always multiplies and earns 0 for a result that is not a finite positive (#767), `SpecialResourceUpkeepModifier` reduces upkeep, `SpecialResourceUpgradeCostModifier` reduces upgrade cost; all wired through `ICareerPassiveService`
- **Resource tiers:** Optional `<Tiers>` XML element defines threshold-based progression (pilot: Gems with 3 tiers). `GetCurrentTier()` resolves highest tier where balance >= threshold. Map bar shows tier name when active.
- **Map bar display:** `SpecialResourceMapBarMixin` adds one `MapInfoItemVM` to `SecondaryInfoItems` on its first refresh, guarded by `Contains` (`MapBarVM.Initialize` runs that refresh before the view loads and the next one 2 s later, #958), and removes it while the hero has no resource (#977) (dormant ownership hazard, see `.claude/rules/gui-ui.md`; the old IndexOutOfRange claim did not reproduce on v1.4.8). The tooltip renders the daily breakdown: title with balance and cap, tier or next tier, `Daily change` rundown with income (town count), elite upkeep (troop-type count) and one row per troop type in the extended (Alt) view, net, `Depleted in N days` while the balance shrinks (no countdown when the net is below the balance's float resolution, since the stored value would never move), or, at zero with a net at or below zero, a notice that elite troops desert each day while the resource stays at zero (the tick adds the net before it tests the balance, so at zero with income covering upkeep nothing deserts and no notice shows); then the per-event rates (each projected through `ISpecialResourceService.ScaleEarned`, so they show the post-gain amount the earning paths store; the battle row reads "Per {SIZE}-man battle", the base an enemy of `battle_reference_size` men pays; a smaller or larger enemy pays a share of it, `taom_res_tt_per_battle_ref`). Every label is a `{=taom_res_tt_*}` key rendered through `TextObject.ToString()` because `TooltipProperty` accepts strings only. `HasWarning` lights when `HasUpkeepDue` and `balance + net <= 0`, the desertion trigger, one day ahead; vanilla lights gold the same way (`MapInfoVM.UpdatePlayerInfo`). Until 2026-09-11 the tooltip computed upkeep from an EMPTY troop list, so it never showed an upkeep line (#558). See [gui-sprite-system.md](gui-sprite-system.md).
- **Comprehensive logging:** `[SpecRes]` prefix throughout all components

### Component Diagram

```
special_resources_config.xml + troop_resource_costs.xml
        |
  SpecialResourceConfigProvider (loads + caches XML, multi-key indexes)
        |
  SpecialResourceService (resolve, earn, spend, GetDailyBreakdown, daily tick, desertion)
       / \         \          \              \
      /   \         \          \              \
Behavior  Patch26    MapBarMixin  SpriteWidget  Cheats (taom.print/add_special_resources)
(events)  (party UI) (map bar)   (dynamic icon)
   |                    |                          ICareerPassiveService (gain, upkeep, upgrade cost)
   +-- PartyUpkeepReader (roster + town count, shared by behavior, mixin and console)
   +-- SpecialResourceMessages (the four outflow toasts, pure)
                                              DailyResourceBreakdown / TroopUpkeepLine (domain)
                                              ResourceTier (domain), GetCurrentTier (service)
```

## Configuration

### Resource Definitions: `Main/_Module/ModuleData/special_resources/special_resources_config.xml`

```xml
<!-- excerpt: the shipped row also lists gundabad, dolguldur, goblin, mistymountainorcs and bluecraig as kingdom and culture -->
<Resource id="war_spoils" display_name="War Spoils" icon_sprite="SpecialResources\taom_war_spoils_icon"
  cap="10000" starting_amount="0" daily_per_town="0.2"
  per_battle_victory_base="50" per_raid="100" per_siege_victory="250"
  per_prisoner="2" per_tournament_win="3" per_hideout_clear="8">
  <Kingdom id="empire_s" />
  <Kingdom id="isengard" />
  <Culture id="mordor" />
  <Culture id="isengard" />
</Resource>
```

Battle, raid and siege use the same base for every resource (see the table below; changed
2026-11-10). A raid and a siege pay that base flat. A battle pays it scaled by the enemy's size: three optional attributes on
`<Resource>`, `battle_reference_size`, `battle_min_scale` and `battle_max_scale`, set the scale. An invalid set (a reference of 0 or
less, a negative floor, a ceiling under the floor, or a value that is not a number) reverts all three to the defaults with one
warning. Daily income, prisoner, tournament and hideout rates still differ per faction identity:
- **Mining/trade factions** (Erebor, Dale): high daily
- **Honor factions** (Rohan): high tournament
- **Peaceful factions** (Elves): high daily, low prisoner

### Resource Tiers (Optional): `<Tiers>` element inside `<Resource>`

```xml
<Resource id="gems" ...>
  <Tiers>
    <Tier level="1" name="Apprentice Miner" threshold="100"
          description="Dwarven mining efficiency improves." />
    <Tier level="2" name="Journeyman Smith" threshold="250"
          description="Erebor's forges burn bright." />
    <Tier level="3" name="Master of the Treasury" threshold="400"
          description="The wealth of Erebor flows." />
  </Tiers>
</Resource>
```

The Gems tiers are shared, so an Ered Luin player also reads "Erebor's forges burn bright" and "The
wealth of Erebor flows". Rewording them for both dwarf realms is open.

Tiers are sorted by threshold at parse time. `GetCurrentTier()` reverse-walks to find the highest met threshold. Resources without `<Tiers>` have an empty list (backward compatible).

Multiple `<Kingdom>` and `<Culture>` child elements map to the same resource (many-to-one).

The provider shows `display_name` under the key `taom_res_name_<id>`, and each tier's `name` and `description` under `taom_res_tier_<id>_<level>_name` and `_desc`, so a translated row applies (#1385). It resolves them once, when the config first loads, so after a language change in a running game the names stay in the first language until the game restarts. A changed or added text needs its English row in `taom_module_strings.xml`; `SpecialResourceConfigProviderTextTests` names the row to write.

### Troop Costs: `Main/_Module/ModuleData/special_resources/troop_resource_costs.xml`

```xml
<!-- Upgrade target: charged on the party-screen upgrade (Patch26) -->
<Troop id="mordor_uruk_darkblade" resource_id="war_spoils" upgrade_cost="2" daily_upkeep="0.1" />
<!-- Charged at recruitment (Patch51), not upgrade. The elephant rider is in no pool since 2026-10-15:
     merchant_cost is the Elite Emissary price, recruit_cost only a captured rider recruited from prisoners -->
<Troop id="harad_elephant_rider" resource_id="war_drums" recruit_cost="50" daily_upkeep="10" merchant_cost="70" />
<Troop id="taom_spider_creature" resource_id="war_spoils" recruit_cost="5" daily_upkeep="1" />
<!-- Its upgrade rungs (#616): the climb costs War Spoils, the upkeep stays the creature rate -->
<Troop id="taom_spider_rider_brown" resource_id="war_spoils" upgrade_cost="2" daily_upkeep="1" />
```

Three cost fields, any combination allowed per troop:

| Field | When charged | Path |
|-------|-------------|------|
| `upgrade_cost` | Party-screen upgrade into this troop | Patch26 (`PartyScreenLogic.UpgradeTroop`) |
| `recruit_cost` | Recruited as a volunteer or from prisoners (one-time) | Patch51 gate (volunteers), Patch26 clamp (party-screen prisoners, #563) + `OnUnitRecruitedEvent` charge |
| `daily_upkeep` | Every daily tick the troop is in the party | `OnDailyTickHero` → `GetDailyBreakdown` |

`recruit_cost` exists because the spider (a Dol Guldur volunteer) and the Harad riders are **recruits, not upgrade targets**: nothing
upgrades into them, so `upgrade_cost` would never fire. It is kept distinct from `upgrade_cost` so a troop
that is both can't be double-charged. The **charged resource is always the player's resolved resource**
(`ResolveResource(kingdom, culture)`); the `resource_id` attribute is documentation only. Fully data-driven:
giving any troop a `recruit_cost` gates + charges it with no code change. The trolls (`cave_troll`, `hill_troll`, 2026-09-25) carry `recruit_cost` 50 and `daily_upkeep` 5 and 4 but are in no volunteer pool and no tavern, so the charge lands only when the player recruits a captured troll, the prisoner path, which the party screen clamps to the balance since #563; AI lords recruit prisoners through `OnTroopRecruited` and pay nothing. A Free-culture player pays in their own resource and then loses the troll to alignment desertion on the next daily tick (a known limitation, not yet decided).

**Recruit gate (Patch51_RecruitmentResourceGate):** a postfix on the private `RecruitmentVM.RefreshPartyProperties`
disables the Done button (with a `{=taom_recruit_needs_resource}` "Requires N <Resource>" hint) when the cart
holds an unaffordable troop — mirroring vanilla's gold gate, only ever forcing the flag false. The matching
deduction is on `OnUnitRecruitedEvent` (player-only; the AI/generic recruit path fires `OnTroopRecruited`
instead, so AI lords are never charged). **The greyed button is not the gate.** v1.5.3's
`GauntletMenuRecruitVolunteersView.OnFrameTick` sends the Confirm hotkey straight to
`RecruitmentVM.ExecuteDone`, which never reads `IsDoneEnabled`, and `OnDone` rechecks gold only, so until
2026-09-15 the hotkey recruited an unaffordable cart and the charge floored at the balance (Codex review
112, #600). `RecruitmentVM_ExecuteDone_Patch`, in the same category, re-runs the cart verdict as a prefix
on `ExecuteDone` and skips the commit with the same line in red. `ExecuteDone` is the one public entry
the button, the hotkey and the over-limit inquiry pass through; the quit path calls `ExecuteReset` first,
so its cart is empty. Both patches fold the cart through the pure `RecruitCartGrouping`.

**Prisoner recruit gate (Patch26, #563):** the party screen's prisoner recruit pays the same `recruit_cost` as the volunteer screen (the maintainer's decision of 2026-11-19, option A of #563; the alternative, a free recruit as a capture reward, was declined). `PartyScreenLogic_AddCommand_Patch` gates `PartyCommandCode.RecruitTroop` in the prefix that already clamps `UpgradeTroop`. `ISpecialResourceService.ClampRecruitCount` returns how many of the requested prisoners the balance covers after the upgrade spend queued in this screen and the `recruit_cost` of the prisoners already recruited in it (`PartyScreenLogic.CurrentData.RecruitedPrisonersHistory`, which the engine charges at Done through `OnMainPartyPrisonerRecruited` and then `OnUnitRecruited` once per unit). A partial count is clamped through the command's `TotalNumber` with a yellow `{=taom_res_recruit_clamped}` line; a count of zero returns false, which skips `RecruitPrisoner` (it would change nothing at zero either), with the volunteer gate's `{=taom_recruit_needs_resource}` line in yellow. A troop without a `recruit_cost`, a hero whose kingdom and culture map to no resource, and Elite Troops Cost Gold Only (every `recruit_cost` reads 0) pass unchanged. Known gap: the upgrade clamp does not count prisoners recruited earlier in the same screen, so an upgrade queued after a prisoner recruit can still exceed the balance and its commit floors at zero. Co-op: Coop's prisoner path charges nothing (see "Co-op recruit charge"), and a guest's balance can be stale (#967), so while a co-op session is live the gate lets every prisoner recruit through (`PartyUpgradeResourceCheckHook.ClampRecruitCount` reads `ICoopSessionProvider.IsSessionActive` on each call; the maintainer's decision A of 2026-11-19 on the digest). The gate returns with server-owned balances and a charged co-op prisoner path (#967). Tests in `PartyUpgradeResourceCheckHookCoopTests`. Not checked in a session.

### Encyclopedia badge (#590)

The encyclopedia troop tree (Home > Troops > a troop) marks every troop whose row carries an
`upgrade_cost`, a `recruit_cost` or a `daily_upkeep` above zero with that troop's resource icon in the
bottom-right corner of its card (27 rows on 2026-09-13, 43 since the Gondor wiring of 2026-09-15, #600). A row that only carries a `merchant_cost` is
an ordinary tree troop the Elite Emissary sells and shows nothing. Hovering the badge lists the
resource, then Upgrade, Recruit, Upkeep per day and Elite Emissary price where set, and adds a line
naming the player's own resource when it is not the troop's, because those three charges land in the
PLAYER's resolved resource whatever the troop's faction.

How it is wired: TAOM's clone of `EncyclopediaUnitTreeNodeItem.xml` carries the badge widget beside
the vanilla tier and type icons, bound to `EncyclopediaUnitBadgeMixin`, a UIExtenderEx mixin on
`EncyclopediaUnitVM` (the VM the card binds as `{Unit}`). Neither tree VM exposes the troop, so the
mixin reads the private `_character` field once at construction (registered in
`docs/reference/taleworlds-api-snapshot/reflection-sites.md`, gated by `ReflectionSiteBindingTests`).
The icon comes from the row's `resource_id` through `ISpecialResourceConfigProvider.GetById`, which
makes that attribute load-bearing for the first time: `TroopResourceCostDataTests` requires every
`resource_id` in the shipped file to name a configured resource. The tooltip is a lazy
`BasicTooltipViewModel`, so nothing renders until hover and no refresh hook is needed. Predicate and
rows live in the pure `SpecialResourceTroopBadge`. The 11 icons are 1024 px sources drawn at 22 px
here (33 px on the map bar); if they alias, widen the widget first and bake a small variant second.

### Current Values (read from `special_resources_config.xml`, 2026-09-11)

Every resource has cap 10000 and starting amount 0. Daily income is per owned town before the career
gain passive (the gain scales every source below); the battle payout is the base times the enemy's size in men divided by `battle_reference_size` (default 100), clamped to `battle_min_scale` (0.05) through `battle_max_scale` (3). Beating 15 orcs pays 0.15 of the base, a 100-man battle pays the base, and 300 men or more pay three times it.

Battle base, Raid and Siege are flat 50 / 100 / 250 for every resource since 2026-11-10 (previously
differentiated per faction, roughly 5 to 14 / 0 to 16 / 10 to 20). Town/day, Prisoner, Tournament and
Hideout still differ per resource.

| Resource | Town/day | Battle base | Raid | Siege | Prisoner | Tournament | Hideout |
|---|---:|---:|---:|---:|---:|---:|---:|
| War Spoils | 0.2 | 50 | 100 | 250 | 2 | 3 | 8 |
| Gems | 1.0 | 50 | 100 | 250 | 0 | 8 | 4 |
| Castar | 0.6 | 50 | 100 | 250 | 1 | 6 | 5 |
| Marks | 0.4 | 50 | 100 | 250 | 1 | 10 | 6 |
| Elven Wine | 0.8 | 50 | 100 | 250 | 0 | 8 | 4 |
| Lake Fish | 0.7 | 50 | 100 | 250 | 1 | 8 | 5 |
| War Drums | 0.3 | 50 | 100 | 250 | 2 | 4 | 8 |
| Tribal Relics | 0.4 | 50 | 100 | 250 | 1 | 6 | 8 |
| Dunlending Ale | 0.3 | 50 | 100 | 250 | 1 | 5 | 10 |
| Plunder | 0.3 | 50 | 100 | 250 | 3 | 4 | 10 |
| War Banners | 0.5 | 50 | 100 | 250 | 1 | 6 | 5 |

`troop_resource_costs.xml` holds 92 rows (`grep -c "<Troop "`, 2026-11-04): 50 carry a `daily_upkeep` (among them the 3 dire wolf riders at 0.05, the 8 Mordor uruk elites at 0.05
to 0.3, the 13 Black Numenoreans at 0.03 to 0.15 since the second halving of 2026-09-15 (#600; the
2026-09-11 rescale to 0.05 to 0.3 shipped in v2.0.29), the 16 Gondor elites at level 41 and above at
0.2 to 0.4 (#600, the Mordor band: L41 upgrade 4 / upkeep 0.2, L46 5 / 0.3, L51 6 / 0.4), the 3
Ironpass rams at 0.1 to 0.25, and the 3 creatures: spider 1, elephant 10, Mumakil 500) and 42 are
merchant-only Elite Emissary offers across Erebor and the Iron Hills, Dol Guldur, Isengard, Gundabad,
Mirkwood, Rivendell, Rohan and Rhun (Gondor's eight offers carry upkeep too since #600). Only the 50
count as upkeep troops for desertion. `TroopResourceCostDataTests` pins two shapes of this file: every
Gondor troop at level 41 or above carries both an `upgrade_cost` and a `daily_upkeep`, and no tree
troop's `daily_upkeep` exceeds 0.4 (the creatures are exempt), so the 1.0 to 3.0 class cannot return
unnoticed. The Black Numenorean values are exact two-decimal numbers because `FormatAmount` renders
`0.##`: 0.025 would display as 0.03 while charging 0.025.

**`upgrade_cost` does not cover a notable pick.** `TaomVolunteerModel.GetBasicVolunteer` seeds an
EMPTY volunteer slot straight from the recruitment pools, and vanilla's `MaxVolunteerTier` cap in
`RecruitmentCampaignBehavior` gates only the growth of an occupied slot, never the seed, so a pooled
elite arrives at any level and never passes through Patch26. Two of the Gondor sixteen are pooled
(the Ithilien Ranger at 10 percent in Minas Tirith and both Osgiliaths, the Fountain Guard in
`clan_empire_west_1`'s pool and the vassal reward) and shipped for a day with no `recruit_cost`, so
they were free to recruit and only ever cost upkeep. Both now carry a `recruit_cost` equal to their
upgrade cost (6 and 5): a notable pick is a door into the rung, not the emissary's on-demand price,
the Ranger has no incoming upgrade edge so this is the only price it ever pays, and the same attribute
is charged per unit on prisoner recruits (clamped to the balance in the party screen since #563), where an emissary-band price would drain the
balance to zero in one screen and start desertion the next day; and
`EveryVolunteerPooledUpkeepTroop_CarriesRecruitCost` requires it of every pooled upkeep troop
(hand-written pools through `VolunteerRecruitmentService.AllPooledTroopIds` plus every
`recruitment_pools/*.json`). RCA: `docs/reviews/rca-gondor-castar-costs-2026-09-15.md`. The Mumakil's 500 a day is
authored creature pricing (one unit eats about eighteen maximum battle payouts a day); it is a balance
question, not a defect, and the daily toast now makes it visible.

## Gold-only option (#1108)

Players asked for a way to get elite troops for gold alone. **Elite Troops Cost Gold Only**
(`EliteTroopsCostGoldOnly`, MCM group "Special Resources", default off, no restart needed) provides it.

While the option is on, `SpecialResourceConfigProvider.GetTroopCost` returns each row with `upgrade_cost`,
`recruit_cost` and `daily_upkeep` at zero and `merchant_cost` unchanged. Every reader has handled that
merchant-only shape since #558, so the upgrade gate (Patch26), the recruit gate and charge (Patch51, and the
prisoner recruit charge), upkeep, desertion, the map-bar warning and the encyclopedia badge carry no branch
of their own. The zeroed rows are built once at load, because the map bar reads this path at 5 to 10 Hz. The
game's gold prices, XP costs and wages still apply. The [Elite Emissary](elite-emissary.md) sells for gold
while the option is on.

The option does not change earning, the amount on the map bar or saved balances, and nothing it does is saved.
The bar's upkeep rows and red warning go away, because no upkeep is due. The armoury
still charges resource plus gold (`ArmouryUpgradeService`). The career passives
`SpecialResourceUpkeepModifier` and `SpecialResourceUpgradeCostModifier` have nothing to modify while it is
on. Turning it off restores every charge, and a party with upkeep troops at a zero balance deserts again from
the next daily tick. AI lords pay none of these costs either way.

Under co-op the option is per peer, like other `TaomSettings` toggles: Patch26 and Patch51 read the client's
MCM value, and a dedicated server reads `taom-server-settings.json`. The authority holds the balances and reads
its own value for the recruit charge, the upgrade charge and daily upkeep, so a mismatch changes what each peer's gates allow and
what the authority charges. A mismatch cannot cost troops, because remote desertion is off during a session.
Both settings are simulation-relevant, so `SettingsFingerprint`
hashes them and the "Special Resources" code in each peer's log shows a mismatch.

Owed in game: the claims in `tools/ingame_checks/1108.toml`.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SpecialResources/ISpecialResourceService.cs` | Service interface + TroopUpkeepInfo + TroopDesertionEntry |
| `Main/Features/SpecialResources/SpecialResourceService.cs` | Core logic (resolve, earn, spend, desertion, session) |
| `Main/Features/SpecialResources/ISpecialResourceStorageService.cs` | Storage interface |
| `Main/Features/SpecialResources/SpecialResourceStorageService.cs` | Composite-key dict persistence |
| `Main/Features/SpecialResources/ISpecialResourceConfigProvider.cs` | Config interface (GetByKingdomId, GetByCultureId, GetById, GetTroopCost) |
| `Main/Features/SpecialResources/SpecialResourceConfigProvider.cs` | XML loader with multi-key indexing; returns the merchant-only rows while the gold-only option is on (#1108) |
| `Main/Features/SpecialResources/ISpecialResourceSettingsProvider.cs` | The gold-only option's toggle and emissary gold rate (#1108) |
| `Main/Features/SpecialResources/SpecialResourceSettingsProvider.cs` | MCM over the compiled defaults for the gold-only option; range-checks the emissary gold rate (#1108) |
| `Main/Features/SpecialResources/SpecialResourcesBehavior.cs` | CampaignBehavior: subscribes the events, seeds, forwards each event to the earning service (276-line ratchet) |
| `Main/Features/SpecialResources/SpecialResourceEarningService.cs` | Who earns, pays and ticks for each event: the single-player branches moved unchanged, plus the co-op authority's per-player earning and daily tick (#967 C1) |
| `Main/Features/SpecialResources/SpecialResourceEarningModels.cs` | Plain data between adapter and service: `EarnerRef`, `VictorySnapshot`, `RaidOrHideoutSnapshot`, `DailyTickInput`, `DailyOutcome`, `EarningNotice`, `RecruitContext`, `RecruitChargeNotice` |
| `Main/Features/SpecialResources/SpecialResourceToasts.cs` | The on-screen lines (earning, daily, desertion, recruit charge, upgrade spend); shows only the local player's |
| `Main/Adapters/SpecialResourceEventAdapter.cs` | Reads `MapEvent`, the raid and hideout components, `Hero` and the recruit scope into those data objects, and removes deserting troops (ADR-007) |
| `Main/Features/SpecialResources/SpecialResourceEarnPolicy.cs` | The pure earn decisions: participation victory, which event types pay the battle credit, and `MayEarn(sessionActive, isAuthority, isDedicated, control)`, the who-may-earn table |
| `Main/Features/SpecialResources/SpecialResourceMessages.cs` | Pure builders for the four outflow messages (daily, overdraft, upgrade spend, recruit charge) |
| `Main/Features/SpecialResources/PartyUpkeepReader.cs` | Reads the party roster and town count off engine objects for the tick, the tooltip and the console dump |
| `Main/Features/SpecialResources/Domain/DailyResourceBreakdown.cs` | Earning, upkeep, net, per-troop upkeep lines, `DaysUntilDepleted` |
| `Main/Features/SpecialResources/SpecialResourcesIoC.cs` | DryIoc registrations |
| `Main/Features/SpecialResources/Domain/SpecialResource.cs` | Resource definition (KingdomIds/CultureIds lists) |
| `Main/Features/SpecialResources/Domain/TroopResourceCostEntry.cs` | Per-troop cost record |
| `Main/Features/SpecialResources/Hooks/PartyCharacterVM_InitializeUpgrades_Patch.cs` | Grey out upgrades, show cost hint |
| `Main/Features/SpecialResources/Hooks/PartyScreenLogic_AddCommand_Patch.cs` | Prefix: clamp an upgrade or a party-screen prisoner recruit (#563) to what the balance covers |
| `Main/Features/SpecialResources/Hooks/PartyScreenLogic_UpgradeTroop_Patch.cs` | Postfix: queue resource spend |
| `Main/Features/SpecialResources/Hooks/PartyScreenLogic_DoneLogic_ChargePatch.cs` | Postfix: charge the queued spend when `DoneLogic` succeeds, also while the screen stays open (#1516) |
| `Main/Features/SpecialResources/Hooks/IOnPartyUpgradeResourceCheck.cs` | Upgrade hook interface |
| `Main/Features/SpecialResources/Hooks/PartyUpgradeResourceCheckHook.cs` | Upgrade hook implementation |
| `Main/Features/SpecialResources/Hooks/IOnRecruitmentResourceGate.cs` | Recruit gate hook interface |
| `Main/Features/SpecialResources/Hooks/RecruitmentResourceGateHook.cs` | Recruit gate hook implementation |
| `Main/Features/SpecialResources/Hooks/RecruitmentVM_RecruitGate_Patch.cs` | Patch51: block Done button when recruit cost unaffordable; `EvaluateCart` shared with the prefix |
| `Main/Features/SpecialResources/Hooks/RecruitmentVM_ExecuteDone_Patch.cs` | Patch51: prefix on `ExecuteDone`, the commit boundary the Confirm hotkey reaches without the button (#600) |
| `Main/Features/SpecialResources/Hooks/RecruitCartGrouping.cs` | Pure: cart of units to one `RecruitCartEntry` per troop id |
| `Main/Features/SpecialResources/Cheats/SpecialResourceCheats.cs` | `taom.add_special_resources` console command |
| `Client/Features/SpecialResources/UI/SpecialResourceMapBarMixin.cs` | Map bar UIExtenderEx mixin |
| `Client/Features/SpecialResources/UI/SpecialResourceSpriteWidget.cs` | Dynamic icon sprite (extends IconBrushWidget) |
| `Client/Features/SpecialResources/UI/SpecialResourcePrefab.cs` | PrefabExtension: swap widget in BottomInfoBar |
| `Main/Features/SpecialResources/SpecialResourceTroopBadge.cs` | Pure predicate and tooltip rows for the encyclopedia badge (#590) |
| `Client/Features/SpecialResources/UI/EncyclopediaUnitBadgeMixin.cs` | UIExtenderEx mixin on `EncyclopediaUnitVM`: badge visibility, icon sprite, lazy tooltip (#590) |
| `Main/_Module/GUI/PreFabs/Encyclopedia/EncyclopediaSubPages/EncyclopediaUnitTreeNodeItem.xml` | TAOM clone of the vanilla troop-tree node; carries the badge widget beside the tier and type icons |
| `Main/_Module/ModuleData/special_resources/special_resources_config.xml` | 11 resource definitions |
| `Main/_Module/ModuleData/special_resources/troop_resource_costs.xml` | 92 cost rows: 50 with daily upkeep, 42 merchant-only emissary offers |

## Dependencies

- `IPathService` (Core) — module data path resolution
- `IModLogger` (Core) — logging (`[SpecRes]` prefix)
- `IDedicatedServerProvider` (CoopInterop) — suppresses every earn path on a headless dedicated server
- Consumer: [armour acquisition](armour-acquisition.md) forges lord kit for the resource through `ISpecialResourceSpender` (`GetBalance`, `TrySpend`: affordability-checked, finite positive amounts only), which `SpecialResourceService` implements beside the troop-keyed `ISpecialResourceService`
- UIExtenderEx: map bar mixin + prefab extension, encyclopedia badge mixin (#590)
- Harmony 2.x: Patch26_SpecialResources (4 patches)

## Tests

- `SpecialResourceServiceTests.cs`: 81 tests (resolve, earn, spend, validate, daily tick, projected-net deficit warning, pending transaction, desertion, career passives, session reset, edge cases)
- `SpecialResourcesBehaviorSessionResetTests.cs`: 5 tests (plan 001) against real storage. A new campaign in the same process starts with empty storage and still resets the service's session state without reading any hero; a load whose behavior record lacks the balances key yields empty storage; a save loaded over another campaign's balances restores exactly the saved keys and values; the save direction writes the live dictionary and leaves the storage alone
- `SpecialResourceGainTests.cs`: 22 test methods (#767). The gain scales all six earning paths and the daily path, a gain of 0 leaves the base exact, a gain below -1 or a NaN earns 0 with no debit, the public `ScaleEarned` projection equals what each path stores, a NaN or infinite upkeep modifier charges the configured upkeep, desertion judges the effective upkeep (including a negative configured upkeep), and `HasUpkeepDue` is false for zero or NaN upkeep
- `SpecialResourceBreakdownTests.cs`: 24 tests. A configured upkeep that is NaN, infinite, zero or negative gives no line, no upkeep and no desertion. The breakdown excludes zero-upkeep troops from its lines, applies the career modifiers per line so the lines sum to the total (including a relief past minus 100 percent, which clamps to zero), checks the net against an independent expected value; `DaysUntilDepleted`, including a net below the balance's float resolution, which yields no countdown; a merchant-only troop and a troop without a cost row do not desert at zero balance while a mixed party deserts only its upkeep troops; `CommitSession` and `ChargeRecruitCost` return the amount that actually left the wallet, measured through real storage, including a recruit charge that lands on a smaller balance
- `SpecialResourcePrisonerRecruitGateTests.cs`: the party-screen prisoner clamp (#563) against real storage: whole, partial and refused counts, earlier recruits and queued upgrades in the same screen, troops without a cost, no resource, NaN, and the charge that follows a clamp never flooring
- `SpecialResourceMessagesTests.cs`: each outflow message keeps every number in a slot (no digit baked into the default text) and binds the expected attributes, including the two party-screen prisoner recruit lines (#563); `FormatAmount`
- `SpecialResourceDumpFormatTests.cs`: 8 tests for the `taom.print_special_resources` report, including the breakdown lines
- `SpecialResourceStorageServiceTests.cs`: 19 tests (get/set/add, clamp, multi-hero, multi-resource, restore-null, Contains, and the non-finite cases: `Set` refuses NaN and infinity, `Add` with a NaN delta leaves the balance alone, `RestoreData` repairs a poisoned entry to zero)
- `SpecialResourceServiceGrantTests.cs` — 9 tests for `GrantAmount` (cap clamp, floor at 0, already-at-cap, unresolved kingdom/culture, NaN/Infinity rejection, grant during an open party-screen session) against a real storage instance
- `SpecialResourceSpenderTests.cs`: 6 tests for the narrow spend armour acquisition uses: the balance resolved by kingdom, then culture, with its display name; none for a hero whose kingdom and culture have no resource; `TrySpend` debits only a balance that covers the amount, and refuses a non-finite or non-positive amount or a hero with no resource
- `SpecialResourceEarnPolicyTests.cs`: the AI-led-army regression, player-led still earns, losing side, unresolved battle, player on no side, neither side resolved, and every `MapEvent.BattleTypes` value with both field-party flags against an independent expectation (plus a guard on the enum's members); and `MayEarn` for every combination of session, authority, dedicated and player control against an independent expectation (#967 C1)
- `SpecialResourceEarningServiceCharacterizationTests.cs`, `SpecialResourceEarningServiceDailyTests.cs`, `SpecialResourceEarningServiceCoopTests.cs`: the single-player paths moved unchanged (including the NaN balance gates, pinned as parity; the battle path now passes the raw enemy count), then the co-op authority's per-player earning, seeding, daily tick and recruit payer, and that a client writes nothing (#967 C1)
- `SpecialResourcesBehaviorLineCountTests.cs`: the 276-line ratchet on the behavior
- `SpecialResourceMapBarMixinWiringTests.cs`: 4 source pins on the map-bar mixin (comments stripped): the entry is added on the first refresh behind `Contains` with only the three guard returns before it (#958), the no-resource guard comes before the insert, and the no-resource branch removes the entry (#977)
- `SpecialResourceCheatsFormatTests.cs` — 6 tests for the console echo, including a legacy balance above a lowered cap
- `SpecialResourceTierServiceTests.cs` (14), `SpecialResourceConfigProviderTierTests.cs` (6, plus the 2 `GetById` tests for a known and an unknown or null id) and `ResourceTierTests.cs` (3): tier resolution by threshold, `<Tiers>` parsing and sort order, the domain record
- `SpecialResourceTroopBadgeTests.cs`: 14 tests (#590). The predicate for each cost field alone, the merchant-only row shape and a null row; the rows for a captain, an elephant rider and a ram in their fixed order with zero fields omitted; the paid-in note only when the player's resource differs; no digit baked into any label
- `RecruitGatePatchTests.cs`: 4 tests (#600). `RecruitCartGrouping` counts duplicates, skips nulls, keeps first-seen order; the `ExecuteDone` prefix carries Patch51's category and targets `ExecuteDone`
- `TroopResourceCostDataTests.cs`: tests reading the shipped XML: every `resource_id` names a configured resource, every badged row reaches a `SpecialResources\` icon sprite, every Gondor troop at level 41 or above carries an `upgrade_cost` and a `daily_upkeep`, no tree troop's `daily_upkeep` exceeds the 0.4 band ceiling, every volunteer-pooled upkeep troop carries a `recruit_cost` (#600), and no troop in `troops_arthedain.xml` has a row (#963). Ered Luin's troops have no row either, by the
comment in `troop_resource_costs.xml`, but no test pins that
- `SpecialResourceGoldOnlyTests.cs`: the gold-only option (#1108) through the real provider, service and storage over real XML: the row with the toggle on, off and flipped live, the IoC wiring, and the recruit, upgrade, upkeep, desertion and badge readers, each with a toggle-off case that proves the fixture reaches the gate
- `SpecialResourceSettingsProviderTests.cs`: the toggle's default and MCM read-through, the rate at both limits, and an out-of-range rate falling back to 200 with one warning (#1108)
- `TAOM.Tests/Features/DevConsole/ConsoleCommandBindingTests.cs` — 5 tests pinning the engine reflection contract for every attributed TAOM console command (assembly-wide; see [dev-console.md](dev-console.md))

## Cheat Command

`taom.add_special_resources [amount]` — the Special Resources counterpart to vanilla's
`campaign.add_gold_to_hero`. Requires cheat mode (`cheat_mode = 1` in
`Documents/Mount and Blade II Bannerlord/Configs/engine_config.txt`); the in-game console opens with
<kbd>Alt</kbd>+<kbd>~</kbd>.

| Input | Effect |
|-------|--------|
| `taom.add_special_resources` | +1000 to whichever resource your kingdom/culture resolves to |
| `taom.add_special_resources 500` | +500 |
| `taom.add_special_resources -300` | −300, floored at 0 (drive it to 0 to exercise the desertion path) |
| `taom.add_special_resources help` | Usage text |
| `taom.print_special_resources` | Read-only: name, id, balance, cap, tier, pending spend, then the daily breakdown (income with town count, upkeep with one line per troop type, net). Paste this when a player reports a vanished balance |

The grant targets the *resolved* resource only — there is no resource-id argument, because
`ResolveResource(kingdom, culture)` is the single thing the player's UI, upgrade gate, and recruit
gate all read. It clamps to that resource's `cap` exactly like every legitimate earn path
(`AddCapped`), and the console echoes the real before→after so a clamp is never silent.

`SpecialResourceCheats.AddSpecialResources` is a thin entry point: it validates the console text and
delegates to `ISpecialResourceService.GrantAmount`. The console echo is built by `FormatResult`, kept
`internal` so its branches are testable without a running campaign. The cheat gate, the help branch
and the exception guard live in `TaomConsole.RunInCampaign` with every other `taom.*` command, and
`NaN` / `Infinity` rejection (which `float.TryParse` otherwise accepts) is handled by
`DevConsoleArgs.TryParseAmount`.

**Adding another TAOM console command:** read [dev-console.md](dev-console.md) first. It owns the
engine contract — the unguarded `Delegate.CreateDelegate` in the discovery loop, the silent
duplicate-name drop, the naming convention, the risk tiers, and the unresolved discovery-timing
question. Do not duplicate any of that here.

## How to Add a New Kingdom's Resource

1. Add a `<Resource>` element with `<Kingdom>` and `<Culture>` children to `special_resources_config.xml`
2. Or add `<Kingdom>`/`<Culture>` children to an existing resource for shared balance
3. Add `<Troop>` rows to `troop_resource_costs.xml` for T6+ troops
4. Add a 33x33 PNG icon to `Main/_Module/GUI/SpriteParts/ui_taom/SpecialResources/` and reference it as `icon_sprite="SpecialResources\<file name without extension>"`; then re-run the sprite generator and verify the bake, per [gui-sprite-system.md](gui-sprite-system.md) (a loose PNG alone renders blank)
5. Register the English rows of the new `display_name` and tier texts in `taom_module_strings.xml` (the test above names them)
6. No C# change is needed: the feature is data-driven

## How to Tune Earning Rates

Edit attributes on the `<Resource>` element. Each resource has its own rates; the table under Configuration is the shipped set. The provider is `Reuse.Singleton`, so a change needs a full game restart, not a new campaign.

## Earning Rules

*Who* qualifies to earn, and which events pay the battle credit, are decisions in `SpecialResourceEarnPolicy`. They are pure statics
so they can be tested without a running campaign (`MapEvent` is sealed and unconstructible in a unit
test) — the behavior keeps the plumbing, the policy keeps the verdict, the same split as
`PatchShieldPolicy` / `CoopSessionPolicy`.

**Participation, not command.** A battle pays out when `MapEvent.PlayerSide == MapEvent.WinningSide`.
The gate this replaced asked whether the player *is* the winning side's `LeaderParty.LeaderHero`,
which conflated fighting with commanding — and **in ordinary single-player, joining any AI lord's army
makes you stop being the leader party's hero, so every victory you fought inside that army paid
zero.** Players who campaign as a vassal will notice earnings they never used to get.

`BattleSideEnum.None` on **either** side fails the gate. An unresolved battle state is the routine
reading on a co-op client — the server is authoritative and never re-broadcasts `BattleState` — and
treating it as a win would pay out for defeats.

**A dedicated server credits nobody, until a session starts.** `Hero.MainHero` exists on a headless server, but it is the idle
world-gen hero the campaign was created around, not anybody's character. With no co-op session,
`SpecialResourceEarnPolicy.MayEarn` therefore refuses all five earn paths (battle, raid, prisoners,
hideout, tournament) when `IDedicatedServerProvider.IsDedicatedServer` is true, and the earning service logs one
`[SpecRes]` line and stays quiet after. During a session the registered players earn on the server
(see "Per-player earning under co-op" below).

That gate keys off the **process**: `DedicatedServerProvider` (the test seam) reads the engine's build constant
`GameNetwork.IsDedicatedServer`, true in the server build and false in the client build. It is not
a claim that a client-hosted host plays: the co-op "host" is a loopback client of a separate server
process, so no human plays on the authority process either way ([#967 design comment](https://github.com/haterade22/TAOM/issues/967#issuecomment-6328464305)).

**Which hero gets the starting seed after a multiplayer join.** `ISpecialResourceService.InitializeHero`
has a caller beyond `OnCharacterCreationIsOver` / `OnGameLoaded`: when a co-op join replaces the
character-creation hero with a host-authored one,
[player-possession.md](player-possession.md) re-invokes the seed against the hero the player actually
ends up controlling, resolving it from the character-creation culture and the live kingdom.

**What each event pays.**

- **Battle credit:** any won battle, except a raid or extortion event (raid, forced supplies, forced
  volunteers) in which no field party was beaten (#770). A field party is a party that is neither
  militia nor villagers and started with healthy troops. A defending player who beats an AI lord's
  raiding party, a lord's party inside a village the player raids or extorts, and any of these events in which a lord's party is beaten (an AI army's
  raid included) pay. A militia-only fight and the loot do not.
- **`per_raid`:** once per raid, only when the village ends Looted (the engine sets that state just
  before it raises `RaidCompleted`), and only to the attacker. Beating the militia first pays nothing.
  A hero of a culture listed in `configs/horde_plunder.json` earns `per_raid` times that culture's
  `ResourceRaidMultiplier` (Gundabad, Misty Mountain Orcs, Goblin-town, Blue Craig: x2, so 200;
  [Horde Plunder](horde-plunder.md), #1645). The tooltip's "Per raid" row shows the scaled value.
- **`per_siege_victory`:** a won siege assault or relief battle (`SiegeAssaultEventComponent` or `SiegeOutsideEventComponent`, whatever the live battle type reads, so a relief battle joined by the garrison still pays it). A sally-out pays the field battle rate.
- **Hideout clear:** pays both the battle credit and `per_hideout_clear`, on purpose. A "send
  troops" clear raises the completed event twice (from its success menu, then at finalize); only
  the finalized event pays `per_hideout_clear`, so it pays once, even across a save made in the
  success menu (#790).

## Co-op recruit charge (#966)

Under BannerlordCoop the server raises `OnUnitRecruited` for a guest's recruitment, and the event carries no party. Patch113 (`CoopRecruitAttributionPatch`) brackets Coop's `HandleOnRecruitmentDone` with `RecruitAttributionScope`, and `SpecialResourcesBehavior.OnUnitRecruited` hands the scoped party's leader to `RecruitChargePolicy.ChoosePayer` (since #967 C1 through `SpecialResourceEarningService.ChargeRecruit`): a client pays nothing, a scoped recruit charges that party's leader (or nobody, never the host), a dedicated server without a scope charges nobody, a live session without a scope charges nobody (the authority's own `MainHero` pays nothing during a session), and anything else charges `Hero.MainHero` as before. The toast shows only when the payer is this machine's `MainHero`.

**Not effective yet:** a guest's affordability gates (Patch51; the Patch26 prisoner clamp of #563 stands aside in a session) read a stale client balance, and the server's charge floors at zero, until balances are server-owned. Coop's prisoner and mercenary recruit paths never raise `OnUnitRecruited`, so their `recruit_cost` is never charged under co-op, host included. Both are tracked in #967. Single-player is unchanged. Detail: [coop-interop.md](coop-interop.md), [harmony-patch-registry.md](../reference/harmony-patch-registry.md).

## Co-op upgrade charge (#967 C2)

Coop's client replaces `PartyScreenLogic.DoneLogic`. Its prefix calls `Reset(true)`, which raises `AfterReset`, so `SpecialResourcesBehavior.OnPartyScreenReset` cancels the queued spend and the client commits nothing. On the server, `TryApplyTroopRosterDeltas` changes the roster, and `PartyDoneLogicHandler.ApplyUpgradedTroopHistory` stands in for `OnPlayerUpgradedTroops`: it grants the leader's upgrade XP. Patch144 (`CoopUpgradeChargePatch`) runs after that method and charges each target troop's `upgrade_cost` to the player Coop applied the screen for, through `SpecialResourceEarningService.ChargeCoopUpgrades` and `SpendForUpgrade`. The payer rule is `RecruitChargePolicy.ChoosePayer` with that player in the scope position, so a client pays nothing. The first charge seeds a guest's starting amount.

**Not effective yet:** a guest sees the charge only at the next join, because the client balance stays stale until #967 C4. (With `TAOM.CoopCompat`, opening the emissary or the armoury copies the host's balance for that faction to the guest, #1329.) Until then the client's Patch26 gate and clamp read a balance that upgrades never lowered, and the server's charge floors at zero. #967 C5 makes careers server-owned, and until then the server may not hold a guest's career discount, so a guest can pay the full price. With Elite Troops Cost Gold Only on at the server, each row's `upgrade_cost` reads 0 and nothing is charged. Single-player is unchanged.

## Per-player earning under co-op (#967 C1)

With no co-op session every earning path is the single-player code, moved unchanged from
`SpecialResourcesBehavior` into `SpecialResourceEarningService`, and it credits only the local
`Hero.MainHero`. During a live session the authority credits each registered remote player instead, and a
client writes nothing. The adapter fills the candidate list only on the authority of a live session, so
single-player never touches the player registry.

**Who earns** is `SpecialResourceEarnPolicy.MayEarn(sessionActive, isAuthority, isDedicated, control)`: a
client never; otherwise only a hero `IPlayerControlQuery.OfHero` calls `Player`, and with no session not on
a dedicated server. With no session `OfHero` is the local `Hero.MainHero` comparison, so single-player is
unchanged. In a session the **registry alone decides**, the local `MainHero` included, for two verified
reasons: no human plays on the authority process, and the registry lists joiners only, never the server's
own hero; and on the co-op server `Hero.MainHero`, `MainParty` and the player faction are temporarily a
guest's inside `BarterPlayerContext` (hideout finalize, barters) and `MainHeroSubstitutionScope` (crime), so
`== Hero.MainHero` is not a stable identity there. The authority's own hero is therefore `NotPlayer`: it
earns, pays and counts as nobody's during a session ([#967 design comment](https://github.com/haterade22/TAOM/issues/967#issuecomment-6328464305)). An `Unknown` registry answer earns
nothing. A guest swapped in as `MainHero` does earn, with no toast: a session notice is never local.

| Event | Who is paid during a session |
|---|---|
| Won battle or siege | The leader of each party on the winning side that is a registered player, with the same enemy-size scale as single-player (the enemy count alone; the party's own size no longer matters) |
| Raid, hideout clear | The leaders of the attacker side's parties that are registered players, once each |
| Tournament | The winner's hero, if registered |
| Prisoners | Nobody. `OnPrisonerTakenEvent` carries only the roster, so it cannot say whose capture it was; one log line, until #967 C2 patches in the capturing party |
| Daily tick | Every living registered player hero, on the server |
| Recruit cost | The scoped party's leader; an unscoped recruit charges nobody |

A remote player's first server balance is the resource's `StartingAmount`, written by
`SeedIfUntracked` before their first earn or tick; balance reconciliation with the client is #967 C4.
During a session the daily tick keeps the player's income and upkeep but **does not desert troops**
(it logs once), and shows no message on the host, until the balance mirror and the notices land
(#967 C4 and C6). The one-tick desertion grace is the service's `_graceSpent` field: single-player only,
spent by the first daily tick of a campaign (even one for a hero with no resource), and the service is
registered Transient and resolved once per campaign, so every campaign starts with a fresh grace. A
session has no grace yet; when C4 and C6 turn remote desertion on, each player gets a first-tick grace at
the desertion branch.

During a session two extra `LogInfo` lines name the hero: `[SpecRes] Co-op <source>: credited hero <id>`
after each earn, and `[SpecRes] DailyTick (co-op): <id> <before>→<after> <resource>` for each ticked
player. Single-player log text is unchanged.

Owed in game. Single-player, same amounts as before: field win, win inside an AI army, raid,
party-screen prisoners, tournament, send-troops hideout (pays once), daily line then desertion after
grace, elephant recruit charge. Co-op (Steam host and two guests, server log): read the hero id on the
`Co-op <source>: credited hero` and `DailyTick (co-op)` lines, so a guest's win credits that guest's hero
only; two guests each earn the same enemy-size scaled amount; a guest's raid, hideout and tournament win pay once;
prisoners pay nobody with one log line; upkeep per player and no desertion; the client log shows no
battle, siege, raid, hideout or tournament `SpecRes` earn lines. The seed line check is dropped while every
resource's `starting_amount` is 0 (a seed then only records the pair).

## Desertion Mechanics

- Triggers daily when resource balance is 0 and the breakdown has upkeep due (`HasUpkeepDue`, judged after the career upkeep modifier)
- An upkeep-costing troop is one whose cost row has `daily_upkeep > 0`. The rule is applied in `CalculateDesertion` and in `GetDailyBreakdown`, never on the presence of a row: 42 of the 85 rows in `troop_resource_costs.xml` are merchant-only Elite Emissary offers, and until 2026-09-11 a party holding one of those at zero balance lost 10% of them a day to "your Gems are depleted" (#558)
- 10% of each troop type deserts per day (minimum 1 per type)
- Center-screen notification: "X elite troops deserted — your [Resource] are depleted!"
- Uses vanilla `TroopRoster.AddToCounts(character, -count)` for roster removal

## Party-screen subscription lifecycle

`SpecialResourcesBehavior` listens to the static `ScreenManager.OnPushScreen` to open the party-screen spend session. A static event outlives every campaign, and a new behavior instance is built on each campaign start or save load, so the subscription is process-scoped while the subscriber is campaign-scoped. The handler only opens the party-screen spend session. At most one handler is live: `RegisterEvents` removes the handler held in a private static field, then stores and adds this instance's, and `OnGameOverEvent` removes it and clears the field. The same rule applies to the diagnostics behavior, which unsubscribes before it subscribes.

## Performance

- IoC.Resolve cached in MapBarMixin constructor (not per-refresh)
- Config provider lazy-loaded with dictionary indexes
- No LINQ in hot paths — direct enumeration loops
- SpriteWidget caches resolved sprite (loads once, not per-frame)
- String formatting only when amount changes (cached `_lastAmount`); `HasWarning` is written only when it flips (`_lastWarning`)
- The map-bar refresh (about 5 Hz, 10 Hz in fast-forward) walks the roster once and builds the breakdown to drive `HasWarning`; the cost class equals vanilla's own per-refresh `CalculateClanGoldChange` on the same tick, and a roster-version cache was declined in review 95 (a field plus a stale-icon edge for a few hundred bytes per refresh). Revisit if a profile shows it
- Comprehensive logging uses `LogDebug` for high-frequency paths, `LogInfo` for events

## Changelog

- 2026-12-03 (#1701): `SpecialResourceEventAdapter` now sets `IsSiege` from `MapEvent.Component` (`SiegeAssaultEventComponent` or `SiegeOutsideEventComponent`) instead of `IsSiegeAssault || IsSiegeOutside`. A relief battle joined by the garrison has its live type rewritten to `SallyOut` and previously paid the field battle rate instead of `per_siege_victory`. Tests in `SpecialResourceEventAdapterTests`.
- 2026-11-25: the ten `emissary_price_multiplier="20"` attributes are removed from `special_resources_config.xml`, so the Elite Emissary's resource price is `merchant_cost` again (L46 28, L51 45). A Rohan player reported 360 Marks for one rider against about 25 Marks for a 50-man win. The battle-pay scaling of 2026-11-12 stays. `TroopResourceCostDataTests.EveryEmissaryPrice_EqualsItsMerchantCost` replaces the at-least-100 test. Owed in game: read the Edoras emissary prices.
- 2026-11-21 (#1516): the queued upgrade cost is charged when `PartyScreenLogic.DoneLogic` succeeds, not when the screen closes. A Done can succeed while the screen stays open: Talk with pending changes, a companion removed from the screen, and TAOM's forced commit (`PartyScreenCommit`, used by the Provender-master, gifts, Hard Questions and Sworn Anew). Vanilla then applies the upgrades and empties `UpgradedTroopsHistory`, so a later Escape dropped the queued cost and the upgrades were free. `ISpecialResourceService.CommitAppliedUpgrades` charges and keeps the session open; the normal Done charges once, because the close finds nothing pending. In a live co-op session the hook charges nothing (Patch144 charges on the server). The map bar applies a party screen's changes and pops it with no `PartyScreenClosedEvent` (`MapNavigationHelper.ApplyCurrentChanges`, `SwitchToANewScreen`), so `SpecialResourcesBehavior.AttachToPartyScreen` now moves its subscriptions to the next screen instead of staying on the popped one (Codex F1: without it, a Reset on the next screen left its upgrades queued and the new Done charged them). Tests in `SpecialResourceServiceTests`, `PartyUpgradeResourceCheckHookCoopTests` and `SpecialResourcesBehaviorPartyScreenAttachTests`. Owed in game: upgrade a resource troop, Talk to a companion, confirm, press Escape; the balance drops once.
- 2026-11-19 (#563): a prisoner recruited in the party screen is clamped to the `recruit_cost` the balance covers, net of the upgrades queued and the prisoners already recruited in that screen; a refused recruit shows the volunteer gate's "Requires" line. Before, a captured spider, troll or Harad rider was recruited at any balance and the charge floored at zero. In a co-op session the clamp stands aside, because Coop's prisoner path charges nothing there (#967). Tests in `SpecialResourcePrisonerRecruitGateTests` and `PartyUpgradeResourceCheckHookCoopTests`. Owed in game: capture a spider at zero balance and try to recruit it.
- 2026-11-10 (Mike): every one of the 11 resources now pays the same flat rate per win: `per_siege_victory="250"`, `per_raid="100"`, `per_battle_victory_base="50"` (still scaled by the enemy size ratio at earn time), replacing the previous per-resource tiers of roughly 10 to 20, 0 to 16 and 5 to 14. `per_prisoner` and the other rates are unchanged. No lord-specific capture reward exists; `per_prisoner` still pays per captured unit of any kind, not per lord. Config only; no new test needed, `SpecialResourceServiceTests` and sibling suites (440 total) still pass against the new values.
- 2026-11-09 (#1108): the MCM option Elite Troops Cost Gold Only removes the special-resource troop costs and makes the Elite Emissary sell for gold. See "Gold-only option". Owed in game.
- 2026-10-21 (#967 C1): earning moved out of `SpecialResourcesBehavior` into `SpecialResourceEarningService` (behavior 615 to 276 lines, pinned by `SpecialResourcesBehaviorLineCountTests`). The co-op authority now credits each registered remote player for battle, siege, raid, hideout and tournament wins and ticks their daily income and upkeep; its own `MainHero` earns nothing during a session, and prisoner income pays nobody until C2. `SpecialResourceEarnPolicy.MayCreditMainHero` is replaced by `SpecialResourceEarnPolicy.MayEarn`, and in a session the player registry alone decides who is a player. Single-player behaviour is unchanged. See "Per-player earning under co-op (#967 C1)".
- 2026-10-08 (#771): one party-screen subscriber per process. `ScreenManager.OnPushScreen` is a static event, so a behavior left subscribed by a save load without a Game Over never became garbage, and after N loads each party-screen open wrote N `[SpecRes] PartyScreen session BEGUN` lines. `SpecialResourcesBehavior` now keeps its handler in a private static field of the engine's `ScreenManager.OnPushScreenEvent` type, removing the previous one before adding its own; the next campaign's `RegisterEvents` or a Game Over (a no-heir death) removes it and clears the field. `TroopCountDiagnosticsBehavior` (a singleton) removes its handler before adding it, so its dump is written once. No unit test covers it (campaign entry point). The in-game check is still owed: load a save three times in one session, open the party screen once, and expect one `[SpecRes] PartyScreen session BEGUN` line and one `[TroopCountDiag]` dump.
- 2026-10-09 (#790): a "send troops" hideout clear paid `per_hideout_clear` twice; it now pays
  only when the hideout event is finalized. No unit test covers it (campaign entry point). Owed in
  game: one send-troops clear writes one `[SpecRes] HIDEOUT:` line, also after saving in its success
  menu and loading.
- 2026-10-09 (#770): a raid no longer also pays the battle credit for a militia-only fight. `SpecialResourceEarnPolicy.PaysBattleCredit(type, beatAFieldParty)` is false for a raid, forced supplies and forced volunteers unless the enemy side held a non-militia, non-villager party that started with healthy troops, so a real fight against a lord inside those events (defending your own village, a lord inside a village you raid, an army raid in which a lord's party is beaten) pays. `per_raid` is paid once, only when the village state is Looted and the player is on the winning side, so a resisted raid no longer pays it twice, and the tournament, hideout and raid toasts show the earned delta, so a `per_raid="0"` culture sees none. Tests in `SpecialResourceEarnPolicyTests`. Owed in game: a raid with a same-faction lord inside shows one BATTLE and one RAID line; defending your own village from an enemy lord raid and winning shows one BATTLE line and no RAID; a militia-only raid shows no BATTLE and one RAID; a Rohan raid with no lord shows no BATTLE line, a `RAID: +0` line and no toast.
- 2026-11-12 (language pass, #763): the two unused keys `taom_res_tt_per_battle` and `taom_specres_mcm_gold_rate_hint` are removed from `taom_module_strings.xml`, the 12 language files and the translation caches, and `taom_res_tt_per_battle_ref` and `taom_specres_mcm_gold_rate_hint_base` are translated in all 12 languages.
- 2026-11-12 (later): `EarnerRef.PartyManCount`, its two adapter reads and the test-kit parameter are removed; nothing read them once battle pay stopped dividing by the party's size. No behavior change.
- 2026-11-12: the Elite Emissary's resource price is now `merchant_cost` times the `emissary_price_multiplier` of the resource the troop's own cost row names (ten resources ship 20, War Drums none), folded into `TroopResourceCostEntry.EmissaryPrice` at load. With battle pay scaled to enemy size, the base prices of 6 to 45 were still one or two fights. A L46 troop now costs 560 and a L51 troop 900; upkeep is unchanged. The price follows the troop, not the settlement's owner: the owner's resource comes from a kingdom-first lookup that can differ from the culture whose troops are offered (a defected clan), and an owner-keyed multiplier would have moved the price by a factor of 20 there and made the encyclopedia badge disagree with the charge (found by the deep review, `docs/reviews/rca-special-resource-pricing-2026-11-12.md`). Gold-only prices ignore the multiplier. The raw `merchant_cost` values in the rows are unchanged, so the data tests that pin them still hold. The map-bar tooltip row now reads `Per {SIZE}-man battle` (new key `taom_res_tt_per_battle_ref`), because "Per battle +50" overstated a small fight by up to 20 times, and the MCM gold-rate hint names the base cost (new key `taom_specres_mcm_gold_rate_hint_base`); the two old keys are now unused, and the language rows for the new keys wait for the project lead's pass. Tests: `SpecialResourceConfigProviderEmissaryPriceTests`, `TroopResourceCostDataTests` (price under every cap, at least 100), `EliteEmissaryServiceTests`, `SpecialResourceServiceTests`, `SpecialResourceTroopBadgeTests`. Saves made before this change buy 20 times fewer emissary troops with the same balance. In-game check owed: open an emissary in a key settlement and read the new prices, then read the map-bar tooltip.
- 2026-11-12: a battle victory pays by the enemy's absolute size, not the ratio of enemy to player men clamped to 0.5 to 2. The old rule paid 25 to 100 for beating 10 to 20 orcs, enough for several tier 9 and 10 emissary troops after one fight. Now `base * clamp(enemyCount / battle_reference_size, battle_min_scale, battle_max_scale)` with defaults 100, 0.05 and 3, so 15 orcs pay 7.5 of a base 50, a 100-man battle pays 50, and 5 or fewer enemies pay the floor of 2.5. A non-finite count pays the floor. Prices are unchanged. Raid, siege, hideout, tournament and prisoner pay are unchanged and can still be farmed. In-game check owed: win a small fight and a large one and read the `[SpecRes] BATTLE` log line. Tests in `SpecialResourceServiceTests` and `SpecialResourceConfigProviderBattleScaleTests`.
- 2026-10-08 (#767): the career gain scales every earning source (battle, raid, siege, prisoners, tournament, hideout) as well as the daily town income, through one public `ScaleEarned` that the map-bar tooltip also reads. Upkeep has one computation (`BuildUpkeepLines`) shared by the breakdown and desertion, so a non-finite upkeep modifier charges the configured upkeep and a troop whose career-modified upkeep is zero no longer deserts or triggers warnings. The six earning methods share one `Earn` helper. Tests in `SpecialResourceGainTests`.
- 2026-09-25: the cave and hill trolls became special-resource troops (Mike: "cost should be high and upkeep lowish, 4 to 5"): recruit 50, upkeep 5 and 4, outside the tree-troop 0.4 ceiling with the other creatures (`TroopResourceCostDataTests`).
- 2026-09-24 (plan 001): a second campaign started in the same game process no longer inherits the first one's balances. `OnNewGameCreated` wipes the singleton storage, and the SyncData load reads into a null local so a behavior record without the balances key loads empty. A save older than the feature (no record at all) still inherits a previous campaign's balances until the load-path follow-up lands. Five tests in `SpecialResourcesBehaviorSessionResetTests`. In-game smoke owed: finish or quit a campaign, start another without restarting, check the map bar shows only the new culture's starting amount.
- 2026-09-15 (#600): Gondor's 16 elites at level 41 and above cost Castar at the Mordor band (L41 upgrade 4 / upkeep 0.2 a day, L46 5 / 0.3, L51 6 / 0.4); until then Gondor's only rows were the eight merchant-only emissary prices, so a Gondor player promoted into Fountain Guards for gold and XP alone. The Black Numenorean line's upkeep halved again to 0.03 / 0.05 / 0.08 / 0.1 / 0.15 on player feedback that the line is hard to keep (the 2026-09-11 rescale had shipped in v2.0.29 the day before, so the report likely predates it). Three shipped-data tests pin the Gondor coverage, a 0.4 ceiling on tree-troop upkeep, and a `recruit_cost` on every volunteer-pooled upkeep troop: the deep review found the Ithilien Ranger and the Fountain Guard reachable from a notable for gold alone (the volunteer model seeds empty slots from the pools at any level), so both now carry one equal to their upgrade cost (6 / 5). Codex review 112 then found the recruit gate bypassable by the Confirm hotkey (`ExecuteDone` never reads `IsDoneEnabled`); `RecruitmentVM_ExecuteDone_Patch` closes it at the commit boundary. In-game smoke owed.
- 2026-09-13 (#590): the encyclopedia troop tree badges every troop that costs a resource to upgrade, recruit or keep, with the troop's own resource icon and a hover tooltip of the costs; `ISpecialResourceConfigProvider.GetById`; the row's `resource_id` is now gated by `TroopResourceCostDataTests`; six `taom_res_badge_*` keys seeded as English in all 12 languages and translated the same day in the backlog run (#579). Verified in game the same day.
- 2026-09-11 (#558): every outflow is visible. The tooltip renders the real daily breakdown (it had computed upkeep from an empty list since the first commit), with per-troop upkeep rows, days until depleted and a warning flag one day ahead of desertion; a daily income/upkeep line, an overdraft line, an upgrade-spend line and a recruit-charge line join the earning toast; troops whose row carries no `daily_upkeep` no longer desert; `taom.print_special_resources` prints the breakdown; 20 new `taom_res_*` keys, seeded as English in all 12 languages (translator run owed). Data: the 13 Black Numenorean rows rescaled to the Mordor line's upkeep ratio and merchant band. Codex (GPT-6-Astra at ultra, review 95) added three MEDIUM fixes the same day: measured debits behind the spend and charge lines, a range-checked countdown cast, and the zero-balance notice gated on the net.
- 2026-08-03 — Earning is keyed on participation (`MapEvent.PlayerSide == WinningSide`) instead of commanding the winning side, which also fixes single-player: fighting inside an AI lord's army used to pay nothing. Added `SpecialResourceEarnPolicy` (pure, 8 tests) and a dedicated-server gate that suppresses all five earn paths.
- 2026-07-30 — Added the `taom.add_special_resources` console cheat (TAOM's first console command) plus `ISpecialResourceService.GrantAmount`, the only arbitrary-amount grant path in the feature.
- 2026-06-19 — Gate the war elephant + spider behind recruit cost + daily upkeep via a new `recruit_cost` XML field and `Patch51_RecruitmentResourceGate` (block Done button) + `OnUnitRecruitedEvent` charge.
- 2026-06-01 — Deficit warning now fires only when the next tick's projected net would push the balance to ≤ 0 (`GetProjectedDailyNet` shared with the real tick math), replacing the low-but-stable `< Cap*0.1` warning.
- 2026-05-14 — R1-reset of resource state, added desertion grace, and per-resource seeding (closes deferred #133).
- 2026-05-13 — Fixed SyncData per-resource cap clamp + screen-event leak + NaN ParseFloat (#133), and made `QueueUpgradeSpend` debit the career-discounted effective cost with regression tests (#174, #194).
- 2026-05-04 — Deduped the hot-path `ResolveResource` DEBUG log spam by `(kingdom, culture)` key.
- 2026-04-14 — Corrected the Gondor resource display name from "Caster" to "Castar".
- 2026-04-08 — Initial Per-Kingdom Special Resource System (#73): 11 resources across 18 kingdoms, earning/spending/desertion/map-bar/SyncData; plus Codex adversarial review fixes (#72) including the `mordor`→`empire_s` ship-blocker and the transactional upgrade-spend pattern.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/coop-interop.md](./coop-interop.md)
- [docs/features/dev-console.md](./dev-console.md)
- [docs/features/elite-emissary.md](./elite-emissary.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/configs-balance.md](../modding/configs-balance.md)
- [docs/modding/configs-factions-and-world.md](../modding/configs-factions-and-world.md)

<!-- backlinks-end -->
