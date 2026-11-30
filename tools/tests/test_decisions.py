"""Tests for tools/decisions.py (#1654): the decision ledger's records, joins, marks, review pack and coverage."""

import io
import json
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import decisions as dl  # noqa: E402

DAY = 86400


class Rig:
    """A decision store, an edit ledger and a repo folder in a temporary folder."""

    def __init__(self, case):
        tmp = tempfile.TemporaryDirectory()
        case.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.store = self.root / "git" / "taom-decisions"
        self.repo = self.root / "repo"
        self.ledger = self.repo / ".claude" / "logs" / "sessions"
        self.ledger.mkdir(parents=True)
        self.out = self.root / "out"
        self.count = 0

    def me(self, session="sess-a", branch="feat/x"):
        return dl.Me(session=session, agent="", worktree="E:/repos/wt", branch=branch, head="abc1234", claim="")

    def run(self, *argv, session="sess-a", now=1000):
        """Runs the CLI; returns (exit code, stdout, stderr)."""
        out, err = io.StringIO(), io.StringIO()
        self.count += 1
        with redirect_stdout(out), redirect_stderr(err):
            code = dl.main(list(argv), me=self.me(session) if session is not None else dl.Me("", "", "", "", "", ""),
                           store=self.store, repo=self.repo, now=now, token=f"{self.count:04x}")
        return code, out.getvalue(), err.getvalue()

    def log(self, what="patch or model", options="patch | model", chose="patch", why="the seam is narrow", evidence="Main/X.cs:10",
            confidence="likely", expect="the test stays green", session="sess-a", now=1000, extra=()):
        code, out, err = self.run("log", "--what", what, "--options", options, "--chose", chose, "--why", why, "--evidence", evidence,
                                  "--confidence", confidence, "--expect", expect, *extra, session=session, now=now)
        if code != 0:
            raise AssertionError(f"log failed {code}: {err}")
        return out.split()[1]

    def lines(self, session="sess-a"):
        path = self.store / f"{session}.jsonl"
        return [json.loads(x) for x in path.read_text(encoding="utf-8").splitlines()] if path.exists() else []


class LogTests(unittest.TestCase):
    def setUp(self):
        self.rig = Rig(self)

    def test_log_writes_one_complete_line(self):
        rid = self.rig.log(extra=("--kind", "design", "--issue", "1654", "--undo", "revert the commit"))
        (line,) = self.rig.lines()
        self.assertEqual(line["id"], rid)
        self.assertEqual(line["type"], "decision")
        self.assertEqual(line["v"], 1)
        self.assertEqual(line["what"], "patch or model")
        self.assertEqual(line["options"], ["patch", "model"])
        self.assertEqual(line["chose"], "patch")
        self.assertEqual(line["why"], "the seam is narrow")
        self.assertEqual(line["evidence"], "Main/X.cs:10")
        self.assertEqual(line["confidence"], "likely")
        self.assertEqual(line["expect"], "the test stays green")
        self.assertEqual(line["kind"], "design")
        self.assertEqual(line["issue"], "1654")
        self.assertEqual(line["undo"], "revert the commit")
        self.assertEqual((line["session"], line["branch"], line["head"], line["worktree"], line["ts"]), ("sess-a", "feat/x", "abc1234", "E:/repos/wt", 1000))

    def test_two_logs_get_two_ids_and_two_lines(self):
        first, second = self.rig.log(), self.rig.log()
        self.assertNotEqual(first, second)
        self.assertEqual([x["id"] for x in self.rig.lines()], [first, second])

    def test_kind_defaults_to_other(self):
        self.rig.log()
        self.assertEqual(self.rig.lines()[0]["kind"], "other")

    def refused(self, *swap):
        argv = ["log", "--what", "w", "--options", "a | b", "--chose", "a", "--why", "y", "--evidence", "none", "--confidence", "likely", "--expect", "e"]
        for flag, value in zip(swap[::2], swap[1::2]):
            argv[argv.index(flag) + 1] = value
        code, _, err = self.rig.run(*argv)
        self.assertEqual(code, 2, err)
        self.assertEqual(self.rig.lines(), [])
        return err

    def test_refuses_a_choice_that_is_no_option(self):
        self.assertIn("a | b", self.refused("--chose", "c"))

    def test_refuses_one_option(self):
        self.refused("--options", "a", "--chose", "a")

    def test_refuses_an_empty_reason(self):
        self.refused("--why", "  ")

    def test_refuses_an_overlong_field(self):
        self.assertIn("--why", self.refused("--why", "x" * (dl.MAX_TEXT + 1)))

    def test_refuses_an_unknown_confidence(self):
        with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
            self.rig.run("log", "--what", "w", "--options", "a | b", "--chose", "a", "--why", "y", "--evidence", "none", "--confidence", "sure", "--expect", "e")

    def test_no_session_is_refused(self):
        code, _, err = self.rig.run("log", "--what", "w", "--options", "a | b", "--chose", "a", "--why", "y", "--evidence", "none",
                                    "--confidence", "likely", "--expect", "e", session=None)
        self.assertEqual(code, 2)
        self.assertIn("--session", err)

    def test_session_flag_names_the_file(self):
        code, _, _ = self.rig.run("log", "--what", "w", "--options", "a | b", "--chose", "a", "--why", "y", "--evidence", "none",
                                  "--confidence", "likely", "--expect", "e", "--session", "codex 11/28", session=None)
        self.assertEqual(code, 0)
        self.assertEqual(len(self.rig.lines("codex-11-28")), 1)

    def test_choice_matches_an_option_without_case(self):
        self.rig.log(options="Patch | Model", chose="patch")
        self.assertEqual(self.rig.lines()[0]["chose"], "Patch")


