# Troop Weight System

> **⚠️ READ THIS FIRST: the feature has been reframed twice. Current behavior is:**
>
> | Layer | Where it lives | Current behavior |
> |---|---|---|
> | **Enforcement** | `TaomPartySizeModel` → `ITroopWeightService.ApplyPartySizeWeightPenalty` | The elite tax **deflates the party-size LIMIT** by the weight surplus. Unchanged since 2026-07-11. |
> | **Display** | `TroopWeightDisplayHook` (5 `Patch17_TroopWeight` postfixes) | Every **capacity** readout shows `weighted-used / true-base` (**19 / 20**). Since 2026-09-06. |
> | **Headcounts** | not patched | Map nameplate, "X vs Y" encounter menu, battle, Battle Ready / Wounded rows all read **raw**. Unchanged since 2026-07-11. |
>
> The two reframes solved *different* problems and neither superseded the other. 2026-07-11 moved the tax
> off `PartyBase.NumberOfAllMembers` so counts stopped disagreeing with the real body count. 2026-09-06
> then moved its *presentation* off the denominator, because a limit that shrinks as you recruit reads as
> "adding troops made my party smaller", the opposite of "this troop takes more space".
>
> **Authoritative sections:** "Count → limit rework (2026-07-11)" for the enforcement math, and
> "Usage frame (2026-09-06)" for what the player sees. **The Overview / Architecture / Phantom-Wounded /
> count-cache sections describe the pre-2026-07-11 design and are retained for history only.**

## Overview

Elite and supernatural units consume more party capacity than standard troops. A cave troll takes 4 party slots, Rivendell elves take 2 each, and legendary commanders take 3. This prevents players from fielding armies composed entirely of elite units, encouraging balanced army compositions that fit Middle-earth lore.

## Why This Exists

- **Vanilla behavior:** All troops count as 1 party member regardless of power level. A party of 100 cave trolls uses the same capacity as 100 peasant militia.
- **TAOM requirement:** LOTR factions have wildly different power tiers. Elven warriors are individually far more powerful than orc grunts. Without constraints, players (and AI) would always recruit the highest-tier units, making army composition meaningless.
- **Without this feature:** Players can field 100+ Rivendell blademasters or cave trolls, trivializing combat and breaking the intended faction asymmetry where evil factions rely on numbers and good factions on quality.

## Architecture

### Design Challenge

