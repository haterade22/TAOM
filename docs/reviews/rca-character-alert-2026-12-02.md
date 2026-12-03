# RCA: Character alert (#1685), 2026-12-02

The deep review of the Character map badge fix found one MEDIUM defect that repeats a recorded cause: the adapter reached two private engine fields by name and added no rows to the reflection binding gate. Lens 2 (engine compatibility), lens 5 (data flow, as LOW) and both Gemini runs reported it, and it was fixed before the commit. Four LOW findings (wiring coverage, a weak source pin, a doubled session counter, doc errors) were fixed and proved by their tests; they need no RCA of their own.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | MEDIUM | `CharacterAlertAdapter` binds `ViewDataTrackerCampaignBehavior._isCharacterNotificationActive` and `_numOfPerks` with `AccessTools.FieldRefAccess` by literal name, with no `ReflectionSiteBindingTests` row and no `reflection-sites.md` row. An engine rename would turn the fix off (one warning, `result=fail` in game) with every offline test green. | Adapters / engine reflection | The adapter was drafted by an outside model from a copied packet. The packet held `adapters.md`, which did not state the rule; the rule lived only in `lessons/adapters-taleworlds-api.md` (#646). Applying the draft, the orchestrator checked the API names against the engine but not the offline gate. | One line in `.claude/rules/adapters.md`, which loads with every adapter file and goes into every outside packet that copies the adapter rules. |

## Repeat of a recorded cause

`docs/reviews/rca-animalia-2026-09-23.md` F3 (#646): `MonsterSizeCatalogAdapter` reached members by name with no binding-gate rows. Its prevention was the lessons entry and a lens 2 check. The lens 2 check worked here: it caught the repeat in review, before any commit. The gap was upstream, at authoring time, where only the lessons file carried the rule.

## Why each agent missed these

- **Kimi (drafting, two rounds):** its packet had no copy of the lesson and no rule file that named the gate.
- **Codex blind review (before deep review):** its five findings covered outcome lines, the manifest, tests and wiring; it did not report the missing rows. Its prompt names the rule files for the changed paths, and `adapters.md` did not carry the rule.
- **Lens 2, lens 5, Gemini runs 1 and 2:** caught it.

## Feedback memories to codify

None. The rule goes in `.claude/rules/adapters.md` and the lessons entry, where ADR-011 routes it.
