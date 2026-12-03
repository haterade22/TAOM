# Bandit Management

## Overview

Replaces vanilla's 5 bandit cultures (`forest_bandits`, `mountain_bandits`, `desert_bandits`, `steppe_bandits`, `sea_raiders`) with lore-appropriate LOTR factions and adds PlayerProgress-driven scaling for hideout density and bandit party size. All scaling is MCM-tunable; defaults give bandits roughly 1.0× vanilla strength in early game and up to 2.5× in endgame. Since #564 the hideout boss fight is NOT scaled: it is exactly the boss plus the MCM `Hideout Boss Bodyguards` count (default 4) on both the daytime assault and the night sneak-in (see "Hideout boss fight: boss + N" below).

## Why This Exists

1. Vanilla bandit culture names ("Forest Bandits", "Sea Raiders") are immersion-breaking in a Middle-earth total conversion. LOTR has natural raider-faction analogues — Dunlendings, Rhûn raiders, Haradrim raiders, Gundabad orcs, Corsairs of Umbar.
2. Vanilla bandit scaling caps at PlayerProgress×1.2 — late-game player parties of 200+ T6 troops trivialise the 25-30-troop bandit warbands that vanilla still spawns. The scaling curve is too flat for a total-conversion late game.
3. Vanilla hideout density is hard-coded (9 hideouts/faction max, 3 parties/hideout max). No way to add more without code patching.

## Architecture

Standard TAOM feature module pattern (ADR-002 thin entry, ADR-007 adapter, single-responsibility services). The runtime side has three pieces:

```
TaomBanditDensityModel : DefaultBanditDensityModel       ← GameModel override
    └── delegates 5 density/first-fight properties to IBanditScalingService
    └── NumberOfMaximumTroopCountForBossFightInHideout = IHideoutBossFightService.BossPhaseTroopCap

Patch39_BanditPartySize (Harmony Postfix)                ← scales party troop counts
    └── targets DefaultPartySizeLimitModel.FindAppropriateInitialRosterForMobileParty
    └── filters to party.IsBandit only

Patch86_HideoutBossFight (one category, two Prefixes)    ← boss fight = boss + N (#564)
    └── Patch86_HideoutAssaultBossFight replaces MapEventHelper.GetPriorityListForHideoutMission
    └── Patch86_HideoutAmbushBossFight trims HideoutAmbushMissionController.SpawnRemainingTroopsForBossFight
    └── both delegate to IHideoutBossFightService

IBanditScalingService                                    ← pure math, no TaleWorlds deps
    └── reads IBanditScalingSettingsProvider (MCM, compiled defaults as fallback)
    └── multiplier = 1 + curve * playerProgress    (vanilla floor enforced)
    └── all inputs NaN/Infinity-guarded via FiniteFloatValidator pattern

IHideoutBossFightService                                 ← pure math, no TaleWorlds deps
    └── BodyguardCount (MCM, live, clamped 0..10); BossPhaseTroopCap = 1 + BodyguardCount
    └── PlanAssault: which healthy troops fight in the camp, which stand with the boss
    └── PlanAmbush: which unspawned troops stand with the boss on the sneak-in
```

### Scaling formula

