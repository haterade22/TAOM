# RCA: the role code prefab and the role tool's silent drop (2026-12-01)

The change (#1671, the follow-on of #1670) added nine role functions, four tiers, the role code on each card of the
encyclopedia troop tree and a Troops section on the kingdom selection screen. The deep review ran before any
commit: four first-wave lenses, two outside samples, a refute pass each way and four second-wave lenses. It
confirmed two HIGH findings. Both are fixed in the working tree. Nothing reached a player, and nothing of the UI
has been seen in a game.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH | The role code widgets went into `EncyclopediaUnitTreeNodeItem.xml`. The page the game loads for a troop is `TAOMEncyclopediaUnitPage.xml` (`FrontEndMovieService.cs:138-142` swaps the movie), and its inline card template kept the bare type icon widget, so no player would have seen a code. | Wrong target file | Every gate passed because the tests and the feature doc pointed at the same wrong file. A test that proves a file holds a widget does not prove the game loads that file. The mixin's properties are on the view model, so the C# side worked whichever prefab was loaded. | The widgets are copied into the inline card of `TAOMEncyclopediaUnitPage.xml`. `TroopRoleCodeTests` loops over both card templates (code, mark, hint parent, widths, no bare `{TypeIconData}`, tier icon and badge kept) and a second test compares the binding shape of the two copies. The doc names the page players see. |
| 2 | HIGH | `build_roles` skipped a character outside `troops/` whose mount row gave a function and no weight (`if "weight" not in given: continue`), with no message. 41 characters were affected: 27 tournament templates, 8 Fords of War riders, 3 spider riders and 3 brood husks. The 14 fighting ones (the last three groups) had no role and no report line. | A verdict taken out of a gate | The verdict was removed from the tool's gate on the strength of a claim that only tournament and Fords of War characters were affected. Nobody listed the characters first. The test that pinned the behaviour was named for it ("gets no role and no problem"), so it stayed green. | The tool reads such a character through the same kit read as a troop. Two files are exempt on purpose and named in one constant (`ROLELESS_FILES`); each prints a NOTE line with its count and ids. The three husks carry overrides, and the three spider riders are beast riders by the kit. The test that pinned the drop is flipped. |

## What was fixed, and how it was checked

Finding 1 (UI step). The widgets were copied, not shared through a prefab: no prefab in the repo proves that an
included prefab binds its parent's data source from inside an `ItemTemplate`, so a shared prefab would have been a
guess. The themed page keeps its own icon size (24 px at `MarginLeft` 8, `MarginTop` 7), and a test pins it. The
same step fixed the left column of the kingdom screen (its bottom
margin is 128 now, so it stops above the Home button), made both columns reset when a kingdom is chosen, gave the
hover of a marked assassin its line, and made the Normal tier colour pure white.

Finding 2 (PY step). `--apply` wrote 1140 roles, where 1134 were written before. The six new rows are the three
husk overrides (`taom_spider_brood_forest`, `taom_spider_brood_brown`, `taom_spider_brood_pale`: medium, beast) and
the three riders of `characters/spider_creature.xml` (`taom_spider_creature` and `taom_spider_rider_brown` light,
`taom_spider_rider_pale` medium, all beast riders). No existing row changed. `--check` exits 0 with 0 problems and
prints the two NOTE lines (27 tournament sets, 8 Fords of War riders). `python -m unittest tools.tests.test_troop_roles`
passed (143 tests at that step; 147 after the closing pass and slice 2). The same step tightened the override rules (a beast rider or machinery override needs the mount row that gives that
function; a beast override needs a character whose role is fixed by a race or a mount row), the pike and non-shooting kit rules and the mounted skirmisher rule, and made the
tool parse each file once a run.

Validation. The implementers ran filtered tests only. The main session ran both full suites after the fix pass and
again after the closing fixes and slice 2 of #1671 (2026-12-01). The last run of that pass: the C# suite gave 51002 passed, 9
skipped and 1 failed (the language rows test `EveryLanguage_DeclaresARowForEveryEnglishKey`, red until the project
lead's language pass), and the Python suite (`python -m unittest discover -s tools/tests -t .`) ran 13656 tests, OK,
skipped=14. The run after the fix pass alone gave 50989 passed and 13652 tests.

## Root-cause pattern

The two findings share one habit: a check proved the thing it was written next to and was never pointed at the
thing the player or the game reaches. The prefab tests looked at the file the author edited; the role tool's tests
looked at the troop files the author read. In both, the doc repeated the same assumption, so reading the doc
back confirmed it.

## Why the build's own checks missed these

- The UI tests, the prefab gates and the doc all named `EncyclopediaUnitTreeNodeItem.xml`. No gate lists which
  prefab the game loads for a given page, so none could disagree.
- The role tool's tests named the tournament and Fords of War characters the author had in mind. A character of
  `characters/spider_creature.xml` or `characters/creature_bandits.xml` was in none of them.
- The review found finding 1 through the outside review and a read of the prefab, and finding 2 through two lenses
  and an outside refute pass; each was then confirmed by reading the generated file and the prefab. This file does
  not record which individual lens missed which finding: the lens reports hold that.

## Left open

- FOLLOW-UP (#1671): the in-game look is owed. The role code and the A in the tier colours on the themed troop page's
  cards, the hover with its assassin line, the left column stopping above the Home button, both columns going back
  to the top when a kingdom is chosen, and how the font size 16 and the width formula fit the 24 px holder.
- FOLLOW-UP (#1671): the language pass is owed for the new keys and for the edited English default of
  `taom_troop_roles_mcm_player_formations_hint`; `LanguageFileCoverageTests.EveryLanguage_DeclaresARowForEveryEnglishKey`
  stays red until then.
- FOLLOW-UP no issue: a gate that maps each swapped movie to the prefab the game loads is not built. The per-feature
  test now loops over both card templates, and a new swap of a page would need the same loop. A general gate waits
  until a second feature hits this.
- The Fords of War riders and the tournament sets stay without a role by the maintainer's word (a Fords roster may
  differ from the campaign). The NOTE lines keep that visible.
- The closing pass after the fix re-review changed the role tool, so a no-weight mount row ridden only by an exempt
  character is no longer counted as ridden, and such characters stay out of the fixed table. `--check` still exits 0.

## Second review (2026-12-01): conditional rows that the worksheet's moves left behind

The second deep review ran on the whole change after slice 2, the maintainer's worksheet and his four decisions. Its
outside reviewer reported one HIGH finding, and the cross-examination confirmed it at MEDIUM: nothing crashes, and
the lost bonuses are 5 to 10 percent under a condition. It is written up here because it reaches players and
because its cause is one this project has recorded before (a rule that moves, and a list nobody walked).

**Finding.** A culture row's `conditional` entry can carry a `functions` filter, and the game matches it by exact
function (`ConditionalRow.AppliesTo`, called from `TroopRoleResolver.AddMatching`). #1671 added specialised
functions and the worksheet moved 311 troops into them by hand override. The filters still named the functions of
before. A comparison of the generated role file on trunk with the tree's showed 57 troops in 12 cultures outside a
row of their own culture: Dale's four bowmen, longbowmen now, lost the plain, snow and siege rows that name bowman
and crossbowman; Gondor's six pikes and three shieldbearers lost the shield wall row; seven Rhun cataphracts lost
the steppe row; and so on. In five kingdoms the troops that fell out were the kingdom's own legendary role.

**Root cause.** The step that applied the worksheet was scoped to three blocks of the hand file (the tiers, the
overrides and the assassin list). No step asked which other lists name functions. The same change had widened two
filters by hand (pike for Isengard, charioteer for Rhun), which shows the mechanism was known and handled case by
case. No gate read the filters: the word "conditional" was not in `tools/troop_roles.py`. No shipped-data test
resolved a troop under mission conditions, so no test could fail.

**Fix.** Sixteen culture rows name the specialised functions of their family (archers: bowman, longbowman,
hybrid_archer; the shield line: line, guard, spear, pike, shieldbearer; riders: cataphract, outrider and
mounted_skirmisher beside the cavalry functions the row had; Cardolan's plain row also names melee_cavalry, so its
three knights keep it). Forty-nine troops have their row again. Eight troops that changed to a role of another kind
(seven to shock, one to skirmisher) stay outside, on the maintainer's word of 2026-12-01. A second comparison with
trunk showed no troop with a row it did not have before.

**Prevention.** `python tools/troop_roles.py --check` has a new problem line (`conditional_filter_problems`): a
filter that names a source function of `FUNCTION_SOURCES` and leaves out a specialised function that a troop of the
culture or its bandit pair has. Before the data fix it printed 20 problems on the shipped files; after it, none.
`ShippedConditionalRowsResolveTests` resolves fourteen shipped troops under the condition of their culture's row
and three of the eight outside it. The check cannot see a move between two functions a kit gives (Cardolan's knights)
or a move to another kind of role: the lesson in `docs/reviews/lessons/data-content-cultures.md` covers that part.

**Other fixes of the second review, none above MEDIUM.** The role tool's parse cache was keyed on a file's time
and size, so a rewrite of the same size inside one step of the disk's clock served the old tree, and one test
failed in 19 of 300 runs of the reviewer; the cache now holds a digest of the bytes, a test rewrites a file with the
same size and time, and the test file passed 40 runs of 40. An override row that is not a table is a problem line in
place of a traceback. The formations hint said that beast riders keep the engine's split; they form up in Heavy
Cavalry in a field battle. `WarMachineMountReader` counts a `classifier` block that is not an object as one skip.
Stale notes and comments were corrected (the `_cultures` and `_assassins` notes, the trial roster's comment, the
Charioteer summary, the translator notes, the feature map row, the owed check ranges, and the engine's rule for the
Begin button, which the doc had stated loosely).

**Validation of the final tree.** The C# suite (`dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=`) gave 51042 passed, 9 skipped and 1 failed (`EveryLanguage_DeclaresARowForEveryEnglishKey`, expected until the lead's language pass). The Python suite ran 13679 tests with 2 failures and 14 skipped; both failures are `LiveArmoryTests` of `test_apply_dwarf_chariot_armory`, which fail on this base because the live Armory holds a chariot manoeuvre edit whose tool change is trunk commit c59fb8173, taken by the merge that follows this commit. `python tools/troop_roles.py --check` printed 1140 troops with a role
and 0 problems. Nothing was seen in a game.

- FOLLOW-UP (#1673): eight points the second review left open, four of them decisions of the maintainer (bandit
  rows whose conditional entries differ from their parent's, a guard with a launcher, a charioteer with a thrown
  weapon and the assassin's missile part, the stamina line against the cap).
