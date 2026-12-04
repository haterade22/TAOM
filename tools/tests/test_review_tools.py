"""Tests for tools/review_route.py, tools/review_ledger.py and tools/review_quote_check.py."""

import contextlib
import copy
import io
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))

from tools import review_ledger, review_quote_check, review_route  # noqa: E402

ROUTING = """
[docs]
globs = ["**/*.md", "docs/**"]

[default]
tier = 1
checklists = ["data-flow", "library-behaviour", "runtime-cost"]

[[rule]]
name = "saved data"
globs = ["src/**"]
pattern = 'migrat|serializ|schema'
tier = 1
checklists = ["data-flow", "library-behaviour", "runtime-cost"]

[[rule]]
name = "src general"
globs = ["src/**"]
tier = 2
checklists = ["data-flow"]

[[rule]]
name = "scripts"
globs = ["tools/**", "scripts/**"]
tier = 2
checklists = ["tests-and-tools"]

[whole_change]
tiers = [1, 2]
model = "other-model"
"""


def run_cli(fn, *args):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
        rc = fn(list(args))
    return rc, buf.getvalue()


class GitRepoCase(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(tmp.cleanup)
        self.tmp = Path(tmp.name)
        self.repo = self.tmp / "repo"
        self.repo.mkdir()
        self.git("init", "-q", "-b", "main")
        for key, value in (("user.email", "t@example.invalid"), ("user.name", "t"), ("core.autocrlf", "false")):
            self.git("config", key, value)
        self.write(".claude/skills/deep-review/routing.toml", ROUTING)
        self.write("docs/readme.md", "# Readme\n")
        self.write("src/a.py", "def run():\n    return 1\n")
        self.write("src/b.py", "def other():\n    return 2\n")
        self.write("tools/helper.py", "print('ok')\n")
        self.commit("initial")

    def git(self, *args):
        return subprocess.run(
            ["git", "-C", str(self.repo), *args],
            check=True,
            capture_output=True,
            text=True,
            encoding="utf-8",
        ).stdout

    def write(self, rel, text):
        path = self.repo / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(text.encode("utf-8"))
        return path

    def commit(self, message):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message)


