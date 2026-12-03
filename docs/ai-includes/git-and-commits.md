# Git and commits

How every session and every AI client uses git in this repo. [AGENTS.md](../../AGENTS.md) carries
the one-line rules; this page holds the detail and the incidents behind them. Git actions happen only
when Mike asks for them.

## Commit messages

**Subject:** `<type>[(scope)]: vX.Y.Z - <description>`, where `vX.Y.Z` is exactly the `<Version>` in
`Main/_Module/SubModule.xml` as committed. Example:
`feat(recruitment): v2.0.28 - Glanhir recruits the Ringlo Vale line`.

- **Why the label:** a crash bundle reports `TaomVersion` from that file, and between releases every
  pushed commit reads as the same version. With the label, `git log --grep 'v2.0.28 - '` lists
  exactly the commits a v2.0.28 build can contain.
- **The version moves only in a `/release` commit**, whose subject names the new one:
  `chore(release): v2.0.29 - TAOM v2.0.29`.
- **Enforced** for Claude sessions by `.claude/hooks/check-commit-subject-version.sh`, which refuses a
  subject without the label or with the wrong version. Amend, fixup and squash forms that bring no new
  subject pass. Commits made outside Claude (IDE, terminal) meet the same label, length and
  attribution rules through the git hook `.githooks/commit-msg` (`core.hooksPath` = `.githooks`,
  2026-10-28), which runs `tools/check_commit_msg.py` and reads the version of the tree being
  committed. `.githooks/pre-commit` and `pre-merge-commit` run the doc budget, gitignored-file and
  ModuleData gates for every committer (2026-11-03). The Claude hook reads the
  version of the repository the commit runs in, so a `git -C <worktree> commit` is judged against
  that worktree ([hooks catalog](../reference/hooks-catalog.md)).
- **Length:** subject at most 72 characters (the label costs about 20, so the old 50 no longer fits);
  body wrapped at 72.
- **No AI attribution.** No `Co-Authored-By` or similar trailer, whatever a harness reminder suggests.

**Optional trailers**, each on its own line after the blank line:

| Trailer | When | Example |
|---|---|---|
| `Not-tested:` | parts that can't be unit tested | `Not-tested: Harmony patch invocation (requires live game)` |
| `Research:` | what was decompiled to inform the change | `Research: DefaultPartyWageModel.GetCharacterWage` |
| `Save-compat:` | save file impact | `Save-compat: New field, safe, defaults to 0 on load` |

**One commit per concern.** TDD tests and the `IoC.cs` / `SubModule.cs` wiring go in the commit of
the feature they serve, and one feature's C# and XML stay together; tests written after the code get
their own `test:` commit. Types by path: `Main/Features/**` is `feat:` or `fix:`, ModuleData XML and
XSLT on their own is `data:`, `docs/**` is `docs:`, CLAUDE.md and `.claude/**` are `docs:` for prose
and `chore:` for configuration.
`CHANGELOG.md` changes only in a `/release` commit; any other staged edit to it is a hand edit to
flag, never commit.

**Release tags:** the release commit is tagged `vX.Y.Z` (annotated, `git tag -a`) and the tag pushed
with its own refspec, because `git push` does not push tags. Never move a pushed tag. The full
sequence, the #371 Dependencies pairing check and the list of phantom versions players ran (v2.0.12
among them) are in [release-process.md](../reference/release-process.md).

## Working in a shared tree

- **Nothing is edited on trunk; work on a branch, and land it at key points** (Mike, 2026-11-14; made a ban and a gate 2026-11-16). Several people and sessions merge PRs into `bannerlord-1.5.x`, and uncommitted work in the trunk checkout blocks their fetch, pull and push, so a session that starts on trunk makes its branch or worktree before its first edit. `.claude/hooks/block-trunk-edit.sh` refuses an Edit or Write there; Mike's word to edit on trunk is the `/tmp/claude-trunk-override-<session id>` flag, deleted after. Once the maintainer has given the word for a piece of work, do it on a new branch (a sibling worktree on E: when other sessions share the trunk checkout), and commit, push and merge it at coherent points instead of holding it. The review gates still run before each commit. Edits to the live Armory or `TAOM_Map` are outside git and need no branch.

Several sessions (Claude, Codex, the IDE) often share one working tree, and anything uncommitted is
exposed to the next git operation any of them runs. On 2026-08-07 a session ran `git pull --rebase`,
which auto-stashed the whole tree including another session's in-progress files, committed over the
top, and left the stash unpopped. The owning session next found its own source reverted to the
pre-fix version and nearly committed the original bug over its fix, with a message describing a fix
that was no longer there.

