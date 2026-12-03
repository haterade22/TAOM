# RCA: the refresh of the deep review, and the job that repeats it (2026-12-03)

**Summary.** The change rewrote three lenses of `/deep-review`, its tier table and its reviewer, added three C# gates and one tool, and built
a scheduled job that does such a refresh by itself. Four reviewers read it before the commit: lens 5, the Tooling lens, a critic of the texts
and Gemini. They reported 61 findings, with overlap. Seven were HIGH, five of them in the failure paths of the scheduled job. All were proved
in the code or by a run before they were fixed. Nothing had been committed or registered.

## Findings

| # | Sev | Finding | Category | Found by | Why missed | Preventive action |
|---|---|---|---|---|---|---|
| 1 | HIGH | `review_refresh.py`: a run whose push or `gh` call failed once could never publish; each retry stopped at "nothing to commit" | Retry not repeatable | Tooling, Gemini | The test fakes of `gh` and of the commit check always succeed | Each outside step fails once in a test, and the second try must end with one pull request |
| 2 | HIGH | After one stop, the stop's text with a local path went into the public pull request text, whose own check then refused it on every later run | Diagnosis mixed with output | Tooling, Gemini | No test ran the real `check_public_text.py` on a run that had stopped before | Stops live in the state, never in what is published; the real check runs in the test |
| 3 | HIGH | A replay that never ran, because the model's usage limit answered, counted as "missed" and passed the gate | A gate that reads silence as a result | Tooling | The exit code was 0 | A model answer counts only with its closing line |
| 4 | HIGH | The editor model could change a script and then run it, and `git log --output` and `git grep -O` write and execute | Rights wider than the text said | Tooling | The allow list was read as names, not as what each command can do | Scripts run from the main checkout; `git grep` is gone; the text says what the gates execute |
| 5 | HIGH | A branch whose pull request was closed stopped the job for good, in silence | No way out of a waiting state | Tooling | "The branch exists" was read as "it waits for a merge" | The job waits for an open pull request, not for a branch |
| 6 | HIGH | The tier table lost "a mission or campaign tick", so a daily handler for all towns would get no engine or cost lens | A cut without a check of what it carried | Critic | The new row lists rates, and a daily tick has none of them | The row names ticks again; a cut line is checked against the incidents that made it |
| 7 | HIGH | The reviewer's new rule "a HIGH names the path of a player" lowered every broken gate below HIGH | One rule against another file's rule | Critic | The rule came from the calibration section and was not read against the Tooling lens | The rule names gates and writers too |
| 8 | MEDIUM | Lens 2 said that tests prove the binding of a patch. No test read the parameters of a patch method, and the target test resolved one target for a class whose methods name their own | A gate credited with more than it reads | Critic | The name of the test was taken for its scope | `HarmonyPatchParameterBindingTests`, and a target for each method |
| 9 | MEDIUM | "Sprite names are a gate now" was true for prefabs only | The same | Critic, Data flow, Gemini | `data_gates.py` said so in a note that nobody read | The gate reads `GetSprite("X")` in C#; names in constants stay a check by hand |
| 10 | MEDIUM | The renamed lens got no credit in the yield report, and `/improve` and three documents kept the old names and the old tier text | A rename without its consumers | Data flow, Critic, Gemini | `stale_names.py` finds identifiers, not prose names | `test_deep_review_names.py` holds the table, the lens files, the workflow and the report equal |
| 11 | MEDIUM | The lens told reviewers that every patch on a mission needs `FirstMission` | A rule wider than its reason | Data flow, Critic | The reason (`MovementOrder` reads `Mission.Current` in its static constructor) was dropped while the text was shortened | The text gives the reason |
| 12 | MEDIUM | A record with an older date that reaches trunk later would never be read by a refresh | A date used as a position | Data flow | The doc said "read twice, never lost" and no test merged a late branch | The record names the trunk commit it read |
| 13 | MEDIUM | Two new data gates had no row in `data_gates.py`, so an edit of the live map would not start them | A gate nobody starts | Data flow | The lesson existed (`build-tooling-workflow.md`, "A new gate gets its `data_gates.py` row") and was not read | Both rows |
| 14 | MEDIUM | Three statements in the new cost section had a wrong source or a hypothesis as a fact | Numbers joined under one header | Critic | Each number was right by itself; the header gave all of them the same origin | Each number names its origin |

The rest was LOW or a second report of the same fault. Not fixed, with the reason: none.

## Root cause pattern

Twelve of the fourteen have one shape: **a sentence or a check was trusted by its name.** A gate is credited with the class in its title
(8, 9), a test fake with the behaviour of the real program (1 to 3), an allow list with the harmless meaning of a word (4), a branch name
with a state (5), a short rule with the reason that was cut from it (6, 7, 11). The lenses that this change wrote ask exactly for that: "a
fake that is kinder than the engine", "a scan that reads less than the engine reads".

## Why each reviewer missed what others found

- **Lens 5** does not judge failure paths of a script, so findings 1 to 5 are outside its task.
- **Tooling** does not read rule texts against each other, so 6, 7, 11 and 14 are outside its task.
- **The critic** got the texts and the C# gates only, not the pipeline.
- **Gemini** reported 1 and 2 as MEDIUM and did not see 3 and 5, which need a run over several days.
- **The author's own toy run** was one good run from start to end. It proved the good path and nothing else.

## What is codified

- `docs/reviews/lessons/build-tooling-workflow.md`: two entries of 2026-12-03.
- Machine checks: `HarmonyPatchParameterBindingTests`, the per-method target in `HarmonyPatchBindingTests`, `GetSprite` literals in
  `PrefabSpriteTests`, `test_deep_review_names.py`, two rows in `data_gates.py`, and the failure tests of `test_review_refresh.py`.
