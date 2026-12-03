# RCA: target ladder review (#1688), 2026-12-02

## Top-line

The target ladder weighs each siege and relief of the campaign AI by the kind of move, the fort's rank, its goods and
its danger. It went to a tier 1 review before any commit: two blind Gemini 4 Neon runs and lenses 5, 2, 7 and Tooling,
then, after one HIGH, lenses 1, 3, 4 and 6 and a convergence pass. Nothing reached a player: the code was not
committed and not deployed.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The gate `fort-values` runs when `clans.xml`, `spclans.xslt`, `spcultures.xslt` or `taom_spcultures.xml` of the checkout changes, and its check read those four files from the installed TAOM module. An edit of a clan's kingdom passed the gate, and the shipped `fort_values.json` kept the old home realm, so that realm would not have retaken its fort. After a deploy the gate turned red in the next commit, of another session. | A gate that reads another tree than the one it judges | The generator reused the loaders of the simulator. Their docstring said "the installed module, not the worktree, so a build in progress does not move the baseline", which was right for a study and wrong for a gate. The tests ran on the lead's machine, where both trees were equal in the fields that count. | `settlement_values.py` has one constant for TAOM's files, the checkout, and no loader can be given another. A test asserts that no required file lies in the installed module; two tests change one clan and one culture file and see the check fail. |
| F2 | MEDIUM | The defence of a village and of a fort not yet besieged fell to a quarter of its old score with the ladder on. Raids and patrols keep theirs, so a lone lord would rather have raided than defended his village. | A scale that moves one side of a comparison | `OverallScale` was chosen against raids for an attack on a castle. The simulator has no scenario with a village, since the engine offers none to an army. | `VillageDefence` 0.5, and a rule test that holds a village's defence between a raid and the relief of a castle at four distances. |
| F3 | LOW | A gathering army counted as a relief on its way to the fort where it gathered, whatever it was raised for. | Engine state read by name | `AiBehaviorObject` is the gathering fort until the army marches, and never the fort it will relieve (`Army.cs:663, 683, 727`). | The gathering arm is gone; a test pins that a gathering army does not count. |
| F4 | LOW | The private engine method behind the geography factor had no row in `ReflectionSiteBindingTests` and no pinned parameter types. | Rule not applied (`adapters.md` 5) | The builder wrote a binding test of its own in the feature's folder. | The row, the types, and an entry in `reflection-sites.md`. |
| F5 | MEDIUM | With the ladder off, no test held that the score context gets the real strength and not the inflated one. | Test lost in a move | The test of the old model held two facts, and its replacement held one. | The assertion is back. |
| F6 | MEDIUM | An owed in-game check and a feature doc told the player to look for an army that turns back for any fort up to 4 town gaps away. That number came from home defence alone; the ladder turns back for a crown or key fort and not for a standard one. | Text that a later change made false | The check file belongs to part 1, and nobody read it again when part 2 changed the rule. | Both texts hold the ladder's medians, measured over every realm in the simulator. |
| F7 | LOW | The travel term had no unit test, and a bad `home` field in the table gave no warning. | Test gap | The parity cases hold the term at legal values only. | Rows for zero, half way, the cut, NaN and infinity; a warning and tests for `home`. |

The severities are those after the cross-examination. It lowered F3 (the engine moves a gathering army off a fort when its
siege starts, `Army.cs:246-251`, so little of the case was left), F4 and F7. F1 is the Tooling lens's HIGH; both Gemini runs and
the cross-examiner rated it MEDIUM, and the higher one stands.

The other LOW findings are fixed in the same change: a context object built for raids the engine had already refused, an integer too
large for 64 bits in the table (an exception in place of a warning), stale contract comments, missing rows in the modder docs,
copied tests, and names that said "holder" for the realm that lost the fort.

Refuted, with the line that shows it:

- A missing guard on `MapFaction`: the engine reads `mapFaction.WarPartyComponents` first (`DefaultTargetScoreCalculatingModel.cs:126-133`).
- A NaN or infinite camp strength in `DefenderStrength`: no source of one was named, and the army then asks with its own strength.
- An infinite army strength and a missing clamp after `OverallScale`: the engine caps its ratio at 2 (`DefaultTargetScoreCalculatingModel.cs:282`).

Not applied: the Standards lens proposed an engine-free candidate interface, so that the 120 parity cases could run in CI. It
would add an interface and an object per candidate to a path that runs about 1e5 times per campaign day. `TargetScorer` and
`FortStanding` are boundary code, as `SiegeSituation` is, and `army-targeting.md` says so now. The parity cases need the game
and run before each commit on this machine.

## Root-cause pattern

F1 and F6 share a cause: a fact was right for the job it was written for, and the next job reused it without a new look. The
loader's source was right for a study of the installed game. The turn-back distance was right for home defence alone. Both were
in text that stated the limit, so a reader who asked "is this still true for the new use" would have seen it.

F1 has a sibling that is older than this change. `placeholder-weapons` (and `moduledata` through the same loader) reads one set
of excluded features from the installed module; with those rows removed no price changes today.

## Why each agent missed these

- **The builders** tested the generator on a machine whose installed module came from the same data.
- **Lens 5, lens 2 and lens 7** had no reason to open a Python loader; the Tooling lens found F1 by following the trigger list of
  the gate to the files that the command opens.
- **Gemini** found F1 in both blind runs and rated it MEDIUM. It also found F2, F3, F4 and F7, and the text half of F6 in other lines.
- **Lenses 1, 3, 4 and 6** found F5, F6 and the modder docs, and proposed the simpler code that is now in the tree.

## Left open

- FOLLOW-UP no issue: the "decided" feat mode of `settlement_values.py` has no effect since the four feats shipped. The next
  change of that file removes it.
- FOLLOW-UP no issue: the excluded features of `melee_catalogue.py` come from the installed module (above). No price depends on it
  today; the fix belongs to the next change of that loader.
- UNVERIFIED: the campaign speed with the ladder on. The check is owed in `tools/ingame_checks/1688.toml`.

## Lessons

[build-tooling-workflow.md](lessons/build-tooling-workflow.md): "A gate reads the tree that its trigger names".