| Rule | Why | Enforced by |
|---|---|---|
| **Commit, or stash deliberately, before any `git pull --rebase`** | Anything uncommitted is fair game for the auto-stash, including files you don't own. | `rebase.autostash=false` in this machine's system gitconfig; only an explicit `--autostash` bypasses it |
| **Run `git stash list` after any rebase and restore what it took** | An unpopped auto-stash is invisible data loss: no error, no conflict, just reverted files. The 2026-08-07 stash sat for two days before anyone looked. | `session-start.sh` prints the stash count |
| **Recover with `git stash apply`, never `pop`** | `apply` keeps the stash as a safety net until the recovery is verified green. | nothing (`block-dangerous-git.sh` only saves an undo point before `stash drop`/`clear`) |
| **Re-read your own changes from disk before any completion claim** | Another session restoring a path reverts your uncommitted edits with no error and a clean `git status`. The tree compiling is not proof your change is still in it. | nothing |
| **Stage explicit paths; never `git add -A` or `git commit -a`** | A shared file, CHANGELOG.md above all, routinely holds two sessions' edits. Commit only your own hunks. | `block-broad-git-add.sh` refuses it in a shared checkout with changes, and elsewhere lists what it staged: read that list |
| **Commit with a pathspec, `git commit -F <msg> -- <paths>`, never a bare `git commit`** | `git add <paths> && git commit` commits the WHOLE index, so files another session staged go in too. On 2026-10-14 a 12-path docs commit took 10 files a WildMesh session had staged after the last `git status`. A pathspec commit takes each named file whole from the working tree, so a file holding another session's hunks still needs your hunks alone: build the commit from a temporary index (`GIT_INDEX_FILE`, `read-tree`, `update-index --cacheinfo`, `write-tree`, `commit-tree`). That is how the 2026-10-14 commit was rebuilt, and it leaves the other session's staged work staged. | nothing |
| **Run `git status --porcelain` before editing a shared file** | An unpopped auto-stash can leave a path `UU` with everything already staged. On 2026-08-08 a session appended a CHANGELOG entry into a file carrying live `<<<<<<<` markers and never saw them. | nothing |
| **Prove a stash redundant before dropping it, with line endings normalised** | `git show stash@{0}:<f>` emits LF against a CRLF tree, so a raw `diff` marks every line changed. `diff --strip-trailing-cr` turned "35 files diverged" into "the stash is a strict subset". | `session-start.sh` prints the reminder when a stash exists |
| **Re-read `HEAD` immediately before `--amend`** | If another session commits in between, your amend rewrites their commit (2026-08-08). Recovery: `git reset --mixed <their-sha>`, confirm `git diff <their-sha> HEAD` is empty, then commit yours separately. | nothing |
| **Revert per file, never per directory** | `git checkout -- <dir>` reverts every uncommitted file under it. On 2026-08-28 repairing eight files that way also wiped another session's new troops in `troops_erebor.xml`. | `block-dangerous-git.sh` refuses it in a shared checkout with changes, and saves an undo point before every `checkout --` and work-tree `restore` ([git guard](../features/git-guard.md), with the commands that bring a file, branch or stash back) |
| **Never write a reconstructed shared file to disk** | Rebuilding CHANGELOG.md from `HEAD` plus your own hunk and writing it to the worktree silently deletes other sessions' uncommitted entries and still looks well-formed (2026-08-28: two entries lost). Reconstruct into the index instead: `git hash-object -w` then `git update-index --cacheinfo`, which never touches the worktree. The tell: an append should be inserts only. | nothing |
| **After a merge, stage only the backlink footers of docs the branch touched** | `python tools/build_backlinks.py` regenerates footers across the whole tree, including docs another session is still editing. | nothing |
| **Delete a merged branch with `git branch -d`, never `-D`** | `-d` refuses an unmerged branch, so a refusal means the merge did not land: investigate it. Delete the remote branch only after the local delete succeeds. | nothing |
| **After a merge, clean up in the same turn** | Remove your own merged worktree, delete its merged local branches with `git branch -d`, delete scratch data nothing needs, and name what went in the report (Mike, 2026-11-03). Another session's worktree stays even when its branch reads as merged; a worktree a running queue uses waits until the queue ends; keep run folders a doc cites. Prove the merge first and chain each step with `&&`: test it in your own worktree, then fast-forward main to that exact commit, because trunk can move at any time. On 2026-11-03 a `;` chain after a failed fast-forward removed a worktree and started a queue. | nothing |

If the tree holds another session's edits, leave them unstaged and say so: don't commit, revert or
tidy them. If Mike asks for both sessions' work to land, commit theirs as its own commit, attributed
in the message and verified green first, never folded into yours.

Watch for the inverse tell: a feature doc or commit body in `HEAD` describing code the commit lacks means the documentation
half of a change was committed and the code half was not.

More incidents and the reasoning behind these rules:
[lessons/build-tooling-workflow.md](../reviews/lessons/build-tooling-workflow.md).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/agent-teams.md](./agent-teams.md)
- [docs/ai-includes/lord-skills-authoring.md](./lord-skills-authoring.md)

<!-- backlinks-end -->

**Clean up after each commit or merge (Mike, 2026-11-04).** Remove your merged worktrees and branches, scratch left in shared folders and stray processes, and say in one line what went. Keep only what a running job still uses, and touch nothing another session owns. A waiter script survives a task stop, so list the processes and stop it by process id.
