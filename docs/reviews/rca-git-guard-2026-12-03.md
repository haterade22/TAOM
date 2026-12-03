# RCA: the git guard, #1706 (2026-12-03)

**Summary.** The two git hooks answered `ask` and held unattended sessions. The change gives them an undo point
([git-guard.md](../features/git-guard.md)). The first design also refused calls in a shared checkout and calls whose folder could not be
read. The maintainer cut that on the same day: only the deletion of the GitHub repository is refused, every other git call runs. An architect attacked the plan before the build, and the Tooling lens read the built code. The
plan review gave ten corrections. The code review found six HIGH faults in the first version, each with a run that lost work. All were fixed
before the first commit.

## What happened before

| Fact | Number |
|---|---|
| `ask` answers in the transcripts of seven days | 149 |
| from the two git hooks | 135 |
| on 2 and 3 December (UTC) | 84 |
| median wait, longest wait | 190 s, about 9 hours |
| approved without reading | all, by the maintainer's word |

The fault held this very session too: at 00:45 a command that only printed how the reader sees such text met the old hook, and the session
stood until 08:01. Two subagents stopped the same way that night.

**Why it stayed so long.** The hooks were written for a person at the keyboard (2026-05 and 2026-08). The rules for unattended runs then told
the agents to hide such text in script files (`working-discipline.md`), so the prompt taught a way round itself. No count of the answers
existed until somebody asked.

## Findings of the code review

| # | Sev | Bug | Category | Found by | Why missed | Preventive action |
|---|---|---|---|---|---|---|
| 1 | HIGH | `reset --hard HEAD`, or any call with `2>&1`, passed the refusal in a shared checkout: every word that was no option counted as a named file | Words read without the verb's grammar | Tooling | All my tests used the bare form. Of twelve real hard resets, seven carried an operand or a redirection | Only `checkout`, `restore` and `rm` name files; redirections are dropped first |
| 2 | HIGH | `add -A 2>&1` passed a shared checkout with no list | The same | Tooling | The same | The same, and a path that starts with `:` means the whole tree |
| 3 | HIGH | `git stash -u && git stash drop` lost everything: with no stash yet, nothing was saved | A guard placed on the wrong condition | Tooling | The test dropped a stash that existed | The work tree is saved for `stash drop` too |
| 4 | HIGH | `/tmp/x` was joined to the current folder, so the wrong repository was saved | A library's answer changed with its version | Tooling | `os.path.isabs("/tmp")` is False on Windows since Python 3.13 | `join_dir` takes a leading slash as absolute; `cygpath` gives the real folder |
| 5 | HIGH | A call inside `eval`, `cmd`, `pwsh -Command`, `sudo` or `"$( )"` counted as plain text | A reader that sees less than its sibling | Tooling | `_shellwords` has a reader for runners, and I did not look for it | Each of them is read, and refused when its folder is unknown |
| 6 | HIGH | `clean -ffd` deletes nested repositories, which the undo point leaves out | A limit applied to one verb only | Tooling | The refusal named `worktree` | It covers `clean` with two `f` |
| 7 | MEDIUM | A rename in the work tree could make an undo point that held nothing | A parse of half a field | Tooling | `status -z` puts the old path in the next field for either column | Both columns are read, with a test |

Findings 1 and 5 are about refusals that no longer exist. Their reading stays, because it now decides what the undo point holds.

## Root cause pattern

Five of the seven are one fault: **the tests used the shortest form of each command, and people do not.** The recorded commands were at hand. I
counted whether the reader placed them, and not what the guard answered for them.

## Why the other reviewer missed them

The architect read the plan, before any code existed. Its ten corrections (a failed `cd`, `xargs`, the time of the index copy, staged content,
old branch tips) were all real, and each has a test.

## What is codified

- `docs/reviews/lessons/build-tooling-workflow.md`: one entry of 2026-12-03.
- `tools/test_hooks.sh` 5c2 fails when any hook answers `ask`.
- `tools/tests/test_gitguard.py`: 45 tests on real repositories, with the forms people use.
- `tools/permission_answer.py` with its test: Claude Code's own prompts. The probe for it showed that a hook can approve even `rm -rf /`, so it
  refuses each deletion that Claude Code asks about.
