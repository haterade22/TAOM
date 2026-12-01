# RCA: the beast's charge (2026-11-30)

The change gave the beast function a charge trait and set the numbers of the three beast rows (#1649). Its first
version was data only. The review ran before any commit: one outside run and two lenses (data flow, ModuleData).
The outside run found two HIGH defects that both lenses missed, and each was confirmed in the code. Nothing reached
a player.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH | The charge's damage did nothing for a troll. `ApplyDamageScaling` runs after `ApplyDamageAmplifications`, and there Troll Strikes replaces the damage of a listed troll's strike with a fixed roll of 50 to 70 (`TrollStrikeService.StrikeDamage`). The data note, the doc and the owed game check all said a troll's swing takes the charge, and the `charge=` count would have risen for a blow whose damage did not change. | A trait on a troop whose blows another feature owns | The builder sorted a troll's attacks into "through the damage model" and "written directly" and stopped at the first override that the trait uses. Seven of the eleven beast troops are trolls, and nobody read the other overrides of the model for a troll's monster id. Both lenses were told the charge acts on "a troll's own swing" as the intent and traced the row to the service, where it is correct. | The doc and the data note now say what the charge acts on and what it does not, and the game check no longer uses `charge=` as proof for a troll. The charge then moved off the beast function onto the four war beast troops, so a troll has none. Lessons entry: [gamemodels-services.md](lessons/gamemodels-services.md). |
| 2 | HIGH | The row's `knockdownChance` of 0.3 answered before Troll Strikes' own knockdown rule in `DecideAgentKnockedDownByBlow`. On a running troll's blow it could skip the heavy fall, floor a man whose shield took the blow, and floor a victim on the list of those that are never floored. | Order of verdicts in a shared model override | The comment on that override says each rule declines the others' hits, which was true while no troll had a role charge. The builder chose 0.3 by analogy with the berserker row and did not read the chain the roll joins. | No troll has a charge, and the war beast troops' charge has no knockdown roll; a test resolves each shipped beast and asserts both. |
| 3 | MEDIUM | `dismountPercent` 50 on the beast row did nothing: `Patch48_SpiderHitDismountGuard` takes the dismount flag off every blow on the rider of a creature mount. It also put "Resists being unhorsed" on a troll's page. | A trait with no effect | The builder read the engine's dismount rule and not TAOM's own patch on it. | Removed, with the reason in the doc and an assertion in the test. |
| 4 | MEDIUM | The new doc section stood inside the "Current Values" table and cut it in two. | Doc | Inserted after a row by line number. | Moved below the table. |
| 5 | MEDIUM | The two new tests read the raw rows, not the profile the game resolves, and did not pin the knockdown chance. | Test oracle | Written against the file the change edits. | One test resolves five shipped beasts through the config provider and the resolver. |
| 6 | LOW | Three loose statements: a mumak's top speed (5 m/s; one run shows 6.5), the troll's recovery under the first stamina row (0.595; Stamina holds it at 0.7), "twice the threshold" (the resistance doubles, not the threshold). | Doc | Written from memory of a read, not from the line. | Corrected. |

The Gundabad banner's charge aura now reaches the Gundabad mountain troll, which both lenses reported. The
maintainer keeps it (2026-11-30).

After these findings the maintainer asked for a charge on the trample, which the first version did not have
(`TroopRoleHooks.TrampleCharge` and the shared trample task). A second wave reviewed that part: three lenses and
two outside runs.

## Findings of the second wave

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 7 | HIGH | In a Fords of War match the trample took the charge twice (1.3 times 1.3), and the count doubled. There `FordsScriptedBlows` sends every creature blow through the damage model, where the rider's charge already acts; the new hook added it again in the task. The hook's summary and the doc said the blow never reaches the model. | A feature outside Troop Roles on the same seam | The builder wrote the hook one hour after finding 1 and repeated its mistake: `CustomAttacksUtils.TakeDamage` was read to line 240 and not to the Fords call at line 304. The feature doc's own paragraph on scripted blows was already wrong about Fords. | The hook answers 1 while a Fords match is live, with a test; the doc paragraph is corrected. Two lenses and both outside runs found it, because their briefs asked for every step between the task and the victim's health. |
| 8 | MEDIUM | A troll's page showed "Charge: up to +30% melee damage", false for a troll. | Player-facing text | The describer prints every trait of the profile; the builder had removed the dismount line for this reason and left the charge line. | The charge moved to the war beast troops. |
| 9 | MEDIUM | The hook read the rider's speed before it knew the troop was a beast, once for each victim; it counted a charge and no call; the test class built engine characters with no `RequiresGame` tag; nothing pinned the call in the task. | Hook cost, telemetry, tests | First draft. | The task asks once a trample; the speed is read last; a call is counted with the charge; the tag and a source pin are added. Outside a Fords of War match a victim that blocked with a shield takes no charge, as the damage traits decline a blocked blow. |

## Root-cause pattern

Findings 1, 2 and 3 are one mistake: a trait was put on a new kind of troop after a look at the trait's own seam
only. A troll and a war beast are the troops with the most features on the same seams (Troll Strikes, Brute Force,
the creature mount guard), and each of those features answers after or before the role trait in a shared override.
The RCA of the same day on the beast role ([rca-troop-roles-beasts-2026-11-30.md](rca-troop-roles-beasts-2026-11-30.md))
has the same shape from the data side: a rule reached fewer characters than its author listed.

## Why each reviewer did or did not see findings 1 and 2

- The outside run read both damage models whole and followed a troll's blow through every override.
- The data flow lens traced each changed row forward to its readers, which are all in Troop Roles, and stopped there.
  Its brief stated the troll's swing as the intent, so the premise came back confirmed.
- The ModuleData lens checked the file, its schema and the gates.

## Left open

- A troll has no charge, by the maintainer's decision of 2026-11-30.
- No game run had a troll, a mumak or a war elephant on the field (step 16 of the feature doc).