class FollowUpTests(unittest.TestCase):
    def setUp(self):
        self.rig = Rig(self)

    def test_outcome_joins_to_its_record_from_another_session(self):
        rid = self.rig.log()
        code, _, _ = self.rig.run("outcome", rid, "--result", "corrected", "--ref", "the user asked for the model", session="sess-b", now=2000)
        self.assertEqual(code, 0)
        self.assertEqual(self.rig.lines("sess-b")[0]["type"], "outcome")
        (found,) = dl.join(dl.load(self.rig.store).lines)
        self.assertEqual([(o["result"], o["ref"]) for o in found["outcomes"]], [("corrected", "the user asked for the model")])

    def test_outcome_for_an_unknown_id_is_refused(self):
        self.rig.log()
        code, _, err = self.rig.run("outcome", "d-nothere", "--result", "held", "--ref", "x")
        self.assertEqual(code, 2)
        self.assertIn("d-nothere", err)
        self.assertEqual(len(self.rig.lines()), 1)

    def test_latest_verdict_is_the_current_one(self):
        rid = self.rig.log()
        self.rig.run("verdict", rid, "--verdict", "wrong", "--words", "use the model", now=2000)
        self.rig.run("verdict", rid, "--verdict", "make-rule", "--promoted", ".claude/rules/x.md", now=3000)
        (found,) = dl.join(dl.load(self.rig.store).lines)
        self.assertEqual(found["verdict"]["verdict"], "make-rule")
        self.assertEqual(found["verdict"]["promoted"], ".claude/rules/x.md")
        self.assertEqual(len(found["verdicts"]), 2)

    def test_verdict_for_an_unknown_id_is_refused(self):
        code, _, _ = self.rig.run("verdict", "d-nothere", "--verdict", "good")
        self.assertEqual(code, 2)

    def test_a_malformed_line_is_counted_not_hidden(self):
        self.rig.log()
        with open(self.rig.store / "sess-a.jsonl", "a", encoding="utf-8") as f:
            f.write("{not json\n[1]\n")
        loaded = dl.load(self.rig.store)
        self.assertEqual(len(loaded.lines), 1)
        self.assertEqual(loaded.bad, 2)