Bannerlord's party size system is deeply integrated — `PartyBase.NumberOfAllMembers` and related properties are called hundreds of times per campaign tick for movement, wages, party limit warnings, and AI decisions. The solution must:
1. Be performant (called very frequently)
2. Never decrease the member count (would break game systems expecting raw count)
3. Update UI consistently (recruitment screen, party management screen)
4. Be toggleable (MCM setting for players who don't want this restriction)

### Solution Approach

Four Harmony postfix/prefix patches intercept the property getters that return party member counts. When the weighted count exceeds the raw count, the patch increases `__result`. This approach modifies the *perceived* party size without changing actual troop storage, so all vanilla systems (recruitment, AI, save/load) work unchanged.

Patches target `PartyBase`-level getters only (not `TroopRoster` getters) to avoid firing on every roster in the game (prisoner, garrison, temp rosters). Two additional UI patches ensure the recruitment screen and party management screen display the correct weighted counts.

### Component Diagram

```
troop_weights.xml
        |
  TroopWeightXmlLoader (IPathService for path resolution)
        |
  TroopWeightService (caches weights by StringId)
       / \
      /   \
PartyBase    UI Hooks
Hooks (2)    (2 - Recruitment + Party VM)
      \   /
       \ /
  Harmony Patches (Patch17_TroopWeight)
  [ITroopWeightService.IsEnabled guard: campaign, then MCM]
```

## Phantom-Wounded Display Fix (2026-06-07)

### The bug

A brand-new campaign showed the player party as **"62 troops / 16 wounded"** with no battle fought. The wounds were **phantom**. The party genuinely had **46 soldiers, 0 wounded**, that *weighed* 62 toward the 23 cap because some were weight-≥2 troops.

Vanilla derives the displayed wounded count by subtracting two sibling getters:

```
wounded = PartyBase.NumberOfAllMembers - PartyBase.NumberOfHealthyMembers
```

This feature weights `NumberOfAllMembers` (→ 62) but deliberately leaves `NumberOfHealthyMembers` **unweighted** (→ 46), because that getter feeds gameplay, not just display. So the weight surplus (62 − 46 = 16) rendered as phantom wounds. A weight-2 troop adds 2 to `NumberOfAllMembers` but 1 to `NumberOfHealthyMembers`; the gap is the phantom count.

### Why the getter is NOT weighted (the fix is display-only)

Weighting `NumberOfHealthyMembers` globally would be the tidy fix but is **gameplay-dangerous**. Decompile-verified consumers that would break: `PartyGroupTroopSupplier` (battle troop supply), `MapEventParty._healthyManCountAtStart` + `DisorganizedStateCampaignBehavior` (casualty tracking), `DefaultTroopSacrificeModel` (sacrifice limit — would let you sacrifice more men than you have), `DefaultInventoryCapacityModel`, `DefaultPartyDesertionModel`, battle strength/winner determination. So the fix touches **display only**.

### The four display surfaces fixed

All four compute `NumberOfAllMembers − NumberOfHealthyMembers`. Each gets a display-only Postfix in `Patch17_TroopWeight` that rewrites the shown numbers with a weighted (healthy, wounded) split via `ITroopWeightService.GetWeightedHealthAndWounded`, so **battle-ready + wounded equals the weighted member total** the panel header already shows (e.g. "Battle Ready 62 / Wounded 0", matching "62/23").

| Surface | Vanilla method | What the Postfix rewrites |
|---------|----------------|---------------------------|
| Main party HUD health tooltip | `CampaignUIHelper.GetMainPartyHealthTooltip` | "Battle Ready Troops" + "Wounded Troops" values; strips the spurious healing-rate block when weighted wounded == 0 |
| Any-party health tooltip | `CampaignUIHelper.GetPartyHealthTooltip(PartyBase)` | Same |
| Encounter "X vs Y" menu item | `GameMenuPartyItemVM.RefreshCounts` | `PartySize` / `PartyWoundedSize` / `PartySizeLbl` |
| Party map nameplate text | `Helpers.PartyBaseHelper.GetPartySizeText(PartyBase)` | Rebuilds the `str_party_health` TextObject with weighted `HEALTHY_NUM` / `WOUNDED_NUM` |

All four run for **every** party (the `NumberOfAllMembers` weighting is not main-party-only), so enemy/ally party tooltips and nameplates with heavy troops are corrected too. All four gate on `ITroopWeightService.IsEnabled` (the campaign's own start choice, then MCM): toggling the feature off reverts every surface to vanilla.

### Known property: separate-ceiling rounding

`GetWeightedHealthAndWounded` ceilings weighted healthy and weighted wounded **independently** (matching the existing `PartyVMPopulatePartyListLabelHook`). For **integer** weights — all TAOM ships — `healthy + wounded` exactly equals the weighted member total. With *fractional* weights and mixed wound states, the two ceilings can sum to 1 above `Ceiling(total)`, making the tooltip read 1 higher than the panel header. Cosmetic-only; documented rather than "fixed" because changing it would make the tooltip disagree with the party-list label.

### Performance

`GetWeightedHealthAndWounded` walks the roster (allocation-free — no intermediate collection) and caches the result per party in a `ConditionalWeakTable<PartyBase, box>` keyed by `MemberRoster.VersionNo`. The weak table is reference-keyed (no `GetHashCode` collisions) and auto-evicts on party GC (no unbounded growth — unlike the `Dictionary<int,...>` caches in the count hooks). `VersionNo` is decompile-verified to bump on wound/heal (`TroopRoster.AddToCountsAtIndex` → `UpdateVersion()` when `woundedCountChange != 0`), so the cached wounded count is never stale after a battle.

RCA: [`docs/reviews/rca-troopweight-phantom-wounded-2026-06-07.md`](../reviews/rca-troopweight-phantom-wounded-2026-06-07.md).

## Shed-on-Upgrade — AI lords respect troop weight (2026-06-16)

### The gap

A user reported AI lords (e.g. a Lothlórien army of 317 elves) fielding far more elite troops than
the weight budget should allow. Investigation (decompile-verified) found:

- **AI recruitment already respects weight.** Vanilla `RecruitmentCampaignBehavior` reads the patched
  `PartyBase.NumberOfAllMembers` everywhere it decides "am I full / recruit more," so AI parties stop
  *recruiting* at their weighted cap — exactly like the player.
- **AI auto-upgrades did NOT.** `PartyUpgraderCampaignBehavior.UpgradeReadyTroops(PartyBase)` auto-
  upgrades an AI party's ready troops with no party-size check (it skips only `MainParty`). In vanilla
  this is harmless because an upgrade preserves headcount, and headcount == weight when every troop is
  weight 1. TAOM breaks that invariant: a party fills its cap with weight-1 recruits, then auto-upgrades
  them into weight-2/3 elites and balloons to 2–3× its intended weighted budget. Nothing trimmed it.
- **The player party is immune** — it never auto-upgrades (you upgrade manually and see the weighted
  count via the display patches).

### The fix

A postfix on `UpgradeReadyTroops` (`Patch17_TroopWeight`) runs once per party *after* all its upgrades
(so the roster mutation happens outside vanilla's loop). The hook re-guards `MainParty`/`!IsActive`
(vanilla's own guard), skips leaderless parties (see below), early-outs when
`CalculateWeightedMemberCount(party) <= PartySizeLimit`, then reads the roster into engine-free
`WeightedTroopEntry` rows and calls the pure planner:

`ITroopWeightService.PlanShed(entries, limit)` sheds the lowest-value bodies first (ascending Tier,
then Weight; never heroes/leader) until the weighted total is back within the limit — "fewer, better
troops." Removals apply via `MemberRoster.AddToCounts(character, -count)`. Side benefit: over-cap
*legacy* parties trim on their next upgrade tick too. Gated on `ITroopWeightService.IsEnabled`; event-gated
`[TroopWeight][diag]` logging fires only when a shed happens (strip after in-game sign-off).

### Scope: leader-run parties only (2026-08-07)

Vanilla drives `UpgradeReadyTroops` from `DailyTickPartyEvent`, and `CampaignPeriodicEventManager`
tickers that over **`MobileParty.All`** — so the postfix sees militia, garrison, villager, caravan and
bandit parties, not just lord parties. Only a leader-run party has a limit worth enforcing:
`CalculateMobilePartyMemberSizeLimit` skips the leader/clan/steward branch when `LeaderHero` is null
and returns a flat 20-body base, and `GetPartyMemberSizeLimit` returns 0 for a settlement's own
`PartyBase` (which reaches the hook via `MapEventEnded`). Shedding to those numbers is deletion, not
enforcement, so the hook returns early on `party.LeaderHero == null`.

Shipped 2026-06-16 without that guard, it capped **every settlement's militia at ~20** regardless of
prosperity for three weeks — the overlay kept reporting the model's `MilitiaChange` because the model
never sees the shed. It also undid `Patch39_BanditPartySize` (bandit parties are leaderless, so their
scaled-up spawn rosters were cut back on the next daily tick) and trimmed garrisons to
`CalculateGarrisonPartySizeLimit` at once. Vanilla does not apply that limit as a hard cap, but it
does enforce it slowly: desertion removes a quarter of a garrison's excess over `PartySizeLimit`
every day (v1.5.5 `DefaultPartyDesertionModel.cs:54-65`, ticked for garrisons by
`DesertionCampaignBehavior.cs:21`), and a garrison's morale falls with the excess
(`DefaultPartyMoraleModel.GetPartySizeMoraleEffect`), which adds morale deserters. So the weight
penalty exempts garrisons too (2026-10-16): with the limit deflated by weight, elite garrisons
deserted every day while lords refilled them to the unweighted limit (yotthani's run 5 counted about
20.6 k deserters in the whole free block over 150 days, 19.6 k of them in four elven realms; the cause
is yotthani's reading, [adopt-yotthani-2026-10-16.md](../reviews/adopt-yotthani-2026-10-16.md)).
Patrol parties are exempt for the same reason: their limit comes from the Guard House level
(`10 + 5 x level` for a town through `CalculatePatrolPartySizeLimit`, `castle_patrols.json` for a
castle), nothing sheds or deserts them, and they spawn and refill at that limit (#991), so a deflated limit left an elite patrol over its limit for good and under vanilla's
over-limit speed factor (`DefaultPartySpeedCalculatingModel`). One predicate,
`TroopWeightPenaltyScope.PaysSizePenalty`, decides for the penalty and for every capacity display;
`DisplayFrameSourceTests` pins both. The garrison tooltip below stays deferred as "not
party-size-budgeted".

### Co-op: player-driven parties are exempt (#966)

The shed hook used to exempt only `PartyBase.MainParty`, which under co-op is this peer's own party, so a remote player's party was trimmed as if it were an AI lord's. `PartyUpgraderUpgradeReadyTroopsHook` now returns for any mobile party whose `IPlayerControlQuery.OfParty` is not `NotPlayer`, so both `Player` and `Unknown` (a live session whose registry is unreadable) shed nothing (`PartyUpgraderUpgradeReadyTroopsHook.cs:52`, after the `LeaderHero` exit). With no session the answer reduces to the old `MainParty` comparison. Limit: a companion-led party is not in Coop's registry and still sheds. The `TaomSettings` toggle is still per peer; making it server-authoritative is open. See [coop-interop.md](coop-interop.md).

### Auto-resolve is power-driven, NOT count-driven (why weight can't touch it)

Simulated-battle strength is `Σ over each man (Number − Wounded) × per-troop-power`, built by iterating
`MemberRoster` directly (`MapEvent` → `MapEventSide` → `DefaultMilitaryPowerModel.GetPowerOfParty`). It
**never reads** the TAOM-patched `NumberOfAllMembers`/`NumberOfRegularMembers` getters (it uses the
deliberately-unweighted `NumberOfHealthyMembers` for side size). So troop weight is invisible to auto-
resolve, and 317 elves correctly fight as 317 real bodies at elite power. The *only* weight-side lever
for "elven armies should be a bit lower in a fight" is making the army **be** smaller — which shed-on-
upgrade does. (Scaling per-troop power by weight in `TaomMilitaryPowerModel.GetDefaultTroopPower` is the
only alternative and was rejected — it would nerf elite combat strength, contradicting the design.)

### UI count displays (weighted vs raw)

> **HISTORICAL: do not act on this table.** Every "Fixed" row below was deleted by the 2026-07-11 rework
> and the table was never updated, so for two months it claimed surfaces were weighted that were reading
> raw. The current surface list is in "Usage frame (2026-09-06) → The five display surfaces". Kept only
> because the "Deferred" rows record decisions (garrison counts, map-nameplate hover) that still stand.

Surfaces that read the raw `MemberRoster.TotalManCount` show the *unweighted* headcount. Newly corrected
to the weighted total:

| Surface | Method | Status |
|---------|--------|--------|
| Clan-screen party list ("X/limit" + "Party Size:" subtitle) | `ClanPartyItemVM.UpdateProperties` | **Fixed** (postfix, via `TroopWeightDisplayHook`) |
| Main-party health tooltip — "Land Troop Capacity" row | `CampaignUIHelper.GetMainPartyHealthTooltip` (raw at `:1083`) | **Fixed** (extended `RewriteHealthTooltip`; the red over-capacity tint still follows vanilla's raw compare — cosmetic) |
| Map party-nameplate hover tooltip ("Troops (N)" + formation breakdown) | data-bound map widget — exact builder not located in the decompile | **Deferred** — needs in-game tracing before a safe patch |
| Town garrison tooltip | `CampaignUIHelper.GetTownGarrisonTooltip` (`:561`) | **Deferred** — weighting a garrison count is debatable (garrisons aren't party-size-budgeted) |
| Map info bar troop count | `MapInfoVM` | **Deferred** — low impact (player's own count) |

Already weight-aware (no work): anything reading `NumberOfAllMembers` directly, and the 6 prior patches
(recruitment screen, party-transfer label, the 3 health-tooltip battle-ready/wounded surfaces, map
nameplate *number* via `PartyBaseHelper.GetPartySizeText`). `ArmyManagementItemVM.Strength` is a power
figure, not a count — out of scope.

## Count-Display Investigation + Planned Rework (2026-07-11)

Player reports of "incorrect troop count" split into **two distinct symptoms**, both traced this session.
The umbrella conclusion: the weighting makes displayed party-size numbers disagree with the real body
count, and that (not any single bug) is what confuses players. Issue investigation lives here so a future
session doesn't re-derive it.

### Symptom A — campaign-map nameplate "200 then 20 then back" (NOT the weighting)
The always-visible number over a party icon reads RAW `NumberOfHealthyMembers` via
`SandBoxUIHelper.GetPartyHealthyCount` (`SandBox.ViewModelCollection.dll`) — a value TroopWeight never
patches (`PartyNameplateVM.RefreshDynamicProperties` → `Count`). So the map flicker is **not** the
weighting. A temporary `[CountFlicker]` diagnostic (`SandBoxUIHelper_GetPartyHealthyCount_Patch`,
`Patch17_TroopWeight` category — logs a classified line on any large-ratio swing) captured **38 events**
in one session and proved the mechanism is the vanilla **army-sum**: `GetPartyHealthyCount` sums an army
*leader's* attached parties, so a leader's nameplate shows the whole-army healthy total (e.g. Dûrzan
`swing=52->890`, where `armyTotalHealthy = 52 solo + 838 attached`) and its solo count otherwise —
swinging as army membership/leadership churns. Overwhelmingly lords (37/38 events), essentially not
bandits (1 tiny event). Every event had `NumberOfAllMembers == fresh` (no cache defect) and **zero**
desertion events fired — desertion (`AlignmentDesertion` + `SpecialResources`) is remove-only + daily,
so it cannot produce a back-and-forth swing.

### Symptom B — "party screen shows 325 / capacity 407, but only 159 fight" (IS the weighting, working as designed)
Map + battle show the RAW body count (159); the party screen (weighted `NumberOfAllMembers`) and the
"Land Troop Capacity" bar (weighted healthy+wounded) show the ~2× WEIGHTED slot cost. This is the
feature doing exactly what it's built to do (heavy troops cost more party-size budget) — but the mismatch
reads as "the game can't count." Whether 325 is correct weighting (elite-heavy party) vs an
over-weight bug is confirmable per-party via the existing `[TroopCountDiag]` dump (per-slot weights,
logged on party-screen open).

### IMPLEMENTED 2026-07-11 — option 2: weighting moved from the count onto the size limit
Every surface now shows the real (raw) count while the "heavy troops cost more" cap is preserved. Because
the party screen and the engine's recruit gate read the *same* `NumberOfAllMembers` getter, you can't make
one raw and the other weighted by patching the getter — so the weighting was **relocated off the count**:

1. **Unpatched** `PartyBase.NumberOfAllMembers` / `NumberOfRegularMembers` (patches + hooks + the
   `WeightedCountCache` deleted) → every count (party screen, nameplate, capacity, tooltips, menus, battle)
   now reads RAW and they all agree.
2. **Removed** the 5 `TroopWeightDisplayHook` surfaces + the `[CountFlicker]` diagnostic (~26 files total).
   The phantom-wounded fix those hooks provided is now moot — nothing is weighted in display, so no surplus
   can render as fake wounds.
3. **`TaomPartySizeModel.GetPartyMemberSizeLimit`** now calls `ITroopWeightService.ApplyPartySizeWeightPenalty`,
   which subtracts the weight surplus (`ceil(weighted) − raw`) from the limit — clamped so it never drops
   below 1 (pure, unit-tested `TroopWeightService.ComputeSizePenalty`). Boundary math:
   `weighted = baseLimit` ⟺ `raw = baseLimit − (weighted − raw)`; enforcement path
   `MobileParty.PartySizeRatio = NumberOfAllMembers / PartySizeLimit` (`MobileParty.cs:1176`) +
   `PartyBase.PartySizeLimit` (`PartyBase.cs:343-351`).
4. **Shed-on-upgrade** adapted to the deflated frame: over-cap when `raw > PartySizeLimit`; recovers the
   pre-deflation base (`deflated + surplus`) so `PlanShed` (unchanged) still trims in the weighted frame.

**Visible consequence (by design):** the party-size **limit** now shrinks as heavy troops are added
(`150 / 240` instead of `150 / 300`) — the honest way to show the weight cost without an invisible recruit
wall. The recruit *cap* is preserved exactly; only the intermediate fill-ratio shifts slightly.

**Blast-radius handling** — unpatching a global getter changed every consumer of the weighted count:
- `SpecialResources` battle-reward scaling (`SpecialResourcesBehavior:253`) read the weighted enemy count;
  **preserved** by switching it to an explicit `CalculateWeightedMemberCount` call (same rewards).
- `SettlementFood`'s garrison food-leak correction (`TownFoodSnapshot`) computed `weighted − raw`; now `= 0`
  because the getter is raw, and vanilla food math is correct at source — **net food unchanged**, the
  correction self-neutralizes (left in place; its rationale is now handled upstream).
- Incidental side-effects the old global weighting had on OTHER engine consumers (party speed, etc.) are
  intentionally gone — the feature now affects only the size cap, its stated purpose.

Symptom A (army-sum nameplate) is separate and left as vanilla behavior — a later decision (show solo count
on nameplates, or calm army churn) if players still complain now that the party-UI counts are honest.

## Usage frame (2026-09-06): the tax is shown as capacity USED, not as a smaller party

### The complaint

Players reported that **adding troops shrinks the party size limit**. They were reading the feature
correctly. A 10-body party (a lord plus nine weight-2.0 Nöldorin Lancers) rendered `Troops (10 / 11)`,
and hovering the header produced `Base size +20 / Heavy troops −9 / Total +11`, TAOM's own
`{=taom_troop_weight_size}` line, subtracted by `SubtractResultFramePenalty`.

The 2026-07-11 rework put the tax on the denominator because that was the only place left after the
count-getter patches came out. It is arithmetically right and reads exactly backwards: the design
intent is "an elite troop costs more party space", and what the screen showed was "recruiting elites
takes party space away from you."

### What changed: presentation only

Enforcement is **byte-for-byte unchanged**. `PartyBase.PartySizeLimit` still resolves through
`GetPartyMemberSizeLimit(party)` with `includeDescriptions: false`, still deflates by the weight
surplus, still clamps at ≥ 1. What moved is which side of the fraction the cost appears on:

| | Numerator | Denominator |
|---|---|---|
| 2026-07-11 frame | raw count (10) | deflated limit (11) |
| **2026-09-06 frame** | **weighted cost (19)** | **true base (20)** |

For a party that pays the penalty the two are the same cap, which is the whole reason this is safe to
do as a display change. A garrison or a patrol pays none (`TroopWeightPenaltyScope`, 2026-10-16), so
every capacity display leaves its vanilla raw frame alone:

```
raw > deflated  ⟺  raw > base − surplus  ⟺  raw + surplus > base  ⟺  weighted > base
```

So every vanilla over-capacity warning, `PartyVM.IsMainTroopsLimitWarningEnabled`
(`RightPartyMembersSizeLimit < MemberRosters[1].TotalManCount`), the red tint on the Land Troop
Capacity row, `RecruitmentVM.IsPartyCapacityWarningEnabled`: flips at exactly the same moment it did
before and needed no rewriting. The identity holds against the live deflated limit; the party screen
freezes that limit at open, so since #1430 the main side's flag is restated in the weighted frame there
(see "Party screen transfers"). The recruit cap, the shed planner's budget, AI behaviour and save
compatibility are all untouched.

### The tooltip

`ApplyPartySizeWeightPenalty` now takes `includeDescriptions` and returns early when it is `true`, so
the breakdown reads `Base size +20 / Total +20` with no negative line. **Verified against v1.4.8, not
assumed:** `GetPartyMemberSizeLimit` has exactly two call sites in `TaleWorlds.CampaignSystem`:
`PartyBase.PartySizeLimit` (`false`, the only gameplay consumer) and `PartyBase.PartySizeLimitExplainer`
(`true`). The explainer has exactly two consumers, both tooltips:
`CampaignUIHelper.GetPartyTroopSizeLimitTooltip` and `RecruitmentVM`'s `PartyCapacityHint`. No mod DLL
in the install references it either. If a future engine version routes a gameplay decision through the
explainer, this gate silently stops taxing that decision: re-run that grep on any engine bump.

**v1.5.7 (2026-11-10, #1112):** the re-grep finds a third engine caller, outside
`TaleWorlds.CampaignSystem`. `CampaignUIHelper.GetMainPartyHealthTooltip`
(`TaleWorlds.CampaignSystem.ViewModelCollection`) calls the model with `isCurrentlyAtSea: false` and
no descriptions for its Land Troop Capacity row. It is a tooltip, not a gameplay decision, but it
runs the enforcement path, so each hover over the map bar's troop item writes the main party's base
snapshot (`_lastBaseLimit`). While the engine's cached limit is current, the value written is the
same. While that cache is stale (a Steward level or a clan tier change with no roster change), the
display surfaces below show the fresh base beside vanilla's cached limit until the next roster
change. Display only: the shed skips the main party.

### The five display surfaces

All are postfixes in `Patch17_TroopWeight` delegating to the single `TroopWeightDisplayHook`
(one `Reuse.Singleton` registered via `RegisterMany`, so all five share the service's per-party caches).
Each computes **used** = `ceil(CalculateWeightedMemberCount)` and **limit** = `GetTrueBaseSizeLimit`,
via the pure `TroopWeightDisplay.DisplayUsed` / `DisplayLimit`, both of which fall back rather than
invent, so a failed roster walk (which returns `0f`) renders the raw count, never `0 / 20`.

| Surface | Target (v1.4.8-verified) | Note |
|---|---|---|
| Party-screen `Troops (N / M)` header | `PartyVM.RefreshPartyInformation` | **Not** `PopulatePartyListLabel`: see below |
| Party-screen size tooltip | *(none: the `includeDescriptions` gate handles it)* | No patch needed |
| Main-party HUD capacity row | `CampaignUIHelper.GetMainPartyHealthTooltip` | **Only** the `{=ZgYAGfbD}Land Troop Capacity` row |
| Clan-screen party row | `ClanPartyItemWithPartyVM.UpdateProperties` and `ClanPartyItemWithHeroVM.UpdateProperties` (the `ClanPartyItemVM` base went abstract at v1.5.0; one patch, two `TargetMethods`) | `PartySizeText` + the subtitle rebuilt from it |
| Recruitment-screen capacity | `RecruitmentVM.RefreshPartyProperties` | Weights the pending cart too |
| Per-row `×N` weight tag | `PartyCharacterVM.RefreshValues` | New string `{=taom_troop_weight_tag}` |

**Why the header patch moved.** The 2026-07-11 deletion set contained a `Prefix`-returning-`false` on
`PartyVM.PopulatePartyListLabel`. Reinstating it would have been wrong twice over: that builder is
`private static`, is handed no party, and produces the **prisoner** headers from the same code path, so
it would have weighted `Prisoners (0 / 15)` as well. Its caller `RefreshPartyInformation` has
`__instance`, which reaches both owner parties and only the two troop labels, and a postfix there
suppresses nothing, which also retires the audit-debt flag on that prefix
(`docs/audits/cluster-harmony-patches.md:49`). The header sums the **screen's** VM list rather than the
live roster so it tracks pending transfers mid-drag, and bails to vanilla when the screen's limit is not
the party's own (quest screens pass a custom one).

**Why the `×N` tag exists.** A header reading `19 / 20` above ten visible bodies is a miscount to anyone
who has not read this document. The tag is the thing that makes the arithmetic legible, and without it
this change would just relocate the 2026-07-11 confusion rather than end it.

**The tag shares `PartyCharacterVM.RefreshValues` with CompanionTactics.** `Patch35_CompanionTactics`
(`RoleTooltipDecorator`) prepends a `[ROLE] ` prefix to `PartyCharacterVM.Name`; this feature appends
`×N` to the same property from a different category. They compose **order-independently** because one
prepends and the other appends, and vanilla reassigns `Name` from the character at the top of every
`RefreshValues`, so neither can double-apply. They also do not meet in practice: the decorator only
touches heroes, and heroes are unlisted in `troop_weights.xml` so they weigh 1.0 and take no tag. Anyone
adding a third mutator of this property must re-derive that: the decorator strips only a *leading*
`[...]` prefix, so it would compound rather than replace.

### What deliberately still reads RAW

Everything that is a **headcount** rather than a **capacity**: the map nameplate, the "X vs Y" encounter
menu (`GameMenuPartyItemVM.RefreshCounts`), battle, `MapInfoVM`, the town garrison tooltip, and, most
importantly: the `Battle Ready Troops` / `Wounded Troops` rows that sit directly above the capacity row
in the same tooltip. Weighting those is what manufactured the phantom-wounded bug
([RCA 2026-06-07](../reviews/rca-troopweight-phantom-wounded-2026-06-07.md)); `DisplayHook_DoesNotRewriteHeadcountRows`
pins that they are not touched.

### There is no any-party capacity rewrite (and the first cut wrongly claimed one)

`CampaignUIHelper.GetPartyHealthTooltip(PartyBase)` was patched alongside its main-party sibling until a
v1.4.8 decompile showed it **never emits a `Land Troop Capacity` row at all**: that row exists only in the
parameterless `GetMainPartyHealthTooltip()`, and that it has no caller in any shipped client assembly. The
patch was looping for a label that could not be there. It was deleted. Enemy and ally party health tooltips
therefore show vanilla numbers, which is correct: they are headcounts, not capacity.

The trap worth remembering: that patch target was recovered from the 2026-07-11 deletion set, where it had
rewritten the *Battle Ready / Wounded* rows, which that method does emit. Recovering a target proves the
method exists, not that it produces what the new hook consumes.

### The label and vanilla's warning tint must share a verdict

Vanilla drives its red over-capacity tint from `RightPartyMembersSizeLimit < MemberRosters[1].TotalManCount`
,  a live numerator over a denominator frozen at screen-open (`PartyScreenLogic.cs:491` assigns it exactly
once). Vanilla's label used that same frozen denominator, so the two could never disagree. Giving the label
the true base decoupled them, and on a party whose penalty had been clamped (deflated floored at 1 against a
true base of 100) dragging the heavy troops off rendered a comfortable `30 / 100` beside a still-red
warning.

`BuildLabel` now returns an `IsOverCapacity` verdict with the label, and the caller **clears a stale tint:
downgrade only.** It never raises a warning vanilla did not, so no mode gate can be bypassed and no spurious
warning fabricated. (Superseded on the main side by #1430: the header stays weighted for the whole screen,
so the main side's tint is now set both ways under vanilla's own mode gate. See "Party screen transfers".) Found by the data-flow agent in `/deep-review`; RCA
[`rca-troopweight-usage-frame-2026-09-06.md`](../reviews/rca-troopweight-usage-frame-2026-09-06.md).

### This is not purely cosmetic

Two vanilla confirmation prompts read properties this feature rewrites: `RecruitmentVM.ExecuteDone` gates
its "Over Limit" inquiry on `CurrentPartySize <= PartyCapacity`, and the party screen's done-path reads the
troop-limit warning flags. Those prompts now fire in the weighted frame, which is intended: a warning
should key off the cap the player is looking at, and the booleans match vanilla's for every weight the mod
ships, because `raw > deflated ⟺ weighted > base`. `WeightedFrameIdentityTests` reads the real
`troop_weights.xml` and sweeps that identity so a new weight tier or a change to `ComputeSizePenalty`'s
clamp cannot silently move a confirmation threshold. Its one documented boundary is a single-body party
whose lone troop outweighs its entire base limit, which needs a base limit below the heaviest shipped
weight, unreachable while `DefaultPartySizeLimitModel`'s leaderless floor is 20 bodies.

### Known edges

- **Degenerate wounded counts diverge from vanilla, deliberately.** When `WoundedCount > Number`, vanilla's
  `Sum` yields 0 for both healthy and wounded and the troop vanishes from the header; `BuildLabel` clamps
  and reports the entry as fully wounded. The input violates a roster invariant; the defensive clamp is the
  better behavior. Recorded so it is a known divergence rather than a surprise.
- **A never-queried party renders the vanilla fraction for one frame.** `_lastBaseLimit` is a
  `ConditionalWeakTable`, so a `PartyBase` nothing has ever read `PartySizeLimit` on has no cached true
  base and `GetTrueBaseSizeLimit` falls back to the deflated limit. Self-healing, and `DisplayLimit`'s
  fallback is one-way so it can never invent a larger limit.
- **The MCM toggle did not really turn the feature off (fixed 2026-09-06, player-reported).** The gates
  always worked: every one reads `TaomSettings.Instance` live, so flipping the switch stopped the penalty
  and all six display patches at once. The engine did not follow. `PartyBase.PartySizeLimit` caches the
  already-deflated number keyed on `MemberRoster.VersionNo` (`PartyBase.cs:343-355`), and changing a
  setting does not bump that counter, so the counts reverted to vanilla while the enforced cap stayed
  reduced. That reads as "the option does nothing", and it is the sharper form of the re-render note
  below, which understated it as cosmetic. `AiPartySizeSettingsWatcher` already flushes precisely this,
  sweeping `MobileParty.All` with `MemberRoster.UpdateVersion()`; it is wired unconditionally and fires
  on any `SaveTriggered`, so it covers this toggle too. It never ran, because `EnableTroopWeight` was one
  of the settings that omitted `RequireRestart = false`, and with MCM's default of `true` the only path
  reaching `SaveSettings` also quits the game. One-line fix; the flag is now set.
- **Toggling `EnableTroopWeight` off mid-session does not force a re-render.** An already-open screen can
  keep a rewritten label or a `×N` suffix until its next natural refresh. Self-healing on any interaction.
- **The boundary is off by one, and always was.** At `10 / 11` the game offers one free slot; adding a
  weight-2 troop lands at `11 / 10`, which the new frame renders `21 / 20`. Same imprecision, more
  visible. It is inherent to enforcing a weighted cap in the raw frame, not a regression.
- **`GetTrueBaseSizeLimit` falls back to the deflated limit** when it has no cached base for a party.
  Reading `PartySizeLimit` inside it forces a recompute, so the window is narrow, but a surface that
  renders before the model has run for that party shows the deflated limit for one frame.
  `DisplayLimit` deliberately never amplifies that fallback.

### The elite tax is one of six contributors to the same `ExplainedNumber`

`TaomPartySizeModel.GetPartyMemberSizeLimit`
([`Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs:45-95`](../../Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs))
layers six TAOM modifiers onto the single `ExplainedNumber` vanilla hands back, in this order:

| # | Call | How it lands |
|---|------|--------------|
| 1 | `ICulturalFeatsService.ApplyPartySizeFeats` (culture party-size feat) | `AddFactor`, a percentage |
| 2 | `IAiPartySizeService.ApplyAiLordScaling` | multiplier then flat bonus |
| 3 | `IAiPartySizeService.ApplyCaravanScaling` | result-frame flat bonus for caravans |
| 4 | `ICareerPassiveService.ApplyFlat(party.LeaderHero…, PassiveEffectType.PartySize)` (career passive) | result-frame add authored as a body count, after the last `AddFactor` (#768) |
| 5 | `AiPartySizeService.AddResultFrameBonus` with the Eye of Sauron host bonus | result-frame add for the hunter's host |
| 6 | `ITroopWeightService.ApplyPartySizeWeightPenalty` (this feature) | result-frame subtraction of the weight surplus |

So the elite tax **competes** with a culture bonus on the same number, and the two can cancel. On a
Mordor, Dol Guldur or Gundabad party the weight-2.0 uruks, wargs and black guards can make (Isengard's troops count as one man up to level 31 since 2026-11-23)
the surplus subtract more than a small percentage bonus adds. Those cultures' party-size feats carried
a 20% floor for that reason until 2026-10-18 (#818), when a balance pass capped them at 10% (orc realms
+5%) and accepted that the tax can cancel the bonus. Rationale and the excluded cultures:
[cultural-feats.md](./cultural-feats.md) "Evil-culture party-size cap". For how this limit relates to the roster a party is handed at spawn (a separate model that the
limit does not cap), see [party-template-sizing.md](../reference/party-template-sizing.md).

Two things about that interaction read backwards if you assume weight tracks alignment. Both counted
against `troop_weights.xml` and the `troops/troops_*.xml` rosters on 2026-08-14:

- **A weighted troop is not an evil-culture marker.** Rivendell has 22 of its 30 troop ids weighted
  (Lindon's clone of that tree the same 22 of 30 since #749) and Mirkwood 13 of 19, against Dol
  Guldur 16 of 50, Isengard 8 of 52, Mordor 6 of 49 and Gundabad 3 of 30 (Erebor carries 16 of 60). The evil trees are mostly weight-1.0, so the surplus that eats
  their feat comes from a minority of the roster.
- **Three of the seven cultures the floor test pins take no tax at all.** Goblin, Blue Craig and Misty
  Mountain Orcs have zero entries in `troop_weights.xml`, so for them the floor raises a bonus that
  nothing is subtracting from.

Ordering matters only for contributor 3. `ExplainedNumber` sums factors and applies them to
`BaseNumber`, so an `Add` lands in the base frame whenever it runs; the weight penalty is a
result-frame body count, so `SubtractResultFramePenalty` divides `1 + SumOfFactors` back out
(`Main/Features/TroopWeight/TroopWeightService.cs`) and must run after the feats so it reads
the boosted `ResultNumber` as its base. The division is exact in algebra and not in float: the
engine reads `(int)ResultNumber`, and `(B - p/s) * s` lands a hair under `B*s - p`, so Gondor's
0.025 feat turned an intended 70 into 69.99999 (read 69) and the floor of 1 into 0.99999 (read 0).
Since 2026-09-13 (Codex review 105) the method probes the subtraction on a copy of the struct and
lifts it by 0.001 in the result frame when the truncated result would fall below the integer
`ComputeSizePenalty` was given; a legitimately fractional base keeps its fraction.

Contributor 2 is the easiest of the three to miss. The cultural-feats floor section names only 1 and
3, so a reader arriving from there sees two of the three. The two pages that carry all three are
[party-template-sizing.md](../reference/party-template-sizing.md) and the `TaomPartySizeModel` row in
[gamemodel-registry.md](../reference/gamemodel-registry.md).

**Open question, deliberately unanswered.** The Overview above frames this feature as a composition
incentive. A culture whose roster is heavy end to end has no composition to choose, so for it the tax
degenerates into a flat cap cut: an all-weight-2.0 roster settles at `raw = baseLimit / 2` by the
boundary math in point 3 above, and since #585 an all-level-41+ roster at `raw = baseLimit / 3`. On
the counts above that lands on Rivendell and Mirkwood, and neither culture appears in
`ApplyPartySizeFeats`, so nothing offsets it. The Overview also names that exact
case ("100+ Rivendell blademasters") as the thing to prevent, so the flat cut may be the intent rather
than a gap. Lindon, a clone of the Rivendell tree, has carried the same weights since #749 and is in
the same position. Nobody has written down which. The evil party-size cap of 2026-10-18 (#818) answers
the opposing-bonus question for Mordor, Isengard, Dol Guldur and Gundabad by accepting it; it does not
answer this one.

## Main-roster loss diagnostic (TEMPORARY, 2026-10-17)

A player lost about 60 non-hero troops from the main party right after buying Elite Emissary troops, and no TAOM path found removes a whole roster at once. Until it is root-caused, two observe-only prefixes (`Patch_MainRosterLossDiag`, on `TroopRoster.AddToCountsAtIndex` and `TroopRoster.SetElementNumber`) write one DEBUG line per removal of non-hero troops from the main party roster to `Logs/taom_debug_<timestamp>.log`: `[RosterLoss] tick=N -K troop (row A -> B, regulars X -> Y) via <caller chain>`. `tick=` is `Campaign.CurrentTickCount`, so within one load, lines with the same value belong to one map frame, one party-screen session or one mission (the counter is not saved and restarts at 0 on every load). There is no toggle and no MCM switch, and nothing changes a roster. The read guide, the thread and PatchShield notes and the removal checklist are in [the registry entry](../reference/harmony-patch-registry.md#patch_mainrosterlossdiag).

## Configuration

### Config File: `Main/_Module/ModuleData/TroopWeights/troop_weights.xml`

Simple XML format with one element per weighted troop. Any troop not listed defaults to weight 1.0.

```xml
<TroopWeights>
    <TroopWeight id="cave_troll" weight="4.0" />
    <TroopWeight id="imladris_blademaster" weight="2.0" />
</TroopWeights>
```

| Attribute | Type | Description |
|-----------|------|-------------|
| `id` | string | NPCCharacter StringId (case-insensitive) |
| `weight` | float | Party capacity multiplier (must be > 0) |

### Current Weight Tiers

> **Note (2026-05-14):** `cave_troll`'s weight-4.0 row sits inside a comment block in `troop_weights.xml` (WIP: see CHANGELOG "Phase 9c: Disable troll content in-place"), so it is NOT one of the live rows counted below. Re-enable by uncommenting.

**214 live rows** (re-measured 2026-11-24, with the two Ironpass chariot troops at 3.0; `ironpass_ram_chariot` (level 36) got its own row on 2026-11-30 at 2.0 and `rhun_khamul_black_chariot` (level 46) one at 3.0, and a re-count of the file that day, comments left out, gave 217 rows: 126 at 2.0, 82 at 3.0, 7 at 4.0, one at 12.0 and one at 20.0, so the table below is the 2026-11-24 measure plus those two rows; 212 on 2026-11-23, after the Isengard numbers pass removed 12 rows; the 133 the older tables carried had already drifted to 160 on trunk), measured rather than estimated:

| Weight | Count | Troop ids |
|--------|-------|-----------|
| 20.0 | 1 | `harad_mumakil_rider` |
| 12.0 | 1 | `harad_elephant_rider` |
| 4.0 | 7 | `hill_troll`, `gundabad_mountain_troll`, `taom_spider_creature`, `taom_spider_rider_brown`, `taom_spider_rider_pale` (the three Spider Rider rungs, #616), `goblin_spider_rider`, `goblin_spider_lord` (`cave_troll` would be one more, but is commented out) |
| 3.0 | 82 | Every other listed troop at level 41 or above (the two Ironpass chariot troops, `ironpass_war_chariot` and `ironpass_steel_chariot`, and Khamûl's Black Chariot, `rhun_khamul_black_chariot`, among them): the Rivendell and Lindon Gondolin lines (5 each) and Mirkwood palace guard + Thingol's heir (2) at level 51, and at level 41 to 46 the Imladris, Lindon and Mirkwood elites, the Erebor/Iron Hills royal wardens and nobles' tips, `ironpass_ram_marshal`, Khamûl's shadow and veiled lines, the Black Númenórean knight/warden/marksman and temple tips, `orthanc_bodyguard`, `battlemaster_of_the_first_age` |
| 2.0 | 126 | Every other listed troop below level 41: the lower Imladris/Lindon/Mirkwood elves, warg riders (every culture but Isengard), the Black Númenórean initiate to veteran rungs, Dol Guldur uruk black guard, Mordor elite captains, the Orthanc warden and Nazg-hai (level 36), the lower Erebor/Iron Hills nobles, Ironpass ram cavalry rungs (the Ram Chariot, `ironpass_ram_chariot`, included), Gundabad elites, `gondor_pg_vet_cavalry`, the Hired copies of 2.0 troops, the level 31 Dual Wield troops but Isengard's, and every level 31 to 36 troop of the evil and dwarf cultures (the 2026-11-15 sweep), except Isengard at level 31. Isengard counts as one man per troop up to level 31 since 2026-11-23 ([faction-balance.md](faction-balance.md) "Isengard's numbers") |
| 1.0 | default | Every unlisted troop, stated in the file's own header comment, and there is no other default anywhere |

**The level rule (#585, 2026-09-13).** A listed troop at level 41 or above pays 3.0 and a listed troop
below that pays 2.0; the two mount packages price the creature plus its crew and sit outside it. The
file is a flat per-id lookup and no code reads a troop's level, so the rule holds only as long as the
rows do: `TroopWeightLevelBandTests` pins it from both sides of the boundary and fails on a weighted
id that resolves to no troop. Before #585 the 3.0 band was the ten level-46/51 capstones and the file
argued that mounted branches never escalate with tier; both are gone.

**The clone rule (#749, 2026-10-06).** The level rule sees only troops that have a row, so a cloned
tree that ships with no rows passes it: Lindon did from 2026-08-11 until #749. Every `lindon_X` troop
now weighs the same as its Rivendell twin (`rivendell_X` where that troop exists, else `X`), and
`TroopWeightLevelBandTests.EveryLindonTroop_WeighsTheSameAsItsRivendellTwin` fails on a Lindon troop
that differs from its twin or has none.

**The coverage gaps (2026-11-15).** The rule sees only troops that have a row, so a troop nobody listed weighs 1.0 and
nothing complains. A player report (Imladris Bowman 2 slots, Imladris Infantry 1, Blade-Dancer and Blade-Maiden none)
found three kinds. The level 26 Imladris and Mithlond Infantry now match their Bowman. The Hired copies weigh like
their original. The Dual Wield troops (module `DualWield`, its TAOM troop set, defined outside this repo, rows kept here because the
service reads only this file) follow the level rule and never sit below the troop they upgrade from. The evil and dwarf
trees' level 31 to 36 troops now pay 2.0. `TroopWeightCoverageTests` pins all of it and fails on any upgrade that lowers
the weight. Left open: Gondor, Rohan, Rhun, Harad and Dunland carry no weights even at level 41+ (design call; the one exception
is Khamûl's Black Chariot at 3.0, 2026-11-30), and the
Rivendell block comment says "level 21 to 36 (2.0)" while the Lothlorien one says "listed from level 31".

<!-- measured: python -c "import xml.etree.ElementTree as ET,collections;r=ET.parse('Main/_Module/ModuleData/TroopWeights/troop_weights.xml').getroot();d=collections.defaultdict(list);[d[x.get('weight')].append(x.get('id')) for x in r.findall('.//TroopWeight')];print({k:len(v) for k,v in d.items()})" 2026-10-06 -->
| 1.0 | default | All standard human/orc/goblin infantry, archers, militia, cavalry |

### MCM Setting

`TaomSettings.EnableTroopWeight` (default: `true`) is the default a new campaign gets on the Advanced Start Options screen. A campaign that pinned its own choice follows that instead: campaign, then MCM, then on. The hooks check `ITroopWeightService.IsEnabled` before their try block (a source-order test pins it), and the party-size patches read the same answer. See [campaign-start-options.md](campaign-start-options.md).

## Party screen transfers (2026-11-17, #1430)

Two party screen defects from Silas He's fix package (v1.5.6), checked again on v1.5.7.

**The header fell back to the headcount frame after the first heavy troop.** The header guard compared
the screen's limit with `party.PartySizeLimit`. `PartyScreenLogic.Initialize` copies each limit once
(v1.5.7 :491, :494), but the normal screen edits the live `MainParty.MemberRoster`
(`PartyScreenHelper.OpenPartyScreen` :53; `CreateBasicInitDataWithMainParty` :81 does the same for the loot,
manage and donate screens), so the party's weight-deflated limit moves with each heavy
troop moved and the comparison fails. A postfix on `Initialize` now records, per side, whether the
copied limit is its owner's own (`PartyScreenOwnLimits`, a `ConditionalWeakTable` keyed by the screen
logic). The header reads that record; the live comparison stays only as the fallback for a screen with
no record. Because the header now stays weighted while heavy troops are dragged in, the main side also
raises vanilla's red tint (and so the Over Limit prompt at Done) when the weighted count passes the true
base, under vanilla's own mode gate for that flag (`PartyVM` :3069). The other side's gate reads a private
mode, so that side only clears a stale tint.

**Transfer All overfilled the weighted cap.** `PartyScreenLogic.TransferAllTroops` (v1.5.7 :997-1045)
budgets a headcount against the frozen limit. A transpiler inserts `num = Budget(num, this, command)`
before vanilla's `num <= 0` test and moves that test's labels to the inserted load, so every branch that
computed `num` passes through it. For members moved into a side that pays the size penalty and shows
its own limit, `TroopWeightTransferHook` returns the free weighted slots (the true base less the target
roster's weighted count) filled row by row in vanilla's order (`TroopTransferPlanning.WeightedFillBudget`):
whole rows while they fit, the first row that does not fit clamped, then stop. With some room left but
the first eligible troop too heavy for it, the budget is 1, as vanilla's own clamp would move: 0 would make
vanilla move the whole roster (:1015-1018), which is right only when there is no room. Troop locks count only for
rows moved out of the right side, as in vanilla (:1019, :1027). Every other case, and any failure, keeps
vanilla's budget (one warning per process). Without its anchors the transpiler leaves the method vanilla
and logs one warning per process; `TransferAllPatchTests` runs the rewrite over the installed IL, so an engine bump
that moves the anchors fails there.

## Key Files

> Corrected 2026-09-06. This table described the pre-2026-07-11 architecture for two months after that
> rework deleted it. It listed a `WeightedCountCache`, "8 hook interfaces" and "8 Harmony patches" that
> no longer existed. The list below is the actual file set.

| File | Purpose |
|------|---------|
| `Main/Features/TroopWeight/ITroopWeightService.cs` | Service interface: `GetTroopWeight`, `CalculateWeightedMemberCount`, `ApplyPartySizeWeightPenalty`, `GetTrueBaseSizeLimit`, `PlanShed`, … |
| `Main/Features/TroopWeight/TroopWeightService.cs` | Weights dictionary (case-insensitive) + the limit-deflation math + the pure `PlanShed` planner |
| `Main/Features/TroopWeight/TroopWeightDisplay.cs` | **Pure** usage-frame arithmetic: `DisplayUsed`, `DisplayLimit`, `FormatWeightMultiplier` |
| `Main/Features/TroopWeight/TroopWeightPenaltyScope.cs` | `PaysSizePenalty`: garrisons and patrol parties pay no size penalty; read by the penalty and by every capacity display (2026-10-16) |
| `Main/Features/TroopWeight/TroopShedPlanning.cs` | Engine-free `WeightedTroopEntry` / `ShedInstruction` types for the pure shed planner |
| `Main/Features/TroopWeight/ITroopWeightXmlLoader.cs` + `TroopWeightXmlLoader.cs` | Loader interface + `IPathService` XML parser, graceful degradation on missing file |
| `Main/Features/TroopWeight/TroopWeightIoC.cs` | `RegisterTroopWeightFeature()` + `InitializeHooks()` (8 patch initialisations) |
| `Main/Features/TroopWeight/Cheats/TroopWeightCheats.cs` | `taom.print_party_size`, prints the enforced and displayed frames side by side |
| `Main/Features/TroopWeight/Hooks/PartyUpgraderUpgradeReadyTroops*` | Shed-on-upgrade: interface + boundary hook + postfix on `UpgradeReadyTroops` |
| `Main/Features/TroopWeight/Hooks/TroopWeightDisplayHook.cs` | The one hook implementation behind all five display surfaces |
| `Main/Features/TroopWeight/Hooks/IOn*.cs` | 7 hook interfaces: shed-on-upgrade + the 5 display surfaces + the party screen transfer (#1430) |
| `Main/Features/TroopWeight/Hooks/*_Patch.cs` | 8 Harmony patches, all `Patch17_TroopWeight`: `UpgradeReadyTroops` + `PartyVM.RefreshPartyInformation` + `CampaignUIHelper.GetMainPartyHealthTooltip` + `ClanPartyItemWithPartyVM` / `ClanPartyItemWithHeroVM` `.UpdateProperties` + `RecruitmentVM.RefreshPartyProperties` + `PartyCharacterVM.RefreshValues` + `PartyScreenLogic.Initialize` (postfix) + `PartyScreenLogic.TransferAllTroops` (transpiler) |
| `Main/Features/TroopWeight/Hooks/TroopWeightTransferHook.cs` | The party screen hook: records each side's own-limit verdict at screen open, and Transfer All's weighted member budget (#1430) |
| `Main/Features/TroopWeight/PartyScreenOwnLimits.cs` | Per-screen own-limit verdicts, a `ConditionalWeakTable` keyed by the `PartyScreenLogic` (#1430) |
| `Main/Features/TroopWeight/TroopTransferPlanning.cs` | **Pure** `WeightedFillBudget`: how many troops fit the free weighted slots, row by row (#1430) |
| `Main/Features/TroopWeight/Diagnostics/` | TEMPORARY diagnostics: the special-currency count diagnostic (separate investigation) and the main-roster loss diagnostic (`MainRosterLossDiagnostics` plus the two `TroopRoster_*_Patch` prefixes) |
| `Main/_Module/ModuleData/TroopWeights/troop_weights.xml` | Weight definitions, **212 live rows: 125 at 2.0, 79 at 3.0, six at 4.0, one at 12.0, one at 20.0.** A raw grep returns one more because a `cave_troll` row sits inside a comment block. Unlisted troops weigh 1.0 <!-- measured: python -c "import xml.etree.ElementTree as ET,collections;r=ET.parse('Main/_Module/ModuleData/TroopWeights/troop_weights.xml').getroot();w=[x.get('weight') for x in r.findall('.//TroopWeight')];print(len(w),sorted(collections.Counter(w).items()))" 2026-11-23 --> |
| `Main/_Module/ModuleData/taom_module_strings.xml` | `{=taom_troop_weight_size}` (enforcement label, no longer rendered) + `{=taom_troop_weight_tag}` (row `×N` tag) |
| `Main/Features/TaomSettings.cs` | MCM toggle (`EnableTroopWeight`), the new-campaign default; `TroopWeightSettingsProvider` puts the campaign's choice first |

## Dependencies

- `IPathService` (Core/Infrastructure) — Resolves `ModuleDataPath` for XML file location
- `IModLogger` (Core/Logging) — Error/warning logging
- `TaomSettings` (Features) — MCM toggle check in every patch

## Tests

> Corrected 2026-09-06, `TroopWeightHooksTests.cs` was deleted by the 2026-07-11 rework and is not the
> current set. All of `TAOM.Tests/Features/TroopWeight/`:

- `TroopWeightServiceTests.cs`, weight lookup (null/empty/known/unknown/case-insensitive/caching/clear) plus the `ComputeWeightedHealthyAndWounded` core and the `PlanShed` planner (never sheds heroes, cascades across tiers, lowest-tier-first)
- `TroopWeightXmlLoaderTests.cs`, valid XML, missing file, lazy load, duplicate ids, zero/negative/non-finite weights, missing attributes, case insensitivity, reload
- `SizePenaltyTests.cs`: the pure `ComputeSizePenalty` clamp and `SubtractResultFramePenalty`, including the NaN/`int.MinValue` degenerate-cast cases from the 2026-07-17 RCA
- `TroopWeightDisplayTests.cs`: the pure usage-frame arithmetic: weighted vs raw numerator, the one-way fallbacks (a collapsed weighted count and an uncached true base never make the numbers worse), and `FormatWeightMultiplier` (integer / fractional / ≤1 / non-finite)
- `DisplayFrameSourceTests.cs`, source assertions for what a unit test cannot reach through a sealed `PartyBase`: the model forwards `includeDescriptions` and stays branch-free, the service's early-out precedes both the true-base cache write and the penalty subtraction, and the display hook never touches the Battle Ready / Wounded rows
- `PartyUpgraderShedGuardTests.cs`: the shed hook's guard order (bails on leaderless and main parties before reading the roster)
- `TroopWeightCheatsFormatTests.cs`, `taom.print_party_size` rendering, including the enforced-vs-displayed frame pair
- `TroopCountDiagnosticsFormatterTests.cs`: the TEMPORARY special-currency diagnostic formatter
- `TroopTransferPlanningTests.cs`: the pure weighted fill: whole rows, the clamped row, ineligible rows skipped, float noise, bad weights, no room (0, which vanilla reads as "move everything", as it does for a full party) and some room with a too-heavy first troop (1)
- `PartyScreenOwnLimitsTests.cs`: the verdict per side, a second `Initialize` replaces it, two screens never share one, and an unrecorded screen has none
- `TransferAllPatchTests.cs`: the Transfer All rewrite on the installed v1.5.7 IL (one budget call, the moved labels, no anchors leaves the method unchanged, one warning across re-patches) and the header guard's and main-side tint's source
- `MainRosterLossDiagnosticsTests.cs`: the TEMPORARY main-roster loss line formatter, caller-chain filter and `SubModule.cs` wiring

## How to Add a New Weighted Troop

1. Open `Main/_Module/ModuleData/TroopWeights/troop_weights.xml`
2. Add a `<TroopWeight id="troop_string_id" weight="2.0" />` element
3. The `id` must match the NPCCharacter's `id` attribute in the troop XML files (case-insensitive)
4. No code changes needed — the loader picks up new entries on next game load

## How to Add a New Weight Tier

Weight values are continuous floats — any positive value works. Common tiers:
- `1.0`: standard (default for unlisted troops)
- `2.0`: elite below level 41 (occupies 2 party slots)
- `3.0`: elite at level 41 or above (occupies 3 party slots); this is a rule, not a taste, see "The level rule" above
- `4.0`: monster (occupies 4 party slots)

## Performance

- **Troop weight lookup:** `Dictionary<string, float>` eagerly populated at startup — O(1) per troop, no lazy caching or writes on hot path
- **Per-party caches:** two `ConditionalWeakTable<PartyBase, …>` on the service, `_healthCache` (weighted healthy/wounded, keyed on `MemberRoster.VersionNo`) and `_lastBaseLimit` (the pre-deflation true base). Reference-keyed, so no `GetHashCode()` collisions, and they GC-evict with the party so they cannot grow unbounded. `ConditionalWeakTable` is internally synchronised, which matters because these are read from UI refresh paths, not only the campaign tick.
- **Display cost:** the five display postfixes run on UI refresh (party-screen open / transfer, clan-screen open, recruitment refresh, tooltip hover), not per campaign tick, and each does one roster walk plus a `PartySizeLimit` read that the engine itself caches by roster version.
- **Nothing patches a count getter any more.** `PartyBase.NumberOfAllMembers` / `NumberOfRegularMembers` have been unpatched since 2026-07-11. Historical note for anyone tempted to reintroduce one: `TroopRoster.TotalManCount` / `TotalHealthyCount` fire for every roster in the game (prisoners, garrisons, temp rosters), and patching them caused IndexOutOfRange on partially-initialised rosters during load (2026-03-26, issue #45).

## Changelog

- 2026-11-17: party screen transfers (#1430, ported from Silas He's package): the header keeps the weighted frame after a heavy troop moves, and Transfer All fills the weighted cap instead of the headcount one. See "Party screen transfers".
- 2026-10-16: the weight penalty exempts garrisons and patrol parties (`TroopWeightPenaltyScope`), and the capacity displays leave their raw frame alone. Vanilla desertion trims a garrison to its `PartySizeLimit` by a quarter of the excess a day, so a weight-deflated limit made elite garrisons desert while lords refilled them; a deflated patrol limit slowed elite patrols (found through yotthani's campaign runs and the review; see "Scope: leader-run parties only" above).
- 2026-10-06: Lindon's 22 elite rows, each its Rivendell twin's weight (15 at 3.0, 7 at 2.0), plus the clone-parity test (#749). Lindon had no rows since it became its own culture in `cc1713eb3` (2026-08-11), so every Mithlond troop weighed 1.0.
- 2026-09-14: `ClanPartyItemVM.UpdateProperties` went abstract at v1.5.0; the target table and the patch list now name the two concrete overrides the patch targets through `TargetMethods` (a resolvable-but-bodiless target had passed the binding gate; the gate refuses those now).
- 2026-09-06, **Usage frame (display-only).** Players reported that recruiting heavy troops *shrinks* the party size limit: the 2026-07-11 deflation, read backwards. Enforcement is unchanged; the presentation moved to the other side of the fraction. `ApplyPartySizeWeightPenalty` now takes `includeDescriptions` and skips the display path, so the tooltip shows `Base size +20 / Total +20` with no `Heavy troops −9` line (safe: v1.4.8 grep proves `PartySizeLimitExplainer` has only tooltip consumers). Five new `Patch17_TroopWeight` postfixes behind one `TroopWeightDisplayHook` render `weighted-used / true-base` on the party-screen header, both health tooltips' `Land Troop Capacity` row, the clan-screen row and the recruitment screen, and tag heavy rows `×N` (new `{=taom_troop_weight_tag}`, 12 languages). Headcounts still read raw everywhere. Header patch targets `PartyVM.RefreshPartyInformation`, not the `private static PopulatePartyListLabel` the 2026-07-11 set had prefixed: that builder also produces the *prisoner* headers. New pure `TroopWeightDisplay` + `TroopWeightDisplayTests` / `DisplayFrameSourceTests`; `taom.print_party_size` now prints both frames. Also corrected this doc's Key Files / Tests / UI-displays / Performance sections, which had described the deleted pre-2026-07-11 architecture since that rework.
- 2026-07-11 — **Count → limit rework (raw counts everywhere).** Relocated the "elite tax" from weighting the member count to deflating the party-size limit: `TaomPartySizeModel` now subtracts `ceil(weighted)−raw` from the limit (`ApplyPartySizeWeightPenalty` / pure `ComputeSizePenalty`, clamped ≥1), and the two count-getter patches + 5 weighted-display hooks + `WeightedCountCache` + `[CountFlicker]` diagnostic were deleted (~26 files). Every troop count now reads raw (map/party-screen/battle agree); the displayed limit shrinks with heavy troops; the recruit cap is preserved exactly. Shed-on-upgrade adapted to the deflated frame. Ripples: `SpecialResources` reward scaling preserved via explicit weighted-count call; `SettlementFood` garrison correction self-neutralizes (net food unchanged). New string `{=taom_troop_weight_size}` (needs `/localize`).
- 2026-07-11 — Count-cache collision fix + flicker diagnostic (SUPERSEDED same day by the rework above, which deleted both). Had replaced the `GetHashCode()`-keyed `Dictionary` in the count-getter hooks with a reference-keyed `WeightedCountCache` (closing the cross-party contamination flagged in the 2026-06-07 RCA §2) and added the `[CountFlicker]` diagnostic that PROVED the campaign-map "200↔20" flicker is the vanilla army-sum (raw `NumberOfHealthyMembers`), NOT the weighting.
- 2026-06-16 — Shed-on-upgrade: `Patch17_TroopWeight` postfix on `UpgradeReadyTroops` makes AI lords respect the weight budget by trimming the cheapest bodies via the pure `ITroopWeightService.PlanShed` planner; also fixed unweighted UI counts (clan-screen party list + main-party "Land Troop Capacity" row).
- 2026-06-07 — Phantom-wounded display fix across four UI surfaces (main/any-party health tooltips, encounter menu item, party nameplate text), rewriting battle-ready/wounded from a weighted split so the surplus no longer shows as fake wounds.
- 2026-05-14 — Phase 9c: disabled the `cave_troll` weight-4.0 entry in-place (WIP troll content). Phase 9b: added `TroopWeightHooksTests.cs` (10 tests) for the four `IOn*` hook implementations.
- 2026-03-26 — Initial feature: data-driven `troop_weights.xml` (~80 troops), `Patch17_TroopWeight` PartyBase getter postfixes + 2 UI patches, `EnableTroopWeight` MCM toggle; PartyBase-only patching after TroopRoster-level patches caused IndexOutOfRange freezes.

## GitHub Issues

- **Feature:** #41 — [feat: Troop Weight System — Elite unit party capacity](https://github.com/haterade22/TAOM/issues/41) — Closed
- **Bug fix:** #45 — [fix: TroopWeight crashes and freezes from TroopRoster-level patches](https://github.com/haterade22/TAOM/issues/45) — Closed
- **Feature:** #282 — [feat: AI lords respect troop weight on auto-upgrade (shed-on-upgrade) + fix unweighted UI counts](https://github.com/haterade22/TAOM/issues/282) — Closed
- **Bug fix:** #1430: [Troop weight: party screen header and Transfer All from Silas's package](https://github.com/haterade22/TAOM/issues/1430)
- **Bug fix:** #749: [Lindon troops take one party slot and get no survival bonus](https://github.com/haterade22/TAOM/issues/749)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/auto-resolve-diagnostics.md](./auto-resolve-diagnostics.md)
- [docs/features/black-numenorean.md](./black-numenorean.md)
- [docs/features/coop-interop.md](./coop-interop.md)
- [docs/features/cultural-feats.md](./cultural-feats.md)
- [docs/features/troop-skill-balance.md](./troop-skill-balance.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/balance-levers.md](../modding/balance-levers.md)
- [docs/modding/configs-balance.md](../modding/configs-balance.md)
- [docs/reference/engine/settlement-economy-food-prosperity.md](../reference/engine/settlement-economy-food-prosperity.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reference/harmony-patch-registry.md](../reference/harmony-patch-registry.md)
- [docs/reference/party-template-sizing.md](../reference/party-template-sizing.md)

<!-- backlinks-end -->
