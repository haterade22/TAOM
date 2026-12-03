# Git guard

## Overview

No hook of this repository asks a person, and almost none stops a git command. `block-dangerous-git.sh` refuses one thing: a command that deletes the GitHub repository. Every other git command runs. Before one that discards work, the guard saves an undo point when it can. A second, small part answers the prompts that Claude Code itself would show in bypass mode, so a session can work the whole night with nobody there. This is tooling: it changes nothing in the game.

## Why This Exists

- **Before:** two hooks answered `ask` on git calls that delete or stage much. Such an answer opens a prompt even in bypass mode, and the session, or the subagent, stands still until a person comes.
- **Measured on 2026-12-03,** from the transcripts of seven days: 149 such answers, 135 of them from these two hooks. In the night to that day four sessions stood still until 08:01, 29 hours together.
- **The maintainer's rule, 2026-12-03:** sessions delete work all the time in a cleanup, and he approved every prompt unread. So only the deletion of the GitHub repository is refused, and nothing interrupts a session that runs at night.

## Architecture

### Design Challenge

One command can hold many git calls in several repositories, behind `cd`, `-C`, a variable, `xargs` or `bash -c`, and the same words can be plain text in a message or in a script that goes into a file. The hook runs once, before the whole command. Claude Code has prompts of its own, which a hook can answer, the one before `rm -rf /` included.

### Solution Approach

**`block-dangerous-git.sh` and `_gitguard.py danger`**

| Call | Answer |
|---|---|
| `gh repo delete`, or a DELETE on `repos/<owner>/<name>` itself through `gh api`, `curl` or PowerShell | refused, also inside `eval`, `sudo`, `bash -c` or `pwsh` |
| `checkout` of paths, `checkout -f`, `restore`, `rm -f`, `switch -f`, `reset --hard`, `clean`, `worktree remove --force` | undo point of that work tree, then it runs |
| `branch -D`, `update-ref -d`, `stash drop`, `stash clear` | undo point with the tips of all branches or stashes and their names, then it runs |
| `reflog expire`, `prune`, `gc --prune=`, `repack -ad` | it runs, with a note that no undo point holds what it deletes |
| a call whose folder cannot be read (a loop, `xargs`, a variable) | undo point of the session's folder, a note, then it runs |

An undo point that cannot be made (more than 200 MB, a locked file, no time) is a note beside the result and stops nothing.

**The undo point** is a commit that no ref names: the work tree with untracked files as its tree, HEAD as first parent, the staged state as second parent when it differs, and each tip of a deleted branch or stash as a further parent. It is built in a copy of the index, so the real index and the files do not change. It costs 0.04 to 0.2 s. One line for each goes to `taom-undo.log` in the repository's `.git` folder. It has no ref, because `git log --all` would show the points, and `tools/merge_live_file.py` searches that log for a merge base. Git keeps an unreachable new commit, and all that it reaches, for two weeks (`gc.pruneExpire`).

**`block-broad-git-add.sh` and `_gitguard.py add`:** a broad `git add` or `commit -a` runs, with the list of paths beside the result. Only in a shared checkout with changes it is refused, and the reason names the files, so that Claude stages its own by name. A checkout is shared when it is the main work tree of the project's repository, or of any repository with linked worktrees.

**The other gates.** `validate-push.sh` and `check-graphify-usage.sh` refuse what they cannot judge in time. The commit gates that run out of time let the commit go with a note, because `.githooks/pre-commit` runs the same checks at the commit. `tools/test_hooks.sh` 5c2 fails when a hook answers `ask`.

### Claude Code's own prompts

In bypass mode Claude Code still asks about a few shell commands that it cannot check. `tools/permission_answer.py` is a `PermissionRequest` hook in the maintainer's own `~/.claude/settings.json`, so it serves every repository of the machine:

```json
"hooks": {"PermissionRequest": [{"matcher": "Bash|PowerShell|Monitor", "hooks": [
  {"type": "command", "command": "\"C:/Python314/python.exe\" \"E:/repos/TAOM/tools/permission_answer.py\"", "timeout": 20}]}]}
```

- It answers in `bypassPermissions` mode only. In every other mode the prompt shows as before.
- A command that Claude Code could not check goes on at once.
- A deletion is refused at once, with the advice to name a deeper path. Claude Code asks about a deletion in this mode only when it hits a drive, the home folder, a folder at the top of a drive, or a path that it cannot read. A hook can approve even that (tested on 2026-12-03 with version 2.1.334), and nothing brings a drive back, so this one answer is never "go on".
- It does not see the `ask` of another hook. A repository whose hooks ask still stands still.

The same file sets `"askUserQuestionTimeout": "10m"`: a question that nobody answers goes on after ten minutes. `permissions.denyInsteadOfPrompting` was considered and left out: it also removes the question and plan tools from every session, by day too.

## Configuration

None in the repository. `TAOM_GUARD_SECONDS=0` and `TAOM_READER_TIMEOUT` are test switches.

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

- Ignored files are not saved, and neither are repositories inside the work tree.
- Text that the same command writes before its own `git checkout --` is in no undo point: the hook runs before the whole command.
- A session that starts in a linked worktree runs the hooks of that worktree, so it keeps the old prompts until its branch has this change.
- A git call inside a script file is not seen.

## Key Files

| File | Purpose |
|------|---------|
| `.claude/hooks/_gitguard.py` | The answers and the undo point |
| `.claude/hooks/block-dangerous-git.sh`, `.claude/hooks/block-broad-git-add.sh` | Start the guard for the calls that concern it |
| `.claude/hooks/_shellwords.py` | Reads Bash and PowerShell text |
| `tools/permission_answer.py` | The answer to Claude Code's own prompts in bypass mode |

## Testing

`python -m unittest tools.tests.test_gitguard tools.tests.test_permission_answer` runs each row on real scratch repositories: each kind of file comes back, the real index stays as it was, garbage collection keeps a point and the old branch under it, each spelling of a repository deletion is refused and each other deletion runs. `bash tools/test_hooks.sh` pins that each spelling is recognized, sections 4d, 5c2, 7b, 7e and 7h.

## How to verify in game

Not applicable in the game: this is tooling. In a Claude Code session:

1. In a scratch worktree, change a file and run `git checkout -- <file>` through Claude. No prompt opens, and the result carries a `[git guard]` note with the undo point.
2. Run `git show <undo point>:<file>`: it prints the changed text.