class MarkTests(unittest.TestCase):
    def setUp(self):
        self.rig = Rig(self)

    def marks(self, **kw):
        joined = dl.join(dl.load(self.rig.store).lines)
        return {d["id"]: d["marks"] for d in dl.mark(joined, **kw)}

    def test_a_sound_record_gets_no_mark(self):
        rid = self.rig.log()
        self.assertEqual(self.marks()[rid], [])

    def test_a_held_outcome_gets_no_mark(self):
        rid = self.rig.log()
        self.rig.run("outcome", rid, "--result", "held", "--ref", "abc")
        self.assertEqual(self.marks()[rid], [])

    def test_a_reversed_or_corrected_outcome_is_marked(self):
        for result in ("reversed", "corrected"):
            rid = self.rig.log(what=f"fork {result}")
            self.rig.run("outcome", rid, "--result", result, "--ref", "abc")
            self.assertEqual(self.marks()[rid], ["outcome-bad"])

    def test_one_fork_with_two_answers_is_marked_in_both(self):
        a = self.rig.log(what="Patch or model?", chose="patch", session="sess-a")
        b = self.rig.log(what="patch  or MODEL", chose="model", session="sess-b")
        marks = self.marks()
        self.assertEqual((marks[a], marks[b]), (["inconsistent"], ["inconsistent"]))

    def test_a_guess_and_a_choice_without_evidence_are_marked(self):
        guess = self.rig.log(what="g", confidence="guessing")
        bare = self.rig.log(what="b", evidence="None")
        marks = self.marks()
        self.assertEqual((marks[guess], marks[bare]), (["weak-basis"], ["weak-basis"]))

    def test_a_deviation_is_marked(self):
        rid = self.rig.log(extra=("--kind", "deviation"))
        self.assertEqual(self.marks()[rid], ["deviation"])

    def test_the_same_answer_in_three_sessions_is_a_rule_candidate(self):
        ids = [self.rig.log(session=s) for s in ("sess-a", "sess-b")]
        self.assertEqual(self.marks()[ids[0]], [])
        ids.append(self.rig.log(session="sess-c"))
        self.assertEqual([self.marks()[i] for i in ids], [["repeated"]] * 3)

    def test_the_same_answer_three_times_in_one_session_is_not(self):
        ids = [self.rig.log() for _ in range(3)]
        self.assertEqual(self.marks()[ids[0]], [])

    def test_marks_come_strongest_first_and_the_short_list_is_ordered(self):
        weak = self.rig.log(what="w", confidence="guessing", now=1000)
        bad = self.rig.log(what="x", confidence="guessing", now=2000, extra=("--kind", "deviation"))
        self.rig.run("outcome", bad, "--result", "reversed", "--ref", "abc")
        clean = self.rig.log(what="c", now=3000)
        joined = dl.mark(dl.join(dl.load(self.rig.store).lines))
        self.assertEqual({d["id"]: d["marks"] for d in joined}[bad], ["outcome-bad", "weak-basis", "deviation"])
        short = [d["id"] for d in dl.short_list(joined)]
        self.assertEqual(short, [bad, weak])
        self.assertNotIn(clean, short)

    def test_a_judged_record_leaves_the_short_list(self):
        rid = self.rig.log(confidence="guessing")
        self.rig.run("verdict", rid, "--verdict", "good")
        joined = dl.mark(dl.join(dl.load(self.rig.store).lines))
        self.assertEqual(dl.short_list(joined), [])
        self.assertEqual([d["id"] for d in dl.short_list(joined, judged=True)], [rid])


