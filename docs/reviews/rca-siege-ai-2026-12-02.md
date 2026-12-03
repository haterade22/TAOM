# RCA: siege AI review (#1688, #1689), 2026-12-02

## Top-line

Three features went to one tier 1 review before any commit: home defence and relief awareness
(`ArmyTargeting`), longer sieges (`SiegeClock`) and fort production (`FortProduction`). The review had two
blind Gemini 4 Neon runs, lenses 5, 2, 7 and Tooling, a cross-examination, then lenses 1, 3, 4 and 6 as the
second wave. One HIGH was confirmed. Nothing reached a player: the code was not committed and not deployed.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The siege clock did nothing in a co-op campaign. It transpiles `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical`, and BannerlordCoop has a prefix on that method that returns false and answers from its own `AiSiegeAssaultReadiness.Evaluate`. Two docs said that Coop patches neither target. | Another mod replaces the method | The design agent searched the Coop source with about ten names in one pattern and `head -30`. The cap cut the list before the one hit that mattered, and the empty result became a sentence in two docs. | `Patch184_CoopSiegeClock` changes Coop's own copy. The gate `CoopReplacedTranspilerTargetTests` compares every TAOM transpiler target with every bool prefix in the installed Coop DLLs. |
| F2 | MEDIUM | With an own fort under siege, the weight for a target in a foreign theater rose from 0.35 to 1, so the target abroad gained a factor of 2.9. Both outside runs rated it HIGH. | A neutral value is a raise for a damper | "Switch the factor off" was written as "use 1". For a factor below 1 that is a raise. | The theater factor is `Math.Min(1, ...)` while a home siege is open, with a test on a foreign and on a home theater. |
| F3 | MEDIUM | A player who sets Home Defence Priority above 3.0 got 3.0 for a besieged fort, less than for a fort in peace. | An assignment in place of a floor | The config value was compared with the MCM default and not with the MCM range. | The higher of the two wins; tests at both ends of the slider. |
| F4 | MEDIUM | The relief army patch, the score context factory and the lifecycle behaviour had no tests. | Test gap | The service had a full suite, and the boundary classes looked like wiring only. | Tests on bare engine objects (`TAOM.Tests/Infrastructure/BareMap.cs`) and through the container. |
| F5 | MEDIUM | Two test classes ran engine code without `RequiresGame`. | Test gap | They pass on a machine with the game. | The category on each. |
| F6 | LOW | An index of besieged forts, filled by siege events, went stale when the clan that holds a besieged fort changed its kingdom. | Cached state with a missing event | The index listened to the events of a siege, and the owner's kingdom is a second input. | The index is deleted: `SiegeSituation` reads the kingdom's forts live, and the factory keeps one answer for one party and hour. |

The other LOW findings (backlog rows, stale text on the Mordor card, counts in docs, the culture file that the
simulator reads, pins for four feats) are fixed in the same change. Refuted, with the line that shows it: the ration test
without the two perk factors (the engine has the same blind spot, `SettlementHelper.cs:555`), the port query (a
copy of the engine's own `GetDistanceScoreForDefending`; the branch is gone, since TAOM refuses the naval DLC), the null guards
(the engine dereferences the same chain first), the sally read as an assault (a party in a sally never reaches the
scoring, `AiPartyThinkBehavior.cs:65`), and the attack bonuses that stay on (the decision names three factors).

## Root-cause pattern

F1 is the fourth recorded case of an engine method that TAOM and Coop both change (#1141, #1343, #1475). Each time a
person or an agent had to remember the search. `evidence-over-claims.md` C4 already says that a capped result proves nothing,
and the agent had that rule. A rule that was loaded and did not hold needs a machine check, so the prevention is a gate. The gate
covers transpilers. For a prefix or a postfix on a method that Coop replaces, the search by hand stays the rule
(`.claude/rules/harmony-patches.md`).

F2 and F3 share a cause: a constant replaced a value that can lie on either side of it. A floor is `Max` and a cap is `Min`.

## Why each agent missed these

- **The design agent** wrote a claim of absence. Such a claim cites no line, so nobody who checks cited lines reads it again.
- **The builders** had no test that combined a home siege with a foreign theater, or with a slider above 3.0.
- **Gemini** found F2 to F6 blind. Its first packets held no Coop source, so it could not see F1. With the public Coop files in
  the cross-examination packet it confirmed F1 as HIGH.
- **Lenses 5 and 2** read the engine side. F1 came from the lead's search of the Coop checkout for the one method name.
- **Lenses 1, 3, 4 and 6** ran after F1 to F6 were known. Their result is simpler code with equal behaviour: an interface, two
  snapshot types, a copied distance function and four config methods are gone.

## Left open

- FOLLOW-UP no issue: `ResolvedRescueRadius` and `ResolvedDefenderMultiplier` in `ArmyTargetingService` validate values that the
  config provider has already validated. That code is older than this change and gives the right result.
- UNVERIFIED: a camp whose leader changes without a battle can leave `Settlement.LastAttackerParty` on the old leader
  (`BesiegerCamp.cs:214-218`). The repair runs after a battle only.

## Lessons

[harmony-il.md](lessons/harmony-il.md): "A transpiler on a method another mod replaces changes a body that never runs".
