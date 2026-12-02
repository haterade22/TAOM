# RCA: first-use hints, consequence review (2026-12-02)

Issue #882, worktree `E:/repos/taom-ui-tour`, branch `feat/ui-tour-882`, uncommitted tree over `1d3c08db1`. After two
review rounds and two fix passes, a third review asked each outside model for the second and third order consequences
of the change: Gemini 4 Neon over the whole tree, Kimi k3.1-pro over the prefab change in a copied packet, Codex
gpt-6-astra over save data, the global hints option, settings and co-op. Each finding was checked against the
installed v1.5.7 source before any edit. Two HIGH findings and one graded down to MEDIUM were confirmed; all three came
from Gemini, and both earlier rounds missed them. A second wave of four lenses (1, 3, 4, 6) then checked the fixes.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|-----|-----|----------|------------|-------------------|
| C01 | HIGH | All three steps set `MouseRequired = false`, so no TAOM bubble showed its close button or the tutorial hints check box (`TutorialItemPanel.xml:38`, `:79` bind both to `@RequiresMouse`). The doc said the check box turns the tour off. | Engine contract read from a name | The builder read `MouseRequired` as "the step needs the mouse to complete" and never opened the bubble's prefab. No lens read `TutorialItemPanel.xml`: the scope listed TAOM files and engine C#, not the engine's own prefabs. | Screen steps set `true`, as every vanilla screen step does (`StoryMode.GauntletUI` steps); a source pin per step (`Step_MouseRequired_MatchesVanillaForItsContext`); the lessons entry below. |
| C03 | HIGH | The button step completes after the character page has finalized, so the empty element id reaches no listener; `TutorialScreenWidget` keeps the dead highlight frame and the next bubble draws its arrow to the closed page's button (`CharacterDeveloperVM.cs:842`, `ScreenManager.cs:520-521`, `TutorialScreenWidget.cs:132-138`). | Event order across a screen pop | Both rounds checked that the frame finds its target, not how it lets go. The release path crosses four engine types (system, view model, notification widget, screen widget) and no reviewer traced the pop order. | `CareerButtonHint.OnTutorialContextChanged` sends the empty id while the page still listens; a source pin; step 8 of "How to add a tour stop". In-game look owed (manifest `[[human]]` row). |
| C05 | MEDIUM (reported HIGH) | `GauntletTutorialSystem`'s constructor adds its global layer, then calls `GetTypes()` on every active assembly with no catch; a throw leaves `_currentCampaignTutorials` null with `_isInitialized` true, and `OnTick` throws on every frame (`GauntletTutorialSystem.cs:62-79`, `:97`, `:559`). Graded down: TAOM.Dependencies' `CollectAssemblyTypesShim` already swallows a `ReflectionTypeLoadException` except for an active Coop module's assembly, so the open cases are that assembly in single player, another exception type, or a shim that did not install. | Engine start owned by TAOM | Round 1 saw the orphan layer and left the guard to the maintainer as speculative. Nobody read `OnTick` against the half-built state, so the cost was put at "a layer nothing unloads" when it is an exception every frame. | `TutorialSystemAdapter` loads the same types first and does not start on a failure, with the assembly named in the engine check's fail line; a source pin on the order. |

Codex's MEDIUM items 5 and 6 (the global hints option is turned on beyond what the offer asked, and the game saves it)
were confirmed and fixed by telling the player in the offer text (decision `d-20261202131913-670b`). Gemini's C10b (the
system started at load with the hints option off) was fixed in `OnSessionLaunched`. Refuted or not applied, with the
line that settles each: Gemini C14 (`OwnsSaveData` is required by `ModulesWhoseBehaviorsPersistData_DeclareOwnsSaveData`),
Kimi 5 and 6 (`ElementNotificationWidget.cs:97-114`, `:138-146` size the frame and move it back), Codex 13 (a speculative
race, decision `d-20261202131913-65aa`). The accepted costs are listed in
[first-use-hints.md](../features/first-use-hints.md) "Not yet specified".

## Root-cause pattern

All three come from the same gap: the change starts and drives an engine subsystem that vanilla runs only in StoryMode,
and the reviews read the subsystem's C# entry points but not its full loop: the prefab it renders, the screen widget
that keeps state between steps, and its own tick against a partial construction. TAOM owned none of this code before
#882, so no trap sheet or lesson covered it.

## Why each agent missed these

- Lens 2 (engine compatibility) and Lens 5 (data flow), rounds 1 and 2: their briefs named the TAOM files and the
  engine types TAOM calls. `TutorialItemPanel.xml` and `TutorialScreenWidget` are reached only through the system, so
  neither was in a brief, and neither lens followed the frame after completion.
- Lens 7 (XML): reviewed the TAOM prefab change; the engine's bubble prefab was out of its scope.
- Gemini, rounds 1 and 2: asked for defects in the change, not for consequences; the consequence prompt sent it
  through the subsystem's loop.

## Feedback memories to codify

One lesson, in `docs/reviews/lessons/localization-ui.md`: when TAOM starts or drives an engine UI subsystem, read its
own prefab, its tick and its teardown, not only the calls TAOM makes.

FOLLOW-UP: no issue: the in-game looks for C01 and C03 are owed rows in `tools/ingame_checks/882.toml`, checked with the #882 game run.
