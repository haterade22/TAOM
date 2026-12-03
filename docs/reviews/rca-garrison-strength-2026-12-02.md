# RCA: garrison strength review (#1688 part 3), 2026-12-02

## Top-line

Part 3 gives every garrison a size limit by the fort's rank, cheaper pay, local recruits and a place by need, caps the size of
an AI army, and gives each culture garrison traits. It went to a tier 1 review before any commit: two blind Gemini 4 Neon runs and
lenses 5, 2, 7 and Tooling, then, after three HIGH findings, two cross-examinations by Gemini and lenses 1, 3, 4 and 6, and last
one convergence pass over the corrected tree. Nothing reached a player: no player build
held the code.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | AI lords carried off the men that the new wage relief pays for. `GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage` reads the pay budget as a number of men (`Round(budget x 1.5)`), whatever a man costs, and a lord of the owner clan takes the garrison down to it. Garrisons would have stayed near their old size (1.06 times in the simulator, not 1.63). `FindNumberOfTroopsToTakeFromGarrison` had the same fault in the lord's wish to come. | One budget that one engine reader counts in gold and another in men | The consequence ledger named both methods (row C6), and the simulator modelled recruitment alone, so no run showed the second level. | `KeepFactorTranspiler` raises the 1.5 by `1 / (1 - wageRelief)`, the model lowers the wish by the same factor. `garrison_sim.py` has both levels, and its `--check` fails when the median castle of a realm gains less than 1.15 times. A test pins the callers of both methods. |
| F2 | MEDIUM | Three tests asserted the old wage (65, now 55) after the relief went from 0.35 to 0.45. The Data flow and Engine lenses rated it HIGH (a red suite), the cross-examination MEDIUM (no player path). | Gates not run before the review | The number changed after the last full suite, and the review started on the filtered run. | `/deep-review` Step 0 asks for a green run on the exact diff. The full suite ran before the second wave. |
| F3 | HIGH | `garrison_sim.py --check` passed on incomplete data: with every Gondor fort gone, with half the owners unknown, with no crown rank and with no culture traits it printed "every rule holds". | A gate that judges what is there and not what should be there | The map of the day was complete, and the rules were written for each realm in the result. | `data_gaps` lists a fort without a realm, a ranked realm without a fort, a realm without a crown or a clan and an owner culture without traits, and the check then exits 2. The pass line prints the forts and realms it read. Tests break each input. |
| F4 | MEDIUM | Ten tests that make an `ExplainedNumber` or a campaign behavior had no `RequiresGame` tag. They fail in a run on reference assemblies. | Rule not applied (`tests.md`) | The tests run green on a machine with the game. | The tags. The rule was there. |
| F5 | MEDIUM | A bonus that falls with the rank passed the config check, so a hand edit could give a standard fort more men than a crown. | Range check without the order between keys | The weights had the order rule, the limit bonuses did not. | The three bonuses revert together when the order breaks, with tests at the edges. |
| F6 | MEDIUM | The simulator left out the size and wage traits that the cultures had before, and switched Ready Muster off with the feature. | A model that skips a term of the thing it models | Both were added to the C# side later than the first port. | The terms are in. An unknown `taom_garrison_*` trait stops the simulator with an error. |
| F7 | MEDIUM | The registry said that BannerlordCoop switches the engine's garrison behavior off, so that the lords' level has no effect in co-op. Its prefix returns `ModInformation.IsServer`: the server runs the behavior, and the patch is live there. | A patch read by its name (`DisableGarrisonTroopsCampaignBehavior`) | The file name was quoted and its one line was not. | The text is corrected, with a co-op check in `tools/ingame_checks/1688.toml`. |
| F8 | MEDIUM | With the garrison divisor of 30 alone, the new siege clock simulator failed its own gate (53 days for a median town). It took 400 and 200 men as a full garrison, a constant that this change makes false. | A second copy of a number that a feature now computes | Parts 3 and 5 grew in two worktrees. The Standards lens found it when it ran the one on the numbers of the other. | `siege_clock.py` takes the garrison and the food trait from `garrison_sim.py`, and its gate triggers on the same files. The median town siege is 46 days. |
| F9 | LOW | The weights postfix read the campaign clock and two dictionaries for each call, and it runs about 10,000 times for each campaign hour. | Cost in a hot path | The doc said "inside loops" and gave no count. | The daily tick clears the table, the last realm is kept, and the read is one dictionary lookup. |
| F10 | MEDIUM | `siege_clock.py --check` passed on a map that `garrison_sim.py` refuses (no culture traits, no ranks, no Gondor fort), and crashed without the distance cache, where it should say "not run". | F3 again, in the second reader of `live_realms` | F8 made the clock take its garrisons from `garrison_sim.py`, with `realms, _ =`: the gap list of F3 was dropped in the same wave that added it. | `load_forts` raises on a gap, so no reader can drop it, and the missing-data test is the one of the garrison simulator. Two tests. |

The other findings (LOW, and text) are fixed in the same change: old numbers in the model registry and in the in-game checks, the missing
rows of the translation backlog, the count of models that read the traits, the army cap's two floors in the player text, and three source-text
tests that a behaviour test made needless. Both reviews also asked for tests of the boundary methods; staged forts now run through the levy, the muster trait
and the army cap.

Not applied:

- The Standards lens asked to split `TaomPartyWageModel` to get it under its line baseline. That is a change of its own; this one added no line.
- The Efficiency lens noted that `garrison_sim.py` loads the map twice. FOLLOW-UP no issue: about 0.4 s of a gate that runs for a few commits a month.

## Root-cause pattern

F1, F7, F8 and F10 have one cause: a value or a name was read once, for the first use, and the second reader was not opened. The pay budget
has a second reader that counts men. The co-op patch has one line under its name. The full garrison had a second copy in a simulator, and
when the copy went, the gap list had a second reader.

## Why each agent missed these

- **The design run** listed every engine reader of the budget with file and line, and the build took the list as "covered" because the
  first reader was covered.
- **Gemini's two blind runs** did not find F1: the engine's code never leaves this machine, so they saw only TAOM's side of it. They found F2 and F4 to F6
  and most of the text findings.
- **Lens 5 (data flow) and the Tooling lens** found F1, the first by a walk from the wage line to each engine method that reads the
  budget, the second from the simulator's word "settles". The Tooling lens broke the inputs of the check and found F3.
- **Lens 1 (standards)** opened the one line of the co-op patch (F7) and ran the siege clock on the new garrisons (F8).
- **The convergence pass** gave both simulators the same broken maps and found F10, and that the gate `garrison-sim` did not run for a
  change of the wars. Its other findings were sentences that named the state before the second wave. It confirmed that all 24 findings
  of the two blind Gemini runs are out of the tree.
- **The second cross-examination** confirmed F3 as HIGH and named two inputs that still pass: a culture file without any garrison trait, and
  ranks without one key fort. Tests of the shipped data hold both (`GarrisonTraitDataTests`, and `TierTableTests` in
  `test_settlement_values.py` for the key forts of Rohan and Gondor), so the simulator does not repeat them.

## Left open

- UNVERIFIED in game: the garrison sizes and the strength of the field parties in a long campaign. The war ledger's garrison and kingdom lines are
  the check (`tools/ingame_checks/1688.toml`).

## Lessons

[gamemodels-services.md](lessons/gamemodels-services.md): "A budget has a unit for each reader".
