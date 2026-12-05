"""Tests for tools/review_refresh.py: a real git repository with a bare remote, and fakes for claude, gh and the desktop."""

import ast
import contextlib
import datetime
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import tomllib
import types
import unittest
import unittest.mock
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GREEN, RED = (0, "ran"), (1, "ran")
sys.path.insert(0, str(ROOT))

from tools import review_refresh as rr  # noqa: E402

KIT = ROOT / "tools" / "review_refresh_kit"
RCA = """# RCA
## Findings
| # | Sev | Bug |
| 1 | HIGH | `WaveService` lost a wave |
| 2 | LOW | a typo |
## Why each lens missed these
Lens 5 read the caller only.
## Deferred
nothing
## Referenced by
- a footer
"""
CONFIG = """
name = "Toy"
trunk = "main"
remote = "origin"
branch_prefix = "review-refresh/"
state_dir = "{state}"
worktree_root = "{trees}"
[record]
glob = "docs/reviews/refresh-*.md"
first_since = "2026-01-01"
[due]
records = 3
days = 30
records_after_days = 1
days_between_runs = 7
busy_programs = ["game*"]
[evidence]
records = ["docs/reviews/rca-*.md"]
lessons = ["docs/lessons/*.md"]
lesson_heading = "### "
severe_row = '^\\|.*\\|\\s*(CRITICAL|HIGH)\\b'
why_sections = 'lens.*miss'
footer = '(?m)^## Referenced by'
part_limit = 100000
[review]
files = [".claude/review/**"]
lens_dir = ".claude/review/lenses"
max_bytes = 600
also_editable = ["tests/*.py"]
locked = ["tests/test_locked.py"]
silenced = '^-\\s*def test_|^\\+.*noqa'
[claude]
readers = 2
reader_model = "small"
editor_model = "large"
critic_model = "large"
replay_model = "large"
timeout = 60
repairs = 1
read_commands = ["git log"]
[[gate]]
name = "tests"
run = ["gate-tests"]
must_hold = "ran"
[gate_policy]
untrusted = "run"
[[critic]]
name = "outside"
inside = "docs/reviews/raw"
run = ["outside-review", "{{prompt}}", "{{out}}"]
[commit]
subject = "docs(review): v{{version}} - refresh"
version_file = "VERSION"
version_pattern = '([\\d.]+)'
checks = [["check-text", "{{file}}"]]
"""
CASE = """lens = "5-flow.md"
commit = "{commit}"
files = ["src/wave.py"]
scope = "the wave code"
expect = ["lost", "wave\\\\.py"]
redact = ["SECRET EXAMPLE"]
"""


class FakeMachine(rr.Machine):
    """git is real. claude, gh, the gates and the desktop are functions that a test replaces."""

    def __init__(self, today="2026-03-01"):
        super().__init__(datetime.date.fromisoformat(today))
        self.asked, self.commands, self.notices, self.programs = [], [], [], set()
        self.gates = []
        self.open_prs, self.fail = {}, {}
        self.real_checks = self.check_fails = self.outside_fails = self.outside_raw = self.outside_silent = False
        self.outside_rc = 0
        self.outside_answer = "FINDINGS: none"
        self.outside_answers = None
        self.replay_heads = {}
        self.edit = lambda machine, name, prompt, cwd: None
        self.replay_answer = lambda lens_text, label="", decoy=False: "FINDING 1: src/wave.py:1\nA wave is lost."

    def failing(self, key):
        if self.fail.get(key):
            self.fail[key] -= 1
            return True
        return False

    def command(self, args, cwd, timeout, **how):
        if args[0] == "git":
            if "push" in args and self.failing("push"):
                return 1, "network down"
            if ("worktree" in args and "remove" in args and "-review-refresh-" in args[-1]
                    and Path(args[-1]).exists() and self.failing("worktree")):
                return 128, "locked"
            return super().command(args, cwd, timeout)
        self.commands.append(args)
        if args[0] == "gate-tests":
            return self.gates.pop(0) if self.gates else (0, "ran")
        if args[0] == "gh":
            if args[1:3] == ["pr", "list"]:
                if "--head" in args:
                    return 0, self.open_prs.get(args[args.index("--head") + 1], "") + "\n"
                return 0, "\n".join(self.open_prs) + "\n"
            if self.failing("pr"):
                return 1, "gh failed"
            self.open_prs[args[args.index("--head") + 1]] = "https://example.invalid/pr/7"
            return 0, "https://example.invalid/pr/7\n"
        if args[0] == "check-text":
            if self.check_fails:
                return 1, "bad text"
            script = ROOT / "tools/check_public_text.py"
            if self.real_checks and script.exists():
                return super().command([sys.executable, str(script), args[1]], cwd, timeout)
            if self.real_checks and "C:/Users" in Path(args[1]).read_text(encoding="utf-8"):  # a repository without that script
                return 1, "local-path"
        if args[0] == "outside-review":
            if self.outside_fails:
                return 1, "no answer"
            if self.outside_silent:  # exits 0 and writes nothing
                return 0, ""
            answer = self.outside_answers.pop(0) if self.outside_answers else self.outside_answer
            Path(args[2]).write_text(answer if self.outside_raw else answer + "\nREVIEW COMPLETE", encoding="utf-8")
            return self.outside_rc, ""
        if args[0] == "failing-cmd":
            return 3, "boom"
        return 0, ""

    def claude(self, prompt_file, cwd, model, tools, timeout, commands=(), dirs=(), edit=False, locked=(), deny=(), hidden=()):
        name = Path(prompt_file).stem
        text = Path(prompt_file).read_text(encoding="utf-8")
        self.asked.append({"name": name, "model": model, "tools": list(tools), "edit": edit, "commands": list(commands),
                           "folder": Path(prompt_file).parent, "locked": list(locked), "deny": list(deny), "hidden": list(hidden)})
        if name.startswith("prompt_reader"):
            return 0, "# Report\n## 1. Classes\nREVIEW COMPLETE\n"
        if edit:
            self.edit(self, name, text, Path(cwd))
            return 0, "DONE\nchanged"
        if name.startswith("prompt_critic"):
            return 0, "FINDINGS: none\nREVIEW COMPLETE"
        lens = re.search(r"Read (\S+) first", text).group(1)
        label = name.removeprefix("prompt_")
        self.replay_heads[label] = subprocess.run(["git", "-C", str(cwd), "rev-parse", "HEAD"], capture_output=True,
                                                  text=True).stdout.strip()
        return 0, self.replay_answer(Path(lens).read_text(encoding="utf-8"), label, "-2_" in label) + "\nREVIEW COMPLETE"

    def running(self):
        return self.programs

    def notify(self, title, body):
        self.notices.append((title, body))
        return True

    def names(self):
        return [a["name"] for a in self.asked]


