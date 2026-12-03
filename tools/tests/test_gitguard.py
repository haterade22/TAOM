"""_gitguard.py: what the two git hooks answer instead of a prompt, on real repositories (docs/features/git-guard.md)."""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

HOOKS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".claude", "hooks")
sys.path.insert(0, HOOKS)
sys.dont_write_bytecode = True  # no __pycache__ folder inside .claude/hooks
import _gitguard as gg  # noqa: E402

BS = chr(92)


class Case(unittest.TestCase):
    """main: the project's shared checkout. wt: a linked worktree of it. other: a repository of its own."""

    def setUp(self):
        holder = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(holder.cleanup)
        self.root = Path(holder.name).resolve()
        self.main, self.wt, self.other = self.root / "main", self.root / "wt", self.root / "other"
        for repo in (self.main, self.other):
            repo.mkdir()
            self.git(repo, "init", "-q", "-b", "trunk")
            for key, value in (("user.name", "t"), ("user.email", "t@example.invalid"), ("core.autocrlf", "false"), ("gc.autoDetach", "false")):
                self.git(repo, "config", key, value)
            self.write(repo, "a.txt", "base\n")
            self.write(repo, "b.txt", "base\n")
            self.write(repo, ".gitignore", "*.log\n")
            self.git(repo, "add", "a.txt", "b.txt", ".gitignore")
            self.git(repo, "commit", "-q", "-m", "base")
        self.git(self.main, "worktree", "add", "-q", str(self.wt), "-b", "feature")

    def git(self, repo, *args):
        done = subprocess.run(["git", "-C", str(repo), *args], capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(done.returncode, 0, f"git {args}: {done.stdout}{done.stderr}")
        return done.stdout.strip()

    def write(self, repo, name, text):
        path = repo / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")

    def ask(self, command, cwd=None, mode="danger", tool="Bash", seconds="20"):
        """(decision, text): allow or deny, with the note or the reason."""
        payload = json.dumps({"tool_name": tool, "tool_input": {"command": command}, "cwd": str(cwd or self.wt)})
        stdin, out = mock.Mock(buffer=io.BytesIO(payload.encode("utf-8"))), io.StringIO()
        with mock.patch.object(sys, "stdin", stdin), contextlib.redirect_stdout(out), \
                mock.patch.dict(os.environ, {"CLAUDE_PROJECT_DIR": str(self.main)}):
            self.assertEqual(gg.main(["x", mode, seconds]), 0)
        answer = json.loads(out.getvalue()).get("hookSpecificOutput", {})
        self.assertNotIn(answer.get("permissionDecision"), ("ask", "allow"))
        return answer.get("permissionDecision", "allow"), answer.get("permissionDecisionReason") or answer.get("additionalContext") or ""

    def log(self, repo=None):
        path = (repo or self.main) / ".git" / gg.LOG
        return path.read_text(encoding="utf-8").splitlines() if path.exists() else []

    def undo(self, repo=None):
        """The newest undo point."""
        return self.log(repo)[-1].split()[1]

    def saved(self, name, repo=None, commit=None):
        return self.git(repo or self.main, "show", f"{commit or self.undo(repo)}:{name}")

    def assertAllowed(self, command, **more):
        decision, text = self.ask(command, **more)
        self.assertEqual(decision, "allow", f"{command}: {text}")
        return text

    def assertDenied(self, command, part, **more):
        decision, text = self.ask(command, **more)
        self.assertEqual(decision, "deny", f"{command}: {text}")
        self.assertIn(part, text)
        return text


class UndoPointTests(Case):
    def test_changed_deleted_and_untracked_files_come_back(self):
        self.write(self.wt, "a.txt", "mine\n")
        (self.wt / "b.txt").unlink()
        self.write(self.wt, "new/file name.txt", "new\n")
        self.write(self.wt, "big.log", "ignored\n")
        before = self.git(self.wt, "status", "--porcelain")

        text = self.assertAllowed("git checkout -- a.txt && git clean -fd")

        self.assertIn(self.undo()[:12], text)
        self.assertIn("Undo point", text)
        self.assertEqual(self.saved("a.txt"), "mine")
        self.assertEqual(self.saved("new/file name.txt"), "new")
        self.assertEqual(self.git(self.main, "ls-tree", "-r", "--name-only", self.undo()).splitlines(), [".gitignore", "a.txt", "new/file name.txt"])
        self.assertEqual(self.git(self.wt, "status", "--porcelain"), before, "the real index or work tree changed")
        self.git(self.wt, "checkout", self.undo(), "--", "a.txt")
        self.assertEqual((self.wt / "a.txt").read_text(), "mine\n")

    def test_no_ref_shows_the_undo_point(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed("git reset --hard")
        self.assertNotIn(self.undo(), self.git(self.main, "log", "--all", "--format=%H").splitlines())

    def test_staged_content_that_the_file_no_longer_holds_is_a_parent(self):
        self.write(self.wt, "a.txt", "staged\n")
        self.git(self.wt, "add", "a.txt")
        self.write(self.wt, "a.txt", "base\n")
        self.assertAllowed("git reset --hard")
        self.assertEqual(self.saved("a.txt"), "base")
        self.assertEqual(self.saved("a.txt", commit=self.undo() + "^2"), "staged")

    def test_an_edit_of_the_same_size_in_the_second_of_the_add_is_saved(self):
        self.write(self.wt, "a.txt", "AAAA\n")
        self.git(self.wt, "add", "a.txt")
        stamp = (self.wt / "a.txt").stat()
        self.write(self.wt, "a.txt", "BBBB\n")
        os.utime(self.wt / "a.txt", ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
        index = Path(self.git(self.wt, "rev-parse", "--path-format=absolute", "--git-path", "index"))
        os.utime(index, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
        self.assertAllowed("git reset --hard")
        self.assertEqual(self.saved("a.txt"), "BBBB")

    def test_an_unmerged_index_a_held_lock_and_a_repository_without_a_commit(self):
        self.git(self.wt, "checkout", "-q", "-b", "side")
        self.write(self.wt, "a.txt", "side\n")
        self.git(self.wt, "commit", "-qam", "side")
        self.git(self.wt, "checkout", "-q", "feature")
        self.write(self.wt, "a.txt", "feature\n")
        self.git(self.wt, "commit", "-qam", "feature")
        subprocess.run(["git", "-C", str(self.wt), "merge", "side"], capture_output=True)
        Path(self.git(self.wt, "rev-parse", "--path-format=absolute", "--git-path", "index.lock")).write_text("")
        self.assertAllowed("git reset --hard")
        self.assertIn("<<<<<<<", self.saved("a.txt"))

        fresh = self.root / "fresh"
        fresh.mkdir()
        self.git(fresh, "init", "-q")
        self.write(fresh, "first.txt", "one\n")
        self.assertAllowed("git clean -fd", cwd=fresh)
        self.assertEqual(self.saved("first.txt", fresh), "one")

    def test_a_point_that_cannot_be_made_stops_nothing_and_says_so(self):
        self.write(self.wt, "big.bin", "x" * 3000)
        with mock.patch.object(gg, "MAX_BYTES", 2000):
            self.assertIn("No undo point", self.assertAllowed("git reset --hard"))
        self.assertIn("No undo point: time ran out", self.assertAllowed("git reset --hard", seconds="0"))
        self.assertEqual(self.assertAllowed("git status && git branch --list", seconds="0"), "")

    def test_a_rename_in_the_work_tree_hides_no_other_file(self):
        self.write(self.wt, "abc", "one\ntwo\nthree\nfour\n")
        self.git(self.wt, "add", "abc")
        self.git(self.wt, "commit", "-qm", "abc")
        (self.wt / "abc").rename(self.wt / "new")
        self.git(self.wt, "add", "-N", "new")
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed("git reset --hard")
        self.assertEqual((self.saved("a.txt"), self.saved("new")), ("mine", "one\ntwo\nthree\nfour"))

    def test_the_note_names_the_file_that_git_cannot_read(self):
        self.write(self.wt, "locked.bin", "x\n")
        real = gg.Git.run

        def run(git, top, *args, **more):
            if args[0] == "add":
                return 128, "", "error: open(\"locked.bin\"): Permission denied | fatal: adding files failed"
            return real(git, top, *args, **more)
        with mock.patch.object(gg.Git, "run", run):
            self.assertIn("locked.bin", self.assertAllowed("git checkout -- a.txt"))

    def test_one_command_makes_one_point_for_one_tree(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed("git checkout -- a.txt; git checkout -- b.txt; git reset --hard")
        self.assertEqual(len(self.log()), 1)

    def test_a_clean_tree_needs_no_point(self):
        self.assertEqual(self.assertAllowed("git reset --hard && git checkout -- a.txt"), "")
        self.assertEqual(self.log(), [])

    def test_garbage_collection_keeps_the_point_and_the_old_branch_under_it(self):
        self.git(self.wt, "checkout", "-q", "-b", "old")
        self.write(self.wt, "old.txt", "old work\n")
        self.git(self.wt, "add", "old.txt")
        self.git(self.wt, "commit", "-qm", "old")
        tip = self.git(self.wt, "rev-parse", "HEAD")
        self.git(self.wt, "checkout", "-q", "feature")
        for path in (self.main / ".git/objects").rglob("*"):
            if path.is_file():
                path.chmod(0o666)
                os.utime(path, (1_700_000_000, 1_700_000_000))
        self.assertIn("git show -s", self.assertAllowed("git branch -D old"))
        self.git(self.main, "branch", "-D", "old")
        self.git(self.main, "reflog", "expire", "--expire=now", "--expire-unreachable=now", "--all")
        self.git(self.main, "gc", "-q")
        self.assertEqual(self.saved("old.txt", commit=tip), "old work")
        self.assertIn(f"{tip} refs/heads/old", self.git(self.main, "show", "-s", "--format=%B", self.undo()))


class WhichRepositoryTests(Case):
    def test_cd_dash_c_variables_and_home(self):
        for command in (f"cd {self.wt.as_posix()} && git reset --hard", f"git -C {self.wt.as_posix()} reset --hard",
                        f"W={self.wt.as_posix()}; git -C $W reset --hard", f"R={self.root.as_posix()}\nW=\"$R/wt\"\ncd \"$W\"\ngit reset --hard",
                        f"bash -c 'cd {self.wt.as_posix()}; git reset --hard'", "cd ~/wt && git reset --hard"):
            with self.subTest(command=command):
                self.write(self.wt, "a.txt", command + "\n")
                with mock.patch.object(os.path, "expanduser", return_value=str(self.root)):
                    self.assertAllowed(command, cwd=self.other)
                self.assertEqual(self.saved("a.txt"), command)

    def test_a_folder_that_cannot_be_known_saves_the_folder_of_the_session_and_says_so(self):
        w = self.wt.as_posix()
        self.write(self.other, "a.txt", "mine\n")
        for command in ("git -C $W reset --hard", f"W={w}; W=/x; git -C $W reset --hard", f"for W in {w}; do git -C $W reset --hard; done",
                        "T=$(mktemp -d); cd $T; git reset --hard", "git -C $(pwd) checkout -- a.txt", "cd -; git reset --hard", "cd; git reset --hard",
                        f"git --git-dir={w}/.git --work-tree={w} reset --hard", f"GIT_DIR={w}/.git git reset --hard", f"echo {w} | xargs git worktree remove --force",
                        "echo old | xargs git branch -D", "bash <<EOF\ngit reset --hard\nEOF", "env -S 'git reset --hard'", "git reset --hard 'open",
                        f"eval \"cd {w}; git reset --hard\"", f"cmd //c \"cd /d {w} && git reset --hard\"", f"pwsh -Command \"cd {w}; git reset --hard\"",
                        f"sudo git -C {w} reset --hard", f"echo \"$(cd {w}; git reset --hard)\"", f"cd /x 2>/dev/null || cd {w}; git reset --hard",
                        "f() { git reset --hard; }; cd /x; f", f"W={w}; W+=/b; git -C $W reset --hard"):
            with self.subTest(command=command):
                before = len(self.log(self.other))
                self.assertIn("could not be read", self.assertAllowed(command, cwd=self.other))
                self.assertEqual(len(self.log(self.other)), before + 1)
        self.assertEqual(self.saved("a.txt", self.other), "mine")

    def test_a_branch_switch_is_no_discard_and_a_path_without_dashes_is(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertEqual(self.assertAllowed("git checkout trunk"), "")
        self.assertEqual(self.log(), [])
        for command in ("git checkout a.txt", "git checkout HEAD a.txt", "git checkout -qf", "git rm -rf .", "git checkout --pathspec-from-file=l", "git reset --har",
                        "git clean -d --forc", "git -c 'a.b=c d' reset --hard"):
            with self.subTest(command=command):
                before = len(self.log())
                self.assertAllowed(command)
                self.assertEqual(len(self.log()), before + 1)
                self.assertEqual(self.saved("a.txt"), "mine")

    def test_a_path_of_git_bash_is_the_folder_that_bash_means(self):
        done = subprocess.run(["cygpath", "-u", str(self.other)], capture_output=True, text=True)
        if done.returncode:
            self.skipTest("no cygpath")
        mapped = {"/tmp/other": self.other.as_posix()}
        with mock.patch.object(gg, "real_folder", side_effect=lambda p: mapped.get(p, p)):
            for command in ("cd /tmp/other && git checkout -- a.txt", "git -C /tmp/other reset --hard"):
                with self.subTest(command=command):
                    self.write(self.other, "a.txt", command + "\n")
                    self.assertAllowed(command)
                    self.assertEqual(self.saved("a.txt", self.other), command)
        self.assertEqual(gg.real_folder("E:/x"), "E:/x")
        self.assertTrue(gg.real_folder("/tmp").lower().startswith(("c:", "d:", "e:")), gg.real_folder("/tmp"))

    def test_an_absolute_dash_c_is_known_whatever_the_cd_did(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed(f"cd /x || cd /y; git -C {self.wt.as_posix()} reset --hard", cwd=self.other)
        self.assertEqual(self.saved("a.txt"), "mine")

    def test_two_dash_c_join(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed(f"git -C {self.root.as_posix()} -C wt reset --hard", cwd=self.other)
        self.assertEqual(self.saved("a.txt"), "mine")

    def test_a_missing_folder_saves_the_folder_of_the_session(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.assertAllowed("cd /no/such/folder; git reset --hard")
        self.assertEqual(self.saved("a.txt"), "mine")

    def test_every_call_is_judged_in_its_own_repository(self):
        self.write(self.wt, "a.txt", "one\n")
        self.write(self.other, "a.txt", "two\n")
        self.assertAllowed(f"git checkout -- a.txt; cd {self.other.as_posix()} && git reset --hard")
        self.assertEqual((self.saved("a.txt"), self.saved("a.txt", self.other)), ("one", "two"))

    def test_powershell(self):
        path = str(self.wt)
        for command in (f"Set-Location '{path}'; git reset --hard", f"git.exe -C \"{path}\" checkout -- a.txt", f"$w = '{path}'\ngit -C $w reset --hard"):
            with self.subTest(command=command):
                self.write(self.wt, "a.txt", "ps\n")
                before = len(self.log())
                self.assertAllowed(command, cwd=self.other, tool="PowerShell")
                self.assertEqual(len(self.log()), before + 1)

    def test_powershell_folders_that_cannot_be_known(self):
        for command in ("Set-Location (Join-Path a b); git reset --hard", "$env:GIT_DIR = 'E:/x/.git'; git reset --hard", "Push-Location; git reset --hard"):
            with self.subTest(command=command):
                self.assertIn("could not be read", self.assertAllowed(command, tool="PowerShell"))

    def test_text_that_only_names_a_call_is_allowed(self):
        for command in ("git commit -m 'why git reset --hard is gated'", "cat > x.sh <<'EOF'\ngit reset --hard\ngit branch -D x\nEOF", "echo 'git clean -fdx'"):
            with self.subTest(command=command):
                self.assertEqual(self.assertAllowed(command), "")
        self.write(self.wt, "a.txt", "mine\n")
        self.assertEqual(self.assertAllowed("cat > x.sh <<'EOF'\ngit reset --hard\nEOF"), "")
        self.assertEqual(self.saved("a.txt"), "mine", "a text that names a call still leaves a point")
        before = len(self.log())
        self.assertAllowed("git branch --list; git worktree list; git stash list; git commit -m 'reset the count'")
        self.assertEqual(len(self.log()), before, "an ordinary call leaves none")
        self.write(self.wt, "a.txt", "x" * 3000)
        with mock.patch.object(gg, "MAX_BYTES", 2000):
            self.assertAllowed("cat > x.sh <<'EOF'\ngit reset --hard\nEOF")

    def test_calls_that_discard_nothing(self):
        self.write(self.wt, "a.txt", "mine\n")
        for command in ("git restore --staged a.txt", "git clean -fdn", "git reset --soft HEAD", "git branch -d x", "git worktree remove x", "git stash list",
                        "git checkout -b x trunk", "git switch feature", "git gc", "git gc --prune=never", "git worktree prune", "git remote prune origin",
                        "git prune -n", "git reflog expire --dry-run --all", "git repack -A -d", "git rm a.txt", "git rm -f --cached a.txt", "git checkout trunk --",
                        "git add a.txt", "git commit --amend -m x", "git branch --list", "git stash push -m x"):
            with self.subTest(command=command):
                self.assertEqual(gg.classify(command.split()[1:])[0], None)


class NothingIsRefusedTests(Case):
    """The maintainer's rule of 2026-12-03: every git call runs, in a shared checkout too. The work is in the undo point."""

    def test_a_discard_in_a_shared_checkout_runs_and_is_saved(self):
        for command in ("git reset --hard", "git checkout -- .", "git checkout .", "git restore .", "git clean -fd", "git checkout -- $(git diff --name-only)", "git checkout -- '*.txt'",
                        "git reset --hard HEAD", "git reset --hard trunk", "git reset --hard 2>&1 | tail -3", "git reset --hard >/dev/null", "git switch -f trunk",
                        "git clean -fd 2>/dev/null", "git clean -fd -e keep.txt", "git clean -fd -enode_modules", "git checkout -f", "git stash -u && git stash drop",
                        "git checkout b.txt 2>&1 | tail -1", "git restore b.txt >/dev/null", "git stash drop"):
            with self.subTest(command=command):
                self.write(self.main, "b.txt", command + "\n")
                before = len(self.log())
                self.assertAllowed(command, cwd=self.main)
                self.assertEqual(len(self.log()), before + 1)
                self.assertEqual(self.saved("b.txt"), command)

    def test_a_clean_shared_checkout_leaves_no_point(self):
        self.assertEqual(self.assertAllowed("git reset --hard && git clean -fd", cwd=self.main), "")
        self.assertEqual(self.ask("git add -A", cwd=self.main, mode="add"), ("allow", ""))
        self.assertEqual(self.log(), [])


class RepositoryDeletionTests(Case):
    def test_each_spelling_is_refused(self):
        for command in ("gh repo delete owner/name --yes", "gh repo delete", "/usr/bin/gh.exe repo delete x/y", "GH_TOKEN=x gh repo delete x/y", "cd x && gh repo delete x/y",
                        "eval 'gh repo delete x/y'", "pwsh -Command \"gh repo delete x/y\"", "sudo gh repo delete x/y", "bash -c 'gh repo delete x/y'",
                        "gh api -X DELETE repos/owner/name", "gh api --method DELETE /repos/{owner}/{repo}", "gh api -XDELETE repos/o/n", "gh api --method=delete repos/o/n/",
                        "curl -X DELETE -H 'Authorization: x' https://api.github.com/repos/o/n", "curl -sX DELETE https://api.github.com/repos/o/n",
                        "curl -sSXDELETE https://api.github.com/repos/o/n", "curl --request DELETE https://api.github.com/repos/o/n", "curl --request=DELETE --url=https://api.github.com/repos/o/n",
                        "gh api -X DELETE \"repos/$REPO\"", "for r in a/b c/d; do gh api -X DELETE \"repos/$r\"; done", "cat x | xargs -I{} gh api -X DELETE repos/{}",
                        "out=$(gh repo delete x/y --yes)", "echo \"$(gh repo delete x/y)\"", "X=\"$(gh repo delete x/y)\"", "if ! out=$(gh repo delete x/y); then :; fi",
                        "sudo curl -X DELETE https://api.github.com/repos/o/n", "pwsh -c \"irm -Method Delete https://api.github.com/repos/o/n\""):
            with self.subTest(command=command):
                self.assertDenied(command, "only the maintainer")
                self.assertDenied(command, "only the maintainer", seconds="0")
        for command in ("Invoke-RestMethod -Method Delete -Uri 'https://api.github.com/repos/o/n'", "irm https://api.github.com/repos/o/n -Method Delete",
                        "iwr https://api.github.com/repos/o/n -Method DELETE", "Invoke-WebRequest -Method Delete https://api.github.com/repos/o/n",
                        "Start-Process gh -ArgumentList 'repo','delete','x/y'"):
            with self.subTest(command=command):
                self.assertDenied(command, "only the maintainer", tool="PowerShell")

    def test_every_other_deletion_runs(self):
        for command in ("gh repo view", "gh repo delete --help", "gh release delete v1 --yes", "gh api -X DELETE repos/o/n/git/refs/heads/x", "gh api repos/o/n", "gh issue delete 5", "gh run delete 7",
                        "git push origin --delete x", "rm -rf E:/repos/taom-x", "git commit -m 'never run gh repo delete'", "echo 'gh repo delete x/y'",
                        "cat > x.md <<'EOF'\ngh repo delete x/y\nEOF", "curl -X DELETE https://api.github.com/repos/o/n/issues/5/labels"):
            with self.subTest(command=command):
                self.assertEqual(self.ask(command)[0], "allow")


class RefTests(Case):
    def test_a_stash_that_the_same_command_makes_and_drops(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.write(self.wt, "new.txt", "new\n")
        self.assertAllowed("git stash -u && git stash drop")
        self.assertEqual((self.saved("a.txt"), self.saved("new.txt")), ("mine", "new"))

    def test_a_branch_whose_folder_cannot_be_read_keeps_its_tip(self):
        self.git(self.wt, "checkout", "-q", "-b", "old")
        self.write(self.wt, "old.txt", "only here\n")
        self.git(self.wt, "add", "old.txt")
        self.git(self.wt, "commit", "-qm", "old")
        tip = self.git(self.wt, "rev-parse", "HEAD")
        self.git(self.wt, "checkout", "-q", "feature")
        for command in ("git branch --list old | xargs git branch -D", "cd $(git rev-parse --show-toplevel) && git branch -D old", "cd \"$SOME\" && git branch -D old"):
            with self.subTest(command=command):
                before = len(self.log())
                self.assertAllowed(command)
                self.assertEqual(len(self.log()), before + 1)
                self.assertIn(tip, self.git(self.main, "rev-list", self.undo()).splitlines())

    def test_one_point_that_fails_does_not_stop_the_next(self):
        self.write(self.wt, "big.bin", "x" * 3000)
        self.write(self.other, "a.txt", "mine\n")
        with mock.patch.object(gg, "MAX_BYTES", 2000):
            self.assertAllowed(f"git reset --hard; cd {self.other.as_posix()} && git reset --hard")
        self.assertEqual(self.saved("a.txt", self.other), "mine")

    def test_a_remote_branch(self):
        self.git(self.main, "update-ref", "refs/remotes/origin/x", "HEAD")
        self.assertAllowed("git branch -rD origin/x")
        self.assertIn("refs/remotes/origin/x", self.git(self.main, "show", "-s", "--format=%B", self.undo()))

    def test_more_tips_than_a_command_line_holds(self):
        head = self.git(self.main, "rev-parse", "HEAD")
        tree = self.git(self.main, "rev-parse", "HEAD^{tree}")
        stream = "".join(f"commit refs/heads/b{i}\ncommitter t <t@x> {i + 1} +0000\ndata 1\nx\nM 040000 {tree} \n\n" for i in range(1200))
        subprocess.run(["git", "-C", str(self.main), "fast-import", "--quiet"], input=stream.encode(), check=True, capture_output=True)
        self.assertAllowed("git branch -D b7")
        parents = self.git(self.main, "show", "-s", "--format=%P", self.undo()).split()
        self.assertIn(self.git(self.main, "rev-parse", "b1199"), parents)
        self.assertIn(head, parents)

    def test_a_worktree_whose_name_is_also_a_folder(self):
        (self.main / "wt").mkdir()
        self.write(self.main, "wt/x.txt", "folder\n")
        self.write(self.wt, "d.txt", "loose\n")
        self.assertAllowed("git worktree remove --force wt", cwd=self.main)
        self.assertEqual(self.saved("d.txt"), "loose")

    def test_a_clean_that_takes_nested_repositories_names_them(self):
        inner = self.wt / "inner"
        inner.mkdir()
        self.git(inner, "init", "-q")
        self.write(inner, "x.txt", "x\n")
        self.write(self.wt, "a.txt", "mine\n")
        for command in ("git clean -ffd", "git clean -fd --force", f"git worktree remove --force {self.wt.as_posix()}"):
            with self.subTest(command=command):
                self.assertIn("leaves out the repositories inside: inner", self.assertAllowed(command))
                self.assertEqual(self.saved("a.txt"), "mine")
        self.assertNotIn("leaves out", self.assertAllowed("git reset --hard"))

    def test_a_removed_worktree_keeps_its_files_and_its_detached_commit(self):
        self.git(self.wt, "checkout", "-q", "--detach")
        self.write(self.wt, "c.txt", "committed\n")
        self.git(self.wt, "add", "c.txt")
        self.git(self.wt, "commit", "-qm", "detached")
        for name in (self.wt.as_posix(), "wt", "../wt"):
            with self.subTest(name=name):
                before = len(self.log())
                self.assertAllowed(f"git worktree remove --force {name}", cwd=self.main)
                self.assertEqual(len(self.log()), before + 1)
                self.assertEqual(self.saved("c.txt"), "committed")
        self.write(self.wt, "d.txt", "loose\n")
        self.assertAllowed(f"git worktree remove {self.wt.as_posix()} -f", cwd=self.main)
        self.assertEqual(self.saved("d.txt"), "loose")

    def test_a_dropped_stash_comes_back(self):
        self.write(self.wt, "a.txt", "stashed\n")
        self.git(self.wt, "stash")
        stash = self.git(self.wt, "rev-parse", "refs/stash")
        self.assertAllowed("git stash drop")
        self.git(self.wt, "stash", "drop")
        self.assertIn(f"{stash} stash@{{0}}", self.git(self.main, "show", "-s", "--format=%B", self.undo()))
        self.assertIn(stash, self.git(self.main, "rev-list", self.undo()).splitlines())

    def test_a_ref_deleted_by_hand(self):
        self.git(self.main, "update-ref", "refs/notes/mine", "HEAD")
        self.assertAllowed("git update-ref -d refs/notes/mine")
        head = self.git(self.main, "rev-parse", "HEAD")
        self.assertIn(f"{head} refs/notes/mine", self.git(self.main, "show", "-s", "--format=%B", self.undo()))

    def test_what_no_undo_point_can_hold_runs_with_a_note(self):
        self.write(self.wt, "a.txt", "mine\n")
        for command in ("git clean -fdx", "git clean -xf", "git clean -X --force", "git reflog expire --all", "git reflog delete HEAD@{1}", "git prune",
                        "git gc --prune=now", "git repack -ad", "git update-ref --stdin"):
            with self.subTest(command=command):
                self.assertIn("are in no undo point", self.assertAllowed(command))
                self.assertEqual(self.saved("a.txt"), "mine")


class BroadAddTests(Case):
    def add(self, command, **more):
        return self.ask(command, mode="add", **more)

    def test_a_private_worktree_gets_the_list_beside_the_result(self):
        self.write(self.wt, "a.txt", "mine\n")
        self.write(self.wt, "junk.tmp", "x\n")
        for command in ("git add -A", "git add -u", "git add .", "git commit -am x", "git add -N ."):
            with self.subTest(command=command):
                decision, text = self.add(command)
                self.assertEqual(decision, "allow")
                self.assertIn("a.txt", text)
        self.assertEqual(self.log(), [], "a broad add needs no undo point")

    def test_a_shared_checkout_with_changes_refuses_and_names_them(self):
        self.write(self.main, "a.txt", "theirs\n")
        for command in ("git add -A", "git commit -am x", f"cd {self.main.as_posix()}; git add -u", f"git -C {self.main.as_posix()} add ."):
            with self.subTest(command=command):
                decision, text = self.add(command, cwd=self.main)
                self.assertEqual(decision, "deny")
                self.assertIn("a.txt", text)

    def test_a_redirection_or_a_magic_path_is_no_folder(self):
        self.write(self.main, "a.txt", "theirs\n")
        for command in ("git add -A 2>&1 | tail -3", "git add -A >/dev/null && git commit -m x", "git add -A ':!docs'", "git add -u :/", "git add :/", "git commit --all -m x"):
            with self.subTest(command=command):
                self.assertEqual(self.add(command, cwd=self.main)[0], "deny")

    def test_an_untracked_file_is_not_staged_by_an_update(self):
        self.write(self.main, "new.txt", "x\n")
        self.assertEqual(self.add("git commit -am x", cwd=self.main), ("allow", ""))
        self.assertEqual(self.add("git add -u", cwd=self.main), ("allow", ""))
        self.write(self.wt, "new.txt", "x\n")
        self.write(self.wt, "a.txt", "x\n")
        self.assertNotIn("new.txt", self.add("git add -u")[1])

    def test_a_git_error_lets_an_add_run(self):
        self.write(self.main, "a.txt", "theirs\n")
        self.assertEqual(self.add("git add -A ..", cwd=self.main)[0], "allow")

    def test_only_the_named_folder_counts(self):
        self.write(self.main, "a.txt", "theirs\n")
        self.write(self.main, "tools/mine.txt", "x\n")
        self.assertEqual(self.add("git add -u docs", cwd=self.main), ("allow", ""))
        self.assertEqual(self.add("git add -A tools", cwd=self.main)[0], "deny")

    def test_what_never_stages_for_others(self):
        self.write(self.main, "a.txt", "theirs\n")
        for command in ("git add -A -n .", "git add --dry-run .", "GIT_INDEX_FILE=/tmp/i git add -A", "git add a.txt", "git commit --amend -m x",
                        f"cd {self.wt.as_posix()} && git add -A"):
            with self.subTest(command=command):
                self.assertEqual(self.add(command, cwd=self.main)[0], "allow")

    def test_an_unknown_folder_is_judged_as_the_session_folder(self):
        self.write(self.main, "a.txt", "theirs\n")
        self.assertEqual(self.add("cd $T; git add -A", cwd=self.main)[0], "deny")
        self.assertEqual(self.add("cd $T; git add -A")[0], "allow")

    def test_a_failure_lets_an_add_run(self):
        self.write(self.main, "a.txt", "theirs\n")
        self.assertEqual(self.add("git add -A", cwd=self.main, seconds="0"), ("allow", ""))


if __name__ == "__main__":
    unittest.main()
