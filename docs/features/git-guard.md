# Git guard

## Overview

Two Claude Code hooks watch for git calls that throw work away or stage everything. They no longer stop a session with an approval prompt. Before a call that discards work, the guard saves an undo point and lets the call run. Where it cannot save, or where the change may belong to another session, it refuses and tells Claude what to do instead. This is tooling: it changes nothing in the game.

## Why This Exists

- **Before:** `block-dangerous-git.sh` and `block-broad-git-add.sh` answered `ask`. Such an answer opens a prompt even in bypass mode, and the session, or the subagent, stands still until a person comes.
- **Measured on 2026-12-03,** from the transcripts of seven days: 149 such answers, 135 of them from these two hooks, 84 on the last two days alone. Half of the waits were longer than three minutes, the longest about nine hours. The maintainer approved every one without reading it, so the prompt protected nothing.
- **The reason in the old text** was "TAOM has no undo for it". An undo costs 0.04 to 0.2 s, so the guard makes one.

## Architecture

### Design Challenge

One command can hold many git calls in several repositories, behind `cd`, `-C`, a variable, `xargs` or `bash -c`, and the same words can be plain text in a message or in a script that goes into a file. The hook runs once, before the whole command.

### Solution Approach

- **Detection stays in Bash.** The two hooks find a possible call as before (`_shellwords.py commands --blind`), and over-report on purpose. Each verb that can discard work reaches the guard; the old patterns decide only when the guard cannot answer.
- **`_gitguard.py` answers.** It reads every git call with its folder (`_shellwords.git_invocations`), fills in variables that the command sets once to a plain path, drops redirections, and judges each call. It also reads what `eval`, `cmd`, `pwsh`, `sudo`, `xargs`, a `bash <<EOF` and a `"$( )"` run; there it knows no folder, so it refuses.
- **The undo point** is a commit that no ref names: the work tree with untracked files as its tree, HEAD as first parent, the staged state as second parent when it differs, and for a deleted branch or stash each tip as a further parent. It is built in a copy of the index, so the real index and the files do not change. One line for each goes to `taom-undo.log` in the repository's `.git` folder.
- **No ref,** because `git log --all` would show the points, and `tools/merge_live_file.py` searches that log for a merge base. Git keeps an unreachable new commit, and all that it reaches, for two weeks (`gc.pruneExpire`).

| Call | Answer |
|---|---|
| `checkout` of paths (with or without `--`), `checkout -f`, `restore` of the work tree, `rm -f`, `switch -f`, `reset --hard`, `clean -f` | undo point, then it runs. In a shared checkout with changes it is refused, unless a `checkout`, `restore` or `rm` names single files. A switch of the branch is no discard |
| `worktree remove --force`, `clean -ff` | undo point, then it runs. Refused when the tree holds another repository |
| `branch -D`, `update-ref -d`, `stash drop`, `stash clear` | undo point with the tips of all branches or stashes and their names, then it runs |
| `clean -x`, `reflog expire`, `reflog delete`, `update-ref --stdin`, `git prune`, `gc --prune=`, `repack -ad` | refused: no undo point can hold what they delete, and some delete the undo points |
| `add -A`, `add -u`, `add .`, `commit -a` | runs, with the list of paths beside the result. Refused in a shared checkout with changes |
| a discarding call whose folder cannot be known (a loop variable, `xargs`, `cd -`, `cd a \|\| cd b`, a function, `--git-dir`) | refused: name the folder literally |
| only text that names such a call | runs |

A checkout is **shared** when it is the main work tree of the project's repository, or of any repository with linked worktrees.

### The other gates

No hook of this repository answers `ask` any more (`tools/test_hooks.sh` 5c2). `validate-push.sh` and `check-graphify-usage.sh` refuse what they cannot judge in time. The commit gates that run out of time let the commit go with a note, because `.githooks/pre-commit` runs the same checks at the commit.

## Configuration

None. `TAOM_GUARD_SECONDS=0` is a test switch that makes the danger gate refuse each call it recognizes.

## Getting work back

```bash
tail -5 "$(git rev-parse --git-common-dir)/taom-undo.log"   # time, undo point, kind, work tree, command
git show --stat <undo point>                                # what it holds
git checkout <undo point> -- <path>                         # one file back
git show -s <undo point>                                    # for a branch or stash: each hash with its name
git branch <name> <hash>                                    # a deleted branch back
git stash store <hash>                                      # a dropped stash back
```

## Known limits

- Ignored files are not saved. A plain `git worktree remove` deletes them too, and no gate ever held that.
- Text that the same command writes before its own `git checkout --` is in no undo point: the hook runs before the whole command. The old prompt did not protect it either.
- A session that starts in a linked worktree runs the hooks of that worktree, so it keeps the prompts until its branch has this change.
- Claude Code has safety prompts of its own, for example for an `rm` with a variable. No hook removes those.
- A git call inside a script file is not seen, as before.

## Key Files

| File | Purpose |
|------|---------|
| `.claude/hooks/_gitguard.py` | The answers and the undo point |
| `.claude/hooks/block-dangerous-git.sh`, `.claude/hooks/block-broad-git-add.sh` | Find the calls and ask the guard |
| `.claude/hooks/_shellwords.py` | Reads Bash and PowerShell text |

## Testing

`python -m unittest tools.tests.test_gitguard` runs every row of the table on real scratch repositories: each kind of file comes back, the real index stays as it was, garbage collection keeps a point and the old branch under it. `bash tools/test_hooks.sh` pins that the gates and the guard recognize each spelling, sections 4d, 5c2, 7b, 7e and 7h.

## How to verify in game

Not applicable in the game: this is tooling. In a Claude Code session:

1. In a scratch worktree, change a file and run `git checkout -- <file>` through Claude. No prompt opens, and the result carries a `[git guard]` note with the undo point.
2. Run `git show <undo point>:<file>`: it prints the changed text.