def good_edit(machine, name, prompt, cwd):
    """What a good editor does: the checklist in the draft, the record and a test in the worktree."""
    draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
    (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
    record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
    record.write_text("# Refresh\n## Summary\nOne check is new.\n## Cut\nnothing\n", encoding="utf-8")
    (cwd / "tests/test_new.py").write_text("def test_new():\n    pass\n", encoding="utf-8")


class RefreshCase(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(tmp.cleanup)
        self.tmp = Path(tmp.name)
        self.repo, self.state, self.trees = self.tmp / "repo", self.tmp / "state", self.tmp / "trees"
        self.trees.mkdir()
        self.git_in(self.tmp, "init", "-q", "--bare", "-b", "main", "remote.git")
        self.git_in(self.tmp, "init", "-q", "-b", "main", "repo")
        for key, value in (("user.email", "t@example.invalid"), ("user.name", "t"), ("core.autocrlf", "false")):
            self.git("config", key, value)
        self.git("remote", "add", "origin", str(self.tmp / "remote.git"))
        kit = "tools/review_refresh_kit/"
        self.write(kit + "config.toml", CONFIG.format(state=self.state.as_posix(), trees=self.trees.as_posix()))
        self.write(kit + "reader.md", "Since {{since}} read {{part}}\n{{review_files}}")
        self.write(kit + "editor.md", "DRAFT {{draft}} RECORD {{record}}\n{{reports}}\n{{extras}}")
        self.write(kit + "repair.md", "DRAFT {{draft}} RECORD {{record}}\nFINDINGS IN {{findings}}")
        self.write(kit + "critic.md", "{{diff}}")
        self.write("VERSION", "2.0.1\n")
        self.write(".gitignore", "docs/reviews/raw/\n")
        self.write(".claude/review/SKILL.md", "Use `WaveService` and `GoneService` and `gone_file.md` and `VERSION`.\n")
        self.write(".claude/review/lenses/5-flow.md", "Find a lost wave. SECRET EXAMPLE\n")
        self.write("src/wave.py", "class WaveService: pass\n")
        self.write("tests/test_old.py", "def test_old():\n    pass\n")
        for day in ("2026-02-01", "2026-02-02", "2026-02-03"):
            self.write(f"docs/reviews/rca-x-{day}.md", RCA)
        self.write("docs/lessons/a.md", "# Lessons\n### Old one\nSource: 2025-12-01\n### New one\nSource: 2026-02-02\n")
        self.commit("base")
        self.write(kit + "cases/lost-wave.toml", CASE.format(commit=self.git("rev-parse", "HEAD").strip()))
        self.commit("case")
        self.machine = FakeMachine()
        self.machine.edit = good_edit

    def git_in(self, cwd, *args):
        return subprocess.run(["git", "-C", str(cwd), *args], check=True, capture_output=True, text=True).stdout

    def git(self, *args):
        return self.git_in(self.repo, *args)

    def write(self, rel, text):
        path = self.repo / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(text.encode("utf-8"))

    def commit(self, message):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message)
        self.git("push", "-q", "origin", "main")

    def call(self, *args, machine=None):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            rc = rr.main(["--kit", str(self.repo / "tools/review_refresh_kit"), *args], machine or self.machine)
        return rc, out.getvalue()

    def notes(self):
        return json.loads(next(self.state.glob("20*/state.json")).read_text(encoding="utf-8"))["notes"]

    def remote_branches(self):
        return self.git("ls-remote", "--heads", "origin")

    def edit_config(self, transform):
        path = self.repo / "tools/review_refresh_kit/config.toml"
        path.write_text(transform(path.read_text(encoding="utf-8")), encoding="utf-8")

    def enable_escapes(self, keep_records=False, days=None):
        def change(text):
            text = text.replace("[due]\n", "[due]\nescapes = 3\n")
            text = text.replace("[evidence]\n", '[evidence]\nescapes = ["docs/reviews/escapes/*.toml"]\n')
            if not keep_records:  # only the [due] numbers: the [evidence] glob keeps the records counted
                text = re.sub(r"(?m)^records(?:_after_days)? = \d+\n", "", text)
            if days is not None:
                text = re.sub(r"(?m)^days = \d+$", f"days = {days}", text)
            return text
        self.edit_config(change)

    def escape_toml(self, severity="HIGH", reached_user=False):
        return f'severity = "{severity}"\nreached_user = {"true" if reached_user else "false"}\nmechanism = "missed case"\n'


class DueTests(RefreshCase):
    def test_due_at_the_number_of_new_records(self):
        rc, out = self.call("due")
        self.assertEqual((rc, "3 new records" in out), (0, True), out)

    def test_records_before_the_last_refresh_do_not_count(self):
        self.write("docs/reviews/refresh-2026-02-03.md", "# R\n")
        self.commit("refresh")
        rc, out = self.call("due")
        self.assertEqual((rc, "1 new records in 26 days since 2026-02-03" in out), (1, True), out)

    def test_after_the_days_a_few_records_are_enough(self):
        self.write("docs/reviews/refresh-2026-02-03.md", "# R\n")
        self.commit("refresh")
        self.assertEqual(self.call("due", machine=FakeMachine("2026-03-06"))[0], 0)

    def test_the_trunk_on_the_remote_counts_not_the_checkout(self):
        for path in self.repo.glob("docs/reviews/rca-*.md"):
            path.unlink()
        self.assertEqual(self.call("due")[0], 0)

    def test_a_branch_that_waits_for_its_merge_blocks_the_next_run(self):
        self.git("push", "-q", "origin", "main:refs/heads/review-refresh/2026-02-20")
        self.machine.open_prs["review-refresh/2026-02-20"] = "https://example.invalid/pr/1"
        rc, out = self.call("run")
        self.assertEqual((rc, "waits for its merge" in out), (0, True), out)
        self.assertEqual(self.machine.asked, [])

    def test_a_branch_whose_pull_request_was_closed_does_not_block(self):
        self.git("push", "-q", "origin", "main:refs/heads/review-refresh/2026-02-20")
        rc, out = self.call("due")
        self.assertEqual((rc, "waits" in out), (0, False), out)
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertTrue(self.machine.asked, out)

    def test_an_unreadable_pull_request_list_is_cannot_tell(self):
        self.git("push", "-q", "origin", "main:refs/heads/review-refresh/2026-02-20")
        plain = self.machine.command
        self.machine.command = lambda args, cwd, timeout: (1, "no auth") if args[:3] == ["gh", "pr", "list"] else plain(args, cwd, timeout)
        self.assertEqual(self.call("due")[0], 2)

    def test_f3_a_dry_run_that_cannot_tell_if_it_is_due_tells_nobody(self):
        self.git("push", "-q", "origin", "main:refs/heads/review-refresh/2026-02-20")
        plain = self.machine.command
        self.machine.command = lambda args, cwd, timeout: (1, "no auth") if args[:3] == ["gh", "pr", "list"] else plain(args, cwd, timeout)
        self.assertEqual(self.call("run", "--dry-run")[0], 2)
        self.assertEqual(self.machine.notices, [])
        self.assertEqual(self.call("run")[0], 2)  # the scheduled task has no console: it still tells
        self.assertEqual([title for title, _ in self.machine.notices], ["Toy: the review refresh cannot tell if it is due"])

    def test_a_crash_of_due_exits_2_and_prints_its_traceback(self):
        path = self.repo / "tools/review_refresh_kit/config.toml"
        path.write_text(path.read_text(encoding="utf-8").replace('first_since = "2026-01-01"', "first_since = 2026-01-01"), encoding="utf-8")
        rc, out = self.call("due")
        self.assertEqual((rc, "Traceback" in out), (2, True), out)

    def test_a_busy_program_postpones(self):
        self.machine.programs = {"game.exe", "python.exe"}
        rc, out = self.call("run")
        self.assertEqual((rc, "postponed, running: game.exe" in out), (0, True), out)
        self.assertEqual(self.machine.asked, [])

    def test_an_unreadable_program_list_postpones_too(self):
        self.machine.programs = None
        self.assertIn("cannot be read", self.call("run")[1])
        self.assertEqual(self.machine.asked, [])

    def test_a_dry_run_changes_nothing(self):
        rc, out = self.call("run", "--dry-run")
        self.assertEqual((rc, out.strip().splitlines()[-1].startswith("due:")), (0, True), out)
        self.assertFalse(self.state.exists())

    def test_due_at_the_number_of_new_escapes_and_status_names_both_counts(self):
        self.enable_escapes(keep_records=False, days=90)  # 59 days since the first date: the days rule stays quiet
        self.write("docs/reviews/escapes/example.toml", self.escape_toml("CRITICAL", True))
        self.write("docs/reviews/escapes/no-date.toml", self.escape_toml("CRITICAL", True))
        self.write("docs/reviews/escapes/2026-02-10-a.toml", self.escape_toml("HIGH", True))
        self.write("docs/reviews/escapes/2026-02-11-b.toml", self.escape_toml("HIGH", True))
        self.commit("two escapes")
        rc, out = self.call("due")
        self.assertEqual((rc, "2 new escapes" in out, "3 new records" in out), (1, True, True), out)
        self.write("docs/reviews/escapes/2026-02-12-c.toml", self.escape_toml("LOW", False))
        self.commit("third escape")
        rc, out = self.call("due")
        self.assertEqual((rc, "3 new escapes" in out, "3 new records" in out), (0, True, True), out)

    def test_due_on_one_critical_escape_that_reached_a_user(self):
        self.enable_escapes(keep_records=False, days=90)
        self.write("docs/reviews/escapes/2026-02-10-a.toml", self.escape_toml("CRITICAL", False))
        self.commit("critical internal")
        self.assertEqual(self.call("due")[0], 1)
        self.write("docs/reviews/escapes/2026-02-11-b.toml", self.escape_toml("CRITICAL", True))
        self.commit("critical user")
        rc, out = self.call("due")
        self.assertEqual((rc, "2 new escapes" in out), (0, True), out)

    def test_due_after_days_with_one_new_escape(self):
        self.enable_escapes(keep_records=False)
        self.write("docs/reviews/refresh-2026-02-03.md", "# R\n")
        self.write("docs/reviews/escapes/2026-02-10-a.toml", self.escape_toml("MEDIUM", False))
        self.commit("refresh and one escape")
        self.assertEqual(self.call("due", machine=FakeMachine("2026-03-01"))[0], 1)
        self.assertEqual(self.call("due", machine=FakeMachine("2026-03-06"))[0], 0)

    def test_escapes_added_after_last_read_commit_count_regardless_of_date(self):
        self.enable_escapes(keep_records=False)
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/refresh-2026-02-03.md", f"# R\nRead up to trunk commit: {base}\n")
        self.commit("refresh")
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/refresh-2026-02-03.md", f"# R\nRead up to trunk commit: {base}\n")
        self.write("docs/reviews/escapes/2026-01-10-late.toml", self.escape_toml("CRITICAL", True))
        self.commit("late escape")
        rc, out = self.call("due")
        self.assertEqual((rc, "1 new escapes" in out), (0, True), out)


class PackTests(RefreshCase):
    def pack(self):
        out = self.tmp / "pack"
        rc, text = self.call("pack", "--out", str(out))
        self.assertEqual(rc, 0, text)
        return out, "".join(p.read_text(encoding="utf-8") for p in sorted(out.glob("part_*.md")))

    def test_it_holds_the_severe_rows_the_why_and_the_new_lessons_only(self):
        _, text = self.pack()
        for wanted in ("rca-x-2026-02-02.md", "L4 | 1 | HIGH", "Lens 5 read the caller only.", "### New one"):
            self.assertIn(wanted, text)
        for unwanted in ("a typo", "## Deferred", "a footer", "### Old one"):
            self.assertNotIn(unwanted, text)

    def test_names_that_no_file_holds_are_listed_with_their_place(self):
        out, _ = self.pack()
        names = (out / "names.md").read_text(encoding="utf-8")
        self.assertIn("`GoneService` .claude/review/SKILL.md:1", names)
        self.assertIn("`gone_file.md`", names)
        self.assertNotIn("WaveService", names)

    def test_an_empty_pack_is_refused(self):
        rc, text = self.call("pack", "--out", str(self.tmp / "p"), "--since", "2027-01-01")
        self.assertEqual((rc, "is empty" in text), (2, True), text)

    def test_a_failed_evidence_command_is_named(self):
        cfg = rr.load_config(self.repo, self.repo / "tools/review_refresh_kit")
        cfg.data["evidence"]["command"] = [{"name": "x", "run": ["failing-cmd"]}]
        failed = []
        rr.write_pack(cfg, self.machine, self.repo, self.tmp / "p2", "2026-01-01", failed=failed)
        self.assertEqual(failed, ["x (exit 3)"])

    def test_parts_keep_every_block_and_stay_near_the_limit(self):
        blocks = [str(i) * 100 for i in range(9)]
        parts = rr.split_parts(blocks, 2, 250)
        self.assertEqual("".join(parts), "".join(blocks))
        self.assertGreaterEqual(len(parts), 4)
        self.assertEqual(rr.split_parts([], 4, 100), [])

    def test_pack_puts_new_escape_files_first_with_full_text_and_path_heading(self):
        self.edit_config(lambda t: t.replace("[evidence]\n", '[evidence]\nescapes = ["docs/reviews/escapes/*.toml"]\n'))
        self.write("docs/reviews/escapes/example.toml", 'mechanism = "ignore example"\n')
        self.write("docs/reviews/escapes/2026-02-05-missed.toml", 'severity = "HIGH"\nmechanism = "only main hero"\n')
        self.commit("escapes")
        _, text = self.pack()
        self.assertIn("# docs/reviews/escapes/2026-02-05-missed.toml", text)
        self.assertIn('mechanism = "only main hero"', text)
        self.assertNotIn("ignore example", text)
        self.assertLess(text.index("# docs/reviews/escapes/2026-02-05-missed.toml"), text.index("# docs/reviews/rca-x-2026-02-01.md"))

    def test_an_escape_edited_after_the_read_commit_does_not_go_back_into_the_pack(self):
        self.edit_config(lambda t: t.replace("[evidence]\n", '[evidence]\nescapes = ["docs/reviews/escapes/*.toml"]\n'))
        self.write("docs/reviews/escapes/2026-01-10-old.toml", 'mechanism = "the first text"\n')
        self.commit("old escape")
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/escapes/2026-01-10-old.toml", 'mechanism = "the first text"\nfixed = "abc1234"\n')
        self.write("docs/reviews/rca-y-2026-02-04.md", RCA)
        self.commit("the fix of the old escape and a new record")
        cfg = rr.load_config(self.repo, self.repo / "tools/review_refresh_kit")
        parts = rr.write_pack(cfg, self.machine, self.repo, self.tmp / "p4", "2026-01-01", base=base)
        text = "".join(p.read_text(encoding="utf-8") for p in parts)
        self.assertIn("rca-y-2026-02-04.md", text)
        self.assertNotIn("the first text", text)

    def test_pack_expands_root_placeholder_in_evidence_commands(self):
        cfg = rr.load_config(self.repo, self.repo / "tools/review_refresh_kit")
        cfg.data["evidence"]["command"] = [{"name": "ledger", "run": ["ledger-cmd", "{root}/tools/review_ledger.py", "stats"]}]
        rr.write_pack(cfg, self.machine, self.repo, self.tmp / "p3", "2026-01-01")
        cmd = next(c for c in self.machine.commands if c[0] == "ledger-cmd")
        self.assertEqual(cmd[1], f"{self.repo.as_posix()}/tools/review_ledger.py")


class RunTests(RefreshCase):
    def test_a_good_run_ends_with_a_pushed_branch_and_a_pull_request(self):
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        branch = "review-refresh/2026-03-01"
        self.assertIn(branch, self.remote_branches())
        self.git("fetch", "-q", "origin")
        self.assertEqual(self.git("show", f"origin/{branch}:.claude/review/lenses/5-flow.md"), "Find a lost wave. New check.\n")
        self.assertEqual(self.git("log", "-1", "--format=%B", f"origin/{branch}").strip(),
                         "docs(review): v2.0.1 - refresh\n\nOne check is new.\n\nReplay: 5-flow.md too few cases (1 cases)")
        created = next(c for c in self.machine.commands if c[:3] == ["gh", "pr", "create"])
        self.assertEqual(created[created.index("--base") + 1], "main")
        self.assertEqual(self.git("rev-parse", "main"), self.git("rev-parse", "origin/main"), "the trunk did not move")
        self.assertEqual(list(self.trees.iterdir()), [])
        self.assertIn("https://example.invalid/pr/7", self.machine.notices[0][1])
        self.assertIn("replay lost-wave (visible): old 3/3, new 3/3, decoy old 0, decoy new 0", self.notes())

    def test_only_the_editor_may_edit_and_nobody_may_commit(self):
        self.call("run")
        for asked in self.machine.asked:
            editor = asked["name"].startswith(("prompt_editor", "prompt_repair"))
            self.assertEqual("Edit" in asked["tools"], editor, asked)
            self.assertEqual(asked["edit"], editor, asked)
            nothing = asked["name"].startswith(("prompt_reader", "prompt_case"))
            self.assertEqual(asked["commands"], [] if nothing else ["git log"], asked)

    def stopped(self, edit, words):
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual((rc, words in out), (1, True), out)
        self.assertNotIn("review-refresh", self.remote_branches())
        self.assertNotIn("create", [c[2] for c in self.machine.commands if c[0] == "gh"])

    def test_a_change_to_another_file_stops_the_run(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / "src/wave.py").write_text("changed\n", encoding="utf-8")
        self.stopped(edit, "files it may not change: src/wave.py")

    def test_a_file_in_the_draft_outside_the_review_stops_the_run(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "settings.json").write_text("{}", encoding="utf-8")
        self.stopped(edit, "review.files does not allow: settings.json")

    def test_a_new_and_a_deleted_checklist_travel_with_the_draft(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/9-new.md").write_text("new\n", encoding="utf-8")
            (draft / "_claude/review/SKILL.md").unlink()
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 0)
        self.git("fetch", "-q", "origin")
        listed = self.git("ls-tree", "-r", "--name-only", "origin/review-refresh/2026-03-01", "--", ".claude").split()
        self.assertEqual(listed, [".claude/review/lenses/5-flow.md", ".claude/review/lenses/9-new.md"])

    def test_the_draft_holds_no_settings_folder(self):
        seen = []
        self.machine.edit = lambda m, name, prompt, cwd: seen.extend(
            p.as_posix() for p in Path(re.search(r"DRAFT (\S+)", prompt).group(1)).rglob("*"))
        self.call("run")
        self.assertTrue(any("/_claude/" in p for p in seen))
        self.assertFalse(any("/.claude" in p for p in seen))

    def test_a_removed_test_stops_the_run(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / "tests/test_old.py").write_text("x = 1\n", encoding="utf-8")
        self.stopped(edit, "a check was silenced")

    def test_a_silencing_word_in_a_new_file_stops_the_run(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / "tests/test_new.py").write_text("import os  # noqa\n", encoding="utf-8")
        self.stopped(edit, "a check was silenced")

    def test_a_checklist_that_only_grows_stops_the_run(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/SKILL.md").write_text("x" * 700, encoding="utf-8")
        self.stopped(edit, "over the limit of 600")

    def test_an_editor_that_was_refused_is_asked_once_more_and_then_the_run_stops(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (rc, "I am blocked. When you allow it I can say DONE.") if how.get("edit") else (rc, text)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual((rc, "gave no usable answer" in out), (1, True), out)
        self.assertEqual(self.machine.names().count("prompt_editor"), 2)

    def test_an_editor_that_writes_no_record_stops_the_run(self):
        self.stopped(lambda *a: None, "wrote no record")

    def test_a_red_gate_goes_back_to_the_editor_once_and_then_passes(self):
        self.machine.gates = [GREEN, (1, "ran, 1 failed: test_x")]
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertIn("prompt_repair_edit_1", self.machine.names())
        findings = next(self.state.glob("20*/gates_edit_1.md")).read_text(encoding="utf-8")
        self.assertIn("1 failed: test_x", findings)

    def test_gates_that_stay_red_stop_the_run(self):
        self.machine.gates = [GREEN, RED, RED]
        rc, out = self.call("run")
        self.assertEqual((rc, "gates still fail after the repairs: tests" in out), (1, True), out)
        self.assertNotIn("review-refresh", self.remote_branches())

    def test_a_file_that_a_gate_leaves_behind_is_not_the_editors_work(self):
        plain = self.machine.command

        def command(args, cwd, timeout, **how):
            if args[0] == "gate-tests":
                (Path(cwd) / "cache").mkdir(exist_ok=True)
                (Path(cwd) / "cache/left.bin").write_bytes(b"x")
            return plain(args, cwd, timeout)
        self.machine.command = command
        ask = self.machine.claude

        def claude(prompt_file, *args, **how):  # a critic with a finding, so that the editor works once more after the gates
            rc, text = ask(prompt_file, *args, **how)
            return (rc, "FINDINGS: 1\nLOW\nREVIEW COMPLETE") if Path(prompt_file).stem == "prompt_critic" else (rc, text)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.git("fetch", "-q", "origin")
        self.assertNotIn("left.bin", self.git("ls-tree", "-r", "--name-only", "origin/review-refresh/2026-03-01"))

    def test_a_gate_that_exits_0_without_its_proof_is_red(self):
        self.machine.gates = [GREEN, (0, "0 tests"), (0, "0 tests")]
        self.assertIn("gates still fail", self.call("run")[1])

    def test_a_gate_sees_the_proof_that_a_test_runner_prints_on_stderr(self):
        gate = {"name": "t", "run": [sys.executable, "-c", "import sys; sys.stderr.write('Ran 12345 tests')"], "must_hold": r"(?m)^Ran \d{5,} tests"}
        run = types.SimpleNamespace(machine=rr.Machine(), tree=self.repo, cfg={"gate": [gate]})
        self.assertEqual(rr.Run.red_gates(run), [])

    def test_the_replay_judges_the_text_that_the_critic_had_corrected(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md").write_text("Only style.\n", encoding="utf-8")
        self.machine.edit = edit
        self.machine.outside_answer = "FINDINGS: 1\nLOW"
        self.machine.replay_answer = lambda lens, label="", decoy=False: "nothing" if "Only style" in lens else "FINDING 1: src/wave.py:1\nA wave is lost."
        rc, out = self.call("run")
        self.assertEqual((rc, "replay verdict is worse for: 5-flow.md" in out), (1, True), out)

    def test_a_changed_lens_without_a_case_is_named_beside_one_that_has_a_case(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/6-new.md").write_text("Find more.\n", encoding="utf-8")
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 0)
        self.assertIn("replay: no case covers 6-new.md, so its new text is unproved", self.notes())

    def test_a_known_defect_that_the_new_text_misses_stops_the_run(self):
        self.machine.replay_answer = lambda lens, label="", decoy=False: "nothing" if "New check" in lens else "FINDING 1: src/wave.py:1\nA wave is lost."
        rc, out = self.call("run")
        self.assertEqual((rc, "replay verdict is worse for: 5-flow.md" in out), (1, True), out)
        self.assertEqual(sum(n.startswith("prompt_case1_old") for n in self.machine.names()), 3)
        self.assertEqual(sum(n.startswith("prompt_case1_new") for n in self.machine.names()), 3)

    def test_a_replay_never_shows_the_redacted_example(self):
        seen = []
        self.machine.replay_answer = lambda lens, label="", decoy=False: seen.append(lens) or "FINDING 1: src/wave.py:1\nA wave is lost."
        self.call("run")
        self.assertTrue(seen)
        self.assertFalse(any("SECRET EXAMPLE" in text for text in seen))

    def test_findings_of_the_critic_go_to_a_repair_and_the_gates_run_again(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (rc, "FINDINGS: 1\nHIGH\nREVIEW COMPLETE") if Path(prompt_file).stem == "prompt_critic" else (rc, text)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertIn("prompt_repair_critic", self.machine.names())
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 3)

    def test_a_second_call_goes_on_at_the_stage_that_stopped(self):
        self.machine.gates = [GREEN, RED, RED]
        self.call("run")
        again = FakeMachine("2026-03-02")
        again.edit = good_edit
        rc, out = self.call("run", machine=again)
        self.assertEqual(rc, 0, out)
        self.assertNotIn("prompt_reader_part_1", again.names())
        self.assertNotIn("prompt_editor", again.names())

    def test_three_attempts_then_a_notice_and_no_new_run_the_next_day(self):
        for i in range(rr.MAX_ATTEMPTS):
            self.machine.gates = ([GREEN] if i == 0 else []) + [RED, RED]
            self.assertEqual(self.call("run")[0], 1)
        self.assertIn("gave up", self.machine.notices[-1][0])
        later = FakeMachine("2026-03-02")
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, "7 days lie between two runs" in out, later.asked), (0, True, []), out)

    def test_a_second_run_at_the_same_time_does_nothing(self):
        lock = rr.take_lock(self.state)
        self.assertIsNotNone(lock)
        self.addCleanup(rr.release_lock, lock)
        self.assertIn("another run holds the lock", self.call("run")[1])
        self.assertEqual(self.machine.asked, [])

    def test_status_names_the_stage_and_the_reason(self):
        self.assertIn("no run yet", self.call("status")[1])
        self.machine.gates = [GREEN, RED, RED]
        self.call("run")
        out = self.call("status")[1]
        self.assertIn("5 of 9 stages", out)
        self.assertIn("STOPPED (attempt 1 of 3)", out)

    def test_editor_cannot_change_cases_even_when_also_editable_lists_them(self):
        self.edit_config(lambda t: t.replace('also_editable = ["tests/*.py"]',
                                             'also_editable = ["tests/*.py", "tools/review_refresh_kit/cases/*.toml"]'))
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / "tools/review_refresh_kit/cases/new.toml").write_text("lens = '5-flow.md'\n", encoding="utf-8")
        self.stopped(edit, "files it may not change: tools/review_refresh_kit/cases/new.toml")

    def test_hidden_dir_reaches_every_model_run(self):
        hidden = self.tmp / "hidden"
        hidden.mkdir()
        (hidden / "h-case.toml").write_text(CASE.format(commit=self.git("rev-parse", "HEAD").strip()), encoding="utf-8")
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{hidden.as_posix()}"\n')
        self.machine.gates = [GREEN, RED, GREEN, GREEN]
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (rc, "FINDINGS: 1\nLOW\nREVIEW COMPLETE") if Path(prompt_file).stem == "prompt_critic" else (rc, text)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        names = self.machine.names()
        for prefix in ("prompt_reader", "prompt_editor", "prompt_repair_edit_1", "prompt_critic",
                       "prompt_repair_critic", "prompt_critic_2", "prompt_case1_", "prompt_case2_"):
            self.assertTrue(any(n.startswith(prefix) for n in names), (prefix, names))
        for asked in self.machine.asked:
            self.assertEqual([Path(p).resolve() for p in asked["hidden"]], [hidden.resolve()], asked["name"])

    def test_leak_gate_stops_when_changed_checklist_contains_redact_string(self):
        def edit(machine, name, prompt, cwd):  # the base text holds the string once; the change adds it again
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md").write_text(
                "Find a lost wave. SECRET EXAMPLE\nNew check with SECRET EXAMPLE inside.\n", encoding="utf-8")
        self.stopped(edit, "leaks replay case")

    def test_leak_gate_lets_a_change_keep_case_text_that_a_person_wrote_before(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md").write_text(
                "Find a lost wave. SECRET EXAMPLE\nNew check.\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual((rc, "leaks replay case" in out), (0, False), out)

    def test_leak_gate_stops_when_changed_checklist_contains_sample_line_after_repair(self):
        hidden = self.tmp / "hidden"
        hidden.mkdir()
        sample_line = "This hidden sample sentence is longer than twenty chars."
        (hidden / "h-case.toml").write_text(
            CASE.format(commit=self.git("rev-parse", "HEAD").strip()) + f'samples = ["FINDING 1:\\n{sample_line}"]\n',
            encoding="utf-8",
        )
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{hidden.as_posix()}"\n')
        self.machine.gates = [GREEN, RED]

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md"
            if name == "prompt_editor":
                draft.write_text("Find a lost wave. FINDING 1:\n", encoding="utf-8")  # <= 20 chars: allowed
            else:
                draft.write_text(f"Find a lost wave.\n{sample_line}\n", encoding="utf-8")
        self.stopped(edit, "leaks replay case")

    def test_untrusted_code_stop_is_default_and_blocks_gates_when_code_changed(self):
        self.edit_config(lambda t: t.replace('[gate_policy]\nuntrusted = "run"\n', ""))
        rc, out = self.call("run")
        self.assertEqual((rc, "tests/test_new.py" in out), (1, True), out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 1, "trunk gate only")

    def test_untrusted_code_stop_runs_gates_when_only_review_and_markdown_changed(self):
        self.edit_config(lambda t: t.replace('[gate_policy]\nuntrusted = "run"\n', ""))
        self.edit_config(lambda t: t.replace('also_editable = ["tests/*.py"]', 'also_editable = ["tests/*.py", "docs/*.md"]'))

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text("# Refresh\n## Summary\nMarkdown only.\n", encoding="utf-8")
            (cwd / "docs/notes.md").write_text("Note.\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 2)

    def test_untrusted_code_draft_skips_local_gates_and_opens_draft_pr(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "draft"'))
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 1, "local gate skipped on model code")
        self.assertIn("gates not run on model-written code: the pull request is a draft", self.notes())
        created = next(c for c in self.machine.commands if c[:3] == ["gh", "pr", "create"])
        self.assertIn("--draft", created)

    def test_untrusted_code_run_runs_local_gates_without_draft_flag(self):
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 2)
        created = next(c for c in self.machine.commands if c[:3] == ["gh", "pr", "create"])
        self.assertNotIn("--draft", created)

    def test_untrusted_code_stop_blocks_code_added_by_critic_repair(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "stop"'))

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text("# Refresh\n## Summary\nText first.\n", encoding="utf-8")
            if name == "prompt_repair_critic":
                (cwd / "tests/test_new.py").write_text("def test_new():\n    pass\n", encoding="utf-8")
        self.machine.edit = edit
        self.machine.outside_answers = ["FINDINGS: 1\nLOW", "FINDINGS: none"]
        rc, out = self.call("run")
        self.assertEqual((rc, "tests/test_new.py" in out), (1, True), out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 2, "no gate after critic repair wrote code")

    def test_critic_second_pass_stops_on_critical_or_high(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            stem = Path(prompt_file).stem
            if stem == "prompt_critic":
                return 0, "FINDINGS: 1\nHIGH: bad rule\nREVIEW COMPLETE"
            if stem == "prompt_critic_2":
                return 0, "FINDINGS: 1\nCRITICAL: still wrong\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual((rc, "CRITICAL or HIGH" in out, self.machine.open_prs), (1, True, {}), out)
        self.assertTrue((self.state / "2026-03-01/critic_claude_2.md").exists())

    def test_critic_second_pass_runs_outside_critic_and_notes_remaining_count(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            stem = Path(prompt_file).stem
            if stem == "prompt_critic":
                return 0, "FINDINGS: 1\nHIGH: fix me\nREVIEW COMPLETE"
            if stem == "prompt_critic_2":
                return 0, "FINDINGS: 1\nLOW: minor phrasing\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.machine.outside_answers = ["FINDINGS: none", "FINDINGS: 2\nMEDIUM: a\nLOW: b"]
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertTrue((self.state / "2026-03-01/critic_claude_2.md").exists())
        self.assertTrue((self.state / "2026-03-01/critic_outside_2.md").exists())
        self.assertIn("critic second pass: 3 remaining non-severe findings", self.notes())

    def test_f7_the_critic_diff_keeps_crlf_line_ends_as_they_are(self):
        self.write(".claude/review/lenses/5-flow.md", "Find a lost wave.\r\nSECRET EXAMPLE\r\n")
        self.commit("crlf lens")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md").write_bytes(
                b"Find a lost wave. New check.\r\n")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        raw = (self.state / "2026-03-01/change.diff").read_bytes()
        self.assertIn(b"\r\n", raw)
        self.assertNotIn(b"\r\r\n", raw)

    def test_a_repair_that_disputes_a_critic_finding_stops_the_run_for_a_person(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem == "prompt_critic":
                return 0, "FINDINGS: 1\nHIGH | 5-flow.md:1 | the check is false\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "## Disputed\nThe HIGH is wrong: src/wave.py:1.\n",
                                  encoding="utf-8")
        self.machine.claude, self.machine.edit = claude, edit
        rc, out = self.call("run")
        self.assertEqual((rc, "disputes" in out, self.machine.open_prs), (1, True, {}), out)

    def test_a_disputed_section_that_says_none_lets_the_run_go_on(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem == "prompt_critic":
                return 0, "FINDINGS: 1\nLOW | 5-flow.md:1 | a word\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text(record.read_text(encoding="utf-8") + "## Disputed\nnone\n", encoding="utf-8")
        self.machine.claude, self.machine.edit = claude, edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)

    def test_critic_counts_read_the_severity_that_starts_a_finding_never_a_quoted_word(self):
        quoted = ("FINDINGS: 1\nMEDIUM | lenses/5-flow.md:4 | the rule is vague\n"
                  "> A HIGH names the defect that now gets past the review.\n"
                  "What I could not check: CRITICAL paths at run time.\nREVIEW COMPLETE")
        self.assertEqual(rr.critic_counts(quoted), (0, 1))
        listed = "FINDINGS: 3\n1. HIGH | a.md:1 | wrong\n**CRITICAL** | b.md:2 | worse\n- LOW | c.md:3 | style\nREVIEW COMPLETE"
        self.assertEqual(rr.critic_counts(listed), (2, 1))

    def test_critic_counts_take_a_finding_without_a_readable_severity_as_severe(self):
        self.assertEqual(rr.critic_counts("FINDINGS: 2\nLOW | a.md:1 | style\nsomething else is off\nREVIEW COMPLETE"), (1, 1))
        self.assertEqual(rr.critic_counts("The diff looks wrong to me.\nREVIEW COMPLETE")[0], 1)
        self.assertEqual(rr.critic_counts("FINDINGS: none\nREVIEW COMPLETE"), (0, 0))

    def test_critic_counts_never_read_a_severe_finding_as_none(self):
        contradicted = "FINDINGS: none\nHIGH | a.py:1 | broken\nREVIEW COMPLETE"
        self.assertFalse(rr.no_findings(contradicted))
        self.assertEqual(rr.critic_counts(contradicted), (1, 0))
        self.assertEqual(rr.critic_counts("FINDINGS: several\nFINDING 1: HIGH | a.py:1 | broken\nREVIEW COMPLETE"), (1, 0))
        self.assertEqual(rr.critic_counts("FINDINGS: several\nthe rule is wrong\nREVIEW COMPLETE"), (1, 0))
        two = "FINDINGS: 2\nFINDING 1: LOW | a.md:1 | x\nFINDING 2: MEDIUM | b.md:2 | y\nREVIEW COMPLETE"
        self.assertEqual(rr.critic_counts(two), (0, 2))

    def test_a_resumed_critic_stage_runs_the_gates_and_the_policy_again(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "stop"'))
        plain, first = self.machine.claude, {"on": True}

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem == "prompt_critic" and first["on"]:
                return 0, "FINDINGS: 1\nHIGH | 5-flow.md:1 | wrong\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            (cwd / re.search(r"RECORD (\S+)", prompt).group(1)).write_text("# Refresh\n## Summary\nText.\n", encoding="utf-8")
            if name == "prompt_repair_critic":
                (cwd / "tests/test_new.py").write_text("def test_new():\n    pass\n", encoding="utf-8")
        self.machine.claude, self.machine.edit = claude, edit
        rc, out = self.call("run")
        self.assertEqual((rc, "tests/test_new.py" in out), (1, True), out)
        first["on"] = False
        rc, out = self.call("run")
        self.assertEqual((rc, "tests/test_new.py" in out, self.machine.open_prs), (1, True, {}), out)

    def test_the_replay_compares_with_the_commit_the_run_read_not_a_newer_trunk(self):
        plain, limit = self.machine.claude, {"on": True}

        def claude(prompt_file, *args, **how):
            if limit["on"] and Path(prompt_file).stem.startswith("prompt_case1_"):
                return 0, "usage limit reached"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        self.write(".claude/review/lenses/5-flow.md", "Find a lost wave. New check.\n")
        self.commit("the same text reaches the trunk")
        limit["on"] = False
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertIn("replay lost-wave (visible): old 3/3, new 3/3, decoy old 0, decoy new 0", self.notes())

    def test_an_outside_critic_answer_without_its_end_line_stops_the_run(self):
        self.machine.outside_raw = True
        rc, out = self.call("run")
        self.assertEqual((rc, "outside critic outside gave no complete answer" in out, self.machine.open_prs), (1, True, {}), out)

    def test_an_old_outside_answer_never_stands_for_a_new_one(self):
        self.machine.outside_rc = 1  # writes its answer, then fails
        rc, out = self.call("run")
        self.assertEqual((rc, "outside critic outside gave no answer (exit 1)" in out), (1, True), out)
        self.machine.outside_rc, self.machine.outside_silent = 0, True
        rc, out = self.call("run")
        self.assertEqual((rc, "outside critic outside gave no answer (exit 0)" in out, self.machine.open_prs), (1, True, {}), out)

    def test_a_hidden_case_folder_that_is_missing_stops_the_run(self):
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{(self.tmp / "nowhere").as_posix()}"\n')
        rc, out = self.call("run")
        self.assertEqual((rc, "is not a folder" in out, self.machine.open_prs), (1, True, {}), out)

    def test_a_hidden_case_folder_inside_the_repository_stops_the_run(self):
        (self.repo / "hidden").mkdir()
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{(self.repo / "hidden").as_posix()}"\n')
        rc, out = self.call("run")
        self.assertEqual((rc, "inside the repository" in out, self.machine.open_prs), (1, True, {}), out)

    def test_the_record_holds_one_read_marker_that_the_script_wrote_after_every_repair(self):
        base = self.git("rev-parse", "origin/main").strip()

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_editor":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "Read up to trunk commit: 0000000\n"
                                  f"Read up to trunk commit: {base}\n", encoding="utf-8")
        self.machine.edit = edit
        self.machine.outside_answers = ["FINDINGS: 1\nLOW | 5-flow.md:1 | a word", "FINDINGS: none"]
        self.assertEqual(self.call("run")[0], 0)
        self.assertIn("prompt_repair_critic", self.machine.names())
        self.git("fetch", "-q", "origin")
        record = self.git("show", "origin/review-refresh/2026-03-01:docs/reviews/refresh-2026-03-01.md")
        self.assertEqual(re.findall(r"(?m)^Read up to trunk commit: (\S+)", record), [base])

    def test_show_at_reads_a_crlf_blob_as_the_checkout_reads_it(self):
        self.write(".claude/review/lenses/5-flow.md", "Find a lost wave.\r\nSECRET EXAMPLE\r\n")
        self.commit("crlf")
        text = rr.show_at(self.machine, self.repo, "HEAD", ".claude/review/lenses/5-flow.md")
        self.assertEqual(text, (self.repo / ".claude/review/lenses/5-flow.md").read_text(encoding="utf-8"))

    def test_a_deleted_checklist_without_a_case_is_reported_unproved(self):
        self.write(".claude/review/lenses/7-old.md", "Old check.\n")
        self.commit("old lens")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/7-old.md").unlink(missing_ok=True)
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 0)
        self.git("fetch", "-q", "origin")
        body = self.git("log", "-1", "--format=%B", "origin/review-refresh/2026-03-01")
        self.assertIn("7-old.md unproved (0 cases)", body)

    def test_case_file_names_keep_names_that_git_would_quote(self):
        class Quoting:
            def command(self, args, cwd, timeout):
                if "-z" in args:
                    return 0, "src/café.py\0src/other.txt\0"
                return 0, '"src/caf\\303\\251.py"\nsrc/other.txt\n'
        self.assertEqual(rr.case_file_names(Quoting(), self.repo, {"commit": "abc", "files": ["src/*.py"]}), ["café.py"])

    def test_a_question_is_no_finding_for_the_replay_judge(self):
        case = {"expect": [r"lost", r"wave"]}
        self.assertFalse(rr.case_found("FINDING 1: src/wave.py:1\nIs a wave lost here?\nREVIEW COMPLETE", case, ["wave.py"]))
        self.assertTrue(rr.case_found("FINDING 1: src/wave.py:1\nIs a wave lost here?\nA wave is lost.", case, ["wave.py"]))

    def test_the_replay_hides_a_sample_line_that_a_person_wrote_into_the_checklist(self):
        path = self.repo / "tools/review_refresh_kit/cases/lost-wave.toml"
        path.write_text(path.read_text(encoding="utf-8") + "samples = ['''FINDING 1: src/wave.py:1\nA wave is lost in the long "
                        "sample sentence.''']\n", encoding="utf-8")
        self.write(".claude/review/lenses/5-flow.md", "Find a lost wave.\nA wave is lost in the long sample sentence.\n")
        self.commit("a sample in the checklist")
        seen = []
        self.machine.replay_answer = lambda lens, label, decoy: seen.append(lens) or "FINDING 1: src/wave.py:1\nA wave is lost."
        rr.replay(rr.load_config(self.repo, self.repo / "tools/review_refresh_kit"), self.machine, self.repo, self.tmp / "replay")
        self.assertEqual(len(seen), 3)
        self.assertFalse([lens for lens in seen if "long sample sentence" in lens])

    def test_a_leftover_replay_checkout_is_never_judged(self):
        case_commit = re.search(r'commit = "(\w+)"', (self.repo / "tools/review_refresh_kit/cases/lost-wave.toml")
                                .read_text(encoding="utf-8")).group(1)
        self.write("src/wave.py", "class WaveService:\n    pass  # later\n")
        self.commit("later")
        out = self.tmp / "replay"
        self.git("worktree", "add", "--detach", str(out / "tree_case1"), "HEAD")
        rows = rr.replay(rr.load_config(self.repo, self.repo / "tools/review_refresh_kit"), self.machine, self.repo, out)
        self.assertEqual([r["new"] for r in rows], [3])
        self.assertEqual(self.machine.replay_heads["case1_new_1"], case_commit)

    def test_replay_finding_block_requires_expect_and_case_file_in_same_block(self):
        case = {"expect": [r"lost", r"wave"]}
        self.assertTrue(rr.case_found("FINDING 1: src/wave.py:1\nA wave is lost.\nREVIEW COMPLETE", case, ["wave.py"]))
        self.assertFalse(rr.case_found(
            "FINDING 1: src/wave.py:1\nMissing check.\n\nFINDING 2: src/other.py:2\nA wave is lost.",
            case, ["wave.py"],
        ))
        self.assertFalse(rr.case_found("FINDING 1:\nIs a wave lost?", case, ["wave.py"]))
        self.assertFalse(rr.case_found("src/wave.py:1 a wave is lost", case, ["wave.py"]))
        self.assertTrue(rr.case_found("FINDING 1: RegionHint\nA wave is lost.", case, ["RegionHint"]))

    def test_replay_runs_equal_count_and_retries_only_incomplete_answers(self):
        plain = self.machine.claude
        incomplete = {"done": False}
        prompts = []

        def claude(prompt_file, *args, **how):
            stem = Path(prompt_file).stem
            if stem.startswith("prompt_case1_"):
                prompts.append(Path(prompt_file).read_text(encoding="utf-8"))
            if stem == "prompt_case1_old_1" and not incomplete["done"]:
                incomplete["done"] = True
                self.machine.asked.append({"name": stem, "hidden": list(how.get("hidden", ()))})
                return 0, "cut off before end"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.machine.replay_answer = lambda lens, label, decoy: (
            "nothing" if label == "case1_new_1" else "FINDING 1: src/wave.py:1\nA wave is lost."
        )
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(self.machine.names().count("prompt_case1_old_1"), 2, "incomplete answer retried once")
        self.assertEqual(self.machine.names().count("prompt_case1_new_1"), 1, "miss is never retried")
        self.assertEqual(sum(n.startswith("prompt_case1_new_") for n in self.machine.names()), 3)
        self.assertIn("replay lost-wave (visible): old 3/3, new 2/3, decoy old 0, decoy new 0", self.notes())
        self.assertTrue(any("FINDING <n>:" in p for p in prompts))

    def test_replay_bootstrap_and_small_sample_verdicts(self):
        def row(old, new, runs=3, d_old=0, d_new=0):
            return {"old": old, "new": new, "runs": runs, "decoy_old": d_old, "decoy_new": d_new}
        self.assertEqual(rr.checklist_verdict([]), "unproved")
        self.assertEqual(rr.checklist_verdict([row(2, 0)]), "worse")  # the gate this one replaced stopped here
        self.assertEqual(rr.checklist_verdict([row(1, 0)]), "worse")
        self.assertEqual(rr.checklist_verdict([row(3, 1)]), "too few cases")
        self.assertEqual(rr.checklist_verdict([row(3, 0)]), "worse")
        self.assertEqual(rr.checklist_verdict([row(3, 3, d_old=0, d_new=1), row(3, 3, d_old=0, d_new=1)]), "worse")
        self.assertEqual(rr.checklist_verdict([row(0, 3)] * 4), "better")
        self.assertEqual(rr.checklist_verdict([row(3, 0)] * 4), "worse")
        self.assertEqual(rr.checklist_verdict([row(3, 2), row(3, 2), row(3, 2), row(3, 3)]), "worse")
        self.assertEqual(rr.checklist_verdict([row(2, 3), row(2, 3), row(2, 3), row(3, 3)]), "better")
        self.assertEqual(rr.checklist_verdict([row(3, 3), row(3, 3), row(3, 3), row(3, 0)]), "worse")
        self.assertEqual(rr.checklist_verdict([row(2, 3), row(3, 2), row(2, 2), row(1, 1)]), "inconclusive")
        self.assertEqual(rr.checklist_verdict([row(None, 3, d_old=None)] * 4), "no old text")

    def test_replay_decoy_on_fixed_commit_stops_when_new_exceeds_old_by_two(self):
        bug_commit = self.git("rev-parse", "HEAD").strip()
        self.write("src/wave.py", "class WaveService:\n    def fixed(self): pass\n")
        self.commit("fix wave")
        fix_commit = self.git("rev-parse", "HEAD").strip()
        case_text = CASE.format(commit=bug_commit) + f'fixed = "{fix_commit}"\n'
        self.write("tools/review_refresh_kit/cases/lost-wave.toml", case_text)
        self.commit("add fixed to case")
        hidden = self.tmp / "hidden"
        hidden.mkdir()
        (hidden / "lost-wave-2.toml").write_text(case_text, encoding="utf-8")
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{hidden.as_posix()}"\n')
        self.machine.replay_answer = lambda lens, label, decoy: (
            ("FINDING 1: src/wave.py:1\nA wave is lost." if "New check" in lens else "nothing")
            if decoy else "FINDING 1: src/wave.py:1\nA wave is lost."
        )
        rc, out = self.call("run")
        self.assertEqual((rc, "replay verdict is worse for: 5-flow.md" in out), (1, True), out)
        self.assertIn("replay lost-wave (visible): old 3/3, new 3/3, decoy old 0, decoy new 1", self.notes())
        self.assertIn("replay hidden-1 (hidden): old 3/3, new 3/3, decoy old 0, decoy new 1", self.notes())
        self.assertFalse([n for n in self.notes() if "lost-wave-2" in n], self.notes())  # the name of a hidden case tells
        record = (next(self.trees.iterdir()) / "docs/reviews/refresh-2026-03-01.md").read_text(encoding="utf-8")
        self.assertEqual(("| hidden-1 | hidden |" in record, "lost-wave-2" in record), (True, False), record)
        self.assertIn("hidden-1: lost-wave-2", (self.state / "2026-03-01/replay/hidden.txt").read_text(encoding="utf-8"))
        heads = self.machine.replay_heads
        self.assertEqual({heads["case1-2_old_1"], heads["case1-2_new_1"]}, {fix_commit})
        self.assertEqual({heads["case1_old_1"], heads["case1_new_3"]}, {bug_commit})
        self.assertIn("case2: hidden-1", (self.state / "2026-03-01/replay/cases.txt").read_text(encoding="utf-8"))

    def test_replay_writes_record_section_and_commit_summary_ignoring_editor_text(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text(
                "# Refresh\n## Summary\nOne check is new.\nReplay: 5-flow.md better (99 cases)\n"
                "## Replay (written by the script)\nFake better verdict.\n",
                encoding="utf-8",
            )
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.git("fetch", "-q", "origin")
        branch = "origin/review-refresh/2026-03-01"
        record = self.git("show", f"{branch}:docs/reviews/refresh-2026-03-01.md")
        self.assertIn("## Replay (written by the script)", record)
        self.assertIn("| lost-wave | visible | 3 | 3 | 3 | 0 | 0 |", record)
        self.assertIn("- 5-flow.md: too few cases (1 cases)", record)
        self.assertNotIn("Fake better verdict", record)
        self.assertNotIn("99 cases", record)
        body = self.git("log", "-1", "--format=%B", branch)
        self.assertIn("Replay: 5-flow.md too few cases (1 cases)", body)
        self.assertNotIn("99 cases", body)

    def test_export_includes_v2_tools_escape_example_and_non_markdown_starter_files(self):
        fake = self.tmp / "fake_repo"
        tools = fake / "tools"
        kit = tools / "review_refresh_kit"
        for rel in ("tools/review_route.py", "tools/review_ledger.py", "tools/review_quote_check.py",
                    "tools/register_review_refresh_task.ps1", "tools/tests/test_review_refresh.py",
                    "tools/tests/test_review_tools.py", "tools/review_refresh_kit/reader.md",
                    "tools/review_refresh_kit/editor.md", "tools/review_refresh_kit/repair.md",
                    "tools/review_refresh_kit/critic.md", "tools/review_refresh_kit/handover/HANDOVER.md",
                    "tools/review_refresh_kit/handover/config.example.toml",
                    "tools/review_refresh_kit/handover/case.example.toml",
                    "tools/review_refresh_kit/handover/escape.example.toml",
                    "tools/review_refresh_kit/handover/starter/skill.md",
                    "tools/review_refresh_kit/handover/starter/routing.toml"):
            p = fake / rel
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text("# " + rel + "\n", encoding="utf-8")
        out = self.tmp / "exported"
        cfg = rr.Config(fake, kit, {})
        zip_path = rr.export(cfg, out)
        self.assertTrue(zip_path.exists())
        for rel in ("tools/review_route.py", "tools/review_ledger.py", "tools/review_quote_check.py",
                    "tools/tests/test_review_tools.py", "docs/reviews/escapes/example.toml", "starter/routing.toml"):
            self.assertTrue((out / rel).exists(), rel)
        with self.assertRaises(rr.Stop):
            rr.export(cfg, out)


class FailurePathTests(RefreshCase):
    """What the scheduled run meets when something goes wrong: each test is one finding of the review of 2026-12-03."""

    def failed_once_then_ok(self, key):
        self.machine.fail = {key: 1}
        self.assertEqual(self.call("run")[0], 1 if key != "worktree" else 0)
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(list(self.machine.open_prs), ["review-refresh/2026-03-01"])

    def test_h1_a_push_that_failed_once_is_repeated(self):
        self.failed_once_then_ok("push")

    def test_h1_a_pull_request_that_failed_once_is_repeated_and_made_once(self):
        self.failed_once_then_ok("pr")
        self.assertEqual(sum(c[:3] == ["gh", "pr", "create"] for c in self.machine.commands), 2)

    def test_h1_a_checkout_that_cannot_be_removed_is_no_stop(self):
        self.failed_once_then_ok("worktree")
        self.assertEqual(self.machine.fail["worktree"], 0)
        self.assertTrue(any("ready" in title for title, _ in self.machine.notices))

    def test_h1_an_open_pull_request_is_not_made_again(self):
        self.machine.fail = {"push": 1}
        self.call("run")
        self.machine.open_prs["review-refresh/2026-03-01"] = "https://example.invalid/pr/9"
        self.assertEqual(self.call("run")[0], 0)
        self.assertFalse(any(c[:3] == ["gh", "pr", "create"] for c in self.machine.commands))

    def usage_limit_on_day_one(self):
        self.machine.real_checks = True
        plain, limit = self.machine.claude, {"on": True}

        def claude(prompt_file, *args, **how):
            if limit["on"] and Path(prompt_file).stem.startswith("prompt_reader"):
                return 0, "You have reached your usage limit"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        limit["on"] = False
        self.machine.today += datetime.timedelta(days=1)

    def test_h2_a_stop_does_not_stay_in_the_pull_request(self):
        self.usage_limit_on_day_one()
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        body = (self.state / "2026-03-01/pull-request.md").read_text(encoding="utf-8")
        self.assertNotIn("STOPPED", body)
        status = self.call("status")[1]
        self.assertIn("STOPPED (attempt 1 of 3)", status)

    def test_h2_the_record_is_read_by_the_commit_checks(self):
        self.machine.real_checks = True

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / re.search(r"RECORD (\S+)", prompt).group(1)).write_text("# R\n## Summary\nOk.\n## Evidence\nC:/Users/x/file\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual((rc, "local-path" in out), (1, True), out)

    def test_h3_a_replay_that_hit_the_usage_limit_is_a_stop_and_no_miss(self):
        plain = self.machine.claude
        self.machine.claude = lambda prompt_file, *a, **how: (0, "usage limit reached") if Path(prompt_file).stem.startswith("prompt_case1_") \
            else plain(prompt_file, *a, **how)
        rc, out = self.call("run")
        self.assertEqual((rc, "gave no complete answer" in out), (1, True), out)
        self.assertFalse(any(n.startswith("replay lost-wave") for n in self.notes()))

    def unusable(self, stem, text):
        plain = self.machine.claude
        self.machine.claude = lambda prompt_file, *a, **how: (0, text) if Path(prompt_file).stem.startswith(stem) else plain(prompt_file, *a, **how)
        rc, out = self.call("run")
        self.assertEqual((rc, "gave no usable answer" in out), (1, True), out)

    def test_h3_a_reader_without_its_end_line_is_a_stop(self):
        self.unusable("prompt_reader", "# Report\n## 1. Classes\n")

    def test_h3_a_critic_without_its_end_line_is_a_stop(self):
        self.unusable("prompt_critic", "FINDINGS: none")

    def test_m2_a_file_that_a_gate_rewrote_is_caught_before_the_commit(self):
        plain = self.machine.command

        def command(args, cwd, timeout, **how):
            if args[0] == "gate-tests":
                (Path(cwd) / "src/wave.py").write_text("changed\n", encoding="utf-8")
            return plain(args, cwd, timeout)
        self.machine.command = command
        rc, out = self.call("run")
        self.assertEqual((rc, "files it may not change: src/wave.py" in out), (1, True), out)
        self.assertEqual(self.machine.open_prs, {})

    def quoted(self, report):
        plain = self.machine.claude
        self.machine.claude = lambda prompt_file, *a, **how: (0, report) if Path(prompt_file).stem == "prompt_critic" else plain(prompt_file, *a, **how)
        self.assertEqual(self.call("run")[0], 0)
        self.assertIn("prompt_repair_critic", self.machine.names())

    def test_m3_a_later_quote_of_none_does_not_drop_the_findings(self):
        self.quoted("FINDINGS: 1\nHIGH\nit says\nFINDINGS: none\nREVIEW COMPLETE")

    def test_m3_a_marked_up_first_line_still_counts(self):
        self.quoted("**FINDINGS: 2**\nx\n`FINDINGS: none`\nREVIEW COMPLETE")

    def test_m4_a_crash_in_a_run_counts_as_a_stop_with_its_traceback(self):
        def claude(*args, **how):
            raise RuntimeError("boom")
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual((rc, "Traceback" in out, "boom" in out), (1, True, True), out)
        self.assertIn("STOPPED (attempt 1 of 3)", self.call("status")[1])

    def test_m4_a_run_that_was_killed_three_times_gives_one_notice(self):
        folder = self.state / "2026-02-20"
        folder.mkdir(parents=True)
        (folder / "state.json").write_text(json.dumps({"since": "2026-01-01", "date": "2026-02-20", "done": ["worktree"],
                                                       "attempts": 3, "notes": []}), encoding="utf-8")
        self.call("run")
        self.call("run")
        self.assertEqual(sum("gave up" in title for title, _ in self.machine.notices), 1)

    def test_f3_a_dry_run_writes_no_state_and_tells_nobody(self):
        folder = self.state / "2026-02-20"
        folder.mkdir(parents=True)
        state = folder / "state.json"
        state.write_text(json.dumps({"since": "2026-01-01", "date": "2026-02-20", "done": ["worktree"],
                                     "attempts": 3, "notes": []}), encoding="utf-8")
        before = state.read_bytes()
        rc, out = self.call("run", "--dry-run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(state.read_bytes(), before)
        self.assertEqual(self.machine.notices, [])

    def test_f3_a_run_that_finds_the_lock_taken_writes_no_state(self):
        folder = self.state / "2026-02-20"
        folder.mkdir(parents=True)
        state = folder / "state.json"
        state.write_text(json.dumps({"since": "2026-01-01", "date": "2026-02-20", "done": ["worktree"],
                                     "attempts": 3, "notes": []}), encoding="utf-8")
        lock = rr.take_lock(self.state)
        self.assertIsNotNone(lock)
        self.addCleanup(rr.release_lock, lock)
        before = state.read_bytes()
        rc, out = self.call("run")
        self.assertEqual((rc, "another run holds the lock" in out), (0, True), out)
        self.assertEqual(state.read_bytes(), before)
        self.assertEqual(self.machine.notices, [])

    def test_m4_a_checkout_that_is_gone_starts_the_run_again_from_its_worktree(self):
        self.machine.gates = [GREEN, RED, RED]
        self.assertEqual(self.call("run")[0], 1)
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(len(self.machine.open_prs), 1)

    def test_m7_a_good_run_leaves_no_local_branch(self):
        self.call("run")
        self.assertEqual(self.git("branch", "--list", "review-refresh/*").strip(), "")

    def test_m7_a_new_run_removes_what_an_earlier_one_left(self):
        for i in range(rr.MAX_ATTEMPTS):
            self.machine.gates = ([GREEN] if i == 0 else []) + [RED, RED]
            self.call("run")
        self.assertIn("review-refresh/2026-03-01", self.git("branch", "--list", "review-refresh/*"))
        later = FakeMachine("2026-03-09")
        later.edit = good_edit
        self.assertEqual(self.call("run", machine=later)[0], 0)
        self.assertEqual(self.git("branch", "--list", "review-refresh/*").strip(), "")
        self.assertEqual(list(self.trees.iterdir()), [])

    def test_m9_a_red_trunk_postpones_once_for_each_commit_without_a_model_call(self):
        self.machine.gates = [RED]
        rc, out = self.call("run")
        self.assertEqual((rc, "postponed, the trunk is red" in out), (0, True), out)
        self.assertEqual(self.machine.asked, [])
        self.assertTrue(self.machine.notices)
        self.assertEqual((list(self.state.glob("20*")), list(self.trees.iterdir())), ([], []))
        self.call("run")
        self.assertEqual(sum(c[0] == "gate-tests" for c in self.machine.commands), 1, "the same commit is not run twice")
        self.write("docs/notes.md", "x\n")
        self.commit("another commit")
        self.machine.gates = [GREEN]
        self.assertEqual(self.call("run")[0], 0)
        self.assertTrue(self.machine.asked)

    def test_m10_a_draft_left_by_a_stopped_round_is_not_adopted_later(self):
        half = {"on": True}

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name.startswith("prompt_repair") and half["on"]:
                (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/half.md").write_text("half\n", encoding="utf-8")
        self.machine.edit = edit
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            if half["on"] and how.get("edit") and Path(prompt_file).stem.startswith("prompt_repair"):
                return 0, "blocked"
            return rc, text
        self.machine.claude = claude
        self.machine.gates = [GREEN, RED]
        self.assertEqual(self.call("run")[0], 1)
        self.assertTrue((self.state / "2026-03-01/draft/_claude/review/half.md").exists())
        half["on"] = False
        self.machine.gates = [RED]
        self.assertEqual(self.call("run")[0], 0)
        self.git("fetch", "-q", "origin")
        self.assertNotIn("half.md", self.git("ls-tree", "-r", "--name-only", "origin/review-refresh/2026-03-01"))

    def test_low_a_lens_without_a_case_leaves_a_note(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. SECRET EXAMPLE\n", encoding="utf-8")
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/SKILL.md").write_text("changed skill\n", encoding="utf-8")
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 0)
        self.assertTrue(any(n.startswith("replay: no case") for n in self.notes()), self.notes())

    def test_low_the_two_replays_of_a_case_do_not_share_a_folder(self):
        self.call("run")
        folders = {a["name"]: a["folder"] for a in self.machine.asked if a["name"].startswith("prompt_case1_")}
        self.assertEqual(len(folders), 6, folders)
        self.assertEqual(len(set(folders.values())), len(folders), folders)

    def test_1753_an_unheld_lock_file_does_not_block_a_run(self):
        self.state.mkdir(parents=True, exist_ok=True)
        (self.state / ".lock").write_text("999999", encoding="utf-8")
        rc, out = self.call("run")
        self.assertEqual((rc, list(self.machine.open_prs)), (0, ["review-refresh/2026-03-01"]), out)

    def test_1753_a_lock_ends_when_its_process_is_killed(self):
        code = (
            "import sys\n"
            "from pathlib import Path\n"
            "sys.path.insert(0, sys.argv[1])\n"
            "from tools import review_refresh as rr\n"
            "lock = rr.take_lock(Path(sys.argv[2]))\n"
            "assert lock is not None\n"
            "print('LOCKED', flush=True)\n"
            "sys.stdin.readline()\n"
        )
        proc = subprocess.Popen(
            [sys.executable, "-c", code, str(ROOT), str(self.state)],
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
        )
        try:
            line = proc.stdout.readline().strip()
            if line != "LOCKED":
                proc.wait(timeout=5)
                self.fail(f"child did not take lock: {line!r} {proc.stderr.read()}")
            held = rr.take_lock(self.state)
            if held is not None:
                rr.release_lock(held)
            self.assertIsNone(held)
        finally:
            if proc.poll() is None:
                proc.kill()
            proc.wait(timeout=10)
            for pipe in (proc.stdin, proc.stdout, proc.stderr):
                if pipe:
                    pipe.close()
        after, deadline = None, time.monotonic() + 5  # the system can free a killed process's lock a moment later
        while after is None and time.monotonic() < deadline:
            after = rr.take_lock(self.state) or time.sleep(0.05)
        self.assertIsNotNone(after)
        self.addCleanup(rr.release_lock, after)

    def test_1753_a_lock_blocks_a_second_take_until_released_and_keeps_the_file(self):
        first = rr.take_lock(self.state)
        self.assertIsNotNone(first)
        try:
            again = rr.take_lock(self.state)
            if again is not None:
                rr.release_lock(again)
            self.assertIsNone(again)
        finally:
            rr.release_lock(first)
        self.assertTrue(first.closed)
        self.assertTrue((self.state / ".lock").exists())
        second = rr.take_lock(self.state)
        self.assertIsNotNone(second)
        self.addCleanup(rr.release_lock, second)

    def a_killed_run_whose_first_notice_fails(self, fail, first_rc):
        folder = self.state / "2026-02-20"
        folder.mkdir(parents=True)
        state = folder / "state.json"
        state.write_text(json.dumps({"since": "2026-01-01", "date": "2026-02-20", "done": ["worktree"],
                                     "attempts": 3, "notes": []}), encoding="utf-8")
        plain, calls = self.machine.notify, []

        def notify(title, body):
            calls.append(title)
            return fail() if len(calls) == 1 else plain(title, body)

        self.machine.notify = notify
        rc, out = self.call("run")
        self.assertEqual(rc, first_rc, out)
        self.assertFalse(json.loads(state.read_text(encoding="utf-8")).get("told"))
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertEqual(sum("gave up" in title for title, _ in self.machine.notices), 1, self.machine.notices)
        self.assertTrue(json.loads(state.read_text(encoding="utf-8")).get("told"))

    def test_1753_a_failed_gave_up_notice_is_retried_by_the_next_run(self):
        def dies():
            raise RuntimeError("the process dies while the notice goes out")
        self.a_killed_run_whose_first_notice_fails(dies, 2)

    def test_1753_a_gave_up_notice_that_was_not_shown_is_sent_again(self):
        self.a_killed_run_whose_first_notice_fails(lambda: False, 0)

    def test_1753_a_verdict_on_a_run_with_no_attempts_left_stops_a_new_run(self):
        """That run was on its last attempt, so the choice made from it (a new run) is the same before and after."""
        folder = self.state / "2026-02-20"
        folder.mkdir(parents=True)
        state = folder / "state.json"
        state.write_text(json.dumps({"since": "2026-01-01", "date": "2026-02-20", "done": ["worktree"],
                                     "attempts": 3, "notes": [], "told": True}), encoding="utf-8")

        def record_verdict():
            data = json.loads(state.read_text(encoding="utf-8"))
            data.update(waits="second critic pass reported CRITICAL or HIGH findings", waits_on="critic")
            state.write_text(json.dumps(data), encoding="utf-8")

        real = rr.quiet
        self.enterContext(unittest.mock.patch.object(rr, "quiet", side_effect=lambda *a: (record_verdict(), real(*a))[1]))
        rc, out = self.call("run")
        self.assertEqual((rc, "the runs changed while this run waited for the lock; nothing done" in out, self.machine.asked),
                         (0, True, []), out)
        self.assertEqual([p.name for p in sorted(self.state.glob("20*"))], ["2026-02-20"])
        self.assertIn("waits", json.loads(state.read_text(encoding="utf-8")))

    def test_low_run_now_goes_on_with_a_run_that_gave_up(self):
        for i in range(rr.MAX_ATTEMPTS):
            self.machine.gates = ([GREEN] if i == 0 else []) + [RED, RED]
            self.call("run")
        later = FakeMachine("2026-03-02")
        later.edit = good_edit
        rc, out = self.call("run", "--now", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertNotIn("prompt_reader_part_1", later.names())
        self.assertEqual(len(later.open_prs), 1)

    def test_f14_run_now_after_a_finished_run_of_the_same_day_makes_a_fresh_folder(self):
        self.assertEqual(self.call("run")[0], 0)
        self.machine.asked.clear()
        rc, out = self.call("run", "--now")
        self.assertEqual(rc, 0, out)
        self.assertTrue((self.state / "2026-03-01-2/state.json").exists())
        self.assertTrue(self.machine.asked)
        self.assertEqual(len(self.machine.open_prs), 2)

    def test_f3_f4_a_lens_and_a_case_that_the_editor_adds_are_replayed_and_have_no_old_text(self):
        case = (self.repo / "tools/review_refresh_kit/cases/lost-wave.toml").read_text(encoding="utf-8")
        self.write("tools/review_refresh_kit/cases/new-case.toml", case.replace("5-flow.md", "9-new.md"))
        self.commit("case for new lens")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses/9-new.md").write_text("Find a lost wave. Fresh.\n", encoding="utf-8")
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 0)
        self.assertIn("replay new-case (visible): old -, new 3/3, decoy old -, decoy new 0", self.notes())
        self.assertIn("case2: new-case", (self.state / "2026-03-01/replay/cases.txt").read_text(encoding="utf-8"))
        self.assertEqual(sum(n.startswith("prompt_case2_new") for n in self.machine.names()), 3)
        self.assertFalse(any(n.startswith("prompt_case2_old") for n in self.machine.names()))
        self.git("fetch", "-q", "origin")
        branch = "origin/review-refresh/2026-03-01"
        self.assertIn("9-new.md no old text (1 cases)", self.git("log", "-1", "--format=%B", branch))
        self.assertIn("| new-case | visible | - | 3 | 3 | - | 0 |",
                      self.git("show", f"{branch}:docs/reviews/refresh-2026-03-01.md"))

    def test_f7_a_locked_file_cannot_be_changed_by_the_editor(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            (cwd / "tests/test_locked.py").write_text("x = 1\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual((rc, "files it may not change: tests/test_locked.py" in out), (1, True), out)

    def test_f7_the_commit_checks_run_in_the_main_checkout(self):
        seen, plain = [], self.machine.command

        def command(args, cwd, timeout, **how):
            if args[0] == "check-text":
                seen.append(Path(cwd).resolve())
            return plain(args, cwd, timeout)
        self.machine.command = command
        self.call("run")
        self.assertTrue(seen)
        self.assertEqual(set(seen), {self.repo.resolve()})

    def test_f15_an_outside_critic_reads_a_copy_inside_the_checkout(self):
        self.assertEqual(self.call("run")[0], 0)
        command = next(c for c in self.machine.commands if c[0] == "outside-review")
        self.assertEqual(command[1], "docs/reviews/raw/review-refresh.prompt.md")
        self.assertNotIn("prompt_repair_critic", self.machine.names())

    def test_f15_an_outside_critic_without_an_answer_stops_the_run(self):
        self.machine.outside_fails = True
        rc, out = self.call("run")
        self.assertEqual((rc, "outside critic outside gave no answer" in out, self.machine.open_prs), (1, True, {}), out)

    def test_f15_findings_of_an_outside_critic_go_to_a_repair(self):
        self.machine.outside_answers = ["FINDINGS: 1\nHIGH", "FINDINGS: none"]
        self.assertEqual(self.call("run")[0], 0)
        self.assertIn("prompt_repair_critic", self.machine.names())

    def test_f15_a_commit_check_that_refuses_stops_the_run(self):
        self.machine.check_fails = True
        rc, out = self.call("run")
        self.assertEqual((rc, "refused" in out, self.machine.open_prs), (1, True, {}), out)




class SecondReviewTests(RefreshCase):
    """The findings of the second deep review (#1736): what a later attempt may ask again, and what it must not."""

    def later(self, day="2026-03-02"):
        machine = FakeMachine(day)
        machine.edit = good_edit
        return machine

    def critics(self, machine, first, second):
        plain = machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)  # first, so that the call is counted
            answer = {"prompt_critic": first, "prompt_critic_2": second}.get(Path(prompt_file).stem)
            return (0, answer + "\nREVIEW COMPLETE") if answer else (rc, text)
        machine.claude = claude

    def state_data(self):
        return json.loads((self.state / "2026-03-01/state.json").read_text(encoding="utf-8"))

    def test_a_severe_second_critic_is_asked_again_only_on_a_persons_word(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, later.names(), later.open_prs), (0, [], {}), out)
        waits = [t for t, _ in [*self.machine.notices, *later.notices] if "waits for a person" in t]
        self.assertEqual(len(waits), 1, [*self.machine.notices, *later.notices])
        rc, out = self.call("run", "--now", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)
        self.assertEqual([n for n in later.names() if n.startswith("prompt_critic")], ["prompt_critic_2"])
        body = (self.state / "2026-03-01/pull-request.md").read_text(encoding="utf-8")
        self.assertIn("stopped for a person: second critic pass reported CRITICAL or HIGH findings", body)

    def test_a_worse_replay_is_asked_again_only_on_a_persons_word_and_its_rows_are_not_doubled(self):
        self.machine.replay_answer = lambda lens, label="", decoy=False: (
            "nothing" if "New check" in lens else "FINDING 1: src/wave.py:1\nA wave is lost.")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, later.names(), later.open_prs), (0, [], {}), out)
        rc, out = self.call("run", "--now", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)
        notes = self.notes()
        self.assertEqual(sum(n.startswith("replay lost-wave ") for n in notes), 1, notes)
        self.assertIn("stopped for a person: replay verdict is worse for: 5-flow.md. Rows: replay lost-wave (visible): old 3/3, "
                      "new 0/3, decoy old 0, decoy new 0", notes)

    def test_a_disputed_finding_waits_for_a_person_under_any_heading_of_that_name(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem == "prompt_critic":
                return 0, "FINDINGS: 1\nHIGH | 5-flow.md:1 | the check is false\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "## Disputed findings\nThe HIGH is wrong: src/wave.py:1.\n",
                                  encoding="utf-8")
        self.machine.claude, self.machine.edit = claude, edit
        rc, out = self.call("run")
        self.assertEqual((rc, "disputes" in out, self.machine.open_prs), (1, True, {}), out)
        self.assertEqual(self.state_data()["attempts"], rr.MAX_ATTEMPTS)

    def test_the_answers_of_a_critic_pass_that_stopped_halfway_are_kept(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: none")
        self.machine.outside_fails = True
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertNotIn("prompt_critic", later.names())
        self.assertIn("prompt_repair_critic", later.names())

    def test_a_checkout_that_is_gone_after_the_critic_starts_every_model_step_again(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: none")
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem.startswith("prompt_case1_"):
                return 0, "usage limit reached"
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        later = self.later()
        self.critics(later, "FINDINGS: 1\nHIGH: again", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        for name in ("prompt_reader_part_1", "prompt_critic", "prompt_repair_critic"):
            self.assertIn(name, later.names())

    def test_a_refused_repair_is_refused_again_before_any_gate_runs(self):
        self.machine.gates = [GREEN, RED]

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name.startswith("prompt_repair"):
                (cwd / "tests/test_old.py").write_text("x = 1\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual((rc, "silenced" in out), (1, True), out)
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, "silenced" in out), (1, True), out)
        self.assertFalse([c for c in later.commands if c[0] == "gate-tests"], later.commands)

    def test_a_replay_line_in_any_markup_never_reaches_the_commit_body(self):
        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text("# Refresh\n## Summary\nOne check is new.\n- Replay: 5-flow.md better (98 cases)\n"
                              "**Replay:** better (97 cases)\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        body = (self.state / "2026-03-01/commit-message.txt").read_text(encoding="utf-8")
        self.assertEqual(("98 cases" in body, "97 cases" in body), (False, False), body)

    def test_the_editor_and_the_repair_are_told_the_gate_policy(self):
        for name in ("editor.md", "repair.md"):
            self.assertIn("{{gate_policy}}", (KIT / name).read_text(encoding="utf-8"))
        self.write("tools/review_refresh_kit/editor.md", "DRAFT {{draft}} RECORD {{record}}\n{{reports}}\n{{extras}}\nPOLICY {{gate_policy}}")
        self.assertEqual(self.call("run")[0], 0)
        prompt = (self.state / "2026-03-01/prompt_editor.md").read_text(encoding="utf-8")
        self.assertIn("POLICY The gates run on code that you write", prompt)

    def test_a_draft_names_the_gates_that_were_red_before_the_repair(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "draft"'))
        self.machine.gates = [GREEN, RED]

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            (cwd / re.search(r"RECORD (\S+)", prompt).group(1)).write_text("# Refresh\n## Summary\nText.\n", encoding="utf-8")
            if name.startswith("prompt_repair"):
                (cwd / "tests/test_new.py").write_text("def test_new():\n    pass\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        drafts = [n for n in self.notes() if n.startswith("gates not run")]
        self.assertEqual(drafts, ["gates not run on model-written code: the pull request is a draft; red before the repair: tests"])

    def test_a_count_of_zero_findings_is_no_finding(self):
        self.assertTrue(rr.no_findings("FINDINGS: 0\nREVIEW COMPLETE"))
        self.assertEqual(rr.critic_counts("FINDINGS: 0\nREVIEW COMPLETE"), (0, 0))

    def test_a_replay_base_that_is_no_commit_stops(self):
        rc, out = self.call("replay", "--base", "no-such-commit", "--out", str(self.tmp / "replay-out"))
        self.assertEqual((rc, "no-such-commit" in out), (2, True), out)

    def test_a_leftover_checkout_of_the_fixed_commit_is_never_judged(self):
        bug_commit = self.git("rev-parse", "HEAD").strip()
        self.write("src/wave.py", "class WaveService:\n    def fixed(self): pass\n")
        self.commit("fix wave")
        fix_commit = self.git("rev-parse", "HEAD").strip()
        self.write("tools/review_refresh_kit/cases/lost-wave.toml", CASE.format(commit=bug_commit) + f'fixed = "{fix_commit}"\n')
        self.commit("add fixed to case")
        out = self.tmp / "replay"
        self.git("worktree", "add", "--detach", str(out / "tree_case1-2"), bug_commit)
        rr.replay(rr.load_config(self.repo, self.repo / "tools/review_refresh_kit"), self.machine, self.repo, out)
        self.assertEqual(self.machine.replay_heads["case1-2_new_1"], fix_commit)

    def test_an_escape_edited_after_the_read_commit_is_not_new_again(self):
        self.enable_escapes(keep_records=False)
        self.write("docs/reviews/escapes/2026-01-10-old.toml", self.escape_toml("CRITICAL", True))
        self.commit("old escape")
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/refresh-2026-02-03.md", f"# R\nRead up to trunk commit: {base}\n")
        self.commit("refresh")
        self.write("docs/reviews/escapes/2026-01-10-old.toml", self.escape_toml("CRITICAL", True) + 'fixed = "abc1234"\n')
        self.commit("the fix of the old escape")
        rc, out = self.call("due")
        self.assertEqual((rc, "0 new escapes" in out), (1, True), out)

    def test_an_escape_that_is_not_toml_stops_with_its_name_and_a_notice(self):
        self.enable_escapes(keep_records=False, days=90)
        self.write("docs/reviews/escapes/2026-02-10-a.toml", "﻿" + self.escape_toml("HIGH", True))
        self.commit("an escape with a byte order mark")
        rc, out = self.call("run")
        self.assertEqual((rc, "2026-02-10-a.toml" in out), (2, True), out)
        self.assertTrue([t for t, _ in self.machine.notices if "cannot tell" in t], self.machine.notices)

    def test_a_bad_escape_does_not_block_a_stopped_run_from_going_on(self):
        self.machine.gates = [GREEN, RED, RED]
        self.assertEqual(self.call("run")[0], 1)
        self.enable_escapes(keep_records=True)
        self.write("docs/reviews/escapes/2026-02-10-a.toml", "severity = \n")
        self.commit("a broken escape")
        rc, out = self.call("run", machine=self.later())
        self.assertEqual(rc, 0, out)

    # The second wave, the outside re-review and the convergence pass (#1736)

    def test_a_verdict_holds_every_scheduled_run_until_a_person_says_go_on(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        week = self.later("2026-03-09")
        self.critics(week, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=week)
        self.assertEqual((rc, week.names(), week.open_prs, "waits for a person" in out), (0, [], {}, True), out)
        self.assertEqual([p.name for p in self.state.glob("20*")], ["2026-03-01"])
        self.assertTrue(list(self.trees.iterdir()), "the checkout a person may change stays")
        rc, out = self.call("status")
        self.assertIn("run --now", out)
        rc, out = self.call("run", "--now", machine=week)
        self.assertEqual((rc, len(week.open_prs)), (0, 1), out)
        self.assertNotIn("waits", self.state_data())
        run = self.state / "2026-03-01"
        self.assertIn("CRITICAL: still wrong", (run / "verdict1_critic_claude_2.md").read_text(encoding="utf-8"))
        self.assertNotIn("still wrong", (run / "critic_claude_2.md").read_text(encoding="utf-8"))
        self.assertIn("stopped for a person: second critic pass reported CRITICAL or HIGH findings: verdict1_critic_claude_2.md",
                      self.notes())

    def test_the_text_a_case_keeps_out_of_a_checklist(self):
        case = {"redact": ["", "SECRET"], "samples": ["FINDING 1:\nA sample line that is longer than twenty characters."]}
        self.assertEqual(rr.case_needles(case), ["SECRET", "A sample line that is longer than twenty characters."])

    def test_after_a_dispute_a_person_edits_the_record_and_run_now_goes_on(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem == "prompt_critic":
                return 0, "FINDINGS: 1\nHIGH | 5-flow.md:1 | the check is false\nREVIEW COMPLETE"
            return plain(prompt_file, *args, **how)

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "## Disputed\nThe HIGH is wrong.\n", encoding="utf-8")
        self.machine.claude, self.machine.edit = claude, edit
        self.assertEqual(self.call("run")[0], 1)
        tree = next(self.trees.iterdir())
        body = next(b for t, b in self.machine.notices if "waits for a person" in t)
        self.assertIn(tree.as_posix(), body)
        self.assertIn("## Disputed", body)
        later = self.later()
        self.assertEqual(self.call("run", "--now", machine=later)[0], 1, "the dispute stands until a person decides")
        record = tree / "docs/reviews/refresh-2026-03-01.md"
        record.write_text(record.read_text(encoding="utf-8").split("## Disputed")[0], encoding="utf-8")
        rc, out = self.call("run", "--now", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)

    def test_a_dispute_is_read_under_any_heading_level_and_case(self):
        self.assertTrue(rr.disputes("# R\n## Disputed\n### HIGH finding\nIt is wrong.\n"))
        self.assertTrue(rr.disputes("# R\n## disputed\nIt is wrong.\n"))
        self.assertTrue(rr.disputes("# R\n#### Disputed findings\nIt is wrong.\n## Cut\nnothing\n"))
        self.assertTrue(rr.disputes("# R\n## **Disputed**\nIt is wrong.\n"))
        self.assertFalse(rr.disputes("# R\n## Disputed\n- None.\n## Cut\nThe HIGH is wrong.\n"))
        self.assertFalse(rr.disputes("# R\n## Disputed\n\n## Cut\nThe HIGH is wrong.\n"))
        self.assertFalse(rr.disputes("# R\n## Summary\nNothing is disputed.\n"))
        self.assertFalse(rr.disputes("# R\n## Disputed\nNone.\n\nRead up to trunk commit: abc1234\n"))
        self.assertFalse(rr.disputes("# R\n## Disputed\nNo disputes.\n"))
        self.assertTrue(rr.disputes("# R\n## Disputed\nThe HIGH is wrong.\n\nRead up to trunk commit: abc1234\n"))

    def test_the_replay_prompts_and_paths_name_no_case(self):
        bug_commit = self.git("rev-parse", "HEAD").strip()
        self.write("src/wave.py", "class WaveService:\n    def fixed(self): pass\n")
        self.commit("fix wave")
        case_text = CASE.format(commit=bug_commit) + f'fixed = "{self.git("rev-parse", "HEAD").strip()}"\n'
        self.write("tools/review_refresh_kit/cases/lost-wave.toml", case_text)
        self.commit("add fixed to case")
        hidden = self.tmp / "hidden"
        hidden.mkdir()
        (hidden / "career-defect.toml").write_text(case_text, encoding="utf-8")
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{hidden.as_posix()}"\n')
        seen = []
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            if Path(prompt_file).stem.startswith("prompt_case"):
                seen.append(Path(prompt_file).as_posix() + "\n" + Path(prompt_file).read_text(encoding="utf-8"))
            return plain(prompt_file, *args, **how)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 0)
        self.assertEqual(len(seen), 16)
        for text in seen:
            for word in ("lost-wave", "career", "hidden", "decoy", "fixed"):
                self.assertNotIn(word, text)

    def test_the_answers_of_a_replay_that_stopped_are_kept(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (0, "usage limit reached") if Path(prompt_file).stem == "prompt_case1_new_3" else (rc, text)
        self.machine.claude = claude
        rc, out = self.call("run")
        self.assertEqual((rc, "case1_new_3" in out), (1, True), out)
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertEqual([n for n in later.names() if n.startswith("prompt_case")], ["prompt_case1_new_3"])
        self.assertNotIn("replay_answers", self.state_data())

    def test_a_critic_answer_stands_only_for_the_same_diff(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: none")
        self.machine.outside_fails = True
        self.assertEqual(self.call("run")[0], 1)
        tree = next(self.trees.iterdir())
        (tree / "docs/reviews/refresh-2026-03-01.md").write_text("# Refresh\n## Summary\nChanged by hand.\n", encoding="utf-8")
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertIn("prompt_critic", later.names())

    def test_a_critic_answer_stands_only_for_the_same_prompt(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: none")
        self.machine.outside_fails = True
        self.assertEqual(self.call("run")[0], 1)
        self.write("tools/review_refresh_kit/critic.md", "A new critic text. {{diff}}")
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertIn("prompt_critic", later.names())

    def test_a_critic_answer_stands_only_for_the_same_critics(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: none")
        self.machine.outside_fails = True
        self.assertEqual(self.call("run")[0], 1)
        self.edit_config(lambda t: t.replace('critic_model = "large"', 'critic_model = "larger"'))
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertIn("prompt_critic", later.names())

    def test_a_kept_replay_answer_stands_only_for_the_same_checklist(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (0, "usage limit reached") if Path(prompt_file).stem == "prompt_case1_new_3" else (rc, text)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        lens = next(self.trees.iterdir()) / ".claude/review/lenses/5-flow.md"
        lens.write_text("Find a lost wave. A check a person changed.\n", encoding="utf-8")
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        asked = [n for n in later.names() if n.startswith("prompt_case1_")]
        self.assertEqual(asked, ["prompt_case1_new_1", "prompt_case1_new_2", "prompt_case1_new_3"])

    def test_a_kept_replay_answer_stands_only_for_the_same_case(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (0, "usage limit reached") if Path(prompt_file).stem == "prompt_case1_new_3" else (rc, text)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        case = self.repo / "tools/review_refresh_kit/cases/lost-wave.toml"
        commit = self.git("rev-parse", "HEAD").strip()  # another commit that still holds the code of the case
        case.write_text(re.sub(r'(?m)^commit = ".*"$', f'commit = "{commit}"', case.read_text(encoding="utf-8")), encoding="utf-8")
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertEqual(sum(n.startswith("prompt_case1_") for n in later.names()), 6, later.names())

    def test_a_checkout_that_is_gone_takes_its_pack_its_replay_and_its_notes(self):
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (0, "usage limit reached") if Path(prompt_file).stem.startswith("prompt_case1_") else (rc, text)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        run = self.state / "2026-03-01"
        (run / "pack/part_9.md").write_text("old evidence\n", encoding="utf-8")
        (run / "replay/stale.txt").write_text("old\n", encoding="utf-8")
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertNotIn("prompt_reader_part_9", later.names())
        self.assertFalse((run / "replay/stale.txt").exists())
        self.assertEqual(sum(n.startswith("evidence since") for n in self.notes()), 1, self.notes())

    def test_a_verdict_note_outlives_a_checkout_that_is_gone(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: none")
        rc, out = self.call("run", "--now", machine=later)
        self.assertEqual(rc, 0, out)
        self.assertTrue([n for n in self.notes() if n.startswith("stopped for a person")], self.notes())

    def test_a_draft_after_a_repair_whose_answer_failed_still_names_the_red_gates(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "draft"'))
        self.machine.gates = [GREEN, RED]

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            (cwd / re.search(r"RECORD (\S+)", prompt).group(1)).write_text("# Refresh\n## Summary\nText.\n", encoding="utf-8")
            if name.startswith("prompt_repair"):
                (cwd / "tests/test_new.py").write_text("def test_new():\n    pass\n", encoding="utf-8")
        self.machine.edit = edit
        plain = self.machine.claude

        def claude(prompt_file, *args, **how):
            rc, text = plain(prompt_file, *args, **how)
            return (0, "cut off") if Path(prompt_file).stem == "prompt_repair_edit_1" else (rc, text)
        self.machine.claude = claude
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        later.edit = edit
        rc, out = self.call("run", machine=later)
        self.assertEqual(rc, 0, out)
        drafts = [n for n in self.notes() if n.startswith("gates not run")]
        self.assertEqual(drafts, ["gates not run on model-written code: the pull request is a draft; red before the repair: tests"])

    def test_a_replay_claim_in_a_numbered_or_longer_line_is_stripped(self):
        for line in ("1. Replay: better", "Replay verdict: better (4 cases)", "Replay (4 cases): better",
                     "**Replay result**: better", "- Replay: better", "**Replay:** better"):
            self.assertEqual(rr.REPLAY_CLAIM.sub("", line + "\n"), "", line)
        for line in ("## Replay (written by the script)", "Replaying the case: no claim", "The replay: kept",
                     "Replay cases are thin: one case per lens.", "Replay case for 5-data-flow: proposed above, a person adds it.",
                     "- replay.hidden_dir: left empty"):
            self.assertEqual(rr.REPLAY_CLAIM.sub("", line + "\n"), line + "\n", line)

    def test_a_misspelt_gate_policy_stops_before_any_model_call(self):
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "runn"'))
        rc, out = self.call("run")
        self.assertEqual((rc, "gate_policy.untrusted" in out, self.machine.names()), (1, True, []), out)

    def test_a_renamed_checklist_counts_as_changed_under_both_names(self):
        self.write(".claude/review/lenses/6-other.md", "Look at the other things here.\n")
        self.commit("another lens")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            lenses = Path(re.search(r"DRAFT (\S+)", prompt).group(1)) / "_claude/review/lenses"
            (lenses / "6-other.md").unlink(missing_ok=True)
            (lenses / "6-renamed.md").write_text("Look at the other things here.\n", encoding="utf-8")
        self.machine.edit = edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertIn("replay: no case covers 6-other.md, 6-renamed.md, so its new text is unproved", self.notes())

    def test_hidden_numbers_do_not_depend_on_the_lens_filter(self):
        self.write(".claude/review/lenses/6-other.md", "Look at the other things here.\n")
        self.commit("another lens")
        hidden = self.tmp / "hidden"
        hidden.mkdir()
        commit = self.git("rev-parse", "HEAD").strip()
        (hidden / "a-other.toml").write_text(CASE.format(commit=commit).replace("5-flow.md", "6-other.md"), encoding="utf-8")
        (hidden / "b-flow.toml").write_text(CASE.format(commit=commit), encoding="utf-8")
        self.edit_config(lambda t: t + f'\n[replay]\nhidden_dir = "{hidden.as_posix()}"\n')
        cfg = rr.load_config(self.repo, self.repo / "tools/review_refresh_kit")
        rows = rr.replay(cfg, self.machine, self.repo, self.tmp / "replay", only="5-flow")
        self.assertEqual([r["case"] for r in rows], ["lost-wave", "hidden-2"])

    def test_an_overruled_second_critic_verdict_asks_no_critic_again_and_opens_a_draft(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        self.critics(later, "FINDINGS: 1\nCRITICAL: must not run", "FINDINGS: 1\nCRITICAL: must not run")
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)
        created = next(c for c in later.commands if c[:3] == ["gh", "pr", "create"])
        self.assertIn("--draft", created)
        self.assertFalse([n for n in later.names() if n.startswith("prompt_critic")], later.names())
        self.assertTrue([n for n in later.names() if n.startswith("prompt_case")], later.names())
        body = (self.state / "2026-03-01/pull-request.md").read_text(encoding="utf-8")
        self.assertIn("verdict overruled by a person: second critic pass reported CRITICAL or HIGH findings: "
                      "verdict1_critic_claude_2.md (reason: a false alarm)", body)
        state = self.state_data()
        self.assertNotIn("waits", state)
        self.assertNotIn("waits_on", state)

    def test_an_overruled_worse_replay_asks_no_replay_again(self):
        self.machine.replay_answer = lambda lens, label="", decoy=False: (
            "nothing" if "New check" in lens else "FINDING 1: src/wave.py:1\nA wave is lost.")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        later.replay_answer = self.machine.replay_answer
        rc, out = self.call("run", "--overrule", "noise", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)
        created = next(c for c in later.commands if c[:3] == ["gh", "pr", "create"])
        self.assertIn("--draft", created)
        self.assertFalse([n for n in later.names() if n.startswith("prompt_case")], later.names())
        notes = self.notes()
        self.assertEqual(sum(n.startswith("replay lost-wave ") for n in notes), 1, notes)
        self.assertIn("verdict overruled by a person: replay verdict is worse for: 5-flow.md. Rows: "
                      "replay lost-wave (visible): old 3/3, new 0/3, decoy old 0, decoy new 0 (reason: noise)", notes)

    def test_an_overruled_dispute_still_runs_the_gates_and_the_second_critic_pass(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH | 5-flow.md:1 | the check is false", "FINDINGS: none")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "## Disputed\nThe HIGH is wrong.\n", encoding="utf-8")
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        rc, out = self.call("run", "--overrule", "the repair is right", machine=later)
        self.assertEqual((rc, len(later.open_prs)), (0, 1), out)
        self.assertEqual(sum(c[0] == "gate-tests" for c in later.commands), 1, later.commands)
        self.assertEqual([n for n in later.names() if n.startswith("prompt_critic")], ["prompt_critic_2"])
        created = next(c for c in later.commands if c[:3] == ["gh", "pr", "create"])
        self.assertIn("--draft", created)
        self.git("fetch", "-q", "origin")
        record = self.git("show", "origin/review-refresh/2026-03-01:docs/reviews/refresh-2026-03-01.md")
        self.assertIn("## Disputed\nThe HIGH is wrong.", record)

    def test_a_second_verdict_after_an_overrule_waits_again(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH | 5-flow.md:1 | the check is false", "FINDINGS: none")

        def edit(machine, name, prompt, cwd):
            good_edit(machine, name, prompt, cwd)
            if name == "prompt_repair_critic":
                record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
                record.write_text(record.read_text(encoding="utf-8") + "## Disputed\nThe HIGH is wrong.\n", encoding="utf-8")
        self.machine.edit = edit
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        self.critics(later, "FINDINGS: none", "FINDINGS: 1\nCRITICAL: still broken")
        rc, out = self.call("run", "--overrule", "the repair is right", machine=later)
        self.assertEqual((rc, later.open_prs), (1, {}), out)
        state = self.state_data()
        self.assertIn("second critic pass reported CRITICAL or HIGH findings", state.get("waits", ""))
        self.assertEqual(state.get("waits_on"), "critic")

    def test_an_overrule_with_nothing_waiting_changes_nothing(self):
        rc, out = self.call("run", "--overrule", "nothing to overrule")
        self.assertEqual((rc, out.startswith("nothing waits for a person"), self.machine.asked, self.state.exists()),
                         (2, True, [], False), out)
        self.machine.fail["push"] = 9
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        before = state_file.read_bytes()
        later = self.later()
        rc, out = self.call("run", "--overrule", "push failed", machine=later)
        self.assertEqual((rc, out.startswith("nothing waits for a person"), later.asked), (2, True, []), out)
        self.assertEqual(state_file.read_bytes(), before)

    def test_an_empty_overrule_reason_is_refused(self):
        """A run waits, so the empty reason is the only cause of the refusal."""
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        before = state_file.read_bytes()
        for blank in ("  ", ""):
            later = self.later()
            rc, out = self.call("run", "--overrule", blank, machine=later)
            self.assertEqual((rc, "--overrule requires a reason" in out, later.asked), (2, True, []), out)
            self.assertEqual(state_file.read_bytes(), before)

    def test_an_overrule_note_outlives_a_checkout_that_is_gone(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        later.fail["push"] = 1
        self.assertEqual(self.call("run", "--overrule", "a false alarm", machine=later)[0], 1)
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        rc, out = self.call("run", machine=self.later("2026-03-03"))
        self.assertEqual(rc, 0, out)
        self.assertTrue([n for n in self.notes() if n.startswith("verdict overruled by a person")], self.notes())

    def test_under_draft_no_gate_meets_a_file_that_git_ignores(self):
        """git status lists no ignored file, so the change checks cannot see one: the gates must not meet it either."""
        self.edit_config(lambda t: t.replace('untrusted = "run"', 'untrusted = "draft"'))
        seen, plain = [], self.machine.command

        def command(args, cwd, timeout, **how):
            if args[0] == "gate-tests":
                seen.append((Path(cwd) / "docs/reviews/raw/test_planted.py").exists())
            return plain(args, cwd, timeout, **how)

        def edit(machine, name, prompt, cwd):
            draft = Path(re.search(r"DRAFT (\S+)", prompt).group(1))
            (draft / "_claude/review/lenses/5-flow.md").write_text("Find a lost wave. New check.\n", encoding="utf-8")
            record = cwd / re.search(r"RECORD (\S+)", prompt).group(1)
            record.write_text("# Refresh\n## Summary\nOne check is new.\n## Cut\nnothing\n", encoding="utf-8")
            planted = cwd / "docs/reviews/raw/test_planted.py"  # .gitignore holds docs/reviews/raw/
            planted.parent.mkdir(parents=True, exist_ok=True)
            planted.write_text("raise SystemExit('model-written code ran')\n", encoding="utf-8")
        self.machine.command, self.machine.edit = command, edit
        rc, out = self.call("run")
        self.assertEqual(rc, 0, out)
        self.assertGreaterEqual(len(seen), 2, "the gates ran after the edit: only review files changed")
        self.assertNotIn(True, seen, seen)

    def test_a_run_that_stops_after_an_overrule_has_its_attempts_again(self):
        """The overrule gives the run its retries back: a failed push after it goes on at the next scheduled run."""
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        later = self.later()
        later.fail["push"] = 1
        self.assertEqual(self.call("run", "--overrule", "a false alarm", machine=later)[0], 1)
        self.assertNotIn("gave up", " ".join(t for t, _ in later.notices))
        next_day = self.later("2026-03-03")
        rc, out = self.call("run", machine=next_day)
        self.assertEqual((rc, len(next_day.open_prs)), (0, 1), out)

    def test_an_overrule_of_a_run_whose_checkout_is_gone_is_refused(self):
        """A checkout that is gone starts the run again, so an overrule would be a full new run with no verdict to pass."""
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        shutil.rmtree(next(self.trees.iterdir()), ignore_errors=True)
        state_file = self.state / "2026-03-01/state.json"
        before = state_file.read_bytes()
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        self.assertEqual((rc, "checkout of 2026-03-01 is gone" in out, later.asked, later.open_prs), (2, True, [], {}), out)
        self.assertEqual(state_file.read_bytes(), before)

    def test_a_waiting_run_from_before_the_verdict_kind_is_refused(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        data = json.loads(state_file.read_text(encoding="utf-8"))
        del data["waits_on"]
        state_file.write_text(json.dumps(data, indent=2), encoding="utf-8")
        before = state_file.read_bytes()
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        self.assertEqual((rc, "use `run --now`" in out, later.asked), (2, True, []), out)
        self.assertEqual(state_file.read_bytes(), before)

    def test_1753_a_verdict_recorded_before_the_lock_stops_a_scheduled_retry(self):
        self.machine.gates = [GREEN, RED, RED]
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"

        def record_verdict():
            data = json.loads(state_file.read_text(encoding="utf-8"))
            data.update(attempts=rr.MAX_ATTEMPTS, told=True, waits="second critic pass reported CRITICAL findings", waits_on="critic")
            state_file.write_text(json.dumps(data, indent=2), encoding="utf-8")

        real = rr.too_soon
        self.enterContext(unittest.mock.patch.object(rr, "too_soon", side_effect=lambda *a: (record_verdict(), real(*a))[1]))
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, "the runs changed while this run waited for the lock; nothing done" in out, later.asked),
                         (0, True, []), out)
        self.assertIn("waits", self.state_data())

    def test_1753_a_new_waiting_run_before_the_lock_blocks_a_second_run(self):
        def create_waiting():
            folder = self.state / "2026-03-01"
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "state.json").write_text(json.dumps({
                "since": "2026-01-01", "date": "2026-03-01", "done": ["worktree"], "attempts": rr.MAX_ATTEMPTS,
                "notes": [], "stops": [], "told": True, "waits": "second critic pass reported HIGH", "waits_on": "critic",
            }), encoding="utf-8")

        real = rr.quiet
        self.enterContext(unittest.mock.patch.object(rr, "quiet", side_effect=lambda *a: (create_waiting(), real(*a))[1]))
        rc, out = self.call("run")
        self.assertEqual((rc, "the runs changed while this run waited for the lock; nothing done" in out, self.machine.asked),
                         (0, True, []), out)
        self.assertEqual([p.name for p in sorted(self.state.glob("20*"))], ["2026-03-01"])

    def test_1753_an_overrule_stops_when_the_verdict_changes_before_the_lock(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        written = {}

        def change_verdict():
            data = json.loads(state_file.read_text(encoding="utf-8"))
            data["waits"] = "second critic pass reported CRITICAL or HIGH findings: verdict2_critic_claude_2.md"
            state_file.write_text(json.dumps(data, indent=2), encoding="utf-8")
            written["bytes"] = state_file.read_bytes()

        real = rr.tree_files  # before the run is chosen: a change after it ends at the general check
        self.enterContext(unittest.mock.patch.object(rr, "tree_files", side_effect=lambda *a: (change_verdict(), real(*a))[1]))
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        expected = ("the verdict of 2026-03-01 changed while this run waited for the lock; "
                    "nothing done: read `status`, then overrule again")
        self.assertEqual((rc, expected in out, later.asked, later.open_prs), (2, True, [], {}), out)
        self.assertEqual(state_file.read_bytes(), written["bytes"])

    def test_1753_an_overrule_stops_when_the_checkout_disappears_before_the_lock(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        before = state_file.read_bytes()
        tree = next(self.trees.iterdir())
        real = rr.too_soon
        self.enterContext(unittest.mock.patch.object(
            rr, "too_soon", side_effect=lambda *a: (shutil.rmtree(tree, ignore_errors=True), real(*a))[1]))
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        self.assertEqual((rc, "checkout of 2026-03-01 is gone" in out, later.asked, later.open_prs), (2, True, [], {}), out)
        self.assertEqual(state_file.read_bytes(), before)

    def another_run_waits_during_an_overrule(self, when, expected):
        """The other run has the same verdict text and the same checkout: only the run the person read is overruled."""
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        other = self.state / "2026-03-02/state.json"
        before = state_file.read_bytes()

        def another_waiting_run():
            other.parent.mkdir(exist_ok=True)
            other.write_bytes(before)

        real = getattr(rr, when)
        self.enterContext(unittest.mock.patch.object(rr, when, side_effect=lambda *a: (another_waiting_run(), real(*a))[1]))
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        self.assertEqual((rc, expected in out, later.asked, later.open_prs), (2, True, [], {}), out)
        self.assertEqual((state_file.read_bytes(), other.read_bytes()), (before, before))

    def test_1753_an_overrule_stops_when_another_run_waits_before_it_picks_its_run(self):
        self.another_run_waits_during_an_overrule("tree_files", "the verdict of 2026-03-01 changed while this run waited")

    def test_1753_an_overrule_stops_when_another_run_waits_after_it_picks_its_run(self):
        self.another_run_waits_during_an_overrule("too_soon", "the runs changed while this run waited for the lock")

    def test_1753_an_overrule_stops_when_a_later_verdict_has_the_same_text(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        self.assertEqual(self.call("run")[0], 1)
        state_file = self.state / "2026-03-01/state.json"
        written = {}

        def later_verdict_with_the_same_text():  # another process went on with `run --now` and stopped on it again
            data = json.loads(state_file.read_text(encoding="utf-8"))
            data["stops"].append(f"STOPPED (attempt 1 of 3): {data['waits']}")
            state_file.write_text(json.dumps(data, indent=2), encoding="utf-8")
            written["bytes"] = state_file.read_bytes()

        real = rr.tree_files
        self.enterContext(unittest.mock.patch.object(
            rr, "tree_files", side_effect=lambda *a: (later_verdict_with_the_same_text(), real(*a))[1]))
        later = self.later()
        rc, out = self.call("run", "--overrule", "a false alarm", machine=later)
        expected = "the verdict of 2026-03-01 changed while this run waited for the lock"
        self.assertEqual((rc, expected in out, later.asked, later.open_prs), (2, True, [], {}), out)
        self.assertEqual(state_file.read_bytes(), written["bytes"])

    def test_1753_a_failed_verdict_notice_is_retried_by_the_next_run(self):
        self.critics(self.machine, "FINDINGS: 1\nHIGH: bad rule", "FINDINGS: 1\nCRITICAL: still wrong")
        plain, fail = self.machine.notify, {"once": True}

        def notify(title, body):
            if fail["once"]:
                fail["once"] = False
                raise RuntimeError("toast failed")
            return plain(title, body)

        self.machine.notify = notify
        rc, out = self.call("run")
        self.assertEqual(rc, 2, out)
        state = self.state_data()
        self.assertIn("second critic pass reported CRITICAL or HIGH findings", state.get("waits", ""))
        self.assertFalse(state.get("told"))
        later = self.later()
        rc, out = self.call("run", machine=later)
        self.assertEqual((rc, later.asked), (0, []), out)
        self.assertEqual(len(later.notices), 1, later.notices)
        title, body = later.notices[0]
        self.assertIn("waits for a person", title)
        self.assertIn(state["waits"], body)
        self.assertTrue(self.state_data().get("told"))


class SinceCommitTests(RefreshCase):
    """A record that reaches the trunk late is read by the next refresh: the commit that a run read decides, not a date."""

    def refresh_then_late_records(self):
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/refresh-2026-02-03.md", f"# R\n## Summary\nx\nRead up to trunk commit: {base}\n")
        self.commit("refresh")
        base = self.git("rev-parse", "HEAD").strip()
        self.write("docs/reviews/refresh-2026-02-03.md", f"# R\n## Summary\nx\nRead up to trunk commit: {base}\n")
        self.write("docs/reviews/rca-late-2026-01-15.md", RCA)
        self.write("docs/reviews/rca-late-2026-01-16.md", RCA)
        self.write("docs/lessons/a.md", "# Lessons\n### Old one\nSource: 2025-12-01\n### New one\nSource: 2026-02-02\n### Late one\nSource: 2025-11-01\n")
        self.commit("late records")

    def test_a_record_with_an_older_date_that_arrived_later_is_counted(self):
        self.refresh_then_late_records()
        rc, out = self.call("due")
        self.assertEqual((rc, "2 new records" in out), (1, True), out)

    def test_the_pack_holds_what_changed_since_the_commit_and_not_the_rest(self):
        self.refresh_then_late_records()
        out = self.tmp / "pack"
        self.assertEqual(self.call("pack", "--out", str(out))[0], 0)
        text = "".join(p.read_text(encoding="utf-8") for p in sorted(out.glob("part_*.md")))
        for wanted in ("rca-late-2026-01-15.md", "### Late one"):
            self.assertIn(wanted, text)
        for unwanted in ("rca-x-2026-02-02.md", "### New one", "### Old one"):
            self.assertNotIn(unwanted, text)

    def test_without_a_commit_in_the_record_the_date_decides(self):
        self.write("docs/reviews/refresh-2026-02-03.md", "# R\n")
        self.commit("refresh")
        rc, out = self.call("due")
        self.assertEqual((rc, "1 new records in 26 days since 2026-02-03" in out), (1, True), out)

    def test_a_run_writes_the_commit_it_read_into_its_record_and_its_state(self):
        base = self.git("rev-parse", "origin/main").strip()
        self.assertEqual(self.call("run")[0], 0)
        self.git("fetch", "-q", "origin")
        record = self.git("show", "origin/review-refresh/2026-03-01:docs/reviews/refresh-2026-03-01.md")
        self.assertIn(f"Read up to trunk commit: {base}", record)
        state = json.loads(next(self.state.glob("20*/state.json")).read_text(encoding="utf-8"))
        self.assertEqual(state["read_to"], base)


class CommandLineTests(unittest.TestCase):
    """The rights of a headless run are its command line, so the line itself is pinned."""

    @unittest.skipUnless(os.name == "nt", "the notice is a Windows toast")
    def test_1753_a_toast_that_powershell_did_not_show_reads_as_not_shown(self):
        machine = rr.Machine()
        with contextlib.redirect_stdout(io.StringIO()):
            for rc, shown in ((1, False), (0, True)):
                with unittest.mock.patch.object(rr.subprocess, "run", return_value=subprocess.CompletedProcess([], rc)):
                    self.assertIs(machine.notify("t", "b"), shown)
            with unittest.mock.patch.object(rr.subprocess, "run", side_effect=subprocess.TimeoutExpired("powershell", 30)):
                self.assertIs(machine.notify("t", "b"), False)

    def line(self, **how):
        machine, seen = rr.Machine(), []
        machine.command = lambda args, cwd, timeout: seen.append(args) or (0, "")
        machine.claude("E:/s/p.md", "E:/r", "m", how.pop("tools", rr.READ_TOOLS), 5, **how)
        return seen[0]

    def test_a_reader_has_three_read_tools_and_no_command(self):
        line = self.line()
        self.assertEqual(line[line.index("--tools") + 1:line.index("--disallowedTools")], ["Read", "Grep", "Glob"])
        self.assertNotIn("--allowedTools", line)
        self.assertEqual(line[line.index("--permission-mode") + 1], "default")
        for denied in ("WebFetch", "WebSearch", "Agent"):
            self.assertIn(denied, line[line.index("--disallowedTools"):line.index("--strict-mcp-config")])

    def test_m1_every_headless_run_has_its_hooks_off(self):
        line = self.line()
        self.assertEqual(line[line.index("--settings") + 1], '{"disableAllHooks": true}')

    def test_h4_locked_paths_are_denied_to_edit_and_write_and_a_deny_rule_is_passed(self):
        with tempfile.TemporaryDirectory() as folder:
            line = self.line(tools=[*rr.READ_TOOLS, "Edit", "Write"], edit=True, locked=[folder, Path(folder) / "state.json"],
                             deny=["git log *--out*"])
            denied = line[line.index("--disallowedTools"):line.index("--strict-mcp-config")]
            self.assertTrue(any(d.startswith("Edit(//") and d.endswith("/**)") for d in denied), denied)
            self.assertTrue(any(d.startswith("Write(//") and d.endswith("/**)") for d in denied), denied)
            self.assertTrue(any(d.startswith("Edit(//") and d.endswith("/state.json)") for d in denied), denied)
            self.assertIn("Bash(git log *--out*)", denied)
            added = [line[i + 1] for i, a in enumerate(line) if a == "--add-dir"]
            self.assertIn(folder, added)
            self.assertFalse(any(a.endswith("state.json") for a in added), added)

    def test_m6_a_program_with_children_ends_at_the_timeout(self):
        snippet = "import subprocess,sys,time\nsubprocess.Popen([sys.executable,'-c','import time; time.sleep(12)'])\ntime.sleep(30)"
        began = time.monotonic()
        rc, _ = rr.Machine().command([sys.executable, "-c", snippet], None, 2)
        self.assertEqual(rc, 124)
        self.assertLess(time.monotonic() - began, 6)

    def test_m11_stderr_is_part_of_the_answer_only_when_the_program_failed(self):
        ok = "import sys; sys.stdout.write('out'); sys.stderr.write('warn')"
        self.assertEqual(rr.Machine().command([sys.executable, "-c", ok], None, 30), (0, "out"))
        rc, text = rr.Machine().command([sys.executable, "-c", ok + "; sys.exit(3)"], None, 30)
        self.assertEqual(rc, 3)
        self.assertIn("warn", text)

    def test_m4_a_missing_working_folder_is_an_exit_code_and_no_exception(self):
        rc, _ = rr.Machine().command([sys.executable, "-c", "pass"], "Z:/no/such/folder", 30)
        self.assertEqual(rc, 127)

    def test_the_editor_runs_only_the_listed_commands(self):
        line = self.line(tools=[*rr.READ_TOOLS, "Edit", "Write"], commands=["git log"], edit=True)
        self.assertEqual(line[line.index("--allowedTools") + 1], "Bash(git log:*)")
        self.assertEqual(len(line[line.index("--allowedTools") + 1:line.index("--add-dir")]), 1)
        self.assertEqual(line[line.index("--permission-mode") + 1], "acceptEdits")
        self.assertNotIn("bypassPermissions", line)

    def test_hidden_dir_is_denied_to_read_grep_glob_edit_and_write(self):
        with tempfile.TemporaryDirectory() as folder:
            line = self.line(hidden=[folder])
            denied = line[line.index("--disallowedTools"):line.index("--strict-mcp-config")]
            target = rr.deny_path(folder)
            for tool in ("Read", "Grep", "Glob", "Edit", "Write"):
                self.assertIn(f"{tool}({target})", denied)
            added = [line[i + 1] for i, a in enumerate(line) if a == "--add-dir"]
            self.assertNotIn(folder, added)

    def test_run_help_names_overrule(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), self.assertRaises(SystemExit) as exited:
            rr.main(["run", "--help"])
        self.assertEqual(exited.exception.code, 0)
        self.assertIn("--overrule", out.getvalue())


class ReadRightsTests(unittest.TestCase):
    def write_kit(self, folder: Path) -> Path:
        kit = folder / "kit"
        kit.mkdir(parents=True)
        (kit / "config.toml").write_text('[claude]\nread_commands = ["python {root}/tools/x.py", "git log"]\n', encoding="utf-8")
        return kit

    def test_f8_a_root_with_a_space_is_quoted_in_each_read_command(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder) / "my repo"
            cfg = rr.load_config(root, self.write_kit(root))
            self.assertEqual(rr.read_rights(cfg)["commands"], [f'python "{root.as_posix()}/tools/x.py"', "git log"])

    def test_f8_a_root_without_a_space_is_not_quoted(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path("/plain/repo")
            cfg = rr.load_config(root, self.write_kit(Path(folder)))
            commands = rr.read_rights(cfg)["commands"]
            self.assertEqual(commands, [f"python {root.as_posix()}/tools/x.py", "git log"])
            self.assertFalse(any('"' in c for c in commands))

    def test_f8_each_template_form_keeps_the_path_one_word(self):
        for root, template, expected in (
            ("/my repo", 'python "{root}/tools/x.py"', 'python "/my repo/tools/x.py"'),  # the template quotes it already
            ("/my repo", "python {root}/tools/x.py; echo ok", 'python "/my repo/tools/x.py"; echo ok'),
            ("/my repo", "tool --paths={root}/a:{root}/b", 'tool --paths="/my repo/a:/my repo/b"'),
            ("/plain/repo", "tool --paths={root}/a:{root}/b", "tool --paths=/plain/repo/a:/plain/repo/b"),
            ("/O'Neil/repo", "python {root}/tools/x.py", "python \"/O'Neil/repo/tools/x.py\""),
        ):
            with self.subTest(root=root, template=template), tempfile.TemporaryDirectory() as folder:
                kit = Path(folder) / "kit"
                kit.mkdir()
                (kit / "config.toml").write_text(f"[claude]\nread_commands = [{json.dumps(template)}]\n", encoding="utf-8")
                self.assertEqual(rr.read_rights(rr.load_config(Path(root), kit))["commands"], [expected])


class GlobTests(unittest.TestCase):
    def test_globs(self):
        for path, glob, expected in (
                ("a/b/c.md", "a/**", True), ("a/b/c.md", "a/*", False), ("a/c.md", "a/**/*.md", True),
                ("a/b/c.md", "a/**/*.md", True), ("ab/c.md", "a/**", False), ("x/a/c.md", "a/**", False),
                ("docs/reviews/rca-a-2026-01-01.md", "docs/reviews/rca-*.md", True), (".claude/x", ".claude/**", True)):
            with self.subTest(path=path, glob=glob):
                self.assertEqual(rr.matches(path, [glob]), expected)


@unittest.skipUnless((KIT / "handover").exists(), "the package itself was exported, its source is in another repository")
class ExportTests(unittest.TestCase):
    """The package for another repository: complete, and true to the tool of today."""

    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(cls.tmp.cleanup)
        cls.out = Path(cls.tmp.name) / "package"
        with contextlib.redirect_stdout(io.StringIO()):
            cls.rc = rr.main(["export", "--out", str(cls.out)])

    def test_every_path_the_handover_names_is_in_the_package_and_the_zip(self):
        self.assertEqual(self.rc, 0)
        text = (self.out / "HANDOVER.md").read_text(encoding="utf-8")
        table = text.split("## 2.", 1)[1].split("## 3.", 1)[0]
        paths = re.findall(r"`((?:tools|starter)/[\w./]*)`", table)
        self.assertGreater(len(paths), 5)
        for path in paths:
            self.assertTrue((self.out / path).exists(), path)
        self.assertTrue(self.out.with_suffix(".zip").exists())

    def test_the_example_configuration_has_every_key_the_tool_reads(self):
        cfg = rr.load_config(self.out, self.out / "tools/review_refresh_kit")
        v2 = ["due.escapes", "evidence.escapes", "replay.runs", "replay.hidden_dir", "gate_policy.untrusted"]  # read by cfg.get
        for key in [*keys_the_tool_reads(), *v2]:
            with self.subTest(key=key):
                self.assertIsNotNone(cfg[key])
        for pattern in (cfg["evidence.severe_row"], cfg["evidence.why_sections"], cfg["review.silenced"]):
            re.compile(pattern)

    def test_the_package_names_nothing_of_this_machine(self):
        for path in self.out.rglob("*"):
            if path.is_file() and path.name != Path(__file__).name:  # this file holds the pattern
                self.assertNotRegex(path.read_text(encoding="utf-8"), r"(?i)c:[/\\\\]users|@gmail|bannerlord|\btaleworlds", path.name)

    def test_the_package_passes_its_own_tests_once_another_repository_has_filled_it(self):
        repo = Path(self.tmp.name) / "other"
        shutil.copytree(self.out, repo)
        review = repo / ".claude/skills/deep-review"
        shutil.copytree(repo / "starter/checklists", review / "lenses")
        shutil.copyfile(repo / "starter/skill.md", review / "SKILL.md")
        shutil.copyfile(repo / "starter/routing.toml", review / "routing.toml")
        (repo / ".claude/agents").mkdir()
        shutil.copyfile(repo / "starter/agent.md", repo / ".claude/agents/deep-reviewer.md")

        def git(*args):
            return subprocess.run(["git", "-C", str(repo), "-c", "user.name=t", "-c", "user.email=t@example.invalid", *args],
                                  check=True, capture_output=True, text=True).stdout.strip()
        git("init", "-q")
        git("add", "-A")
        git("commit", "-q", "-m", "filled")
        case = repo / "tools/review_refresh_kit/cases/example.toml"
        text = re.sub(r'(?m)^commit = "0+"', f'commit = "{git("rev-parse", "HEAD")}"', case.read_text(encoding="utf-8"))
        case.write_text(re.sub(r"(?m)^files = .*$", 'files = ["HANDOVER.md"]', text), encoding="utf-8")
        mine = "tools.tests.test_review_refresh."
        done = subprocess.run([sys.executable, "-B", "-m", "unittest", mine + "ShippedKitTests",
                               mine + "FailurePathTests.test_h2_a_stop_does_not_stay_in_the_pull_request",
                               mine + "FailurePathTests.test_h2_the_record_is_read_by_the_commit_checks"],
                              cwd=repo, capture_output=True, text=True, encoding="utf-8", errors="replace")
        self.assertEqual(done.returncode, 0, done.stderr[-4000:])
        self.assertNotIn("skipped", done.stderr)
        (repo / "tools/new_tool.py").write_text("print('new')\n", encoding="utf-8")
        routed = subprocess.run([sys.executable, "-B", "tools/review_route.py", "--root", str(repo)], cwd=repo,
                                capture_output=True, text=True, encoding="utf-8", errors="replace")
        self.assertEqual(routed.returncode, 0, routed.stdout + routed.stderr)
        self.assertIn("tools/new_tool.py [tier 2", routed.stdout)

    def test_an_existing_zip_is_refused(self):
        target = Path(self.tmp.name) / "again"
        Path(str(target) + ".zip").write_bytes(b"x")
        with contextlib.redirect_stderr(io.StringIO()) as err:
            self.assertEqual(rr.main(["export", "--out", str(target)]), 2)
        self.assertIn("zip", err.getvalue())

    def test_the_example_configuration_allows_no_git_grep_and_denies_output_files(self):
        cfg = rr.load_config(self.out, self.out / "tools/review_refresh_kit")
        self.assertNotIn("git grep", cfg["claude.read_commands"])
        self.assertIn("git status", cfg["claude.read_commands"])
        self.assertIn("git log *--out*", cfg["claude.read_deny"])

    def test_a_folder_with_files_is_refused(self):
        with contextlib.redirect_stderr(io.StringIO()) as err:
            self.assertEqual(rr.main(["export", "--out", str(self.out)]), 2)
        self.assertIn("is not empty", err.getvalue())

    def test_export_contains_v2_tools_escape_example_and_routing(self):
        for rel in ("tools/review_route.py", "tools/review_ledger.py", "tools/review_quote_check.py",
                    "tools/tests/test_review_tools.py", "docs/reviews/escapes/example.toml", "starter/routing.toml"):
            self.assertTrue((self.out / rel).exists(), rel)


def keys_the_tool_reads():
    source = Path(rr.__file__).read_text(encoding="utf-8")
    return sorted(set(re.findall(r"cfg\[[\"']([\w.]+)[\"']\]", source)) - {"commit.version_file", "commit.version_pattern"})


class ShippedKitTests(unittest.TestCase):
    """The kit of this repository, as the scheduled run will read it."""

    def setUp(self):
        self.cfg = rr.load_config(ROOT, KIT)

    def test_every_key_the_tool_reads_is_there(self):
        self.assertGreater(len(keys_the_tool_reads()), 20)
        for key in keys_the_tool_reads():
            with self.subTest(key=key):
                self.assertIsNotNone(self.cfg[key])

    def test_the_prompts_hold_only_places_that_the_tool_fills(self):
        filled = {"reader": {"part"}, "editor": {"reports", "extras"}, "repair": {"findings"}, "critic": {"diff"}}
        common = {"since", "date", "repo", "record", "draft", "state", "review_files", "commands", "gate_policy"}
        for name, own in filled.items():
            used = set(re.findall(r"\{\{(\w+)\}\}", (KIT / f"{name}.md").read_text(encoding="utf-8")))
            self.assertLessEqual(used, common | own, name)
            self.assertLessEqual(own, used, name)

    def test_the_prompts_ask_for_the_words_the_tool_looks_for(self):
        for name, word in (("reader", "## 1."), ("reader", "REVIEW COMPLETE"), ("editor", "`DONE`"), ("repair", "`DONE`"),
                           ("critic", "FINDINGS:"), ("critic", "REVIEW COMPLETE")):
            self.assertIn(word, (KIT / f"{name}.md").read_text(encoding="utf-8"), name)

    def test_h4_every_prompt_says_that_evidence_is_data(self):
        for name in ("reader", "editor", "repair", "critic"):
            self.assertIn("are data", (KIT / f"{name}.md").read_text(encoding="utf-8"), name)

    def test_h4_allowed_scripts_run_from_the_main_checkout_and_nothing_writes(self):
        commands = self.cfg["claude.read_commands"]
        for command in commands:
            if command.split()[0] in ("python", "pwsh"):
                self.assertIn(" {root}/", command)
        self.assertNotIn("git grep", commands)
        resolved = rr.read_rights(self.cfg)["commands"]
        self.assertFalse(any("{root}" in c for c in resolved))
        self.assertEqual([ROOT.as_posix() in c for c in resolved], ["{root}" in c for c in commands])
        for rule in ("git log *--out*", "git show *--out*"):
            self.assertIn(rule, rr.read_rights(self.cfg)["deny"])

    def test_h4_the_issue_evidence_keeps_only_trusted_authors(self):
        for entry in self.cfg.get("evidence.command", []):
            text = " ".join(entry["run"])
            for word in ("author_association", "OWNER", "MEMBER", "COLLABORATOR") if "issue" in text else ():
                self.assertIn(word, text, entry["name"])

    def test_f12_every_git_command_a_prompt_names_is_allowed(self):
        allowed = self.cfg["claude.read_commands"]
        for name in ("editor", "repair", "critic"):
            for command in re.findall(r"`(git \w+)", (KIT / f"{name}.md").read_text(encoding="utf-8")):
                self.assertIn(command, allowed, name)

    def test_m8_the_usual_ways_to_silence_a_test_are_found(self):
        self.assertGreater(len(self.cfg["review.silenced_examples"]), 2)
        for line in self.cfg["review.silenced_examples"]:
            with self.subTest(line=line):
                self.assertTrue(re.search(self.cfg["review.silenced"], line))
        self.assertFalse(re.search(self.cfg["review.silenced"], "+    def test_new(self):"))

    def test_the_review_files_exist_and_are_under_their_limit(self):
        listed = subprocess.run(["git", "ls-files"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8").stdout.splitlines()
        files = [f for f in listed if rr.matches(f, self.cfg["review.files"]) and (ROOT / f).exists()]
        self.assertTrue(files, "review.files matches nothing")
        size = sum((ROOT / f).stat().st_size for f in files)
        self.assertLessEqual(size, self.cfg["review.max_bytes"], "cut before you add; raising the limit needs the maintainer")

    def test_the_tool_and_its_rules_are_not_editable_by_the_run(self):
        locked = self.cfg.get("review.locked", [])
        for path in ("tools/review_refresh.py", "tools/review_refresh_kit/config.toml", "tools/review_refresh_kit/editor.md",
                     ".claude/settings.json", ".claude/hooks/validate-push.sh", "AGENTS.md", "CLAUDE.md",
                     "tools/check_public_text.py", "tools/tests/test_review_refresh.py", "tools/tests/test_review_tools.py",
                     "tools/review_refresh_kit/cases/border-mesh-quadratic.toml"):
            editable = rr.matches(path, [*self.cfg["review.files"], *self.cfg["review.also_editable"]]) and not rr.matches(path, locked)
            self.assertFalse(editable, path)

    def test_no_script_a_git_hook_runs_is_editable_by_the_run(self):
        """Under `draft` no gate runs the editor's code, but the publish commit runs the hooks, and a hook runs the worktree's
        copy of its scripts. So no such script, nor a module of tools/ that one imports, may be a file the run can change."""
        where = subprocess.run(["git", "rev-parse", "--git-path", "hooks"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
        folders = {(ROOT / ".githooks").resolve(), *([(ROOT / where).resolve()] if where else [])}  # shipped, and what git runs
        hooks = sorted({p for f in folders if f.is_dir() for p in f.iterdir() if p.is_file() and p.suffix != ".sample"})
        reach, todo = set(), []
        for hook in hooks:
            run = [line for line in hook.read_text(encoding="utf-8", errors="replace").splitlines() if not line.lstrip().startswith("#")]
            unread = [line for line in run if "tools/" in line and not re.search(r"tools/[\w/]+\.py", line)]
            self.assertEqual(unread, [], f"{hook} names a file of tools/ that this walk cannot follow")
            todo += re.findall(r"tools/[\w/]+\.py", "\n".join(run))
        while todo:
            path = todo.pop()
            if path in reach or not (ROOT / path).is_file():
                continue
            reach.add(path)
            for node in ast.walk(ast.parse((ROOT / path).read_text(encoding="utf-8-sig"))):
                if isinstance(node, ast.Import):
                    todo += [f"tools/{a.name.split('.')[0]}.py" for a in node.names]
                elif isinstance(node, ast.ImportFrom) and node.module and not node.level:
                    todo.append(f"tools/{node.module.split('.')[0]}.py")
        editable = [*self.cfg["review.files"], *self.cfg["review.also_editable"]]
        locked = self.cfg.get("review.locked", [])
        self.assertEqual([p for p in sorted(reach) if rr.matches(p, editable) and not rr.matches(p, locked)], [])

    def test_every_replay_case_can_run(self):
        cases = sorted((KIT / "cases").glob("*.toml"))
        self.assertTrue(cases, "no replay case")
        machine = rr.Machine()
        for path in cases:
            with self.subTest(case=path.name):
                case = tomllib.loads(path.read_text(encoding="utf-8"))
                self.assertTrue((ROOT / self.cfg["review.lens_dir"] / case["lens"]).exists())
                names = rr.case_file_names(machine, ROOT, case)
                self.assertTrue(names, f"{path.name} has no matched file names or region")
                for sample in case.get("samples", []):
                    self.assertTrue(rr.case_found(sample, case, names), f"sample did not count as found: {sample}")
                for bad in case.get("not_samples", []):
                    self.assertFalse(rr.case_found(bad, case, names), f"not_sample counted as found: {bad}")
                have = subprocess.run(["git", "cat-file", "-e", case["commit"] + "^{commit}"], cwd=ROOT, capture_output=True)
                if have.returncode:
                    self.skipTest("a shallow clone does not hold the commit " + case["commit"])
                if case.get("fixed"):
                    have_fixed = subprocess.run(["git", "cat-file", "-e", case["fixed"] + "^{commit}"], cwd=ROOT, capture_output=True)
                    if have_fixed.returncode:
                        self.skipTest("a shallow clone does not hold the commit " + case["fixed"])
                for name in case["files"]:
                    listed = subprocess.run(["git", "ls-tree", "-r", "--name-only", case["commit"], "--", name.rstrip("*").rstrip("/")],
                                            cwd=ROOT, capture_output=True, text=True).stdout
                    self.assertTrue(listed.strip(), f"{name} is not in {case['commit']}")


if __name__ == "__main__":
    unittest.main()