class ReviewTests(unittest.TestCase):
    def setUp(self):
        self.rig = Rig(self)

    def test_review_writes_the_pack_and_the_page(self):
        rid = self.rig.log(what="use <script>alert(1)</script>?", confidence="guessing", now=9 * DAY)
        self.rig.log(what="clean", now=9 * DAY)
        code, out, _ = self.rig.run("review", "--out", str(self.rig.out), now=10 * DAY)
        self.assertEqual(code, 0)
        pack = json.loads((self.rig.out / "pack.json").read_text(encoding="utf-8"))
        self.assertEqual(pack["counts"], {"records": 2, "short_list": 1, "judged": 0, "bad_lines": 0})
        self.assertEqual([d["id"] for d in pack["short_list"]], [rid])
        self.assertEqual(len(pack["records"]), 2)
        page = (self.rig.out / "review.html").read_text(encoding="utf-8")
        self.assertIn(rid, page)
        self.assertNotIn("<script>alert(1)", page)
        self.assertIn("&lt;script&gt;alert(1)", page)
        self.assertIn(str(self.rig.out / "review.html"), out)

    def test_review_leaves_out_records_older_than_the_window(self):
        self.rig.log(what="old", confidence="guessing", now=1 * DAY)
        new = self.rig.log(what="new", confidence="guessing", now=9 * DAY)
        self.rig.run("review", "--since", "7", "--out", str(self.rig.out), now=10 * DAY)
        pack = json.loads((self.rig.out / "pack.json").read_text(encoding="utf-8"))
        self.assertEqual([d["id"] for d in pack["records"]], [new])

    def test_review_counts_an_old_twin_for_the_inconsistency_mark(self):
        self.rig.log(chose="model", session="sess-b", now=1 * DAY)
        new = self.rig.log(chose="patch", now=9 * DAY)
        self.rig.run("review", "--since", "7", "--out", str(self.rig.out), now=10 * DAY)
        pack = json.loads((self.rig.out / "pack.json").read_text(encoding="utf-8"))
        self.assertEqual([(d["id"], d["marks"]) for d in pack["short_list"]], [(new, ["inconsistent"])])

    def test_review_refuses_a_folder_inside_the_repo(self):
        self.rig.log()
        code, _, err = self.rig.run("review", "--out", str(self.rig.repo / "docs" / "x"))
        self.assertEqual(code, 2)
        self.assertIn("outside the repo", err)
        self.assertFalse((self.rig.repo / "docs").exists())

    def test_add_puts_an_unmarked_record_on_the_short_list(self):
        old = self.rig.log(what="old and clean", now=1 * DAY)
        self.rig.log(what="new and clean", now=9 * DAY)
        code, _, _ = self.rig.run("review", "--add", old, "--out", str(self.rig.out), now=10 * DAY)
        self.assertEqual(code, 0)
        pack = json.loads((self.rig.out / "pack.json").read_text(encoding="utf-8"))
        self.assertEqual([(d["id"], d["marks"]) for d in pack["short_list"]], [(old, ["picked"])])

    def test_add_refuses_an_unknown_id(self):
        self.rig.log()
        code, _, _ = self.rig.run("review", "--add", "d-nothere", "--out", str(self.rig.out))
        self.assertEqual(code, 2)
        self.assertFalse(self.rig.out.exists())

    def test_review_reports_bad_lines(self):
        self.rig.log(now=9 * DAY)
        with open(self.rig.store / "sess-a.jsonl", "a", encoding="utf-8") as f:
            f.write("{broken\n")
        _, out, _ = self.rig.run("review", "--out", str(self.rig.out), now=10 * DAY)
        self.assertIn("1 unreadable line", out)

    def test_stats_counts_verdicts_by_kind(self):
        a = self.rig.log(what="a", extra=("--kind", "design"))
        b = self.rig.log(what="b", extra=("--kind", "design"))
        self.rig.log(what="c", extra=("--kind", "tool"))
        self.rig.run("verdict", a, "--verdict", "good")
        self.rig.run("verdict", b, "--verdict", "wrong")
        code, out, _ = self.rig.run("review", "--stats")
        self.assertEqual(code, 0)
        rows = {line.split()[0]: line.split()[1:] for line in out.splitlines() if line.split() and line.split()[0] in dl.KINDS}
        self.assertEqual(rows["design"], ["2", "1", "1", "0", "0", "0"])
        self.assertEqual(rows["tool"], ["1", "0", "0", "0", "0", "1"])


class CoverageTests(unittest.TestCase):
    def setUp(self):
        self.rig = Rig(self)

    def test_names_the_sessions_that_edited_and_wrote_no_record(self):
        for sid in ("sess-a", "sess-b"):
            (self.rig.ledger / f"{sid}.edits").write_text("1\tx\n", encoding="utf-8")
        (self.rig.ledger / "sess-c.verified").write_text("", encoding="utf-8")
        (self.rig.ledger / "sess-a.agent1.aedits").write_text("1\tx\n", encoding="utf-8")
        self.rig.log(session="sess-a")
        code, out, _ = self.rig.run("coverage")
        self.assertEqual(code, 0)
        self.assertIn("1 of 2", out)
        self.assertIn("sess-b", out)
        self.assertNotIn("sess-c", out)

    def test_an_outcome_alone_does_not_cover_a_session(self):
        rid = self.rig.log(session="sess-a")
        (self.rig.ledger / "sess-b.edits").write_text("1\tx\n", encoding="utf-8")
        self.rig.run("outcome", rid, "--result", "held", "--ref", "x", session="sess-b")
        _, out, _ = self.rig.run("coverage")
        self.assertIn("0 of 1", out)

    def test_a_missing_ledger_is_unchecked_not_clean(self):
        code, out, _ = self.rig.run("coverage", "--ledger", str(self.rig.root / "nowhere"))
        self.assertEqual(code, 3)
        self.assertIn("UNCHECKED", out)


if __name__ == "__main__":
    unittest.main()