class RouteTests(GitRepoCase):
    def route(self, *extra):
        return run_cli(review_route.main, "--root", str(self.repo), *extra)

    def test_docs_only_change_is_tier_3(self):
        self.write("docs/readme.md", "# Updated\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual(data["tier"], 3)
        self.assertEqual(data["checklists"], [])
        self.assertFalse(data["whole_change"])

    def test_unknown_path_uses_default_tier(self):
        self.write("custom/data.xyz", "hello\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual(data["tier"], 1)
        self.assertEqual([c["name"] for c in data["checklists"]], ["data-flow", "library-behaviour", "runtime-cost"])
        self.assertEqual(data["files"], [{"path": "custom/data.xyz", "tier": 1, "rules": ["default"]}])

    def test_pattern_not_in_changed_lines_does_not_match(self):
        self.write("src/a.py", "def run():\n    return 2\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual(data["tier"], 2)
        self.assertEqual(data["files"], [{"path": "src/a.py", "tier": 2, "rules": ["src general"]}])
        self.write("src/a.py", "def run():\n    return migrate_data()\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual(data["tier"], 1)
        self.assertIn("saved data", data["files"][0]["rules"])

    def test_lowest_tier_wins(self):
        self.write("docs/readme.md", "# Updated\n")
        self.write("tools/helper.py", "print('changed')\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        self.assertEqual(json.loads(out)["tier"], 2)
        self.write("src/a.py", "schema_v2 = True\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        self.assertEqual(json.loads(out)["tier"], 1)

    def test_checklists_are_union_with_reasons(self):
        self.write("src/a.py", "def migrate():\n    return 1\n")
        self.write("src/b.py", "def migrate_b():\n    return 2\n")
        self.write("tools/helper.py", "print('updated')\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        by_name = {c["name"]: c["why"] for c in data["checklists"]}
        self.assertEqual(sorted(by_name), ["data-flow", "library-behaviour", "runtime-cost", "tests-and-tools"])
        self.assertIn("saved data: src/a.py", by_name["data-flow"])
        self.assertIn("src general: src/a.py", by_name["data-flow"])
        self.assertEqual(by_name["tests-and-tools"], ["scripts: tools/helper.py"])
        self.assertEqual(by_name["runtime-cost"], ["saved data: src/a.py"])

    def test_untracked_file_counts(self):
        self.write("src/new_migration.py", "def serialize_state():\n    return {}\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual(data["tier"], 1)
        self.assertEqual([f["path"] for f in data["files"]], ["src/new_migration.py"])
        self.assertIn("saved data", data["files"][0]["rules"])

    def test_no_change_exits_3(self):
        rc, out = self.route()
        self.assertEqual(rc, 3, out)
        self.assertIn("UNCHECKED: no change", out)

    def test_missing_or_invalid_routing_file_exits_2(self):
        self.write("docs/readme.md", "# Changed\n")
        rc, _ = self.route("--routing", str(self.tmp / "missing.toml"))
        self.assertEqual(rc, 2)
        for name, body in (
            ("bad_toml.toml", "[docs\nglobs = ["),
            ("missing_default.toml", '[docs]\nglobs = ["**/*.md"]\n'),
            ("bad_tier.toml", '[docs]\nglobs = ["**/*.md"]\n[default]\ntier = 9\nchecklists = ["data-flow"]\n'),
            ("bad_regex.toml", ROUTING.replace("migrat|serializ|schema", "[unclosed")),
        ):
            with self.subTest(case=name):
                bad = self.tmp / name
                bad.write_text(body, encoding="utf-8")
                rc, _ = self.route("--routing", str(bad))
                self.assertEqual(rc, 2)

    def test_a_changed_line_that_starts_with_two_signs_is_read(self):
        self.write("src/a.py", "def run():\n    return 1\n++schemaVersion;\n")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        self.assertIn("saved data", json.loads(out)["files"][0]["rules"])
        self.commit("added")
        self.write("src/b.py", "def other():\n    return 2\n--schema_note\n")
        self.commit("note")
        self.write("src/b.py", "def other():\n    return 2\n")
        rc, out = self.route("--json", "--base", "HEAD")
        self.assertEqual(rc, 0, out)
        self.assertIn("saved data", json.loads(out)["files"][0]["rules"])

    def test_changed_files_keep_names_that_git_would_quote(self):
        def fake(cwd, *args):
            if args[0] == "diff":
                return 0, "src/a\tb.py\0" if "-z" in args else '"src/a\\tb.py"\n'
            return 0, 'new"name.py\0' if "-z" in args else '"new\\"name.py"\n'
        with mock.patch.object(review_route, "run_git", fake):
            files, untracked = review_route.changed_files(self.repo, "HEAD")
        self.assertEqual(files, ['new"name.py', "src/a\tb.py"])
        self.assertEqual(untracked, {'new"name.py'})

    def test_a_routing_file_that_is_not_utf8_exits_2(self):
        self.write("docs/readme.md", "# Changed\n")
        bad = self.tmp / "latin.toml"
        bad.write_bytes(ROUTING.encode("utf-8") + b"# caf\xe9\n")
        rc, out = self.route("--routing", str(bad))
        self.assertEqual(rc, 2, out)

    def test_json_and_text_output(self):
        self.write("tools/helper.py", "print('v2')\n")
        rc_j, out_j = self.route("--json")
        self.assertEqual(rc_j, 0, out_j)
        data = json.loads(out_j)
        self.assertEqual(data["tier"], 2)
        self.assertTrue(data["whole_change"])
        self.assertEqual(data["whole_change_model"], "other-model")
        rc_t, out_t = self.route()
        self.assertEqual(rc_t, 0, out_t)
        self.assertIn("Tier: 2", out_t)
        self.assertIn("tests-and-tools", out_t)

    def test_starter_routing_names_exactly_the_starter_checklists(self):
        candidates = (ROOT / "tools/review_refresh_kit/handover/starter", ROOT / "starter")
        starter = next((p for p in candidates if (p / "routing.toml").is_file()), None)
        if starter is None:
            self.skipTest("starter routing.toml not present in this checkout")
        cfg = review_route.load_routing(starter / "routing.toml")
        used = {cl for rule in cfg["rules"] for cl in rule["checklists"]} | set(cfg["default"]["checklists"])
        self.assertEqual(used, {p.stem for p in (starter / "checklists").glob("*.md")})

    def test_the_routing_in_use_names_only_checklists_that_exist(self):
        """A refresh may edit routing.toml, and this file is locked against it: a bad rule fails here, not after the merge."""
        path = ROOT / review_route.DEFAULT_ROUTING
        if not path.is_file():
            self.skipTest(f"{review_route.DEFAULT_ROUTING} is not in this checkout")
        cfg = review_route.load_routing(path)
        used = {cl for rule in cfg["rules"] for cl in rule["checklists"]} | set(cfg["default"]["checklists"])
        self.assertEqual(sorted(n for n in used if not (path.parent / "lenses" / f"{n}.md").is_file()), [])

    def test_a_moved_file_routes_by_its_old_path_too(self):
        self.write("src/m.py", "def migrate():\n    pass\n")
        self.commit("a migration")
        self.git("mv", "src/m.py", "docs/m.py")
        rc, out = self.route("--json")
        self.assertEqual(rc, 0, out)
        data = json.loads(out)
        self.assertEqual((data["tier"], "src/m.py" in [f["path"] for f in data["files"]]), (1, True), out)

    def test_a_root_below_the_top_level_routes_as_the_top_level(self):
        self.write("src/a.py", "def run():\n    return migrate()\n")
        rc, out = run_cli(review_route.main, "--root", str(self.repo / "src"), "--json")
        self.assertEqual(rc, 0, out)
        self.assertEqual(json.loads(out)["tier"], 1)

    def test_a_base_that_looks_like_an_option_is_refused(self):
        self.write("src/a.py", "def run():\n    return 2\n")
        rc, out = self.route("--base=--output=x.txt")
        self.assertEqual(rc, 2, out)
        self.assertFalse((self.repo / "x.txt").exists())

    def test_a_name_that_the_console_cannot_show_does_not_crash_the_route(self):
        self.write("src/arrow→.py", "x = 1\n")
        console = io.TextIOWrapper(io.BytesIO(), encoding="cp1252")
        with mock.patch.object(sys, "stdout", console), mock.patch.object(sys, "stderr", console):
            rc = review_route.main(["--root", str(self.repo)])
        self.assertEqual(rc, 0)


class LedgerTests(GitRepoCase):
    def valid_entry(self, **overrides):
        entry = {
            "id": "2026-12-04-a1b2c3d",
            "date": "2026-12-04",
            "base": "1111111",
            "head": "2222222",
            "tier": 1,
            "checklists": ["data-flow", "runtime-cost"],
            "baseline_failures": [],
            "reviewers": [
                {"role": "checklist", "checklist": "data-flow", "model": "opus", "seconds": 120, "tokens": None},
                {"role": "whole", "checklist": None, "model": "other-model", "seconds": 200, "tokens": None},
                {"role": "verifier", "checklist": None, "model": "other-model", "seconds": 60, "tokens": None},
            ],
            "findings": [
                {
                    "check": "DF-4",
                    "severity": "HIGH",
                    "file": "src/a.py",
                    "line": 12,
                    "verdict": "CONFIRMED",
                    "verdict_by": "verifier",
                    "fixed_by": None,
                }
            ],
        }
        entry.update(overrides)
        return entry

    def write_json(self, obj, name="entry.json"):
        path = self.tmp / name
        path.write_text(json.dumps(obj), encoding="utf-8")
        return path

    def write_escape(self, name, **overrides):
        vals = {
            "introduced": "aaaaaaa",
            "fixed": "bbbbbbb",
            "files": '["src/a.py"]',
            "severity": "HIGH",
            "mechanism": "migration skipped old records",
            "reached_user": "true",
            "found_by": "user",
            "review": "2026-12-04-a1b2c3d",
            "exposed": "no",
            "should_have": "DF-4",
            "gate_possible": "yes",
        }
        vals.update(overrides)
        lines = [
            f'introduced = "{vals["introduced"]}"',
            f'fixed = "{vals["fixed"]}"',
            f'files = {vals["files"]}',
            f'severity = "{vals["severity"]}"',
            f'mechanism = "{vals["mechanism"]}"',
            f'reached_user = {vals["reached_user"]}',
            f'found_by = "{vals["found_by"]}"',
            f'review = "{vals["review"]}"',
            f'exposed = "{vals["exposed"]}"',
            f'should_have = "{vals["should_have"]}"',
            f'gate_possible = "{vals["gate_possible"]}"',
        ]
        return self.write(f"docs/reviews/escapes/{name}", "\n".join(lines) + "\n")

    def ledger(self, *args):
        return run_cli(review_ledger.main, *args, "--root", str(self.repo))

    def test_add_appends_one_line_to_month_file_and_supports_stdin(self):
        p1 = self.write_json(self.valid_entry(id="2026-12-04-1111111"), "e1.json")
        rc, out = self.ledger("add", str(p1))
        self.assertEqual(rc, 0, out)
        month_file = self.repo / "docs/reviews/ledger/2026-12.jsonl"
        self.assertEqual(len(month_file.read_text(encoding="utf-8").splitlines()), 1)
        entry2 = self.valid_entry(id="2026-12-05-2222222", date="2026-12-05")
        with mock.patch.object(sys, "stdin", io.TextIOWrapper(io.BytesIO(json.dumps(entry2).encode("utf-8")))):
            rc2, out2 = self.ledger("add", "-")
        self.assertEqual(rc2, 0, out2)
        lines = month_file.read_text(encoding="utf-8").splitlines()
        self.assertEqual(len(lines), 2)
        self.assertEqual(json.loads(lines[1])["id"], "2026-12-05-2222222")

    def test_add_from_stdin_reads_utf8_whatever_the_console_code_page(self):
        finding = {**self.valid_entry()["findings"][0], "file": "src/café.py"}
        entry = self.valid_entry(findings=[finding])
        raw = json.dumps(entry, ensure_ascii=False).encode("utf-8")
        with mock.patch.object(sys, "stdin", io.TextIOWrapper(io.BytesIO(raw), encoding="cp1252")):
            rc, out = self.ledger("add", "-")
        self.assertEqual(rc, 0, out)
        stored = json.loads((self.repo / "docs/reviews/ledger/2026-12.jsonl").read_text(encoding="utf-8").splitlines()[0])
        self.assertEqual(stored["findings"][0]["file"], "src/café.py")
        with mock.patch.object(sys, "stdin", io.TextIOWrapper(io.BytesIO(b"\xff{"), encoding="cp1252")):
            rc, out = self.ledger("add", "-")
        self.assertEqual(rc, 2, out)

    def test_a_line_separator_in_a_field_and_a_blank_last_line_keep_the_ledger_readable(self):
        finding = {**self.valid_entry()["findings"][0], "file": "src/a b.py"}
        rc, out = self.ledger("add", str(self.write_json(self.valid_entry(findings=[finding]))))
        self.assertEqual(rc, 0, out)
        with (self.repo / "docs/reviews/ledger/2026-12.jsonl").open("a", encoding="utf-8") as handle:
            handle.write("\n")
        rc, out = self.ledger("check")
        self.assertEqual((rc, "1 ledger lines" in out), (0, True), out)
        rc, out = self.ledger("add", str(self.write_json(self.valid_entry(id="2026-12-04-3333333"), "e3.json")))
        self.assertEqual(rc, 0, out)

    def test_check_refuses_an_escape_whose_name_has_no_date(self):
        self.write_escape("missed-migration.toml")
        rc, out = self.ledger("check")
        self.assertEqual((rc, "missed-migration.toml" in out), (1, True), out)

    def test_add_from_stdin_accepts_a_byte_order_mark(self):
        raw = b"\xef\xbb\xbf" + json.dumps(self.valid_entry()).encode("utf-8")
        with mock.patch.object(sys, "stdin", io.TextIOWrapper(io.BytesIO(raw))):
            rc, out = self.ledger("add", "-")
        self.assertEqual(rc, 0, out)

    def test_add_from_a_file_accepts_a_byte_order_mark(self):
        path = self.tmp / "bom.json"
        path.write_bytes(b"\xef\xbb\xbf" + json.dumps(self.valid_entry()).encode("utf-8"))
        rc, out = self.ledger("add", str(path))
        self.assertEqual(rc, 0, out)

    def test_a_name_that_the_console_cannot_show_does_not_crash_the_ledger(self):
        self.write_escape("arrow→.toml")
        console = io.TextIOWrapper(io.BytesIO(), encoding="cp1252")
        with mock.patch.object(sys, "stdout", console), mock.patch.object(sys, "stderr", console):
            rc = review_ledger.main(["check", "--root", str(self.repo)])
            console.flush()
        self.assertEqual(rc, 1)
        self.assertIn(b"arrow\\u2192.toml", console.buffer.getvalue())

    def assert_refused(self, entry):
        path = self.write_json(entry, "bad.json")
        rc, out = self.ledger("add", str(path))
        self.assertEqual(rc, 1, out)

    def test_add_refuses_bad_id(self):
        for mut in (lambda e: e.pop("id"), lambda e: e.update(id=""), lambda e: e.update(id=99)):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_date(self):
        for mut in (
            lambda e: e.pop("date"),
            lambda e: e.update(date="12-04-2026"),
            lambda e: e.update(date="2026-02-30"),
        ):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_base_and_head(self):
        for mut in (
            lambda e: e.pop("base"),
            lambda e: e.update(base=""),
            lambda e: e.pop("head"),
            lambda e: e.update(head=""),
        ):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_tier(self):
        for mut in (
            lambda e: e.pop("tier"),
            lambda e: e.update(tier=0),
            lambda e: e.update(tier=4),
            lambda e: e.update(tier="1"),
            lambda e: e.update(tier=True),
        ):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_checklists(self):
        for mut in (
            lambda e: e.pop("checklists"),
            lambda e: e.update(checklists="data-flow"),
            lambda e: e.update(checklists=[""]),
        ):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_reviewers(self):
        for mut in (
            lambda e: e.pop("reviewers"),
            lambda e: e.update(reviewers={}),
            lambda e: e.update(reviewers=[{"role": "unknown", "model": "m"}]),
            lambda e: e.update(reviewers=[{"role": "whole"}]),
            lambda e: e.update(reviewers=[{"role": "whole", "model": ""}]),
        ):
            entry = self.valid_entry()
            mut(entry)
            self.assert_refused(entry)

    def test_add_refuses_bad_findings(self):
        base_fnd = self.valid_entry()["findings"][0]
        bad_cases = [
            None,
            "not-a-list",
            [{**base_fnd, "check": ""}],
            [{**base_fnd, "severity": "INFO"}],
            [{**base_fnd, "file": ""}],
            [{k: v for k, v in base_fnd.items() if k != "line"}],
            [{**base_fnd, "line": "12"}],
            [{**base_fnd, "line": 0}],
            [{**base_fnd, "line": True}],
            [{**base_fnd, "verdict": "MAYBE"}],
        ]
        for bad in bad_cases:
            entry = self.valid_entry()
            if bad is None:
                entry.pop("findings")
            else:
                entry["findings"] = copy.deepcopy(bad)
            self.assert_refused(entry)
        ok_null_line = self.valid_entry(findings=[{**base_fnd, "line": None}])
        rc, out = self.ledger("add", str(self.write_json(ok_null_line, "ok_null.json")))
        self.assertEqual(rc, 0, out)

    def test_correction_line_wins_over_older_line_of_same_id(self):
        old = self.valid_entry(
            id="2026-12-04-abc1234",
            findings=[{"check": "DF-4", "severity": "HIGH", "file": "src/a.py", "line": 10, "verdict": "UNVERIFIED"}],
        )
        self.assertEqual(self.ledger("add", str(self.write_json(old, "old.json")))[0], 0)
        dup = self.valid_entry(id="2026-12-04-abc1234")
        self.assertEqual(self.ledger("add", str(self.write_json(dup, "dup.json")))[0], 1)
        fixed = self.valid_entry(
            id="2026-12-04-abc1234",
            corrects=True,
            findings=[{"check": "DF-4", "severity": "HIGH", "file": "src/a.py", "line": 10, "verdict": "REFUTED"}],
        )
        self.assertEqual(self.ledger("add", str(self.write_json(fixed, "fix.json")))[0], 0)
        rc, out = self.ledger("stats")
        self.assertEqual(rc, 0, out)
        self.assertIn("| DF-4 | 1 | 0 | 1 | 0 | 0 | 0 |", out)

    def test_a_list_where_a_name_belongs_is_a_field_error_not_a_crash(self):
        entry = self.valid_entry()
        entry["reviewers"][0]["role"] = []
        entry["findings"][0]["severity"] = []
        entry["findings"][0]["verdict"] = {}
        rc, out = self.ledger("add", str(self.write_json(entry, "bad_enum.json")))
        self.assertEqual(rc, 1, out)
        for field in ("role must be one of", "severity must be one of", "verdict must be one of"):
            self.assertIn(field, out)
        escape = {"introduced": "a", "fixed": "b", "files": ["src/a.py"], "severity": [], "mechanism": "m",
                  "reached_user": True, "found_by": [], "review": "r", "exposed": {}, "should_have": "DF-4",
                  "gate_possible": []}
        self.assertEqual(len(review_ledger.validate_escape(escape)), 4)

    def test_a_correction_may_not_move_a_review_to_another_month(self):
        self.assertEqual(self.ledger("add", str(self.write_json(self.valid_entry(), "dec.json")))[0], 0)
        moved = self.valid_entry(date="2026-11-30", corrects=True)
        rc, out = self.ledger("add", str(self.write_json(moved, "nov.json")))
        self.assertEqual(rc, 1, out)
        self.assertIn("month", out)
        self.assertFalse((self.repo / "docs/reviews/ledger/2026-11.jsonl").exists())
        self.assertEqual(self.ledger("check")[0], 0)

    def test_check_refuses_an_entry_in_the_file_of_another_month(self):
        self.write("docs/reviews/ledger/1999-01.jsonl", json.dumps(self.valid_entry()) + "\n")
        rc, out = self.ledger("check")
        self.assertEqual(rc, 1, out)
        self.assertIn("1999-01.jsonl", out)

    def test_check_validates_ledger_and_escapes_and_stops_on_first_bad(self):
        self.assertEqual(self.ledger("add", str(self.write_json(self.valid_entry(), "ok.json")))[0], 0)
        self.write_escape("2026-12-04-good.toml")
        rc, out = self.ledger("check")
        self.assertEqual(rc, 0, out)
        bad_esc_1 = self.write_escape("2026-12-05-bad1.toml", exposed="maybe")
        bad_esc_2 = self.write_escape("2026-12-06-bad2.toml", severity="BOGUS")
        rc, out = self.ledger("check")
        self.assertEqual(rc, 1, out)
        self.assertIn(bad_esc_1.name, out)
        self.assertNotIn(bad_esc_2.name, out)
        bad_esc_1.unlink()
        bad_esc_2.unlink()
        bad_ledger_1 = self.write("docs/reviews/ledger/2026-11.jsonl", '{"id": "x"}\n')
        bad_ledger_2 = self.write("docs/reviews/ledger/2026-12.jsonl", 'not json\n')
        rc, out = self.ledger("check")
        self.assertEqual(rc, 1, out)
        self.assertIn(bad_ledger_1.name, out)
        self.assertNotIn(bad_ledger_2.name, out)

    def test_stats_counts_per_check_with_totals_and_since(self):
        e1 = self.valid_entry(
            id="2026-11-10-1111111",
            date="2026-11-10",
            findings=[{"check": "RC-2", "severity": "MEDIUM", "file": "src/a.py", "line": 3, "verdict": "UNVERIFIED"}],
        )
        e2 = self.valid_entry(
            id="2026-12-04-2222222",
            date="2026-12-04",
            findings=[
                {"check": "DF-4", "severity": "HIGH", "file": "src/a.py", "line": 5, "verdict": "CONFIRMED"},
                {"check": "DF-4", "severity": "LOW", "file": "src/a.py", "line": 8, "verdict": "REFUTED"},
                {"check": "whole", "severity": "CRITICAL", "file": "src/b.py", "line": None, "verdict": "UNVERIFIED"},
            ],
        )
        for i, e in enumerate((e1, e2), 1):
            self.assertEqual(self.ledger("add", str(self.write_json(e, f"s{i}.json")))[0], 0)
        self.write_escape("2026-11-15-old.toml", should_have="RC-2", exposed="yes")
        self.write_escape("2026-12-02-esc1.toml", should_have="DF-4", exposed="no")
        self.write_escape("2026-12-03-esc2.toml", should_have="DF-4", exposed="yes")
        self.write_escape("example.toml", should_have="DF-4", exposed="no")
        rc, out = self.ledger("stats")
        self.assertEqual(rc, 0, out)
        self.assertIn("| DF-4 | 2 | 1 | 1 | 0 | 2 | 1 |", out)
        self.assertIn("| RC-2 | 1 | 0 | 0 | 1 | 1 | 0 |", out)
        self.assertIn("| whole | 1 | 0 | 0 | 1 | 0 | 0 |", out)
        self.assertLess(out.index("| DF-4 |"), out.index("| RC-2 |"))
        self.assertLess(out.index("| RC-2 |"), out.index("| whole |"))
        self.assertIn("Totals: 2 reviews, 4 findings (1 CONFIRMED, 1 REFUTED, 2 UNVERIFIED), 3 escapes (1 exposed=no)", out)
        rc2, out2 = self.ledger("stats", "--since", "2026-12-01")
        self.assertEqual(rc2, 0, out2)
        self.assertNotIn("| RC-2 |", out2)
        self.assertIn("| DF-4 | 2 | 1 | 1 | 0 | 2 | 1 |", out2)
        self.assertIn("Totals: 1 reviews, 3 findings (1 CONFIRMED, 1 REFUTED, 1 UNVERIFIED), 2 escapes (1 exposed=no)", out2)

    def test_example_escape_file_is_valid(self):
        candidates = (
            ROOT / "tools/review_refresh_kit/handover/escape.example.toml",
            ROOT / "docs/reviews/escapes/example.toml",
        )
        example = next((p for p in candidates if p.is_file()), None)
        if example is None:
            self.skipTest("escape example file not present in this checkout")
        import tomllib
        data = tomllib.loads(example.read_text(encoding="utf-8"))
        self.assertEqual(review_ledger.validate_escape(data), [])


class QuoteCheckTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(tmp.cleanup)
        self.tmp = Path(tmp.name)
        self.root = self.tmp / "checkout"
        (self.root / "src").mkdir(parents=True)
        self.sample = self.root / "src/sample.py"
        self.sample.write_text(
            "\n".join([
                "def compute(alpha, beta):",
                "    if   alpha > 0   and  beta > 0:",
                "        return alpha + beta",
                "    total = (",
                "        alpha * 2",
                "        + beta * 3",
                "    )",
                '    marker = "line-eight"',
                '    marker = "line-nine"',
                '    marker = "line-ten"',
                "    return total",
            ]) + "\n",
            encoding="utf-8",
        )
        (self.tmp / "outside.py").write_text("secret = 1\n", encoding="utf-8")

    def check_quotes(self, text):
        answer = self.tmp / "answer.md"
        answer.write_text(text, encoding="utf-8")
        return run_cli(review_quote_check.main, str(answer), "--root", str(self.root))

    def test_exact_quote_passes(self):
        rc, out = self.check_quotes("QUOTE src/sample.py:1 | def compute(alpha, beta):\n")
        self.assertEqual(rc, 0, out)
        self.assertIn("OK src/sample.py:1", out)

    def test_quote_with_other_whitespace_passes(self):
        rc, out = self.check_quotes("QUOTE src/sample.py:2 | if alpha > 0 and beta > 0:\n")
        self.assertEqual(rc, 0, out)
        self.assertIn("OK src/sample.py:2", out)

    def test_quote_3_lines_away_passes_and_4_lines_away_is_void(self):
        rc_ok, out_ok = self.check_quotes('QUOTE src/sample.py:5 | marker = "line-eight"\n')
        self.assertEqual(rc_ok, 0, out_ok)
        rc_void, out_void = self.check_quotes('QUOTE src/sample.py:4 | marker = "line-eight"\n')
        self.assertEqual(rc_void, 1, out_void)
        self.assertIn("VOID src/sample.py:4:", out_void)

    def test_quote_over_two_joined_lines_passes(self):
        rc2, out2 = self.check_quotes("QUOTE src/sample.py:4 | total = ( alpha * 2\n")
        self.assertEqual(rc2, 0, out2)
        rc3, out3 = self.check_quotes("QUOTE src/sample.py:4 | total = ( alpha * 2 + beta * 3\n")
        self.assertEqual(rc3, 0, out3)

    def test_missing_file_is_void(self):
        rc, out = self.check_quotes("QUOTE src/missing.py:1 | anything\n")
        self.assertEqual(rc, 1, out)
        self.assertIn("VOID src/missing.py:1:", out)

    def test_parent_traversal_path_is_void(self):
        rc, out = self.check_quotes("QUOTE ../outside.py:1 | secret = 1\n")
        self.assertEqual(rc, 1, out)
        self.assertIn("VOID ../outside.py:1:", out)

    def test_absolute_path_is_void(self):
        abs_posix = self.sample.resolve().as_posix()
        rc, out = self.check_quotes(f"QUOTE {abs_posix}:1 | def compute(alpha, beta):\nQUOTE /etc/hosts:1 | localhost\n")
        self.assertEqual(rc, 1, out)
        self.assertEqual(sum(line.startswith("VOID ") for line in out.splitlines()), 2, out)

    def test_no_quote_lines_exits_0_with_message(self):
        rc, out = self.check_quotes("All findings are confirmed.\n")
        self.assertEqual(rc, 0, out)
        self.assertIn("no QUOTE lines", out)

    def test_one_void_exits_1(self):
        text = "QUOTE src/sample.py:1 | def compute(alpha, beta):\nQUOTE src/sample.py:1 | not in file\n"
        rc, out = self.check_quotes(text)
        self.assertEqual(rc, 1, out)
        self.assertIn("OK src/sample.py:1", out)
        self.assertIn("VOID src/sample.py:1:", out)

    def test_a_quote_in_a_list_or_in_code_marks_is_checked(self):
        rc, out = self.check_quotes("- QUOTE src/sample.py:1 | def compute(alpha, beta):\n"
                                    "* `QUOTE src/sample.py:3 | return alpha + beta`\n"
                                    "1. **QUOTE** src/sample.py:11 | return total\n")
        self.assertEqual((rc, out.count("OK src/sample.py:")), (0, 3), out)

    def test_a_made_up_quote_in_a_list_is_void(self):
        rc, out = self.check_quotes("QUOTE src/sample.py:1 | def compute(alpha, beta):\n"
                                    "- QUOTE src/sample.py:2 | if x is None: FAKE\n")
        self.assertEqual(rc, 1, out)
        self.assertIn("VOID src/sample.py:2:", out)

    def test_a_quote_line_in_a_shape_the_tool_cannot_read_is_void(self):
        for text in ("| QUOTE src/sample.py:1 | def compute(alpha, beta): |\n",
                     "QUOTE: src/sample.py:1 | def compute(alpha, beta):\n"):
            rc, out = self.check_quotes(text)
            self.assertEqual(rc, 1, out)
        rc, out = self.check_quotes("Each refutation needs a QUOTE line of its own.\n")
        self.assertEqual((rc, "no QUOTE lines" in out), (0, True), out)

    def test_a_quote_too_short_to_prove_a_line_is_void(self):
        rc, out = self.check_quotes("QUOTE src/sample.py:3 | +\n")
        self.assertEqual(rc, 1, out)
        self.assertIn("too short", out)

    def test_a_made_up_quote_that_markup_wraps_is_void(self):
        for text in ("> **QUOTE src/sample.py:1** | an invented sentence\n",
                     "**QUOTE:** `src/sample.py:1` | an invented sentence\n",
                     "Refuted, see QUOTE `src/sample.py:2` | an invented sentence\n",
                     "__QUOTE__ src/sample.py:1 | an invented sentence\n",
                     "_QUOTE_ src/sample.py:1 | an invented sentence\n"):
            rc, out = self.check_quotes(text)
            self.assertEqual((rc, "VOID" in out), (1, True), (text, out))

    def test_a_quote_whose_text_stands_in_code_marks_is_checked(self):
        rc, out = self.check_quotes("QUOTE src/sample.py:2 | `return alpha + beta`\n")
        self.assertEqual(rc, 0, out)
        rc, out = self.check_quotes("QUOTE src/sample.py:2 | `return alpha - gamma`\n")
        self.assertEqual(rc, 1, out)

    def test_a_label_that_the_console_cannot_show_does_not_crash_the_check(self):
        answer = self.tmp / "answer.md"
        answer.write_text("QUOTE src/arrow→.py:1 | something long enough\n", encoding="utf-8")
        console = io.TextIOWrapper(io.BytesIO(), encoding="cp1252")
        with mock.patch.object(sys, "stdout", console), mock.patch.object(sys, "stderr", console):
            rc = review_quote_check.main([str(answer), "--root", str(self.root)])
            console.flush()
        self.assertEqual(rc, 1)
        self.assertIn(b"Summary: 0 OK, 1 VOID", console.buffer.getvalue())


if __name__ == "__main__":
    unittest.main()
