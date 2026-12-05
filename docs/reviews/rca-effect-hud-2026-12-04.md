# RCA: Battle HUD effect feed and target effects (#1746), 2026-12-04

The deep review of the effect feed line and the crosshair effects row (risk tier 1: the change runs on each hit that starts an
effect and on each HUD frame while the plate shows) found no CRITICAL or HIGH defect. Two confirmed findings repeat a recorded
cause, so they get this file: the adapter reached a private engine field by name with no binding-gate rows (the third time),
and an in-game check step named a setup that cannot show the effect. Lenses 2, 3, 5 and 7 and two Gemini runs reported; one
cross-examiner confirmed all ten Gemini findings and refuted none. Every confirmed finding was fixed before the commit and is
listed below the table.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | MEDIUM (cross-examiner: LOW) | `EffectFeedAdapter` binds `MissionGauntletKillNotificationSingleplayerUIHandler._dataSource` with `AccessTools.Field` by literal name, with no `ReflectionSiteBindingTests` row and no `reflection-sites.md` row. An engine rename would turn the feed lines off with every offline gate green; the adapter's own bind test carries `RequiresGame`, so the binding gate filter skips it. | Adapters / engine reflection | The rule is one line in `.claude/rules/adapters.md` (item 5, added after #1685), and nothing fails when an author misses it. Lens 2 and both Gemini runs caught it, as in #1685, but only after the code existed. | A gate: `ReflectionSiteBindingTests.EveryAdapterLookupByLiteralName_HasADataRow`, named in `adapters.md` item 5. Its first run found three older sites with no row (`RemoteFiefSettlementSwapper.cs:25`, `StaleCharacterAdapter.cs:49` and `:51`); they now have rows. |
| 2 | MEDIUM | `battle-hud.md` check step 9 said to play "a troop whose hits bleed (a sword or axe role)". In `troop_roles.json` only the `berserker` function and the campaign career theme `wounds` carry `bleed`, so a tester who followed the step would see no line and fail a feature that works. | Feature doc / in-game check | I wrote the step from my belief about the roles, not from the data file. | The step now names a setup taken from the data: a character of the orc, goblin or pale Uruk race, whose race row gives Poison and Demoralised (`TroopRoleResolver.ResolveHero` adds the race row to a hero). No machine can check a prose step; no issue: the nearest checks are lens 5 and the outside review, which found this one. |

## Repeats of recorded causes

- Finding 1 repeats `docs/reviews/rca-animalia-2026-09-23.md` F3 (#646) and `docs/reviews/rca-character-alert-2026-12-02.md`
  finding 1 (#1685). #646 added a lessons entry and a lens 2 check; #1685 moved the rule into the adapter path rule. Both
  rest on a reader. The gate in this change is the first check a machine runs. Its limit: it scans only files named
  `*Adapter.cs` or `*Access.cs` and `Main/Adapters/`, and only lookups on a `typeof` type, because a Harmony target lookup
  belongs to `HarmonyPatchBindingTests` and a lookup on a runtime type cannot be checked offline (Category C).
- Finding 2 repeats `docs/reviews/rca-long-defeat-kill-feed-2026-11-13.md` finding 1: a check step that tells the tester
  what the game shows, written without a read of the data or code that produces it.

## Other confirmed findings (fixed, no RCA of their own)

- The crosshair row ran `EffectBarModel.Refresh` each frame for a target with nothing held and nothing shown; it now
  returns after the table read (lens 3).
- The feed adapter built the line's `TextObject` before it found the feed; it now builds it last (lens 3).
- `HitFrameAndRead_AllocateNothing` did not read `RoleEffectStore.Held`; it does now (lens 3).
- `EffectsOn` read `IsHuman` before the slot check and called `IsActive` twice; `CanAffect` now comes first and the second
  `IsActive` is gone (a first-wave lens and Gemini run 2).
- Weak source pins in `CrosshairRolePrefabTests` and `RoleEffectWiringTests`: each pin now reads the method that must hold
  it, the five kinds come from the enum, and the adapter's guards are pinned with their polarity and order (Gemini, lens 5).
- No `translation-backlog.md` section for the eight new keys; added (lens 5, lens 7, Gemini).
- `battle-hud.md` put the personal feed "at the side" (it is at the bottom centre), said "one line" for a hit that can start
  two effects, left out the strength text the shared model builds, and did not say that a co-op guest most likely sees
  neither part (lenses 2, 3 and 5, Gemini).
- Stale summaries of `EffectMark`, `EffectBarModel` and `CrosshairRoleLine.PlateHeight` (Gemini run 1 and the lenses).

## Why each agent missed these

- **The author (me):** wrote the adapter without the binding rows and the check step from memory. Finding 1 is the case the
  new gate exists for.
- **Lens 2 (engine behaviour) and Gemini runs 1 and 2:** caught finding 1.
- **Lens 3 (runtime cost), lens 5 (data flow) and lens 7 (XML):** did not report finding 2. Gemini runs 1 and 2 did, from
  `troop_roles.json`.

## Feedback memories to codify

None. The gate and its line in `adapters.md` hold finding 1; the lessons entry in `adapters-taleworlds-api.md` records it.