For each of `DensityCurve`, `PartySizeCurve`, `BossFightCurve` (the last one scales the first fight only since #564):

```
multiplier(playerProgress) = 1 + curve × clamp(playerProgress, 0, 1)
```

Defaults (`curve = 1.5`) give:

| PlayerProgress | Multiplier | Effect |
|---|---|---|
| 0.0 (new campaign) | 1.0× | Vanilla density + party sizes |
| 0.5 (mid-campaign) | 1.75× | Hideouts/parties up ~75%; bandit parties 75% larger toward MaxValue |
| 1.0 (endgame) | 2.5× | Up to 2.5× vanilla density + 2.5× troop counts (capped at template MaxValue and MCM caps) |

A negative or NaN curve floors the multiplier at 1.0 — bandits **cannot** become weaker than vanilla through this feature.

> **The ceiling this scales toward moved on 2026-09-06 (#543).** The raider and boss templates carried a flat `max_value="50"` from #315, so a four-stack raider template topped out at exactly 200 troops and `Patch39` drove most endgame parties there. The raider templates are now retuned to a troop-POWER budget (~78 power), which lands at 56-80 bodies for a warband depending on the culture's tier mix. Two consequences for this feature: **`Party Size Curve`'s useful range is now much shorter** (the roster clamps at `stack.MaxValue` around a quarter of the way through a campaign, after which raising the slider does nothing), and early-game parties are smaller and more varied (12-32 bodies, against 31-75 before). Retune raiders with `tools/rebalance_template_power.py`, never by hand; reasoning in [caravan-bandit-parity.md](caravan-bandit-parity.md). The boss templates left that tool's scope on 2026-09-11 (#564): they are hand-authored to one `1/1` boss plus soldier stacks summing to min 3 / max 4, pinned by `HideoutBossPartyTemplateTests`, and `Patch39` respects that max like any other.

### What gets scaled

| Surface | Vanilla | TAOM scaling target |
|---|---|---|
| Hideouts per bandit faction (max) | 9 max | Up to `BanditMaxHideoutsPerFaction` (default 100 → physical hideout count binds first) |
| **Initial hideouts per faction (new game)** | 7 | `BanditStartingHideoutsPerFaction` (default 7 since #559; 14 before; renamed in #1017 so the 7 reaches saved settings) |
| Bandit parties per hideout | 3 max | Up to `BanditPartiesPerHideoutCap` (default 6 since #559; the old default of 3 equalled vanilla and pinned it there; renamed in #1017 so the 6 reaches saved settings) |
| Min parties to infest a hideout | 2 | `MinPartiesToInfest` (constant 1: hideouts go active/visible sooner) |
| Troops in hideout first fight | `11 × (2 + PlayerProgress)` | × `BossFightCurve` |
| Troops in hideout boss fight | `1 + 5 × (1 + PlayerProgress)` (boss + 5..10) | **Not scaled.** Exactly `1 + Hideout Boss Bodyguards` (boss + 4 by default) on both routes, independent of the master toggle (#564, see below) |
| Bandit party troops on map | `min + (max-min) × (0.4 + 0.8 × PlayerProgress)` × random(0.2..0.8) | × `PartySizeCurve`, capped at stack `MaxValue` |

### Early-game density ("early burst then settle", 2026-05-29)

`NumberOfInitialHideoutsAtEachBanditFaction` (vanilla 7) is the actual early-game lever: `BanditSpawnCampaignBehavior.SpawnHideoutsAndBanditsPartiallyOnNewGame` fills this many hideouts per faction at new-game init, and each infested hideout drives the hourly roaming-bandit spawn (`SpawnBanditsAroundHideout` scales with infested-hideout count). Raising the *max* cap alone does **not** add early bandits: at `PlayerProgress = 0` the multiplier is `1.0`, so the max stays at vanilla 9. The override shipped this at 14 from 2026-05-29 to 2026-09-11. It is a per-faction TARGET bounded by each faction's physical hideout locations (`FillANewHideoutWithBandits` no-ops when none is left): three of TAOM's 9 bandit factions own only 10, so 14 filled at most 5 x 14 + 3 x 10 = 100 on a fresh map, against vanilla's 5 x 7 = 35 (five settlement-capable bandit factions; looters have no hideouts), and players reported a map swamped with bandits (#559). It is 7 now, vanilla per faction, 63 in total; the live map holds 182 locations (2026-10-29, with the Feral Orcs' 23 dens). The dynamics are unchanged: `AddNewHideouts` only grows a faction while its infested count is below the max, so initial > max means no growth until attrition drops the count under the max, then refills, and the max itself grows with `PlayerProgress` toward the 100 cap. Combined with `MinPartiesToInfest = 1`, hideouts become active/visible with a single party.

**This value is read once, at world-gen, and nothing culls a hideout above the max** (`BanditSpawnCampaignBehavior:283` only adds while below it). Lowering the slider changes nothing about a campaign already in progress. Switching scaling off restores vanilla's live calculations at once (`Hideout.IsInfested` is computed from the parties present against the model's minimum, so with vanilla's 2 back in force a one-party camp stops counting as infested) and stops scaling future spawns; it deletes no party and culls no hideout, so the ones the campaign started with thin only as they are cleared. That is what the #559 reporter saw: the setting had applied, and could not undo world-gen.

## Configuration

### MCM — Players Tune These

Settings live under **TAOM → World / Bandit Scaling** (`GroupOrder = 35`). MCM is the only surface; there is no config file.

| Setting | Range | Default | Effect |
|---|---|---|---|
| Enable Bandit Scaling | bool | true | Master toggle. Off = vanilla density + party sizes for NEW spawns; hideouts already on the map stay. |
| Density Curve | 0.0 – 5.0 | 1.5 | Multiplier on hideout count + parties/hideout at PlayerProgress=1.0 |
| Party Size Curve | 0.0 – 5.0 | 1.5 | Multiplier on bandit party troop counts at PlayerProgress=1.0 |
| Hideout First Fight Curve (`BanditBossFightCurve`; labelled "Boss Fight Curve" until #564) | 0.0-5.0 | 1.5 | Multiplier on the hideout FIRST-fight troop count only (the boss fight is fixed by the row below since #564). The property name is unchanged so a persisted `TAOM.json` value survives |
| Max Hideouts Per Faction Cap | 1 – 100 | 100 | Hard ceiling regardless of curve (physical hideout count binds first) |
| Max Parties Per Hideout Cap | 1-20 | 6 | Hard ceiling regardless of curve. Vanilla 3 is also the floor, so a cap of 3 or less pins the value at vanilla and the curve cannot move it (that was the default until #559). |
| Initial Hideouts Per Faction | 1-30 | 7 | Hideouts each faction starts with on a NEW campaign (vanilla 7, TAOM shipped 14 until #559). Read once at world-gen. |
| Hideout Boss Bodyguards | 0-10 | 4 | Soldiers standing with the boss in the final fight, both routes; 0 = the boss alone. Applies with the master toggle off. Vanilla fields 5 to 10. Read live, so it takes effect at the next hideout fight. |

**Every setting in the group is read live** through `BanditScalingSettingsProvider` on each model
property get and each `Patch39` spawn, and every attribute carries `RequireRestart = false`. That
flag is load-bearing, not cosmetic: MCM's `BaseSettingPropertyAttribute` defaults it to TRUE, and
with it true, pressing Done raises "Game Needs to Restart" whose Cancel branch is an empty delegate
followed by `return` (decompiled `ModOptionsVM.ExecuteDone`), so the change is never written to
`TAOM.json`. It still applies in-session (until the options page's own Cancel or Close undoes it, or
the process ends), because MCM's undo stack writes through to the live instance as the slider moves,
which is what made it look like it had taken. The bandit
group shipped without the flag from 2026-05-27 to 2026-09-11.
`SettingRequireRestartPostureTests` now asserts the flag on every TAOM setting.

> **Upgrade caveat (MCM persists per-property).** _The figures in this paragraph are the 2026-05-29 change's; the current defaults are in the table above and the same caveat applies to the #559 move to 7 / 6._ MCM stores every setting in `Configs/ModSettings/Global/TAOM/TAOM.json` and, on load, overrides the C# default for any property already present. A player who launched a build *before* the 2026-05-29 default change keeps their persisted `Max Hideouts Per Faction Cap = 15` / `Max Parties Per Hideout Cap = 5`; only the brand-new `Initial Hideouts Per Faction` picks up its default (14). That is why the #559 values live under new names (#1017): `BanditPartiesPerHideoutCap` and `BanditStartingHideoutsPerFaction` replace the old properties, so every install picks up 6 and 7 and a deliberate value must be set again. This is inherent MCM behaviour, not a bug: there is no per-property migration hook, so a changed default needs a rename (`tools/check_mcm_default_flips.py`).

`MinPartiesToInfest` (1, vanilla 2) has no MCM knob. It is a constant in `BanditScalingSettingsProvider`, bounded at runtime by `[1, live MaxPartiesPerHideoutCap]`.

### The JSON that used to be here (removed 2026-09-11, #559)

`bandit_management/bandit_scaling_config.json` shipped from 2026-05-27 with the same values as the
MCM defaults. It was the `??` fallback in `SettingClamp.Clamp(TaomSettings.Instance?.Knob, json, min, max)`,
reachable only when `TaomSettings.Instance` is null, and `GlobalSettings<T>.Instance` is populated
whenever MCM is loaded whether or not the player ever opens the UI. MCM is a hard dependency. So on
every real install those six values were never read. The file itself was loaded, and its one
JSON-only field, `MinPartiesToInfest`, did apply; that override is retired and the value is a constant
1. Nothing pinned the six to the C# defaults, and a player who found the file at 1.5 across the board
concluded (reasonably) that it was what the game obeyed. The
constants now live in the provider and `BanditScalingSettingsProviderTests` pins them to
`new TaomSettings()`. Twelve other features still ship the same shape of shadowed JSON; that is a
separate issue.

## LOTR Bandit Culture Replacement

| Vanilla culture | New culture (StringId) | Display name | Troop source |
|---|---|---|---|
| `forest_bandits` | `dunland_raiders` | Dunlending Raiders | [`troops/troops_dunland.xml`](../../Main/_Module/ModuleData/troops/troops_dunland.xml) |
| `mountain_bandits` | `gundabad_raiders` | Gundabad Orc Raiders | [`troops/troops_gundabad.xml`](../../Main/_Module/ModuleData/troops/troops_gundabad.xml) |
| `desert_bandits` | `harad_raiders` | Haradrim Raiders | [`troops/troops_harad.xml`](../../Main/_Module/ModuleData/troops/troops_harad.xml) |
| `steppe_bandits` | `rhun_raiders` | Rhûn Raiders | [`troops/troops_rhun_new.xml`](../../Main/_Module/ModuleData/troops/troops_rhun_new.xml) |
| `sea_raiders` | `umbar_corsairs` | Corsairs of Umbar | [`troops/troops_umbar.xml`](../../Main/_Module/ModuleData/troops/troops_umbar.xml) |

Each LOTR bandit culture has `is_bandit="true"` and `can_have_settlement="true"` (allows hideout ownership). Troops are pulled from each culture's existing TAOM troop XML — no new troop definitions needed.

**Important:** `is_bandit="true"` on a culture does NOT auto-create a bandit clan — a matching `<Faction is_bandit="true">` clan row must be authored separately (in `characters/clans.xml`), and the homeless vanilla bandit clans must be stripped via `spclans.xslt` (see "Bandit clan contract" below). A bandit culture (`is_bandit` + `can_have_settlement`) is **inert** until both a clan references it AND hideouts of its culture exist; with no clan it's never iterated in `Clan.BanditFactions`, and the engine's `_hideouts[clan.Culture]` hard indexer (`BanditSpawnCampaignBehavior.GetInfestedHideoutCount`) only runs for clans whose `Culture.CanHaveSettlement` is true — so a clan with zero hideouts of its culture KNFEs on new-game.

### Wave 2 — heroic-faction offshoots (2026-05-28, live)

Three further bandit cultures themed as renegade offshoots of heroic factions. Fully wired: culture + raider/boss party templates + bandit clan + 10 hideouts each.

| New culture (StringId) | Display name | Parent kingdom (banner) | Troop source | Hideouts |
|---|---|---|---|---|
| `gondor_soldiers` | Gondor Soldiers | `empire_w` (Gondor) | `troops/troops_gondor.xml` (Anórien line) | `hideout_gondor_1`–`10` |
| `erebor_warriors` | Erebor Warriors | `erebor` | `troops/troops_erebor.xml` (regular line) | `hideout_erebor_1`–`10` |
| `mirkwood_stalkers` | Mirkwood Stalkers | `mirkwood` | `troops/troops_mirkwood.xml` (Silvan militia) | `hideout_mirkwood_1`–`10` |

Hideout `scene_name` = the matching scene id created in the map editor (`hideout_gondor_1` etc.). The clans were authored only after the 10 hideouts of each culture existed (so `_hideouts[culture]` is populated before `GetInfestedHideoutCount` runs — the inert-until-hideouts-exist ordering avoids the new-game KNFE).

Two existing ranges were also expanded via `tools/oneoff/add_bandit_hideouts.py`: `hideout_desert_30`–`43` → `harad_raiders`, `hideout_seaside_30`–`45` → `umbar_corsairs` (existing cultures+clans, functional immediately).

### Raider-tier troop roster per culture

T1–T4 troops only (vanilla bandits never field elite kingdom troops):

| Bandit Culture | bandit_bandit (T1) | bandit_raider (T2-3) | bandit_chief (T3) | bandit_boss (dedicated) |
|---|---|---|---|---|
| `dunland_raiders` | `dunland_peasant` (L6) | `dunland_raider`, `dunland_hunter` (L11) | `dunland_clan_warrior` (L16) | `dunland_raiders_boss` (L21) |
| `rhun_raiders` | `balcoth_volunteer` (L11) | `balcoth_footman`, `kharaghul_rider` (L16) | `balcoth_archer` (L21) | `rhun_raiders_boss` (L21) |
| `harad_raiders` | `harad_reg_levy` (L6) | `harad_reg_bowman` (L16) | `harad_reg_footman` (L21) | `harad_raiders_boss` (L21) |
| `gundabad_raiders` | `gundabad_snaga`, `gundabad_hunter` (L11) | `gundabad_grunt`, `gundabad_lurker` (L16) | `gundabad_scout` (L21) | `gundabad_raiders_boss` (L26) |
| `umbar_corsairs` | `aux_basic` (L6) | `umbar_elite`, `umbar_elite_root1` (L11-16) | `umbar_elite_root0` (L16) | `umbar_corsairs_boss` (L21) |
| `feral_orcs` | `feral_orcs_snaga` (L6) | `feral_orcs_raider`, `feral_orcs_archer` (L11) | `feral_orcs_brute` (L16) | `feral_orcs_boss` (L26) |

The three Wave-2 offshoot cultures use the same pattern: `gondor_soldiers_boss`, `erebor_warriors_boss`, `mirkwood_stalkers_boss`. The Feral Orcs ([feral-orcs.md](feral-orcs.md)) are the one bandit culture with a troop line of its own rather than a kingdom's roster.

### Dedicated hideout-boss troops (`occupation="Bandit"` is load-bearing)

Each bandit culture's `bandit_boss` points at a **dedicated** `{culture}_boss` NPCCharacter (defined in that culture's troop XML), mirroring vanilla (`sea_raiders_boss` etc.) — **not** a shared regular-roster troop. Two attributes MUST match the vanilla bandit-boss template:

- **`occupation="Bandit"`** — the hideout boss fight opens with a forced boss conversation. `HideoutMissionController.OnInitialFadeOutOver` first sets the player/bandit teams **non-enemy** (`SetIsEnemyOf(_enemyTeam, false)`) for the walk-up, and enmity is only restored by the `StartBossFightDuelMode`/`StartBossFightBattleMode` consequence of the vanilla `bandit_hideout_start_defender` dialog. But `GuardsCampaignBehavior.conversation_guard_start_on_condition` matches *any* conversation NPC with `Occupation == Soldier` (enum value **7**) inside a settlement and shows *"Can't talk right now. Got to keep my eye on things around here."* If the boss is `occupation="Soldier"`, that **guard dialog hijacks the boss conversation**, the taunt never fires, enmity is never restored, and **all bandits stay friendly → the player is forced to retreat.**
- **`culture="Culture.{bandit_culture}"`** — `HideoutMissionController.SelectBossAgent` preferentially picks the boss only when `character.Culture.IsBandit && Culture.BanditBoss == character`; a non-bandit culture silently falls back to "highest-level agent on the enemy team."

These are dedicated troops (not edited in place) because the original `bandit_boss` referenced **shared** regular-roster troops — e.g. `dunland_wolf_raider` is mid-upgrade-chain, `harad_camelrider` is in regular Harad party templates — so changing their `occupation`/`culture` would corrupt the normal rosters. (Fix: CHANGELOG 2026-05-31.)

### Hideout migration (one-time)

The 99 existing hideouts in `TAOM_Map/ModuleData/settlements.xml` (external module) had their `culture=` attribute swapped to the new LOTR cultures and their display names rewritten from "Hideout" to "Dunlending Raider's Camp" / "Gundabad Orc Raider's Camp" / "Haradrim Raider's Camp" / "Rhûn Raider's Camp" / "Corsair's Cove". Settlement IDs (`hideout_forest_N`, etc.) were intentionally **left unchanged** to preserve save compatibility — a save started before this migration will load fine and just see the renamed hideouts.

Migration is driven by [`tools/oneoff/migrate_hideouts_to_lotr.py`](../../tools/oneoff/migrate_hideouts_to_lotr.py). Safe to re-run idempotently. `--backup` flag writes `.bak` copies of each modified file before overwriting.

### Hideout scenes (scene_name) — must exist on disk

A hideout's `<Location id="hideout_center" scene_name="X">` must resolve to a `Modules/*/SceneObj/X/` folder or **raiding it crashes**. The 99 vanilla-derived hideouts use stock scenes that exist (`bandit_forest_sv`, `desert_hideout_002/004_sv`, `hideout_steppe_001/002_sv`, `mountain_hideout_002/004_sv`, `sea_bandit_a-d_sv`). The 30 wave-2 hideouts (`hideout_gondor/erebor/mirkwood_*`) reference editor scenes not yet exported to `SceneObj/`, so they are **interim-repointed to vanilla hideout scenes** (gondor/mirkwood → `forest_hideout_004_sv`, erebor → `mountain_hideout_002_sv`) to prevent raid crashes; revert each `scene_name` to its settlement id once the custom scenes are compiled. Verify scene refs with [`tools/audit_scene_names.py`](../../tools/audit_scene_names.py) — see [`docs/reference/scene-reference-audit.md`](../reference/scene-reference-audit.md). Vanilla renames scenes between versions, so re-run the audit after any Bannerlord bump.

## Hideout boss fight: boss + N (Patch86, 2026-09-11, #564)

The final fight of a hideout is meant to be the boss and a handful of guards. In TAOM it was routinely boss plus 20 to 40, and boss plus ~90 on the night route at the endgame density cap. The obvious fix, cutting the `*_boss_party_template`s, does not do it on its own: the template sizes the boss PARTY parked in the hideout, and the engine sizes the FIGHT from the whole hideout population. Decompile-verified (v1.4.8), the two routes differ:

| Route | Where the boss group is decided | Before #564 |
|---|---|---|
| Assault (day) | `Helpers.MapEventHelper.GetPriorityListForHideoutMission` (`MapEventHelper.cs:147-172`, single caller `SandBoxMissions.cs:1142`): phase 1 = `min(floor(0.8 × total), FirstFightMax)`, and everything else, highest level first, is the boss phase. Before it, `HideoutCampaignBehavior.ArrangeHideoutTroopCountsForMission` (`:606-656`) trims the hideout to `FirstFightMax + BossFightMax`, but line 615 excludes boss parties from the trim. `HideoutMissionController.SpawnBossAndBodyguards` (`:789`) then spawns every troop phase 1 did not take. | `BossFightMax` scaled up to 2.5x (boss + 5..27), plus a 40-97 man boss party (the old template with `Patch39` pushing stacks to max) that the trim could not touch and that overflowed straight into the boss phase. |
| Sneak in (night) | `HideoutAmbushMissionController.InitializeTroops` (`:751-778`) supplies every troop into the private `_allEnemyTroops`; sentries pop from it (`pop / 8`, `:595-598`); `SpawnBossAndBodyguards` (`:798-821`) computes `Clamp(pop / 2, 4, 20)` and `SpawnRemainingTroopsForBossFight` (`:478-555`) pads the list UP to it (`:507-511`) then spawns every element (`:528-542`). The clamp is a floor, not a cap. | Boss + everyone who was not a sentry. |

Both routes end in `SelectBossAgent` (`return val ?? val2`) and an unguarded `_bossAgent.WieldInitialWeapons`, so the boss phase must always field at least one agent. On a win `PlayerEncounter.DoEnd` (`:1814-1833`) walks every surviving party out of the hideout and unspots it, so troops that never spawn do not block a clear; the vanilla duel branch already leaves the bodyguards alive and relies on that.

### What TAOM does

- **`IHideoutBossFightService`** (pure): `BodyguardCount` is the MCM value read live and clamped to `[0, 10]`; `BossPhaseTroopCap = 1 + BodyguardCount`. `PlanAssault` takes the flattened roster as `(level, isHeroOrBoss, isWounded)` and returns the phase-1 indices plus both counts: the wounded are in neither phase, every healthy hero or `Culture.BanditBoss` troop stands with the boss, the highest-level regulars fill the remaining slots (roster order on ties, as vanilla's stable `OrderByDescending`), and the boss phase is clamped to `[1, healthy - 1]` (`HideoutMissionController.InitializeMission` :590 asserts phase 2 < total). `PlanAmbush` keeps the N highest-level unspawned troops and reports the spawn count vanilla should pad to (only when its troop-type cache can supply the padding, because `GetNewRandomEnemyTroop` :473 derefs it). Every branch is unit-tested (`HideoutBossFightServiceTests`, 33 tests).
- **`TaomBanditDensityModel.NumberOfMaximumTroopCountForBossFightInHideout => BossPhaseTroopCap`**, unconditional. Its only engine consumer is the trim at `HideoutCampaignBehavior.cs:609`, so the hideout is trimmed to `FirstFightMax + (1 + N)` and phase 1 keeps its pre-#564 size. This is the one property where "vanilla is the floor" no longer holds (vanilla is 6..11).
- **`Patch86_HideoutAssaultBossFight`**, Prefix, skip original, on `MapEventHelper.GetPriorityListForHideoutMission`. Replicates the roster build (healthy total, per-party flatten, wounded removed first, heroes and bosses counted after that pass, top-level regulars held back, phase-1 roster returned) and sets `firstPhaseTroopCount = healthy - bossPhase`. Drops vanilla's 0.8 / `FirstFightMax` formula and four `Debug.Print` lines. Fails open to vanilla's own split on any exception, which is safe because the prefix mutates nothing before deciding. Exact on every hideout: a fat boss party on an existing save lands in phase 1 once and never in the boss fight.
- **`Patch86_HideoutAmbushBossFight`**, Prefix, original still runs, on the private `HideoutAmbushMissionController.SpawnRemainingTroopsForBossFight(List<MatrixFrame>, int)`. Injects `____allEnemyTroops`, `____overriddenHideoutBossAgentOrigin` and `____allEnemyTroopTypesCache` (four underscores: three for Harmony plus the field's own), trims the list to the N highest levels and sets `spawnCount = N`; vanilla pads from the cache when fewer remain and spawns the boss from his own origin. The selection is computed before the list is touched, so a throw leaves vanilla's list intact.
- **Template data**: every `*_boss_party_template` is one `1/1` boss stack plus soldier stacks summing to min 3 / max 4 (vanilla's own shape is boss + chief + 2-4 raiders). `HideoutBossPartyTemplateTests` pins it; `tools/rebalance_template_power.py` and the retired `tools/raise_party_template_maxes.py` exclude boss templates so a re-run cannot re-inflate them.
- **MCM `Hideout Boss Bodyguards`** (0-10, default 4, `RequireRestart = false`) in World / Bandit Scaling, independent of `Enable Bandit Scaling`. A new property, so no `TAOM.json` carries an old value and the default reaches existing installs. The old `Boss Fight Curve` now scales the first fight only, so its label is `Hideout First Fight Curve` (the property stays `BanditBossFightCurve`, which is what `TAOM.json` keys on) and its hint says so.

Both prefixes return `bool` and are classified `ReviewedSafe` in `CoopVetoClassificationTests`: the assault target is a pure roster-ordering function for the local hideout mission (the campaign-side trim flows through the GameModel value, and N is a fingerprinted setting); the ambush target mutates `MissionLogic` instance state only. Rejected alternative: a GameModel-only override of `SpawnPercentageForFirstFightInHideoutMission` to `(F + 0.5) / (F + 1 + N)`, exact only when the hideout sits at the cap, boss + 1..3 under it, and blind to a fat boss party on an existing save.

**Diagnostics.** Each fight logs one `[Patch86]` info line with the split (`first phase X, boss phase Y of Z healthy` or `kept X of Y unspawned`). A `HarmonyException` or `No such field` at game init means the category was swallowed and neither prefix runs; the registry section in `docs/reference/harmony-patch-registry.md` has the apply-batch detail.

## Hideout Encounter Descriptions (Patch40, 2026-05-29)

When the player visits a hideout, the encounter menu prose led with the literal placeholder **"(Undefined hideout type)"** for every TAOM bandit hideout. Root cause (decompile-verified, v1.4.5): vanilla `HideoutCampaignBehavior.game_menu_hideout_place_on_init` sets the `HIDEOUT_DESCRIPTION` GameText variable to `{=DOmb81Mu}(Undefined hideout type)` and then overrides it **only** for the five hardcoded vanilla bandit culture StringIds. TAOM renamed those cultures, so none match and the placeholder leaks through. The hideout *name* renders correctly because it comes from the settlement `name=` attribute (a different code path); only the description prose is keyed on culture StringId in C#.

**Fix:** `Patch40_HideoutDescription` — a Postfix on the private `game_menu_hideout_place_on_init`. It runs after vanilla's body (still inside `on_init`, before the menu renders its `{=!}{HIDEOUT_TEXT}` text, whose value embeds `{HIDEOUT_DESCRIPTION}`). GameText variables resolve lazily at render — `MBTextManager.SetTextVariable` stores `new TextObject(value)` and nested `{HIDEOUT_DESCRIPTION}` is substituted from the global context when the menu draws — so re-setting `HIDEOUT_DESCRIPTION` in the Postfix propagates to the displayed prose. Only the `hideout_place` menu shows `{HIDEOUT_DESCRIPTION}`; `hideout_after_wait` uses its own culture-agnostic text, so a single patch is complete.

`IHideoutDescriptionService.GetDescription(cultureStringId)` returns the `{=key}default` template for the seven TAOM bandit cultures it maps (the five originals, `feral_orcs` and `erebor_warriors`) and `null` for any other culture (vanilla / other-mod hideouts keep their own engine description untouched). The service takes a `string` and returns a `string`; no TaleWorlds types cross the boundary (ADR-007).

| Bandit culture | Description key | Biome flavor |
|---|---|---|
| `dunland_raiders` | `taom_hideout_desc_dunland` | Wooded hills of Dunland |
| `gundabad_raiders` | `taom_hideout_desc_gundabad` | Crags of the Misty Mountains |
| `harad_raiders` | `taom_hideout_desc_harad` | Dunes of Harad |
| `rhun_raiders` | `taom_hideout_desc_rhun` | Grasslands of Rhûn |
| `umbar_corsairs` | `taom_hideout_desc_umbar` | Sheltered southern cove |
| `feral_orcs` | `taom_hideout_desc_feral_orcs` | A ragged den in a scarred hollow |
| `erebor_warriors` | `taom_hideout_desc_erebor` | Bleak eastern hills, a fallen Blacklock dwarf-camp |

The seven strings live in [`taom_module_strings.xml`](../../Main/_Module/ModuleData/taom_module_strings.xml). The C# default text in `HideoutDescriptionService` matches the XML default verbatim (so the compiled fallback equals the loaded string).

## Clan and hideout pairing guard (Patch125, 2026-10-29, #1063)

A bandit clan is in TAOM's `characters/clans.xml` and the hideouts of its culture are in TAOM_Map's `settlements.xml`, so either can load alone. A clan with no hideout of its culture (TAOM with an older map) made vanilla `GetInfestedHideoutCount` throw `KeyNotFoundException` on every new game; a hideout with no clan of its culture (a save made before the clan existed, since a saved campaign reloads settlements but not clans) made `AddBanditToHideout` dereference a null clan, reachable from the Gold Rush incident. `Patch125_HideoutClanGuard` returns 0 and null for those two states, runs vanilla otherwise, and logs one warning per culture. The decisions are `HideoutClanGuard`; the details are in the [registry](../reference/harmony-patch-registry.md#patch125_hideoutclanguard). The release check that keeps the pair together is in [release-process.md](../reference/release-process.md). `BanditHideoutLiveDataTests` checks the pairing on this machine's live map. `BanditClanCoverageTests` holds the other direction: every bandit culture has a bandit clan with a home settlement and a party template.

## Key Files

| File | Purpose |
|---|---|
| [`Main/Features/BanditManagement/IHideoutDescriptionService.cs`](../../Main/Features/BanditManagement/IHideoutDescriptionService.cs) | Interface for themed hideout descriptions |
| [`Main/Features/BanditManagement/HideoutDescriptionService.cs`](../../Main/Features/BanditManagement/HideoutDescriptionService.cs) | Culture StringId → `{=key}default` template (null for non-TAOM cultures) |
| [`Main/Features/BanditManagement/Hooks/Patch40_HideoutDescription.cs`](../../Main/Features/BanditManagement/Hooks/Patch40_HideoutDescription.cs) | Postfix on private `game_menu_hideout_place_on_init`; re-sets `HIDEOUT_DESCRIPTION` |
| [`Main/Features/BanditManagement/IBanditScalingSettingsProvider.cs`](../../Main/Features/BanditManagement/IBanditScalingSettingsProvider.cs) | Interface for live MCM read |
| [`Main/Features/BanditManagement/BanditScalingSettingsProvider.cs`](../../Main/Features/BanditManagement/BanditScalingSettingsProvider.cs) | NaN-safe live MCM read; the compiled defaults live here as constants |
| [`Main/Features/BanditManagement/IBanditScalingService.cs`](../../Main/Features/BanditManagement/IBanditScalingService.cs) | Pure math service |
| [`Main/Features/BanditManagement/BanditScalingService.cs`](../../Main/Features/BanditManagement/BanditScalingService.cs) | `multiplier = 1 + curve * progress` |
| [`Main/Features/BanditManagement/Models/TaomBanditDensityModel.cs`](../../Main/Features/BanditManagement/Models/TaomBanditDensityModel.cs) | GameModel override (hideout count, parties/hideout, fight troops) |
| [`Main/Features/BanditManagement/Hooks/Patch39_BanditPartySize.cs`](../../Main/Features/BanditManagement/Hooks/Patch39_BanditPartySize.cs) | Postfix scaling bandit party rosters toward stack MaxValue |
| [`Main/Features/BanditManagement/IHideoutBossFightService.cs`](../../Main/Features/BanditManagement/IHideoutBossFightService.cs) / [`HideoutBossFightService.cs`](../../Main/Features/BanditManagement/HideoutBossFightService.cs) | Boss-fight sizing maths (#564): bodyguard count, boss-phase cap, the assault split and the sneak-in selection |
| [`Main/Features/BanditManagement/Hooks/Patch86_HideoutBossFight.cs`](../../Main/Features/BanditManagement/Hooks/Patch86_HideoutBossFight.cs) | Shared category, logger and service resolver for the two Patch86 prefixes |
| [`Main/Features/BanditManagement/Hooks/Patch86_HideoutAssaultBossFight.cs`](../../Main/Features/BanditManagement/Hooks/Patch86_HideoutAssaultBossFight.cs) | Prefix (skip original) on `MapEventHelper.GetPriorityListForHideoutMission`: the assault-route split |
| [`Main/Features/BanditManagement/Hooks/Patch86_HideoutAmbushBossFight.cs`](../../Main/Features/BanditManagement/Hooks/Patch86_HideoutAmbushBossFight.cs) | Prefix on the private `HideoutAmbushMissionController.SpawnRemainingTroopsForBossFight`: the sneak-in trim |
| [`Main/Features/BanditManagement/BanditManagementIoC.cs`](../../Main/Features/BanditManagement/BanditManagementIoC.cs) | DryIoc registration |
| [`Main/_Module/ModuleData/taom_spcultures.xml`](../../Main/_Module/ModuleData/taom_spcultures.xml) | 9 LOTR bandit culture entries (5 on 2026-05-27, 3 wave-2 offshoots on 2026-05-28, `feral_orcs` on 2026-10-29) |
| [`Main/_Module/ModuleData/taom_partyTemplates.xml`](../../Main/_Module/ModuleData/taom_partyTemplates.xml) | 18 party templates: one raider and one boss per bandit culture. A boss template is one `1/1` boss stack plus soldier stacks summing to min 3 / max 4 (#564) |
| [`Main/_Module/ModuleData/taom_module_strings.xml`](../../Main/_Module/ModuleData/taom_module_strings.xml) | Culture display names + male/female names (~80 keys) |
| [`tools/oneoff/migrate_hideouts_to_lotr.py`](../../tools/oneoff/migrate_hideouts_to_lotr.py) | TAOM_Map hideout culture + name swap |
| [`Main/Features/BanditManagement/HideoutClanGuard.cs`](../../Main/Features/BanditManagement/HideoutClanGuard.cs) / [`Hooks/Patch125_HideoutClanGuard.cs`](../../Main/Features/BanditManagement/Hooks/Patch125_HideoutClanGuard.cs) | Clan and hideout pairing guard (#1063): the decisions and the Harmony patch |
| [`TAOM.Tests/Features/BanditManagement/`](../../TAOM.Tests/Features/BanditManagement/) | unit tests (scaling service, settings provider, density-model helpers, hideout descriptions, boss-fight service, Patch86 bindings) |
| [`TAOM.Tests/Core/HideoutBossPartyTemplateTests.cs`](../../TAOM.Tests/Core/HideoutBossPartyTemplateTests.cs) | Shipped-data gate on the nine boss templates: one pinned boss stack matching the culture's `bandit_boss`, soldier stacks summing to min 3 / max 4 |

## Dependencies

- `DefaultBanditDensityModel` — overridden via `campaignStarter.AddModel` in [SubModule.cs](../../Main/SubModule.cs).
- `DefaultPartySizeLimitModel.FindAppropriateInitialRosterForMobileParty`: Harmony Postfix. Coexists peacefully with [TaomPartySizeModel](../../Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs) (which overrides `GetPartyMemberSizeLimit` and, since #991, `FindAppropriateInitialRosterForMobileParty`, where it calls base first and then fits a land patrol's roster to its limit, so this postfix still sees the base roster).
- `Helpers.MapEventHelper.GetPriorityListForHideoutMission`: Harmony Prefix, skip original (Patch86, assault route). Public static, single caller `SandBoxMissions.OpenHideoutBattleMission`.
- `SandBox.Missions.MissionLogics.Hideout.HideoutAmbushMissionController.SpawnRemainingTroopsForBossFight`: Harmony Prefix, original still runs (Patch86, sneak-in route). Private instance method in SandBox.dll; three private fields injected (`_allEnemyTroops`, `_overriddenHideoutBossAgentOrigin`, `_allEnemyTroopTypesCache`), pinned by `ReflectionSiteBindingTests`.
- `TaomSettings` (MCM): 8 properties in the `World/Bandit Scaling` group (`BanditStartingHideoutsPerFaction` (first `BanditInitialHideoutsPerFaction`) added 2026-05-29, `BanditHideoutBossBodyguards` added by #564).
- Existing TAOM culture troop XMLs — pulls raider-tier T1–T4 troops by ID; no new troop authoring.
- `taom_partyTemplates.xml`: 18 templates (9 raider + 9 boss, one pair per bandit culture).

## Tests

[`TAOM.Tests/Features/BanditManagement/BanditScalingServiceTests.cs`](../../TAOM.Tests/Features/BanditManagement/BanditScalingServiceTests.cs), 18 tests covering:
- Linear curve at 0, 0.5, 1.0
- NaN/Infinity guards on PlayerProgress AND on curve
- Negative-input clamping
- Monotonicity in PlayerProgress
- Vanilla floor (multiplier ≥ 1.0)
- Per-curve isolation (DensityCurve doesn't bleed into PartySizeCurve)
- IsEnabled + cap delegation

[`TAOM.Tests/Features/BanditManagement/BanditScalingSettingsProviderTests.cs`](../../TAOM.Tests/Features/BanditManagement/BanditScalingSettingsProviderTests.cs), 6 tests: with no MCM instance (the state outside the game) every property returns the compiled default, each default matches `new TaomSettings()`, the two #559 defaults are 7 and 6, the #564 bodyguard default is 4, and `MinPartiesToInfest` is 1 and never exceeds the cap.

[`TAOM.Tests/Features/BanditManagement/HideoutBossFightServiceTests.cs`](../../TAOM.Tests/Features/BanditManagement/HideoutBossFightServiceTests.cs), 33 tests: the bodyguard count is read live and clamped to 0..10; the assault split holds back every healthy hero or boss plus the N highest-level regulars (roster order on ties), never fields an empty boss phase, never lets phase 1 go negative, drops the wounded from both phases, absorbs a fat boss party into phase 1, and matches vanilla on a single troop; the sneak-in selection keeps the N highest levels, pads to N only when the type cache can supply, and keeps one troop when there is no boss and N is 0.

[`TAOM.Tests/Features/BanditManagement/Patch86HideoutBossFightBindingTests.cs`](../../TAOM.Tests/Features/BanditManagement/Patch86HideoutBossFightBindingTests.cs), 9 tests (`BindingVerification`): both targets resolve with their parameter NAMES (Harmony binds by name) and the `out` flag, the three injected fields keep their types, every engine member the assault body touches still exists, the campaign trim still reads the boss-phase cap (IL), both prefixes still call the service (IL), and the category is registered in all three places.

[`TAOM.Tests/Features/BanditManagement/TaomBanditDensityModelTests.cs`](../../TAOM.Tests/Features/BanditManagement/TaomBanditDensityModelTests.cs), 9 tests on the `internal static` `Cap`/`Scale` helpers (the model's only computation), including the regression for the "vanilla is the floor" invariant (`Cap(base, mult, hardCap)` with `hardCap < base` returns `base`, never `hardCap`) and the #559 regression that the SHIPPED parties-per-hideout cap leaves the curve room to move (`Cap(3, 2.5f, shippedCap) > 3`).

[`TAOM.Tests/Features/Mcm/SettingRequireRestartPostureTests.cs`](../../TAOM.Tests/Features/Mcm/SettingRequireRestartPostureTests.cs): every value setting in the four settings classes carries `RequireRestart = false` unless allowlisted with a reason.

[`TAOM.Tests/Features/BanditManagement/HideoutDescriptionServiceTests.cs`](../../TAOM.Tests/Features/BanditManagement/HideoutDescriptionServiceTests.cs) : 11 tests. Each of the 7 cultures with a description returns its expected `{=key}`; unknown, vanilla-bandit, empty and null culture ids return `null`. `gondor_soldiers` and `mirkwood_stalkers` have no description and fall through to `null` (see Localization).

BanditManagement + Mcm filtered run: 105/105 (2026-09-11, before #564). The #564 additions' filtered runs are recorded in its CHANGELOG entry.

## How-To

### How to tune scaling without recompiling

1. Open MCM in-game → TAOM → World / Bandit Scaling.
2. Adjust `Density Curve`, `Party Size Curve`, `Hideout First Fight Curve` (range 0.0-5.0), or `Hideout Boss Bodyguards` (0-10) for the size of the final fight.
3. Press Done. No restart prompt appears (every attribute carries `RequireRestart = false`) and the value is on disk in `TAOM.json` at once. Curves and caps apply on the next bandit spawn / hideout query. `Initial Hideouts Per Faction` is the exception: read once at world-gen, so it changes nothing about a campaign already running.

### How to add a new hideout

1. Edit `E:\Steam\...\Modules\TAOM_Map\ModuleData\settlements.xml`.
2. Copy an existing `<Settlement type="Hideout">` block.
3. Change `id` (must be unique), `posX`/`posY`, `culture=` (use one of the 9 LOTR bandit cultures).
4. Rename `name=` text to a unique camp name.
5. Add a `<string>` entry in `taom_module_strings.xml` for the new name key.
6. Rebuild the settlement distance cache via MCM → Map Tools → Rebuild Settlement Distance Cache.

### How to add a new bandit culture

1. Add `<Culture>` entry in [`taom_spcultures.xml`](../../Main/_Module/ModuleData/taom_spcultures.xml). Required attributes: `id`, `name`, `bandit_chief/raider/bandit/boss`, `elite_basic_troop`, `basic_troop`, `is_bandit="true"`, `can_have_settlement="true"`, `encounter_background_mesh`, `bandit_boss_party_template`.
2. Add two party templates in [`taom_partyTemplates.xml`](../../Main/_Module/ModuleData/taom_partyTemplates.xml): `{culture}_raider_party_template` and `{culture}_boss_party_template`. Each references troop NPCCharacter IDs. The boss template is one `1/1` stack of the culture's `bandit_boss` plus soldier stacks summing to min 3 / max 4 (`HideoutBossPartyTemplateTests` fails on anything else); the raider template's maxes are set by `tools/rebalance_template_power.py`.
3. Add localization keys for culture name + male/female names in [`taom_module_strings.xml`](../../Main/_Module/ModuleData/taom_module_strings.xml).
4. Author hideouts referencing the new culture in `TAOM_Map/settlements.xml`.

### How to disable scaling entirely

Either:
- MCM → World / Bandit Scaling → uncheck **Enable Bandit Scaling** (single boolean), OR
- Set every curve to 0.0 (multipliers floor at 1.0).

Both leave the LOTR culture replacement intact: bandits keep their LOTR names, just spawn at vanilla density + sizes. Neither restores vanilla's boss fight: `Hideout Boss Bodyguards` applies with the toggle off, so the final fight stays boss + N (a design choice, not scaling).

## Performance

The GameModel properties (`NumberOfMaximumHideoutsAtEachBanditFaction` etc.) are read by vanilla campaign behaviours at low frequency (hourly tick or less). The Patch39 Postfix runs once per party spawn (~10s of times per in-game day at most). No hot-path concerns.

`Campaign.Current.PlayerProgress` is a TaleWorlds-computed property — assumed cheap. No additional caching needed.

## Localization

Culture display names, male/female names, and the hideout encounter descriptions (`taom_hideout_desc_*`) live in [`taom_module_strings.xml`](../../Main/_Module/ModuleData/taom_module_strings.xml). English defaults are baked into the `text="{=KEY}default"` attribute pattern, so non-English players see English text until translations are produced. To localize, run `python tools/translate_with_claude.py` after authoring; the new keys are picked up automatically. **Coverage gap (measured 2026-09-11, `feral_orcs` added 2026-10-29):** `HideoutDescriptionService` maps 7 of the 9 bandit cultures (the five originals plus `feral_orcs` and `erebor_warriors`); `gondor_soldiers` and `mirkwood_stalkers` have no `taom_hideout_desc_*` string, so their hideouts still show vanilla's "(Undefined hideout type)" placeholder. Two strings and two dictionary rows close it.

The 99 hideout name strings in `TAOM_Map/Languages/<LANG>/loc_settlements.xml` were set to the English LOTR camp names by [`tools/oneoff/migrate_hideouts_to_lotr.py`](../../tools/oneoff/migrate_hideouts_to_lotr.py). Future hand-translation per language is straightforward (each language file has 99 entries with consistent text patterns).

## Save Compatibility

| Surface | Save-compat |
|---|---|
| New MCM settings | Safe — read with `?? default` fallback at every access |
| 5 new LOTR bandit cultures | New cultures only added; no existing culture IDs renamed |
| 10 new party templates | New IDs only added; no existing template renamed |
| Boss templates cut to 1 + 3-4 (#564) | No saved field changes. A boss party already spawned from the old 67-97 template keeps its size until that hideout is cleared once (the engine never trims boss parties); Patch86 still gives boss + N and the surplus fights in phase 1. The next boss party spawned there is 4-5 troops. |
| `BanditHideoutBossBodyguards` | New MCM property, so no `TAOM.json` carries an old value: the default 4 reaches every install |
| Hideout XML migration | Hideout IDs preserved; only `culture=` and display name changed. Saves load and re-bind hideouts to the new (renamed) cultures on next game tick. |
| 80+ new loc keys | Pure additions, can't break existing references |

A save from before this feature loads cleanly; the player sees renamed hideouts + LOTR bandit cultures appear at next bandit spawn. A save FROM this feature loads on a version without it provided the bandit clans get re-mapped to vanilla culture IDs — which they do automatically since `is_bandit="true"` cultures are reaped from the loaded spcultures set at campaign init.

## Changelog

- 2026-09-11, `feat` (#564): the hideout boss fight is exactly 1 boss + N bodyguards on both the assault and the sneak-in route (`Patch86_HideoutBossFight`, `IHideoutBossFightService`, MCM `Hideout Boss Bodyguards` default 4); `TaomBanditDensityModel`'s boss-phase cap becomes `1 + N`; the eight boss party templates cut from 67-97 bodies to one `1/1` boss plus soldier stacks summing to min 3 / max 4, and `tools/rebalance_template_power.py` no longer touches them.
- 2026-09-11, `fix` (#559): `RequireRestart = false` on all 7 settings (MCM was prompting for a restart and discarding the change on Cancel); `bandit_scaling_config.json` and its config provider deleted (its six MCM-backed values were never read while MCM is loaded; the JSON-only `MinPartiesToInfest` override is retired); defaults initial hideouts 14→7 and parties-per-hideout cap 3→6 (the cap equalled vanilla's floor, so Density Curve could not move it). Existing `TAOM.json` files keep 14 / 3 until the group is reset.
- 2026-05-31 — `fix`: hideout boss fight spawned every bandit friendly (forced retreat) — added 8 dedicated `{culture}_boss` troops with `occupation="Bandit"` + matching bandit culture so the guard dialog no longer hijacks the boss conversation.
- 2026-05-29 — `feat`: Patch40 themed LOTR hideout encounter descriptions replace vanilla's "(Undefined hideout type)" placeholder for the 5 TAOM bandit cultures.
- 2026-05-29 — `feat`: early-game density boost + cap tuning — initial hideouts 7→14, min-parties-to-infest 2→1, max caps set to 100 hideouts/3 parties; added the "Initial Hideouts Per Faction" MCM slider and the `Cap()` vanilla-floor fix.
- 2026-05-28 — `feat`: Wave-2 bandit cultures (`gondor_soldiers`, `erebor_warriors`, `mirkwood_stalkers`) + 10 hideouts each, plus expansion of the Haradrim and Umbar hideout ranges.
- 2026-05-28 — `fix`: strip the 5 homeless vanilla bandit clans + retarget each LOTR bandit clan/culture banner to its parent-kingdom heraldry.
- 2026-05-27 — `fix`: XSLT-remove the 5 vanilla hideout-bandit clans to stop the new-game `KeyNotFoundException` in `GetInfestedHideoutCount` (looters clan kept).
- 2026-05-27 — `feat`: initial feature — replace 5 vanilla bandit cultures with LOTR factions, `TaomBanditDensityModel` + `Patch39_BanditPartySize` PlayerProgress scaling, MCM/JSON config, 99-hideout migration (issue #247).

## Migrated notes (from CLAUDE.md, 2026-07-12)

- **`TaomBanditDensityModel` overrides 6 properties** (source-verified): `NumberOfMinimumBanditPartiesInAHideoutToInfestIt`, `NumberOfMaximumHideoutsAtEachBanditFaction`, `NumberOfInitialHideoutsAtEachBanditFaction` (the early-game density lever, vanilla 7; TAOM's default was 14 until #559 and is 7 now), `NumberOfMaximumBanditPartiesInEachHideout`, `NumberOfMaximumTroopCountForFirstFightInHideout`, and `NumberOfMaximumTroopCountForBossFightInHideout`, which since #564 is `1 + Hideout Boss Bodyguards` from `IHideoutBossFightService` rather than a scaled vanilla value.
- The `Cap`/`Scale` helpers are `internal static` and unit-tested **directly via `InternalsVisibleTo("TAOM.Tests")`**; `Cap` floors at vanilla even when an MCM cap is set below the vanilla base. "Vanilla is the floor" holds for the five scaled properties; the boss-phase cap sits below vanilla's 6..11 by design.
- The 9 LOTR bandit cultures each have a **matching bandit clan row in `characters/clans.xml`** (one `<Faction is_bandit="true">` per culture; verified 2026-09-11, `feral_orcs` added 2026-10-29). The file now holds 11 `is_bandit` rows, the other two being the creature-bandit clans (`mirkwood_spiders`, `wild_trolls`).
- The vanilla `looters` clan is **kept** because its `StringId == "looters"` is hardcoded in `DefaultBanditDensityModel`, and looter spawning runs on a separate code path from hideout bandits.
- `TaomBanditDensityModel.GetMaxSupportedNumberOfLootersForClan` returns 0 for the Creature Bandits clans (`mirkwood_spiders`, `wild_trolls`, #692 and #694). Both are looter factions, so vanilla would spawn them anywhere on the map; their own spawners place them instead ([creature-bandits](creature-bandits.md)).
- `TAOM_Map/SubModule.xml` declares `<DependedModule Id="TAOM"/>` (the external map module now depends on TAOM, so the LOTR bandit cultures its hideouts reference are guaranteed loaded).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/caravan-bandit-parity.md](./caravan-bandit-parity.md)
- [docs/features/mcm.md](./mcm.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/clans.md](../modding/clans.md)
- [docs/modding/cultures.md](../modding/cultures.md)
- [docs/modding/load-order-and-dependencies.md](../modding/load-order-and-dependencies.md)
- [docs/modding/party-templates.md](../modding/party-templates.md)
- [docs/modding/settlements.md](../modding/settlements.md)
- [docs/modding/troubleshooting.md](../modding/troubleshooting.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reviews/rca-bandit-management-2026-05-27.md](../reviews/rca-bandit-management-2026-05-27.md)

<!-- backlinks-end -->
