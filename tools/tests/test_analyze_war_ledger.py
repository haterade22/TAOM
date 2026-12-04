"""analyze_war_ledger: reads the [WarLedger] lines and measures how close the AI war stays to a stalemate.

Builds small synthetic logs in a temp dir, so it runs anywhere with no game install and no real logs.
Covers the parser (logger prefix, malformed lines, unknown version), the reload de-duplication and rewind, every
metric, the two target checks, the --csv and --compare outputs and the exit codes.

The line helpers below are modelled on WarLedgerFormatter. The real contract is the shared fixture
tools/tests/fixtures/war_ledger_v1.txt, which WarLedgerFormatterTests pins the C# formatter to and
test_fixture_lines_parse_to_their_values parses with the real analyzer.
"""
import csv
import io
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import analyze_war_ledger as awl  # noqa: E402

PFX = "[2026-10-08 12:00:00] [INFO] "
FIXTURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures", "war_ledger_v1.txt")


def kl(day, k, side="free", pts=10, tier=0, cap="1", base="na", cid="c1", v="1", drop=None):
    line = (f"{PFX}[WarLedger] v={v} t=kingdom cid={cid} day={day} phase=FullWar k={k} side={side} "
            f"ai=1 war=1 towns=3 castles=1 pts={pts} base={base} loss=0.500 cap={cap} str=100 pris=2 "
            f"tier={tier} vr=1.00 pe=1.00")
    if drop:
        line = " ".join(t for t in line.split(" ") if not t.startswith(drop + "="))
    return line


def kdays(days, k="a", **kw):
    return [kl(d, k, **kw) for d in days]


def sl(day, side, pts, base="na", alive=3, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=side cid={cid} day={day} side={side} pts={pts} base={base} alive={alive}"


def sh(day, share, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=share cid={cid} day={day} share={share}"


def gl(day, k="a", forts=1, men=5, fit=5, cid="c1", drop=None):
    line = f"{PFX}[WarLedger] v=1 t=garrison cid={cid} day={day} k={k} forts={forts} men={men} fit={fit}"
    if drop:
        line = " ".join(t for t in line.split(" ") if not t.startswith(drop + "="))
    return line


def ev_destroyed(day, k, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=event cid={cid} day={day} ev=destroyed k={k}"


def ev_pledge(day, k, side, by="ai", cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=event cid={cid} day={day} ev=pledge k={k} side={side} by={by}"


def ev_chron(day, eid, outcome, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=event cid={cid} day={day} ev=chronicle id={eid} outcome={outcome}"


def ev_tier(day, k, frm, to, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=event cid={cid} day={day} ev=tier k={k} from={frm} to={to} loss=0.700"


def parse(lines):
    return awl.parse_lines(lines)


def metrics(lines, cid="c1"):
    return awl.compute_metrics(parse(lines).campaigns[cid])


class ParserTests(unittest.TestCase):
    def test_prefix_is_ignored(self):
        p = parse(["noise line", kl(1, "gondor")])
        self.assertEqual(list(p.campaigns), ["c1"])
        self.assertEqual(p.malformed, 0)
        self.assertEqual(p.campaigns["c1"].kingdoms[(1, "gondor")]["pts"], "10")

    def test_malformed_lines_are_skipped_and_counted(self):
        bad_missing = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=3"
        bad_number = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=x share=0.5"
        bad_float = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=4 share=abc"
        p = parse([bad_missing, bad_number, bad_float, sh(5, "0.5")])
        self.assertEqual(p.malformed, 3)
        self.assertEqual(list(p.campaigns["c1"].shares), [5])

    def test_first_three_malformed_lines_are_kept_verbatim(self):
        bad = [f"{PFX}[WarLedger] v=1 t=share cid=c1 day={d}" for d in range(5)]
        p = parse(bad)
        self.assertEqual(p.malformed, 5)
        self.assertEqual(p.malformed_samples, bad[:3])

    def assert_malformed(self, line):
        p = parse([line])
        self.assertEqual((p.ledger_lines, p.malformed), (1, 1), line)
        self.assertEqual(p.campaigns, {}, line)

    def test_garrison_line_missing_a_key_is_malformed(self):
        for key in ("k", "forts", "men", "fit"):
            self.assert_malformed(gl(3, drop=key))

    def test_garrison_line_with_a_non_integer_count_is_malformed(self):
        for key in ("forts", "men", "fit"):
            self.assert_malformed(gl(3, **{key: "x"}))

    def test_non_finite_shares_are_malformed(self):
        for text in ("nan", "inf", "-inf"):
            self.assert_malformed(sh(6, text))

    def test_non_integer_points_are_malformed(self):
        self.assert_malformed(kl(1, "a", pts="x"))

    def test_non_integer_tier_is_malformed(self):
        self.assert_malformed(kl(1, "a", tier="x"))

    def test_kingdom_line_missing_cap_is_malformed(self):
        self.assert_malformed(kl(1, "a", drop="cap"))

    def test_tier_event_without_to_is_malformed(self):
        self.assert_malformed(ev_tier(3, "a", 0, 1).replace(" to=1", ""))

    def test_token_without_equals_is_malformed(self):
        self.assert_malformed(f"{PFX}[WarLedger] v=1 t=share cid=c1 day=3 share")

    def test_unknown_record_type_is_malformed(self):
        self.assert_malformed(f"{PFX}[WarLedger] v=1 t=bogus cid=c1 day=3")

    def test_unknown_event_kind_is_malformed(self):
        self.assert_malformed(f"{PFX}[WarLedger] v=1 t=event cid=c1 day=3 ev=bogus")

    def test_pledge_event_without_its_keys_is_malformed(self):
        self.assert_malformed(ev_pledge(3, "cardolan", "free").replace(" by=ai", ""))
        self.assert_malformed(ev_pledge(3, "cardolan", "free").replace(" side=free", ""))
        self.assert_malformed(ev_pledge(3, "cardolan", "free").replace(" k=cardolan", ""))

    def test_pledge_event_to_a_side_nobody_joins_is_malformed(self):
        self.assert_malformed(ev_pledge(3, "cardolan", "neutral"))
        self.assert_malformed(ev_pledge(3, "cardolan", "good"))

    def test_side_line_with_a_bad_base_is_malformed(self):
        self.assert_malformed(sl(1, "free", 5, base="4x"))

    def test_unknown_version_raises(self):
        with self.assertRaises(awl.UnknownVersion) as ctx:
            parse([kl(1, "gondor", v="2")])
        self.assertIn("2", str(ctx.exception))

    def test_reload_keeps_last_line(self):
        p = parse([kl(5, "gondor", pts=10), sh(5, "0.9"), sl(5, "free", 1), ev_destroyed(5, "x"), gl(5, men=10),
                   kl(5, "gondor", pts=99), sh(5, "0.5"), sl(5, "free", 2), ev_destroyed(5, "x"), gl(5, men=99)])
        c = p.campaigns["c1"]
        self.assertEqual(c.kingdoms[(5, "gondor")]["pts"], "99")
        self.assertEqual(c.garrisons[(5, "a")]["men"], "99")
        self.assertEqual(c.shares[5], 0.5)
        self.assertEqual(c.sides[(5, "free")]["pts"], "2")
        self.assertEqual(len(c.events), 1)

    def test_two_cids_reported_separately(self):
        lines = [sh(1, "0.5", cid="a"), sh(2, "0.5", cid="a"), sh(1, "0.9", cid="b")]
        p = parse(lines)
        self.assertEqual(sorted(p.campaigns), ["a", "b"])
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "x.log")
            with open(path, "w", encoding="utf-8") as f:
                f.write("\n".join(lines))
            out = io.StringIO()
            with redirect_stdout(out):
                code = awl.main([path])
            self.assertEqual(code, 0)
            self.assertIn("cid a", out.getvalue())
            self.assertIn("cid b", out.getvalue())
            out = io.StringIO()
            with redirect_stdout(out):
                awl.main([path, "--cid", "b"])
            self.assertNotIn("cid a", out.getvalue())


class FixtureTests(unittest.TestCase):
    """The shared contract with the C# formatter: tools/tests/fixtures/war_ledger_v1.txt."""

    def fixture_lines(self):
        with open(FIXTURE, encoding="utf-8") as f:
            return [ln for ln in f.read().splitlines() if ln]

    def test_fixture_lines_parse_to_their_values(self):
        lines = self.fixture_lines()
        logged = [f"{PFX}{ln}\r\n" for ln in lines]
        p = parse(logged)
        self.assertEqual((p.ledger_lines, p.malformed), (len(lines), 0))
        c = p.campaigns["c1"]

        full = c.kingdoms[(12, "empire_w")]
        self.assertEqual((full["pts"], full["cap"], full["tier"], full["base"]), ("7", "1", "1", "10"))
        bare = c.kingdoms[(0, "rebels")]
        self.assertEqual((bare["base"], bare["loss"], bare["cap"]), ("na", "na", "na"))

        evil = c.sides[(12, "evil")]
        self.assertEqual((evil["pts"], evil["base"]), ("31", "40"))
        self.assertEqual(c.sides[(5, "neutral")]["base"], "na")

        self.assertEqual(c.shares, {12: 0.524, 13: 0.0, 14: None})

        by_kind = {}
        for _, f in c.events:
            by_kind.setdefault(f["ev"], []).append(f)
        self.assertEqual(len(by_kind["tier"]), 2)
        self.assertEqual([f["k"] for f in by_kind["destroyed"]], ["vlandia"])
        self.assertEqual((by_kind["chronicle"][0]["id"], by_kind["chronicle"][0]["outcome"]), ("hornburg", "Held"))
        self.assertEqual([(f["k"], f["side"], f["by"]) for f in by_kind["pledge"]], [("cardolan", "free", "ai")])
        gar = c.garrisons[(12, "bluecraig")]
        self.assertEqual((gar["forts"], gar["men"], gar["fit"]), ("3", "450", "400"))
        clamped = [f for f in by_kind["tier"] if f["k"] == "k"][0]
        self.assertEqual((clamped["from"], clamped["to"], clamped["loss"]), ("0", "2", "0.000"))

    def test_net_change_uses_points_when_the_base_is_na(self):
        m = awl.compute_metrics(parse(self.fixture_lines()).campaigns["c1"])
        self.assertEqual(m["net_change"]["evil"], 31 - 40)
        self.assertEqual(m["net_change"]["neutral"], 0)


class MetricTests(unittest.TestCase):
    def test_days_covered(self):
        m = metrics([sh(3, "0.5"), sh(4, "0.5"), sh(9, "0.5")])
        self.assertEqual((m["first_day"], m["last_day"], m["day_count"]), (3, 9, 3))

    def test_share_metrics_with_na(self):
        m = metrics([sh(0, "0.5"), sh(1, "0.75"), sh(2, "na"), sh(3, "0.3"), sh(4, "0.55")])
        self.assertEqual(m["share_days"], 4)
        self.assertEqual(m["na_days"], 1)
        self.assertAlmostEqual(m["mean_dev"], (0.0 + 0.25 + 0.2 + 0.05) / 4)
        self.assertAlmostEqual(m["max_dev"], 0.25)
        self.assertEqual(m["max_dev_day"], 1)
        self.assertAlmostEqual(m["in_band_fraction"], 2 / 4)

    def test_band_edges_are_inclusive(self):
        m = metrics([sh(1, "0.400"), sh(2, "0.600"), sh(3, "0.900")])
        self.assertAlmostEqual(m["in_band_fraction"], 2 / 3)
        m = metrics([sh(1, "0.399"), sh(2, "0.601")])
        self.assertEqual(m["in_band_fraction"], 0.0)

    def test_lead_change_needs_the_dead_band(self):
        wobble = [sh(i, s) for i, s in enumerate(["0.55", "0.49", "0.51", "0.47", "0.5", "0.53"])]
        # 0.55 (+) -> 0.49 in band -> 0.51 in band -> 0.47 (-): one change; then 0.53 (+): second
        self.assertEqual(metrics(wobble)["lead_changes"], 2)
        inside = [sh(i, s) for i, s in enumerate(["0.51", "0.49", "0.52", "0.48", "0.5"])]
        self.assertEqual(metrics(inside)["lead_changes"], 0)
        same_side = [sh(i, s) for i, s in enumerate(["0.6", "0.5", "0.7"])]
        self.assertEqual(metrics(same_side)["lead_changes"], 0)

    def test_first_capital_loss(self):
        lines = [kl(1, "gondor", cap="1"), kl(2, "gondor", cap="na"), kl(3, "gondor", cap="0"),
                 kl(4, "gondor", cap="0"),
                 kl(1, "mordor", side="evil", cap="1"), kl(2, "mordor", side="evil", cap="0"),
                 kl(1, "rohan", cap="na"), kl(2, "rohan", cap="0")]
        m = metrics(lines)
        self.assertEqual(m["capital_loss"], {"gondor": 3, "mordor": 2})
        self.assertEqual(m["capital_loss_side"], {"free": 3, "evil": 2})
        self.assertEqual(m["earliest_capital_loss"], 2)

    def test_a_recaptured_capital_keeps_the_first_loss_day(self):
        m = metrics([kl(1, "a", cap="1"), kl(2, "a", cap="0"), kl(3, "a", cap="1"), kl(4, "a", cap="0")])
        self.assertEqual(m["capital_loss"], {"a": 2})
        self.assertEqual(m["earliest_capital_loss"], 2)

    def test_earliest_loss_per_side_is_the_minimum_whatever_the_order(self):
        lines = []
        for k, lost in (("a", 50), ("b", 20), ("c", 70)):
            lines += [kl(1, k, cap="1"), kl(lost, k, cap="0")]
        self.assertEqual(metrics(lines)["capital_loss_side"], {"free": 20})

    def test_destroyed_events(self):
        m = metrics([ev_destroyed(40, "rohan"), ev_destroyed(70, "mordor")])
        self.assertEqual(m["destroyed"], [(40, "rohan"), (70, "mordor")])

    # War Pledge (#1113): a Neutral realm joined a side. One line per join, listed by day.
    def test_pledge_events(self):
        m = metrics([ev_pledge(90, "rhudaur", "evil"), ev_pledge(60, "cardolan", "free", by="console")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "console"), (90, "rhudaur", "evil", "ai")])

    def test_a_repeated_pledge_line_counts_once(self):
        m = metrics([ev_pledge(60, "cardolan", "free"), ev_pledge(60, "cardolan", "free")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "ai")])

    def test_a_load_before_a_pledge_drops_it(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=50"
        m = metrics([ev_pledge(40, "cardolan", "free"), ev_pledge(60, "rhudaur", "evil"), load])
        self.assertEqual(m["pledges"], [(40, "cardolan", "free", "ai")])

    def test_report_lists_the_pledges(self):
        out = awl.format_report("c1", metrics([ev_pledge(60, "cardolan", "free"), ev_pledge(90, "rhudaur", "evil", by="console")]))
        self.assertIn("Realms pledged\n  day 60: cardolan to free (ai)\n  day 90: rhudaur to evil (console)\n", out)

    def test_report_says_none_without_a_pledge(self):
        self.assertIn("Realms pledged\n  none\n", awl.format_report("c1", metrics([kl(1, "a")])))

    # A reload of the pledge day keeps that day's lines from both runs. One realm pledges once, so the
    # last line read for a kingdom is the pledge that stood, as for a chronicle resolution.
    def test_a_realm_pledged_again_after_a_same_day_reload_counts_once_and_the_last_line_stands(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load,
                     ev_pledge(60, "cardolan", "evil", by="console")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "evil", "console")])
        self.assertEqual(dict(awl.flat_metrics(m))["realms_pledged"], 1)

    def test_a_replayed_pledge_line_is_the_one_that_stands(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        free = ev_pledge(60, "cardolan", "free", by="console")
        evil = ev_pledge(60, "cardolan", "evil", by="console")
        m = metrics([free, load, evil, load, free])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "console")])

    # A load of a save made on the pledge day, before the pledge, keeps the pledge line: that day is kept
    # from both runs. A pledge has no end, so a kingdom line read after it that carries another side is
    # from a run in which the load took the pledge back.
    def test_a_pledge_a_same_day_load_took_back_is_dropped_by_a_later_kingdom_line_of_another_side(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load, kl(61, "cardolan", side="neutral")])
        self.assertEqual(m["pledges"], [])
        self.assertEqual(dict(awl.flat_metrics(m))["realms_pledged"], 0)

    def test_a_later_kingdom_line_of_the_pledged_side_keeps_the_pledge(self):
        m = metrics([kl(60, "cardolan", side="neutral"), ev_pledge(60, "cardolan", "free"),
                     kl(61, "cardolan", side="free")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "ai")])

    def test_a_kingdom_line_is_judged_against_the_last_pledge_line_read(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load,
                     ev_pledge(60, "cardolan", "evil", by="console"), kl(61, "cardolan", side="evil")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "evil", "console")])

    def test_another_realms_kingdom_line_does_not_drop_a_pledge(self):
        m = metrics([ev_pledge(60, "cardolan", "free"), kl(61, "rhudaur", side="neutral")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "ai")])

    # A kingdom line of a day before the pledge says nothing about it, whatever order the lines are read in.
    def test_a_kingdom_line_of_an_earlier_day_does_not_drop_a_pledge(self):
        m = metrics([ev_pledge(60, "cardolan", "free"), kl(59, "cardolan", side="neutral")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "ai")])

    # A save made before that day's ledger tick writes the day's kingdom lines again after the load.
    def test_a_kingdom_line_of_the_pledge_day_read_after_a_load_drops_the_pledge(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load, kl(60, "cardolan", side="neutral")])
        self.assertEqual(m["pledges"], [])

    def test_a_pledge_taken_back_brings_no_older_pledge_line_of_its_realm_back_and_leaves_other_realms(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(40, "arthedain", "free"), ev_pledge(60, "cardolan", "free", by="console"), load,
                     ev_pledge(60, "cardolan", "evil", by="console"), load, kl(61, "cardolan", side="neutral")])
        self.assertEqual(m["pledges"], [(40, "arthedain", "free", "ai")])

    # The pledge line stays stored, so a later load of a save that holds the pledge lists it again. The load
    # writes no second pledge line: only the kingdom lines after it say which run the log is in.
    def test_a_later_load_of_a_save_that_holds_the_pledge_lists_it_again(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        lines = [ev_pledge(60, "cardolan", "free", by="console"), load, kl(61, "cardolan", side="neutral")]
        self.assertEqual(metrics(lines)["pledges"], [])
        lines += [load]
        self.assertEqual(metrics(lines)["pledges"], [(60, "cardolan", "free", "console")],
                         "the load dropped the day-61 line, so nothing contradicts the pledge")
        lines += [kl(61, "cardolan", side="free")]
        self.assertEqual(metrics(lines)["pledges"], [(60, "cardolan", "free", "console")])

    def test_a_load_of_a_later_day_from_the_run_that_holds_the_pledge_lists_it_again(self):
        lines = [ev_pledge(60, "cardolan", "free", by="console"), f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60",
                 kl(61, "cardolan", side="neutral"), f"{PFX}[WarLedger] v=1 t=load cid=c1 day=62",
                 kl(63, "cardolan", side="free")]
        self.assertEqual(metrics(lines)["pledges"], [(60, "cardolan", "free", "console")])

    # A load keeps its own day from both runs, for this record as for every other one.
    def test_a_load_keeps_the_side_a_kingdom_line_of_its_own_day_carried(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load, kl(60, "cardolan", side="neutral"), load])
        self.assertEqual(m["pledges"], [])

    def test_a_realm_that_pledges_again_after_a_load_took_its_pledge_back_is_listed(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load, kl(61, "cardolan", side="neutral"),
                     ev_pledge(62, "cardolan", "evil")])
        self.assertEqual(m["pledges"], [(62, "cardolan", "evil", "ai")])

    # Until a kingdom line of that realm is read after the load, the log cannot say that the pledge is gone.
    def test_a_pledge_a_load_took_back_stays_listed_while_no_later_kingdom_line_of_its_realm_is_read(self):
        load = f"{PFX}[WarLedger] v=1 t=load cid=c1 day=60"
        m = metrics([ev_pledge(60, "cardolan", "free", by="console"), load, kl(61, "rhudaur", side="neutral")])
        self.assertEqual(m["pledges"], [(60, "cardolan", "free", "console")])

    # A kingdom's side changes on the day it pledges, so the first capital loss of a side is read on every
    # loss, not only on a kingdom's first one.
    def test_capital_loss_per_side_counts_a_loss_after_the_kingdom_changed_side(self):
        lines = [kl(10, "cardolan", side="neutral", cap="1"), kl(20, "cardolan", side="neutral", cap="0"),
                 kl(30, "cardolan", side="neutral", cap="1"), ev_pledge(60, "cardolan", "free"),
                 kl(61, "cardolan", side="free", cap="1"), kl(80, "cardolan", side="free", cap="0")]
        m = metrics(lines)
        self.assertEqual(m["capital_loss"], {"cardolan": 20})
        self.assertEqual(m["capital_loss_side"], {"neutral": 20, "free": 80})

    # Net change per side is the side's total, so a realm that joins reads as a gain for its new side and a
    # loss for neutral with no fief changing hands. The report and the comparison say so.
    PLEDGE_NOTE = "note: a realm that pledged counts for its new side from the day it joined"

    def test_report_notes_that_net_change_includes_pledged_realms(self):
        lines = [sl(1, "free", 20, base=20), sl(1, "neutral", 10, base=10),
                 ev_pledge(60, "cardolan", "free"), sl(61, "free", 30, base=30), sl(61, "neutral", 0)]
        out = awl.format_report("c1", metrics(lines))
        self.assertIn("  free: +10\n", out)
        self.assertIn(self.PLEDGE_NOTE, out)

    def test_report_has_no_pledge_note_without_a_pledge(self):
        out = awl.format_report("c1", metrics([sl(1, "free", 20, base=20), sl(61, "free", 30, base=30)]))
        self.assertNotIn(self.PLEDGE_NOTE, out)

    def test_compare_notes_pledges_only_when_a_side_has_one(self):
        quiet = metrics([sl(1, "free", 20, base=20)])
        joined = metrics([sl(1, "free", 20, base=20), ev_pledge(60, "cardolan", "free")])
        self.assertIn(self.PLEDGE_NOTE, awl.format_compare("off", "on", quiet, joined))
        self.assertNotIn(self.PLEDGE_NOTE, awl.format_compare("off", "off", quiet, quiet))

    def test_flat_metrics_count_the_pledges(self):
        rows = dict(awl.flat_metrics(metrics([ev_pledge(60, "cardolan", "free"), ev_pledge(90, "rhudaur", "evil")])))
        self.assertEqual(rows["realms_pledged"], 2)

    def test_flat_metrics_carry_the_sieges_and_the_garrison_men(self):
        lines = [sg_start(1, "a"), sg_end(41, "a", days="40.0"), sg_start(2, "b", kind="castle"),
                 sg_end(27, "b", days="25.0", kind="castle"), sg_start(3, "c"), sg_end(5, "c", days="2.0", out="lifted"),
                 gl(1, "dale", 2, 300, 300), gl(9, "dale", 2, 350, 340), gl(9, "gondor", 3, 900, 900)]
        rows = dict(awl.flat_metrics(metrics(lines)))
        self.assertEqual([rows[k] for k in ("sieges_started", "sieges_taken", "sieges_lifted", "sieges_open_most")], [3, 2, 1, 3])
        self.assertEqual((rows["starved_out_town_days"], rows["starved_out_castle_days"]), (40.0, 25.0))
        self.assertEqual(rows["garrison_men_last"], 1250)

    def test_a_realm_that_fell_before_the_last_day_has_no_men_on_it(self):
        lines = [gl(1, "dale", 2, 300, 300), gl(40, "dale", 1, 250, 250), gl(1, "gondor", 3, 900, 900), gl(90, "gondor", 3, 1000, 990)]
        self.assertEqual(dict(awl.flat_metrics(metrics(lines)))["garrison_men_last"], 1000)

    def test_flat_metrics_of_a_log_without_sieges_or_garrisons(self):
        rows = dict(awl.flat_metrics(metrics([sh(1, "0.5")])))
        self.assertEqual(rows["sieges_started"], 0)
        self.assertEqual([rows[k] for k in ("starved_out_town_days", "starved_out_castle_days", "sieges_open_most", "garrison_men_last")],
                         [None] * 4)

    def test_flat_metrics_carry_early_storm_causes_and_castle_growth(self):
        without = dict(awl.flat_metrics(metrics([sh(1, "0.5")])))
        self.assertEqual(
            [without[k] for k in ("early_fed_castle", "early_unknown", "castle_growth_over_limit")],
            [None, None, None],
        )
        lines = [
            sg_start(1, "c1", kind="castle", camp="1000"),
            sg_storm(4, "c1", days="3.0", kind="castle", camp="2000", dstr="1000", food="400"),
            sg_start(2, "c2", kind="castle", camp="1000"),
            sg_storm(5, "c2", days="3.0", kind="castle", camp="1200", dstr="1000", food="na"),
            sg_start(3, "t1", kind="town", camp="1000"),
            sg_storm(6, "t1", days="3.0", kind="town", camp="3000", dstr="1000", food="500"),
        ]
        m = metrics(lines)
        rows = dict(awl.flat_metrics(m))
        self.assertEqual(rows["early_fed_castle"], 1)
        self.assertEqual(rows["early_unknown"], 1)
        self.assertEqual(rows["castle_growth_over_limit"], 1)
        cmp_out = awl.format_compare("off", "on", metrics([sh(1, "0.5")]), m)
        for key in ("early_fed_castle", "early_unknown", "castle_growth_over_limit"):
            self.assertIn(key, cmp_out)

    def test_churn_buckets(self):
        lines = [kl(0, "a", pts=10), kl(5, "a", pts=14), kl(10, "a", pts=11), kl(19, "a", pts=11),
                 kl(0, "b", pts=3), kl(12, "b", pts=8)]
        m = metrics(lines)
        # a: day5 +4 (bucket 0), day10 -3 (bucket 1), day19 0; b: day12 +5 (bucket 1)
        self.assertEqual(m["churn"], {0: 4, 1: 8})

    def test_tier_days_and_changes(self):
        lines = [kl(1, "a", tier=0), kl(2, "a", tier=1), kl(3, "a", tier=2), kl(4, "a", tier=2),
                 kl(5, "a", tier=1), kl(6, "a", tier=0)]
        t = metrics(lines)["tiers"]["a"]
        self.assertEqual((t["tier1_days"], t["tier2_days"], t["changes"]), (2, 2, 4))

    def test_net_change_per_side(self):
        lines = [sl(1, "free", 100, base="90"), sl(9, "free", 80, base="90"),
                 sl(1, "evil", 50), sl(9, "evil", 70)]
        net = metrics(lines)["net_change"]
        self.assertEqual(net["free"], -10)
        self.assertEqual(net["evil"], 20)

    def test_chronicle_table(self):
        m = metrics([ev_chron(30, "ev_b", "Fell"), ev_chron(10, "ev_a", "Held")])
        self.assertEqual(m["chronicle"], [(10, "ev_a", "Held"), (30, "ev_b", "Fell")])

    def test_chronicle_resolutions_counted_per_outcome(self):
        m = metrics([ev_chron(20, "fellowship", "Occurred"), ev_chron(49, "hornburg", "Held"),
                     ev_chron(55, "lorien", "Lapsed"), ev_chron(60, "osgiliath", "Fell"),
                     ev_chron(61, "dale", "Lapsed"), ev_chron(70, "ents", "Skipped")])
        self.assertEqual(m["chronicle_counts"],
                         {"Occurred": 1, "Held": 1, "Fell": 1, "Lapsed": 2, "Skipped": 1})

    def test_chronicle_count_keeps_the_last_resolution_per_event(self):
        # A reload from before a resolution replays the event: the later line is the outcome that stood.
        m = metrics([ev_chron(49, "hornburg", "Fell"), ev_chron(69, "hornburg", "Held")])
        self.assertEqual(m["chronicle_counts"], {"Held": 1})

    def test_chronicle_count_keeps_a_repeat_read_after_another_outcome(self):
        # Held, Lapsed and Fell-at-close resolve on the saved close day, so a reload that ends the same way
        # writes a byte-identical line: it must still count as the last one read.
        m = metrics([ev_chron(69, "hornburg", "Held"), ev_chron(60, "hornburg", "Fell"), ev_chron(69, "hornburg", "Held")])
        self.assertEqual(m["chronicle_counts"], {"Held": 1})

    def test_chronicle_count_follows_read_order_not_day(self):
        m = metrics([ev_chron(69, "hornburg", "Held"), ev_chron(60, "hornburg", "Fell")])
        self.assertEqual(m["chronicle_counts"], {"Fell": 1})

    def test_chronicle_table_has_one_row_per_event_the_last_read(self):
        m = metrics([ev_chron(69, "hornburg", "Held"), ev_chron(60, "hornburg", "Fell")])
        self.assertEqual(m["chronicle"], [(60, "hornburg", "Fell")])

    def test_chronicle_counts_in_the_summary(self):
        m = metrics([ev_chron(49, "hornburg", "Held"), ev_chron(55, "lorien", "Lapsed"), ev_chron(56, "dale", "Lapsed")])
        report = awl.format_report("c1", m)
        self.assertIn("resolutions by outcome: Held 1, Lapsed 2", report)

    def test_no_chronicle_lines_counts_nothing(self):
        m = metrics([sh(1, "0.5")])
        self.assertEqual(m["chronicle_counts"], {})
        self.assertNotIn("resolutions by outcome", awl.format_report("c1", m))


class TargetTests(unittest.TestCase):
    def test_target_checks_pass(self):
        shares = [sh(i, "0.5") for i in range(10)]
        m = metrics(shares + kdays(range(1, 131)) + [kl(131, "a", cap="0")])
        self.assertTrue(m["target_share_pass"])
        self.assertEqual(m["target_capital"], "PASS")

    def test_target_checks_fail(self):
        shares = [sh(i, "0.5") for i in range(7)] + [sh(i, "0.9") for i in range(7, 10)]
        m = metrics(shares + [kl(10, "a", cap="1"), kl(11, "a", cap="0")])
        self.assertFalse(m["target_share_pass"])
        self.assertEqual(m["target_capital"], "FAIL")
        self.assertIn("FAIL", awl.format_report("c1", m))

    def test_exactly_eighty_percent_in_band_passes(self):
        shares = [sh(i, "0.5") for i in range(8)] + [sh(i, "0.9") for i in range(8, 10)]
        m = metrics(shares)
        self.assertAlmostEqual(m["in_band_fraction"], 0.8)
        self.assertTrue(m["target_share_pass"])
        shares = [sh(i, "0.5") for i in range(7)] + [sh(i, "0.9") for i in range(7, 10)]
        self.assertFalse(metrics(shares)["target_share_pass"])

    def test_capital_target_without_a_capital_state_is_no_data(self):
        self.assertEqual(metrics([sh(1, "0.5")])["target_capital"], "NO DATA")
        self.assertEqual(metrics(kdays(range(1, 130), cap="na"))["target_capital"], "NO DATA")

    def test_capital_target_on_a_log_starting_mid_campaign_is_unknown(self):
        m = metrics([kl(150, "gondor", cap="0"), kl(151, "gondor", cap="0")])
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("first missing day 1", m["target_capital_reason"])

    def test_capital_target_on_a_run_ending_before_day_120_is_unknown(self):
        self.assertEqual(metrics(kdays(range(1, 61)))["target_capital"], "UNKNOWN")
        self.assertEqual(metrics([kl(1, "a", cap="1")])["target_capital"], "UNKNOWN")

    def test_capital_target_with_a_gap_before_day_120_is_unknown(self):
        m = metrics(kdays(range(1, 111)) + kdays(range(130, 141), cap="0"))
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("first missing day 111", m["target_capital_reason"])

    def test_no_capital_loss_through_day_119_passes(self):
        m = metrics(kdays(range(1, 120)))
        self.assertEqual(m["target_capital"], "PASS")
        self.assertIn("PASS", awl.format_report("c1", m))
        self.assertEqual(metrics(kdays(range(1, 119)))["target_capital"], "UNKNOWN")

    def test_capital_lost_on_day_120_passes_and_on_day_119_fails(self):
        self.assertEqual(metrics(kdays(range(1, 120)) + [kl(120, "a", cap="0")])["target_capital"], "PASS")
        self.assertEqual(metrics(kdays(range(1, 119)) + [kl(119, "a", cap="0")])["target_capital"], "FAIL")

    def test_observed_loss_before_day_120_fails_without_full_coverage(self):
        m = metrics([kl(50, "a", cap="1"), kl(51, "a", cap="0")])
        self.assertEqual(m["target_capital"], "FAIL")
        self.assertIn("day 51", m["target_capital_reason"])

    def test_a_capital_unheld_in_the_first_observation_fails_as_lost_by_that_day(self):
        m = metrics(kdays([50], k="w", cap="0"))
        self.assertEqual(m["target_capital"], "FAIL")
        self.assertIn("lost by day 50", m["target_capital_reason"])
        m = metrics(kdays(range(1, 120), k="w", cap="0"))
        self.assertEqual(m["target_capital"], "FAIL")
        self.assertIn("lost by day 1", m["target_capital_reason"])

    def test_an_observed_transition_reports_the_exact_day_not_lost_by(self):
        m = metrics([kl(50, "a", cap="1"), kl(51, "a", cap="0")])
        self.assertNotIn("lost by", m["target_capital_reason"])

    def test_an_unheld_capital_on_day_120_or_later_is_not_a_failure_by_itself(self):
        self.assertNotEqual(metrics(kdays([120, 121], cap="0"))["target_capital"], "FAIL")

    def test_one_kingdoms_complete_rows_do_not_hide_anothers_gap(self):
        m = metrics(kdays(range(1, 120), k="empire_s", side="evil")
                    + [kl(1, "empire_w", cap="1"), kl(120, "empire_w", cap="0")])
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("empire_w", m["target_capital_reason"])
        self.assertIn("first missing day 2", m["target_capital_reason"])

    def test_two_kingdoms_with_complete_rows_pass(self):
        m = metrics(kdays(range(1, 120), k="a") + kdays(range(1, 120), k="b", side="evil"))
        self.assertEqual(m["target_capital"], "PASS")

    def test_a_kingdom_with_only_na_capital_rows_blocks_pass(self):
        m = metrics(kdays(range(1, 120), k="a") + kdays(range(1, 120), k="b", cap="na"))
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("b", m["target_capital_reason"])

    def test_na_days_inside_one_kingdoms_series_are_a_hole(self):
        m = metrics(kdays(range(1, 120), k="a") + kdays(range(1, 120), k="b")
                    + [kl(60, "b", cap="na")])
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("first missing day 60", m["target_capital_reason"])

    def test_a_kingdom_first_seen_after_day_1_blocks_pass(self):
        m = metrics(kdays(range(1, 120), k="a") + kdays(range(50, 120), k="b"))
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("first missing day 1", m["target_capital_reason"])

    def test_a_destroyed_kingdom_needs_coverage_only_until_its_destruction(self):
        base = kdays(range(1, 120), k="a")
        gone = kdays(range(1, 60), k="b") + [ev_destroyed(60, "b")]
        self.assertEqual(metrics(base + gone)["target_capital"], "PASS")
        short = kdays(range(1, 40), k="b") + [ev_destroyed(60, "b")]
        m = metrics(base + short)
        self.assertEqual(m["target_capital"], "UNKNOWN")
        self.assertIn("first missing day 40", m["target_capital_reason"])

    def test_a_destroyed_kingdom_with_no_rows_blocks_pass(self):
        m = metrics(kdays(range(1, 120), k="a") + [ev_destroyed(60, "b")])
        self.assertEqual(m["target_capital"], "UNKNOWN")

class CliTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)

    def write(self, name, lines):
        path = os.path.join(self.tmp.name, name)
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        return path

    def run_main(self, argv):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = awl.main(argv)
        return code, out.getvalue(), err.getvalue()

    def test_unknown_version_exits_2(self):
        path = self.write("a.log", [kl(1, "a", v="7")])
        code, _, err = self.run_main([path])
        self.assertEqual(code, 2)
        self.assertIn("7", err)

    def test_empty_input_exits_1(self):
        path = self.write("a.log", ["nothing here", "still nothing"])
        code, out, err = self.run_main([path])
        self.assertEqual(code, 1)
        self.assertIn("No [WarLedger]", out + err)

    def test_all_malformed_log_says_so(self):
        bad = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=3"
        path = self.write("a.log", [bad, bad])
        code, out, _ = self.run_main([path])
        self.assertEqual(code, 1)
        self.assertIn("2 [WarLedger] lines, all malformed", out)
        code, out, err = self.run_main(["--compare", path, path])
        self.assertEqual(code, 1)
        self.assertIn("2 [WarLedger] lines, all malformed", out + err)

    def test_compare_on_a_file_with_no_ledger_lines_exits_1(self):
        path = self.write("a.log", ["nothing here"])
        good = self.write("b.log", [sh(1, "0.5")])
        code, out, err = self.run_main(["--compare", path, good])
        self.assertEqual(code, 1)
        self.assertIn("No [WarLedger] lines found in", out + err)

    def test_summary_is_ascii_and_reports_malformed(self):
        path = self.write("a.log", [sh(1, "0.5"), f"{PFX}[WarLedger] v=1 t=share cid=c1"])
        code, out, _ = self.run_main([path])
        self.assertEqual(code, 0)
        out.encode("ascii")
        self.assertIn("malformed lines skipped: 1", out)

    def test_malformed_lines_warn_before_any_verdict(self):
        bad = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=3"
        path = self.write("a.log", [sh(1, "0.5"), bad])
        code, out, _ = self.run_main([path])
        self.assertEqual(code, 0)
        warning = out.index("WARNING: 1 of 2 [WarLedger] lines malformed and skipped; first: ")
        self.assertIn(bad, out)
        self.assertLess(warning, out.index("Target check"))

    def test_drifted_kingdom_key_warns_and_is_not_pass(self):
        drifted = [kl(d, "gondor").replace(" castles=", " fortresses=") for d in range(1, 130)]
        path = self.write("a.log", [sh(1, "0.5")] + drifted)
        code, out, _ = self.run_main([path])
        self.assertEqual(code, 0)
        self.assertIn("WARNING: 129 of 130", out)
        self.assertIn("NO DATA", out)
        self.assertNotIn("(b) earliest capital loss on day >= 120: PASS", out)

    def test_compare_reports_each_sides_malformed_lines(self):
        bad = f"{PFX}[WarLedger] v=1 t=share cid=c1 day=3"
        a = self.write("a.log", [sh(1, "0.5"), bad])
        b = self.write("b.log", [sh(1, "0.5"), bad, bad])
        code, out, _ = self.run_main(["--compare", a, b])
        self.assertEqual(code, 0)
        self.assertIn("WARNING: A: 1 of 2", out)
        self.assertIn("WARNING: B: 2 of 3", out)
        self.assertIn("target A: share PASS, capital NO DATA", out)

    def test_csv_output(self):
        # Real emission order: a day's side lines, then its share line, which closes the day.
        path = self.write("a.log", [sl(1, "free", 7), sl(1, "evil", 5), sl(1, "neutral", 2),
                                    sh(1, "0.4"), sh(2, "na")])
        csv_path = os.path.join(self.tmp.name, "out.csv")
        code, _, _ = self.run_main([path, "--csv", csv_path])
        self.assertEqual(code, 0)
        with open(csv_path, newline="") as f:
            rows = list(csv.reader(f))
        self.assertEqual(rows[0], ["cid", "day", "share", "free_pts", "evil_pts", "neutral_pts"])
        self.assertEqual(rows[1], ["c1", "1", "0.4", "7", "5", "2"])
        self.assertEqual(rows[2][:3], ["c1", "2", "na"])

    def test_unwritable_csv_is_an_error_not_a_traceback(self):
        path = self.write("a.log", [sh(1, "0.4")])
        missing = os.path.join(self.tmp.name, "no_such_dir", "out.csv")
        code, _, err = self.run_main([path, "--csv", missing])
        self.assertEqual(code, 1)
        self.assertIn("cannot write", err)

    def test_unknown_cid_exits_1(self):
        path = self.write("a.log", [sh(1, "0.5")])
        code, _, err = self.run_main([path, "--cid", "zz"])
        self.assertEqual(code, 1)
        self.assertIn("cid zz not found", err)

    def test_no_default_log_exits_1(self):
        saved = awl.DEFAULT_LOG_GLOB
        awl.DEFAULT_LOG_GLOB = os.path.join(self.tmp.name, "nothing_*.log")
        self.addCleanup(setattr, awl, "DEFAULT_LOG_GLOB", saved)
        code, out, _ = self.run_main([])
        self.assertEqual(code, 1)
        self.assertIn("no log files match", out)

    def test_compare_shows_difference(self):
        a = self.write("a.log", [sh(i, "0.5") for i in range(4)])
        b = self.write("b.log", [sh(i, "0.5") for i in range(2)] + [sh(i, "0.9") for i in range(2, 4)])
        code, out, _ = self.run_main(["--compare", a, b])
        self.assertEqual(code, 0)
        self.assertIn("max_dev", out)
        line = [ln for ln in out.splitlines() if ln.startswith("max_dev")][0]
        self.assertIn("+0.4", line)

    def test_compare_picks_cid_with_most_days(self):
        a = self.write("a.log", [sh(1, "0.5", cid="x"), sh(1, "0.5", cid="y"), sh(2, "0.5", cid="y")])
        b = self.write("b.log", [sh(1, "0.5", cid="x")])
        code, out, _ = self.run_main(["--compare", a, b])
        self.assertEqual(code, 0)
        self.assertIn("using cid y", out)

    def test_compare_path_cid_suffix(self):
        a = self.write("a.log", [sh(1, "0.5", cid="x"), sh(1, "0.5", cid="y"), sh(2, "0.5", cid="y")])
        code, out, _ = self.run_main(["--compare", a + ":x", a + ":y"])
        self.assertEqual(code, 0)
        self.assertIn("day_count", out)
        self.assertIn(f"A: {a} (cid x)", out)
        self.assertIn(f"B: {a} (cid y)", out)

    def test_compare_labels_name_the_days_each_side_covers(self):
        a = self.write("a.log", [sh(3, "0.5"), sh(9, "0.5")])
        _, out, _ = self.run_main(["--compare", a, a])
        self.assertIn("days 3 to 9", out)

    def test_compare_with_an_unknown_cid_names_it(self):
        a = self.write("a.log", [sh(1, "0.5", cid="x")])
        code, _, err = self.run_main(["--compare", a + ":zz", a])
        self.assertEqual(code, 1)
        self.assertIn("cid zz not found", err)

    def test_compare_golden_target_lines(self):
        good = self.write("a.log", [sh(i, "0.5") for i in range(10)] + kdays(range(1, 120)))
        bad = self.write("b.log", [sh(i, "0.9") for i in range(10)] + [kl(4, "a", cap="1"), kl(5, "a", cap="0")])
        _, out, _ = self.run_main(["--compare", good, bad])
        self.assertIn("target A: share PASS, capital PASS", out)
        self.assertIn("target B: share FAIL, capital FAIL", out)

    def test_compare_with_other_options_is_a_usage_error(self):
        a = self.write("a.log", [sh(1, "0.5")])
        csv_path = os.path.join(self.tmp.name, "cmp.csv")
        for extra in (["--csv", csv_path], ["--cid", "x"], [a]):
            with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as cm:
                awl.main(["--compare", a, a] + extra)
            self.assertEqual(cm.exception.code, 2, extra)
        self.assertFalse(os.path.exists(csv_path))

    def test_split_path_cid_keeps_drive_letter(self):
        self.assertEqual(awl.split_path_cid(r"C:\logs\a.log"), (r"C:\logs\a.log", None))
        self.assertEqual(awl.split_path_cid(r"C:\logs\a.log:run2"), (r"C:\logs\a.log", "run2"))


class ReportTests(unittest.TestCase):
    def test_report_lines_for_every_section(self):
        lines = [kl(0, "a", pts=10, tier=0, cap="1"), kl(5, "a", pts=14, tier=1, cap="1"),
                 kl(10, "a", pts=11, tier=2, cap="0"), kl(19, "a", pts=11, tier=2, cap="0"),
                 sl(1, "free", 100, base="90"), sl(9, "free", 80, base="90"),
                 sl(1, "evil", 50), sl(9, "evil", 70)]
        text = awl.format_report("c1", metrics(lines))
        out = text.splitlines()
        for expected in ("  a: day 10", "  earliest free: day 10", "  days 0-9: 4", "  days 10-19: 3",
                         "  a: 1, 2, 2", "  free: -10", "  evil: +20"):
            self.assertIn(expected, out)
        self.assertIn("a capture counts for both kingdoms", text)

    def test_report_lists_first_fewest_and_last_garrison_rows(self):
        lines = [sh(1, "0.5"), gl(1, "bc", forts=6, men=900, fit=850), gl(2, "bc", forts=5, men=300, fit=200),
                 gl(3, "bc", forts=5, men=300, fit=300), gl(4, "bc", forts=4, men=500, fit=480)]
        out = awl.format_report("c1", metrics(lines)).splitlines()
        self.assertIn("  bc: day 1: 900/850 in 6, day 2: 300/200 in 5, day 4: 500/480 in 4", out)

    def test_report_without_garrison_lines_says_none(self):
        text = awl.format_report("c1", metrics([sh(1, "0.5")]))
        self.assertIn("Garrisons (day: men/fit in forts; first, fewest men, last)\n  none\n", text)

    def test_report_names_the_capital_verdict_and_its_reason(self):
        text = awl.format_report("c1", metrics([kl(150, "a", cap="0")]))
        self.assertIn("(b) earliest capital loss on day >= 120: UNKNOWN (", text)


class OrderingTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)

    def write(self, name, lines, mtime=None):
        path = os.path.join(self.tmp.name, name)
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        if mtime is not None:
            os.utime(path, (mtime, mtime))
        return path

    def test_logs_are_ordered_oldest_first_by_their_name_stamp(self):
        older = self.write("taom_debug_2026-10-08_10-00-00.log", [sh(5, "0.9")])
        newer = self.write("taom_debug_2026-10-08_11-00-00.log", [sh(5, "0.5")])
        self.assertEqual(awl.order_logs([newer, older]), [older, newer])

    def test_newer_log_wins_whatever_the_argument_order(self):
        older = self.write("taom_debug_2026-10-08_10-00-00.log", [sh(5, "0.9")])
        newer = self.write("taom_debug_2026-10-08_11-00-00.log", [sh(5, "0.5")])
        for order in ([older, newer], [newer, older]):
            self.assertEqual(awl.read_files(order).campaigns["c1"].shares[5], 0.5)

    def test_unstamped_logs_fall_back_to_modified_time_and_a_repeat_is_dropped(self):
        old = self.write("x.log", [sh(5, "0.9")], mtime=1_000_000_000)
        new = self.write("y.log", [sh(5, "0.5")], mtime=1_100_000_000)
        self.assertEqual(awl.order_logs([new, old, new]), [old, new])


def day_block(day, share, k_pts=10, cid="c1"):
    """One daily tick as WarLedgerService writes it: kingdom lines, the three side lines, the share, then
    the garrison lines."""
    return [kl(day, "gondor", pts=k_pts, cid=cid), sl(day, "free", k_pts, cid=cid),
            sl(day, "evil", 10, cid=cid), sl(day, "neutral", 0, cid=cid), sh(day, share, cid=cid),
            gl(day, "gondor", cid=cid)]


def ev_load(day, cid="c1"):
    return f"{PFX}[WarLedger] v=1 t=load cid={cid} day={day}"


def tick(day, share, k_pts=10, chronicle=(), tiers=(), cid="c1"):
    """One daily tick in the order the game writes it. WarChronicleModule adds WarChronicleBehavior before
    WarChronicleEventsBehavior and MbEvent listeners run newest-first, so the chronicle's resolution lines
    come first, then the rally's tier lines (RunDaily logs them before WriteDaily), then the day's block."""
    lines = [ev_chron(day, eid, outcome, cid=cid) for eid, outcome in chronicle]
    lines += [ev_tier(day, k, frm, to, cid=cid) for k, frm, to in tiers]
    return lines + day_block(day, share, k_pts=k_pts, cid=cid)


class LoadMarkerTests(unittest.TestCase):
    def test_a_load_drops_the_later_garrison_lines(self):
        p = parse([gl(3), gl(4), ev_load(3)])
        self.assertEqual(list(p.campaigns["c1"].garrisons), [(3, "a")])

    """A load writes `t=load day=S`: every record of that campaign after day S belongs to the abandoned run.

    On a load the engine waits only the elapsed part of the day before the next daily tick
    (Campaign.CreateCampaignEvents, v1.5.5 Campaign.cs:1024-1030), so a save at fraction f of day S next
    ticks at S + 2f: day S again when f < 0.5, day S + 1 otherwise. Day S is kept from both runs.
    """

    def abandoned(self):
        # Days 1 to 4 played. Day 2's tick resolves dale; the game is saved on day 2 after a destruction
        # between ticks, then hornburg falls later the same elapsed day. Day 3 rallies gondor; Rohan dies on day 4.
        lines = tick(1, "0.5") + tick(2, "0.5", chronicle=[("dale", "Occurred")]) + [ev_destroyed(2, "isengard")]
        lines += [ev_chron(2, "hornburg", "Fell")]
        lines += tick(3, "0.9", tiers=[("gondor", 0, 1)]) + tick(4, "0.9", chronicle=[("erebor", "Lapsed")])
        return lines + [ev_destroyed(4, "rohan")]

    def test_a_load_in_the_first_half_of_day_s_rewrites_it_and_loses_none_of_its_events(self):
        # Saved in the first half of elapsed day 2: the reloaded run ticks day 2 again (an exact repeat of dale), then day 3.
        lines = self.abandoned() + [ev_load(2)]
        lines += tick(2, "0.5", chronicle=[("dale", "Occurred")]) + tick(3, "0.4", k_pts=7)
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual(c.shares, {1: 0.5, 2: 0.5, 3: 0.4})
        self.assertEqual(c.kingdoms[(3, "gondor")]["pts"], "7")
        self.assertEqual(m["destroyed"], [(2, "isengard")], "day 2's event stays, day 4's goes")
        self.assertEqual(m["chronicle"], [(2, "dale", "Occurred"), (2, "hornburg", "Fell")])
        self.assertEqual([f["ev"] for d, f in c.events if f["ev"] == "tier"], [], "the abandoned day-3 rally is gone")

    def test_a_load_late_in_the_day_drops_the_abandoned_days_before_the_next_block(self):
        lines = self.abandoned() + [ev_load(2)] + tick(3, "0.4", k_pts=7)
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual(c.days(), [1, 2, 3])
        self.assertNotIn((4, "gondor"), c.kingdoms)
        self.assertEqual(m["destroyed"], [(2, "isengard")])
        self.assertEqual(m["tiers"]["gondor"]["changes"], 0)
        self.assertNotIn("erebor", [eid for _, eid, _ in m["chronicle"]])

    def test_a_load_after_an_abandoned_run_that_closed_exactly_at_s_plus_1_drops_that_day(self):
        # The abandoned run's last lines are day 3's; the reloaded run writes day 3 with no events.
        lines = tick(1, "0.5") + tick(2, "0.5")
        lines += tick(3, "0.9", chronicle=[("dale", "Lapsed")], tiers=[("gondor", 0, 1)])
        lines += [ev_load(2)] + tick(3, "0.4")
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual(c.events, [])
        self.assertEqual((m["chronicle"], m["chronicle_counts"]), ([], {}))
        self.assertEqual(c.shares[3], 0.4)

    def test_the_reloaded_runs_own_next_day_lines_are_kept_in_the_order_the_game_writes_them(self):
        lines = self.abandoned() + [ev_load(2)]
        lines += tick(3, "0.4", chronicle=[("hornburg", "Held")], tiers=[("gondor", 0, 2)]) + [ev_destroyed(3, "dale")]
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual([(d, f["to"]) for d, f in c.events if f["ev"] == "tier"], [(3, "2")])
        self.assertEqual(m["destroyed"], [(2, "isengard"), (3, "dale")])
        self.assertEqual(m["chronicle"], [(2, "dale", "Occurred"), (3, "hornburg", "Held")],
                         "the line read last stands for hornburg")

    def test_without_a_load_marker_nothing_is_rewound(self):
        # Logs from builds before the marker: a reload of an older save keeps the abandoned run's days.
        lines = self.abandoned() + tick(3, "0.4", k_pts=7)
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual(c.shares, {1: 0.5, 2: 0.5, 3: 0.4, 4: 0.9})
        self.assertEqual(c.kingdoms[(3, "gondor")]["pts"], "7", "the last line of a day still wins")
        self.assertEqual(m["destroyed"], [(2, "isengard"), (4, "rohan")])

    def test_a_load_marker_counts_as_a_ledger_line_and_is_not_malformed(self):
        p = parse([ev_load(5)])
        self.assertEqual((p.ledger_lines, p.malformed), (1, 0))

    def test_a_load_marker_without_a_day_is_malformed(self):
        p = parse([f"{PFX}[WarLedger] v=1 t=load cid=c1"])
        self.assertEqual(p.malformed, 1)

    def test_reload_of_the_same_save_double_counts_nothing(self):
        # Days 1 to 3 with their events, then the day-1 save again: days 2 and 3 come back unchanged.
        def from_day_2():
            return (tick(2, "0.6", chronicle=[("dale", "Lapsed")], tiers=[("gondor", 0, 1)])
                    + tick(3, "0.7") + [ev_destroyed(3, "rohan")])
        lines = tick(1, "0.5") + from_day_2() + [ev_load(1)] + from_day_2()
        c = parse(lines).campaigns["c1"]
        m = awl.compute_metrics(c)
        self.assertEqual(len(c.events), 3)
        self.assertEqual(m["destroyed"], [(3, "rohan")])
        self.assertEqual(m["chronicle_counts"], {"Lapsed": 1})
        self.assertEqual((m["day_count"], m["share_days"]), (3, 3))

    def test_a_load_is_per_campaign(self):
        lines = tick(5, "0.5", cid="a") + tick(5, "0.5", cid="b") + [ev_load(2, cid="b")]
        p = parse(lines)
        self.assertEqual(sorted(p.campaigns["a"].shares), [5])
        self.assertEqual(sorted(p.campaigns["b"].shares), [])


def _tail(**optional):
    return "".join(f" {k}={v}" for k, v in optional.items() if v is not None)


def sg_start(day, f, kind="town", by="empire_s", of="empire_w", camp="1800", dfn="620", men="400", cap="450",
             food="1500", cid="c1", dstr=None, walls=None):
    return (f"{PFX}[WarLedger] v=1 t=siege cid={cid} day={day} ev=start f={f} kind={kind} by={by} of={of} "
            f"camp={camp} def={dfn} men={men} cap={cap} food={food}" + _tail(dstr=dstr, walls=walls))


def sg_storm(day, f, days="12.0", camp="1800", dstr="1200", men="400", food="900", walls=None, rel=None, kind="town",
             by="empire_s", of="empire_w", cid="c1"):
    return (f"{PFX}[WarLedger] v=1 t=siege cid={cid} day={day} ev=storm f={f} kind={kind} by={by} of={of} "
            f"days={days} camp={camp} dstr={dstr} men={men} food={food}" + _tail(walls=walls, rel=rel))


def ar_end(day, k="empire_s", reason="CohesionDepleted", n="4", coh="31", infl="-120", f="na", days="na", cid="c1"):
    return (f"{PFX}[WarLedger] v=1 t=army cid={cid} day={day} ev=end k={k} reason={reason} n={n} coh={coh} "
            f"infl={infl} f={f} days={days}")


def sg_battle(day, f, type_="assault", win="att", kind="town", by="empire_s", of="empire_w", cid="c1", walls=None):
    return (f"{PFX}[WarLedger] v=1 t=siege cid={cid} day={day} ev=battle f={f} kind={kind} by={by} of={of} "
            f"type={type_} win={win}" + _tail(walls=walls))


def sg_end(day, f, days="42.5", out="taken", kind="town", by="empire_s", of="empire_w", men="400", food="0",
           starved="3.0", cid="c1", walls=None):
    return (f"{PFX}[WarLedger] v=1 t=siege cid={cid} day={day} ev=end f={f} kind={kind} by={by} of={of} "
            f"days={days} out={out} men={men} food={food} starved={starved}" + _tail(walls=walls))


def sieges(lines, cid="c1"):
    return metrics(lines, cid)["sieges"]


class SiegeParseTests(unittest.TestCase):
    def test_the_three_siege_lines_parse_and_are_not_malformed(self):
        p = parse([sg_start(1, "a"), sg_battle(5, "a"), sg_end(6, "a")])
        self.assertEqual((p.ledger_lines, p.malformed), (3, 0))
        self.assertEqual([f["ev"] for _, f in p.campaigns["c1"].sieges], ["start", "battle", "end"])

    def test_na_values_are_accepted_where_the_engine_gave_nothing(self):
        p = parse([sg_start(1, "a", camp="na", dfn="na", men="na", cap="na", food="na", by="na", of="na"),
                   sg_end(2, "a", days="na", men="na", food="na", starved="na")])
        self.assertEqual(p.malformed, 0)

    def test_a_siege_line_with_a_bad_ev_type_win_out_or_number_is_malformed(self):
        bad = [sg_start(1, "a").replace("ev=start", "ev=begin"),
               sg_battle(1, "a", type_="raid"), sg_battle(1, "a", win="both"),
               sg_end(1, "a", out="fell"), sg_end(1, "a", days="x"), sg_start(1, "a", cap="x"),
               sg_start(1, "a", camp="inf"), sg_end(1, "a", starved="nan")]
        for line in bad:
            p = parse([line])
            self.assertEqual((p.ledger_lines, p.malformed), (1, 1), line)
            self.assertEqual(p.campaigns, {}, line)

    def test_a_siege_line_missing_a_key_is_malformed(self):
        for line, key in ((sg_start(1, "a"), "cap"), (sg_battle(1, "a"), "win"), (sg_end(1, "a"), "starved"),
                          (sg_start(1, "a"), "f"), (sg_end(1, "a"), "out")):
            cut = " ".join(t for t in line.split(" ") if not t.startswith(key + "="))
            p = parse([cut])
            self.assertEqual(p.malformed, 1, cut)

    def test_a_load_rewinds_the_siege_records_like_the_other_records(self):
        lines = [sg_start(10, "a"), sg_battle(20, "a"), sg_end(21, "a"), ev_load(15)]
        c = parse(lines).campaigns["c1"]
        self.assertEqual([(d, f["ev"]) for d, f in c.sieges], [(10, "start")])

    def test_a_load_keeps_the_saves_own_day_and_collapses_an_exact_repeat(self):
        lines = [sg_start(10, "a"), ev_load(10), sg_start(10, "a")]
        c = parse(lines).campaigns["c1"]
        self.assertEqual(len(c.sieges), 1)

    def test_two_equal_battles_on_one_day_count_twice_and_a_load_does_not_count_them_again(self):
        two = [sg_battle(10, "a", "relief", "att")] * 2
        self.assertEqual(sieges(two)["battles"]["relief"], {"att": 2, "def": 0})
        self.assertEqual(sieges(two + [ev_load(10)] + two)["battles"]["relief"], {"att": 2, "def": 0})
        self.assertEqual(sieges(two + [ev_load(10)] + two + two[:1])["battles"]["relief"], {"att": 3, "def": 0})
        self.assertEqual(sieges(two + [ev_load(9)] + two)["battles"]["relief"], {"att": 2, "def": 0})

    def test_a_load_is_per_campaign_for_sieges(self):
        lines = [sg_start(10, "a", cid="x"), sg_start(10, "a", cid="y"), ev_load(1, cid="y")]
        p = parse(lines)
        self.assertEqual(len(p.campaigns["x"].sieges), 1)
        self.assertEqual(len(p.campaigns["y"].sieges), 0)

    def test_the_fixture_siege_lines_parse(self):
        with open(FIXTURE, encoding="utf-8") as fh:
            lines = [f"{PFX}{ln.rstrip()}" for ln in fh if "t=siege" in ln]
        p = parse(lines)
        self.assertEqual((len(lines), p.malformed), (6, 0))
        s = awl.compute_metrics(p.campaigns["c1"])["sieges"]
        self.assertEqual((s["started"], s["ended"], s["taken"], s["lifted"]), (1, 2, 1, 1))
        self.assertEqual(s["orphan_ends"], 1)


class StormAndArmyParseTests(unittest.TestCase):
    def test_the_new_lines_and_keys_parse(self):
        p = parse([sg_start(1, "a", dstr="1190", walls="0.38"), sg_storm(5, "a", walls="0.00", rel="1950"),
                   sg_battle(5, "a", walls="0.12"), sg_end(6, "a", walls="na"), ar_end(7, f="a", days="3.5")])
        self.assertEqual((p.ledger_lines, p.malformed), (5, 0))
        c = p.campaigns["c1"]
        self.assertEqual([f["ev"] for _, f in c.sieges], ["start", "storm", "battle", "end"])
        self.assertEqual([(d, f["reason"]) for d, f in c.armies], [(7, "CohesionDepleted")])

    def test_na_is_accepted_for_every_new_value(self):
        p = parse([sg_start(1, "a", dstr="na", walls="na"),
                   sg_storm(2, "a", days="na", camp="na", dstr="na", men="na", food="na", walls="na", rel="na", by="na", of="na"),
                   ar_end(3, k="na", reason="na", n="na", coh="na", infl="na", f="na", days="na")])
        self.assertEqual(p.malformed, 0)

    def test_walls_outside_zero_to_one_or_not_a_number_is_malformed(self):
        for walls in ("1.01", "-0.1", "x", "inf", "nan"):
            for line in (sg_start(1, "a", walls=walls), sg_battle(1, "a", walls=walls), sg_end(1, "a", walls=walls),
                         sg_storm(1, "a", walls=walls)):
                p = parse([line])
                self.assertEqual((p.ledger_lines, p.malformed), (1, 1), line)

    def test_dstr_negative_or_not_a_number_is_malformed(self):
        for dstr in ("-1", "x", "inf", "nan"):
            for line in (sg_start(1, "a", dstr=dstr), sg_storm(1, "a", dstr=dstr)):
                p = parse([line])
                self.assertEqual((p.ledger_lines, p.malformed), (1, 1), line)

    def test_rel_present_absent_na_and_malformed(self):
        p = parse([sg_storm(1, "a", rel="0"), sg_storm(2, "b", rel="1950"), sg_storm(3, "c"), sg_storm(4, "d", rel="na")])
        self.assertEqual((p.ledger_lines, p.malformed), (4, 0))
        self.assertEqual([f.get("rel") for _, f in p.campaigns["c1"].sieges], ["0", "1950", None, "na"])
        for rel in ("-1", "x", "inf", "nan"):
            p = parse([sg_storm(1, "a", rel=rel)])
            self.assertEqual((p.ledger_lines, p.malformed), (1, 1), rel)

    def test_a_start_without_dstr_or_walls_is_still_valid_but_a_storm_needs_its_own_keys(self):
        self.assertEqual(parse([sg_start(1, "a")]).malformed, 0)
        for key in ("days", "camp", "dstr", "men", "food", "f"):
            cut = " ".join(t for t in sg_storm(1, "a").split(" ") if not t.startswith(key + "="))
            self.assertEqual(parse([cut]).malformed, 1, cut)
        self.assertEqual(parse([sg_storm(1, "a", days="x")]).malformed, 1)

    def test_an_army_line_missing_a_key_or_with_a_bad_value_is_malformed(self):
        for key in ("k", "reason", "n", "coh", "infl", "f", "days"):
            cut = " ".join(t for t in ar_end(1).split(" ") if not t.startswith(key + "="))
            self.assertEqual(parse([cut]).malformed, 1, cut)
        for line in (ar_end(1, n="x"), ar_end(1, coh="inf"), ar_end(1, infl="x"), ar_end(1, days="nan"),
                     ar_end(1).replace("ev=end", "ev=start")):
            self.assertEqual(parse([line]).malformed, 1, line)
        self.assertEqual(parse([ar_end(1, infl="-5000")]).malformed, 0)

    def test_a_load_rewinds_the_army_records_and_does_not_count_a_day_s_lines_twice(self):
        lines = [ar_end(10), ar_end(20), ev_load(15)]
        self.assertEqual([d for d, _ in parse(lines).campaigns["c1"].armies], [10])
        again = [ar_end(10), ev_load(10), ar_end(10)]
        self.assertEqual(len(parse(again).campaigns["c1"].armies), 1)
        two = [ar_end(10), ar_end(10), ev_load(10), ar_end(10), ar_end(10), ar_end(10)]
        self.assertEqual(len(parse(two).campaigns["c1"].armies), 3)

    def test_an_army_load_is_per_campaign(self):
        p = parse([ar_end(10, cid="x"), ar_end(10, cid="y"), ev_load(1, cid="y")])
        self.assertEqual((len(p.campaigns["x"].armies), len(p.campaigns["y"].armies)), (1, 0))

    def test_the_fixture_army_and_storm_lines_parse(self):
        with open(FIXTURE, encoding="utf-8") as fh:
            lines = [f"{PFX}{ln.rstrip()}" for ln in fh if "t=army" in ln or "ev=storm" in ln]
        p = parse(lines)
        self.assertEqual((len(lines), p.malformed), (3, 0))
        c = p.campaigns["c1"]
        self.assertEqual([(f["reason"], f["infl"], f["f"]) for _, f in c.armies],
                         [("CohesionDepleted", "-120", "town_EW1"), ("ObjectiveFinished", "5", "na")])
        storm = [f for _, f in c.sieges if f["ev"] == "storm"][0]
        self.assertEqual((storm["dstr"], storm["walls"], storm["days"], storm["rel"]), ("1190", "0.38", "42.5", "1950"))


class StormMetricTests(unittest.TestCase):
    def test_a_storm_joins_the_next_assault_battle_of_its_fort(self):
        s = sieges([sg_storm(10, "a", days="10.0", camp="2000", dstr="1000"), sg_battle(10, "a", "assault", "att"),
                    sg_storm(20, "b", days="20.0", camp="500", dstr="1000"), sg_battle(20, "b", "assault", "def"),
                    sg_storm(30, "c", days="30.0", camp="1500", dstr="1000", kind="castle"),
                    sg_battle(30, "c", "assault", "att", kind="castle")])["storms"]
        self.assertEqual(s["total"], 3)
        self.assertEqual(s["undecided"], 0)
        self.assertEqual(s["groups"][("town", "won")], (1, 10.0, 2.0, 1))
        self.assertEqual(s["groups"][("town", "lost")], (1, 20.0, 0.5, 1))
        self.assertEqual(s["groups"][("castle", "won")], (1, 30.0, 1.5, 1))
        self.assertIsNone(s["groups"][("castle", "lost")])

    def test_medians_of_several_storms_and_a_ratio_needs_a_defender_strength_above_zero(self):
        lines = [sg_storm(1, "a", days="10.0", camp="1000", dstr="500"), sg_battle(1, "a", "assault", "att"),
                 sg_storm(2, "b", days="20.0", camp="900", dstr="900"), sg_battle(2, "b", "assault", "att"),
                 sg_storm(3, "c", days="40.0", camp="900", dstr="0"), sg_battle(3, "c", "assault", "att"),
                 sg_storm(4, "d", days="na", camp="na", dstr="na"), sg_battle(4, "d", "assault", "att")]
        n, day, ratio, n_ratio = sieges(lines)["storms"]["groups"][("town", "won")]
        self.assertEqual((n, day, ratio, n_ratio), (4, 20.0, 1.5, 2))

    def test_only_an_assault_battle_of_the_same_fort_decides_a_storm(self):
        s = sieges([sg_storm(1, "a"), sg_battle(2, "a", "relief", "def"), sg_battle(2, "b", "assault", "att"),
                    sg_storm(5, "c")])["storms"]
        self.assertEqual((s["total"], s["undecided"]), (2, 2))
        self.assertEqual(s["groups"][("town", "won")], None)

    def test_a_battle_decides_the_latest_storm_before_it_and_only_once(self):
        s = sieges([sg_storm(1, "a", days="5.0"), sg_storm(3, "a", days="9.0"), sg_battle(4, "a", "assault", "att"),
                    sg_battle(5, "a", "assault", "def")])["storms"]
        self.assertEqual((s["total"], s["undecided"]), (2, 1))
        self.assertEqual(s["groups"][("town", "won")][:2], (1, 9.0))
        self.assertIsNone(s["groups"][("town", "lost")])

    def test_a_battle_of_a_later_siege_does_not_decide_an_old_storm(self):
        for between in ([sg_end(2, "a", days="2.0", out="lifted")], [sg_start(10, "a")]):
            with self.subTest(between=between):
                s = sieges([sg_storm(1, "a")] + between + [sg_battle(12, "a", "assault", "att")])["storms"]
                self.assertEqual((s["total"], s["undecided"]), (1, 1))
                self.assertIsNone(s["groups"][("town", "won")])

    def test_storms_before_siege_day_ten_and_their_lowest_ratio(self):
        s = sieges([sg_storm(1, "a", days="9.9", camp="5200", dstr="1000"), sg_storm(2, "b", days="4.0", camp="9000", dstr="1000"),
                    sg_storm(3, "c", days="10.0", camp="1000", dstr="1000"), sg_storm(4, "d", days="na", camp="1", dstr="1")])["storms"]
        self.assertEqual(s["early"], (2, 3, 5.2))
        self.assertEqual(sieges([sg_storm(1, "a", days="3.0", dstr="0")])["storms"]["early"], (1, 1, None))
        self.assertIsNone(sieges([sg_storm(1, "a", days="na")])["storms"]["early"])

    def test_storms_with_walls_under_one_hundredth(self):
        s = sieges([sg_storm(1, "a", days="30.0", walls="0.00"), sg_storm(2, "b", days="12.5", walls="0.009"),
                    sg_storm(3, "c", days="3.0", walls="0.01"), sg_storm(4, "d", days="2.0", walls="na"),
                    sg_storm(5, "e", days="1.0")])["storms"]
        self.assertEqual(s["low_walls"], (2, 12.5))
        self.assertIsNone(sieges([sg_storm(1, "a", walls="0.50")])["storms"]["low_walls"])

    def test_a_load_rewinds_storm_lines_with_the_other_siege_lines(self):
        s = sieges([sg_storm(10, "a"), sg_storm(20, "b"), ev_load(10), sg_storm(10, "a")])["storms"]
        self.assertEqual(s["total"], 1)

    def test_no_storm_gives_none(self):
        s = sieges([sg_start(1, "a"), sg_end(2, "a")])["storms"]
        self.assertEqual((s["total"], s["low_walls"], s["relief"]), (0, None, None))
        self.assertIsNone(s["early_causes"])
        self.assertEqual(s["camp_growth"], {"town": None, "castle": None})
        self.assertTrue(all(v is None for v in s["groups"].values()))

    def test_storm_relief_bands_and_edges(self):
        lines = [
            sg_storm(1, "a", camp="1000", rel="499"),
            sg_storm(2, "b", camp="1000", rel="500"),
            sg_storm(3, "c", camp="1000", rel="999"),
            sg_storm(4, "d", camp="1000", rel="1000"),
            sg_storm(5, "e", camp="1000", rel="1199"),
            sg_storm(6, "f", camp="1000", rel="1200"),
            sg_storm(7, "g", camp="1000", rel="2500"),
        ]
        self.assertEqual(sieges(lines)["storms"]["relief"], (7, 7, (1, 2, 2, 2)))

    def test_storm_relief_zero_counts_in_denominator_only_and_camp_zero_or_missing_is_skipped(self):
        lines = [
            sg_storm(1, "a", camp="1000", rel="0"),
            sg_storm(2, "b", camp="1000", rel="1100"),
            sg_storm(3, "c", camp="0", rel="500"),
            sg_storm(4, "d", camp="na", rel="500"),
            sg_storm(5, "e", camp="1000", rel="na"),
            sg_storm(6, "f", camp="1000"),
        ]
        self.assertEqual(sieges(lines)["storms"]["relief"], (1, 2, (0, 0, 1, 0)))
        self.assertEqual(sieges([sg_storm(1, "a", camp="1000", rel="0")])["storms"]["relief"], (0, 1, (0, 0, 0, 0)))

    def test_storm_relief_counts_decided_storms_of_both_kinds_and_no_storm_without_the_key(self):
        lines = [sg_storm(1, "a", camp="10000", rel="12000.5"), sg_battle(1, "a"),
                 sg_storm(2, "b", camp="1000", rel="0", kind="castle"), sg_storm(3, "c")]
        out = awl.format_report("c1", metrics(lines))
        self.assertIn("  storms: 3 (won 1, lost 0, undecided 2)\n", out)
        self.assertIn("  storms with relief nearby: 1 of 2 (rel/camp <0.50 0, 0.50-1.00 0, 1.00-1.20 0, >=1.20 1)\n", out)

    def test_storm_relief_without_both_numbers_is_none(self):
        lines = [
            sg_storm(1, "a", camp="0", rel="500"),
            sg_storm(2, "b", camp="1000", rel="na"),
            sg_storm(3, "c", camp="1000"),
            sg_storm(4, "d", camp="na", rel="500"),
        ]
        self.assertIsNone(sieges(lines)["storms"]["relief"])

    def test_early_storms_by_cause_sorts_each_class_and_skips_day_ten_and_na(self):
        lines = [
            sg_storm(1, "t1", days="4.0", kind="town", food="500", dstr="1000"),
            sg_storm(2, "c_starve", days="5.0", kind="castle", food="0", dstr="800"),
            sg_storm(3, "c_empty", days="6.0", kind="castle", food="300", dstr="0"),
            sg_storm(4, "c_fed", days="7.5", kind="castle", camp="2400", dstr="1200", food="400", by="mordor"),
            sg_storm(5, "u_kind", days="2.0", kind="na", food="400", dstr="1000"),
            sg_storm(6, "c_day10", days="10.0", kind="castle", food="400", dstr="1000"),
            sg_storm(7, "c_na_days", days="na", kind="castle", food="400", dstr="1000"),
        ]
        counts, fed = sieges(lines)["storms"]["early_causes"]
        self.assertEqual(counts, {"town": 1, "starving": 1, "empty": 1, "fed": 1, "unknown": 1})
        self.assertEqual(fed, [("c_fed", 4, 7.5, 2.0, "mordor")])
        na_counts, _ = sieges([
            sg_storm(1, "u1", days="3.0", kind="castle", food="na", dstr="1000"),
            sg_storm(2, "u2", days="3.0", kind="castle", food="500", dstr="na"),
        ])["storms"]["early_causes"]
        self.assertEqual(na_counts["unknown"], 2)
        self.assertIsNone(sieges([sg_storm(1, "a", days="na")])["storms"]["early_causes"])

    def test_early_storm_class_order_puts_starving_before_empty(self):
        counts, fed = sieges([
            sg_storm(2, "c_both", days="3.0", kind="castle", food="0", dstr="0"),
        ])["storms"]["early_causes"]
        self.assertEqual(counts, {"town": 0, "starving": 1, "empty": 0, "fed": 0, "unknown": 0})
        self.assertEqual(fed, [])

    def test_a_zero_is_read_as_a_number_not_as_text(self):
        counts, _ = sieges([
            sg_storm(2, "c_starve", days="3.0", kind="castle", food="0.0", dstr="800"),
            sg_storm(3, "c_empty", days="3.0", kind="castle", food="400", dstr="0.0"),
        ])["storms"]["early_causes"]
        self.assertEqual((counts["starving"], counts["empty"], counts["unknown"]), (1, 1, 0))

    def test_early_fed_castle_list_keeps_read_order_and_report_caps_at_ten(self):
        forts = [f"c{i}" for i in range(12, 0, -1)]
        lines = [sg_storm(i + 1, f, days="4.0", kind="castle",
                          camp="na" if i == 1 else "1800", dstr="1200", food="500", by="mordor")
                 for i, f in enumerate(forts)]
        counts, fed = sieges(lines)["storms"]["early_causes"]
        self.assertEqual(counts["fed"], 12)
        self.assertEqual([row[0] for row in fed], forts)
        self.assertEqual(fed[0], ("c12", 1, 4.0, 1.5, "mordor"))
        self.assertEqual(fed[1], ("c11", 2, 4.0, None, "mordor"))
        out = awl.format_report("c1", metrics(lines)).splitlines()
        idx = out.index("  early storms by cause: town 0, starving castle 0, empty castle 0, fed castle 12, unknown 0")
        self.assertEqual(out[idx + 1], "    fed castle c12 day 1 siege day 4.0 camp/dstr 1.50 by mordor")
        self.assertEqual(out[idx + 2], "    fed castle c11 day 2 siege day 4.0 camp/dstr n/a by mordor")
        self.assertEqual(out[idx + 10], "    fed castle c3 day 10 siege day 4.0 camp/dstr 1.50 by mordor")
        self.assertEqual(out[idx + 11], "  ... and 2 more")
        self.assertFalse(any("fed castle c2 " in ln or "fed castle c1 " in ln for ln in out))

    def test_camp_growth_pairs_each_storm_with_its_own_siege_start(self):
        lines = [
            sg_storm(1, "no_start", kind="castle", camp="2000"),
            sg_start(2, "ended", kind="castle", camp="1000"),
            sg_end(3, "ended", kind="castle"),
            sg_storm(4, "ended", kind="castle", camp="2500"),
            sg_start(5, "two", kind="castle", camp="1000"),
            sg_storm(8, "two", kind="castle", camp="2000"),
            sg_end(9, "two", kind="castle"),
            sg_start(12, "two", kind="castle", camp="2000"),
            sg_storm(15, "two", kind="castle", camp="2400"),
            sg_start(16, "zero", kind="castle", camp="0"),
            sg_storm(17, "zero", kind="castle", camp="1000"),
            sg_start(18, "na_start", kind="castle", camp="na"),
            sg_storm(19, "na_start", kind="castle", camp="1000"),
            sg_start(20, "edge", kind="castle", camp="1000"),
            sg_storm(21, "edge", kind="castle", camp="1500"),
            sg_start(22, "t1", kind="town", camp="1000"),
            sg_storm(23, "t1", kind="town", camp="2000"),
            sg_start(24, "taken", kind="castle", camp="1000"),
            sg_battle(25, "taken", type_="assault", win="att", kind="castle"),
            sg_storm(26, "taken", kind="castle", camp="2000"),
        ]
        growth = sieges(lines)["storms"]["camp_growth"]
        self.assertEqual(growth["castle"], (2, 4, 1.75), "a storm after a won assault keeps the start of its siege")
        self.assertEqual(growth["town"], (1, 1, 2.0))


class ArmyMetricTests(unittest.TestCase):
    def test_armies_per_reason_and_those_that_besieged_a_fort(self):
        a = sieges([ar_end(1, reason="CohesionDepleted", f="t1", days="10.0"),
                    ar_end(2, reason="CohesionDepleted", f="t2", days="20.0"),
                    ar_end(3, reason="CohesionDepleted"),
                    ar_end(4, reason="ObjectiveFinished", f="t3", days="na"),
                    ar_end(5, reason="FoodProblem")])["armies"]
        self.assertEqual(a["ended"], 5)
        self.assertEqual(a["by_reason"], [("CohesionDepleted", 3), ("FoodProblem", 1), ("ObjectiveFinished", 1)])
        self.assertEqual(a["besieging"], [("CohesionDepleted", 2, 15.0), ("ObjectiveFinished", 1, None)])

    def test_no_army_line_gives_nothing(self):
        a = sieges([sg_start(1, "a")])["armies"]
        self.assertEqual((a["ended"], a["by_reason"], a["besieging"]), (0, [], []))


class SiegeMetricTests(unittest.TestCase):
    def test_no_siege_lines_gives_zeros(self):
        s = sieges([sh(1, "0.5")])
        self.assertEqual((s["started"], s["ended"], s["taken"], s["lifted"]), (0, 0, 0, 0))
        self.assertIsNone(s["max_open"])

    def test_started_ended_taken_and_lifted(self):
        s = sieges([sg_start(1, "a"), sg_end(40, "a", out="taken"), sg_start(2, "b"), sg_end(30, "b", out="lifted"),
                    sg_start(3, "c"), sg_end(20, "c", out="lifted")])
        self.assertEqual((s["started"], s["ended"], s["taken"], s["lifted"]), (3, 3, 1, 2))

    def test_a_start_with_no_end_is_open_and_an_end_with_no_start_is_an_orphan(self):
        s = sieges([sg_start(1, "a"), sg_end(9, "b", out="lifted"), sg_start(5, "c"), sg_end(6, "c")])
        self.assertEqual((s["started"], s["ended"]), (2, 2))
        self.assertEqual((s["open_at_end"], s["orphan_ends"]), (1, 1))

    def test_a_second_start_for_a_fort_that_never_ended_leaves_the_first_open(self):
        s = sieges([sg_start(1, "a"), sg_start(50, "a"), sg_end(60, "a")])
        self.assertEqual((s["started"], s["ended"], s["open_at_end"], s["orphan_ends"]), (2, 1, 1, 0))

    def test_one_fort_can_be_besieged_again_after_its_siege_ended(self):
        s = sieges([sg_start(1, "a"), sg_end(10, "a"), sg_start(20, "a"), sg_end(30, "a")])
        self.assertEqual((s["started"], s["ended"], s["open_at_end"], s["orphan_ends"]), (2, 2, 0, 0))

    def test_median_and_longest_length_by_kind(self):
        s = sieges([sg_end(50, "t1", days="40.0"), sg_end(60, "t2", days="44.0"), sg_end(70, "t3", days="60.2"),
                    sg_end(30, "c1", days="20.0", kind="castle"), sg_end(31, "c2", days="30.0", kind="castle")])
        self.assertEqual(s["length"]["town"], (44.0, 60.2, 3))
        self.assertEqual(s["length"]["castle"], (25.0, 30.0, 2))

    def test_the_length_of_the_starved_out_forts_is_apart_from_the_lifted_sieges(self):
        lifted = [sg_end(3 + i, f"l{i}", days="3.0", out="lifted", starved="0") for i in range(5)]
        taken = [sg_end(50 + i, f"t{i}", days=f"{41 + i}.0", out="taken", starved="4.0") for i in range(3)]
        early = [sg_end(60, "e", days="9.0", out="taken", starved="0"), sg_end(61, "n", days="8.0", out="taken", starved="na"),
                 sg_end(62, "s", days="70.0", out="lifted", starved="9.0")]
        s = sieges(lifted + taken + early + [sg_end(63, "c", days="30.0", kind="castle", starved="2.0")])
        self.assertEqual(s["length"]["town"], (8.0, 70.0, 11))
        self.assertEqual(s["starved_out"]["town"], (42.0, 43.0, 3))
        self.assertEqual(s["starved_out"]["castle"], (30.0, 30.0, 1))
        self.assertIsNone(sieges(lifted)["starved_out"]["town"])

    def test_a_length_of_na_is_left_out_of_every_length_figure(self):
        s = sieges([sg_end(5, "t1", days="na"), sg_end(6, "t2", days="10.0")])
        self.assertEqual(s["length"]["town"], (10.0, 10.0, 1))
        self.assertEqual(s["within4"], (0, 1))

    def test_share_that_ended_within_four_days(self):
        s = sieges([sg_end(5, "a", days="0.5"), sg_end(6, "b", days="4.0"), sg_end(7, "c", days="4.1"),
                    sg_end(8, "d", days="40.0")])
        self.assertEqual(s["within4"], (2, 4))

    def test_battles_by_type_with_the_winner(self):
        s = sieges([sg_battle(1, "a", "assault", "att"), sg_battle(2, "a", "assault", "def"),
                    sg_battle(3, "b", "assault", "def"), sg_battle(4, "b", "sally", "att"),
                    sg_battle(5, "b", "relief", "def")])
        self.assertEqual(s["battles"]["assault"], {"att": 1, "def": 2})
        self.assertEqual(s["battles"]["sally"], {"att": 1, "def": 0})
        self.assertEqual(s["battles"]["relief"], {"att": 0, "def": 1})

    def test_garrison_fill_at_the_start_is_the_median_of_men_over_cap_per_kind(self):
        s = sieges([sg_start(1, "a", men="450", cap="450"), sg_start(2, "b", men="225", cap="450"),
                    sg_start(3, "c", men="90", cap="450"), sg_start(4, "d", men="na", cap="450"),
                    sg_start(5, "e", men="10", cap="0"), sg_start(6, "f", men="10", cap="na"),
                    sg_start(7, "g", men="180", cap="200", kind="castle")])
        self.assertEqual(s["fill"], {"town": (0.5, 3), "castle": (0.9, 1)})

    def test_garrison_fill_with_nothing_readable_is_none(self):
        self.assertEqual(sieges([sg_start(1, "a", men="na")])["fill"], {"town": None, "castle": None})

    def test_most_sieges_open_on_one_day(self):
        s = sieges([sg_start(1, "a"), sg_start(2, "b"), sg_start(3, "c"), sg_end(4, "a"), sg_end(6, "b"),
                    sg_end(9, "c")])
        self.assertEqual(s["max_open"], (3, 3))

    def test_a_siege_that_never_ended_counts_open_until_the_last_day_read(self):
        s = sieges([sg_start(1, "a"), sg_start(5, "b"), sg_end(6, "b"), sh(20, "0.5")])
        self.assertEqual(s["max_open"], (2, 5))

    def test_a_fort_besieged_again_is_one_open_siege_on_the_day_of_the_new_start(self):
        s = sieges([sg_start(1, "a"), sg_start(50, "a"), sg_start(55, "b"), sg_end(56, "b"), sg_end(60, "a")])
        self.assertEqual(s["max_open"], (2, 55))
        self.assertEqual(sieges([sg_start(1, "a"), sg_start(50, "a")])["max_open"], (1, 1))

    def test_a_siege_older_than_the_log_counts_open_from_the_day_its_length_gives(self):
        s = sieges([sg_start(45, "c"), sg_end(47, "c"), sg_end(50, "a", days="40.0"), sg_end(52, "b", days="40.0")])
        self.assertEqual(s["max_open"], (3, 45))
        self.assertEqual(sieges([sg_end(5, "a", days="40.0")])["max_open"], (1, 0))
        self.assertIsNone(sieges([sg_end(50, "a", days="na")])["max_open"])

    def test_a_same_day_start_and_end_is_open_on_that_day(self):
        self.assertEqual(sieges([sg_start(7, "a"), sg_end(7, "a")])["max_open"], (1, 7))

    def test_sieges_per_holder_with_the_forts_it_lost(self):
        s = sieges([sg_start(1, "a", of="elves"), sg_end(9, "a", of="elves", out="taken"), sg_start(2, "b", of="elves"),
                    sg_end(5, "b", of="elves", out="lifted"), sg_end(6, "c", of="gondor", out="taken"), sg_start(7, "d", of="rohan")])
        self.assertEqual(s["per_holder"], [("elves", 2, 1), ("gondor", 1, 1), ("rohan", 1, 0)])

    def test_sieges_per_besieger_kingdom_counts_each_siege_once(self):
        s = sieges([sg_start(1, "a", by="x"), sg_end(5, "a", by="x"), sg_start(2, "b", by="y"),
                    sg_start(3, "c", by="x"), sg_end(9, "d", by="z")])
        self.assertEqual(s["per_besieger"], [("x", 2), ("y", 1), ("z", 1)])

    def test_the_csv_is_unchanged_by_siege_lines(self):
        with tempfile.TemporaryDirectory() as tmp:
            log = os.path.join(tmp, "a.log")
            with open(log, "w", encoding="utf-8") as fh:
                fh.write("\n".join([sh(1, "0.5"), sg_start(1, "a"), sg_end(2, "a")]) + "\n")
            csv_path = os.path.join(tmp, "s.csv")
            with redirect_stdout(io.StringIO()):
                self.assertEqual(awl.main([log, "--csv", csv_path]), 0)
            with open(csv_path, encoding="utf-8") as fh:
                self.assertEqual(fh.read().splitlines(),
                                 ["cid,day,share,free_pts,evil_pts,neutral_pts", "c1,1,0.5,,,"])


class SiegeReportTests(unittest.TestCase):
    def test_report_without_siege_lines_says_none(self):
        text = awl.format_report("c1", metrics([sh(1, "0.5")]))
        self.assertIn("Sieges\n  none\n", text)

    def test_report_prints_every_figure_of_the_section(self):
        lines = [sh(1, "0.5"),
                 sg_start(1, "t1", men="225", cap="450"), sg_end(41, "t1", days="40.0", out="taken"),
                 sg_start(2, "c1", kind="castle", men="450", cap="450"),
                 sg_end(26, "c1", days="24.0", kind="castle", out="lifted"),
                 sg_start(3, "t2", by="mordor"), sg_battle(10, "t1", "assault", "att"),
                 sg_battle(11, "t1", "relief", "def")]
        out = awl.format_report("c1", metrics(lines)).splitlines()
        i = out.index("Sieges")
        block = out[i + 1:out.index("Target check") - 1]
        self.assertEqual(block, [
            "  started 3, ended 2 (taken 1, lifted 1); still open at the end of the log 1; ends with no start 0",
            "  length in days, towns: median 40.0, longest 40.0 (n=1)",
            "  length in days, castles: median 24.0, longest 24.0 (n=1)",
            "  taken after the food ran out, towns: median 40.0, longest 40.0 (n=1)",
            "  taken after the food ran out, castles: n/a",
            "  ended within 4 days: 0.000 (0 of 2)",
            "  battles (att = the besiegers won, def = the fort's side won): assault att 1 def 0; "
            "sally att 0 def 0; relief att 0 def 1",
            "  garrison fill at the start (men / cap), towns: median 0.694 (n=2)",
            "  garrison fill at the start (men / cap), castles: median 1.000 (n=1)",
            "  most sieges open on one day: 3 (day 3)",
            "  sieges per besieger: empire_s 2, mordor 1",
            "  sieges per holder (forts taken): empire_w 3 (1)",
            "  storms: n/a",
            "  storms, towns, won: n/a",
            "  storms, towns, lost: n/a",
            "  storms, castles, won: n/a",
            "  storms, castles, lost: n/a",
            "  storms before siege day 10: n/a",
            "  early storms by cause: n/a",
            "  camps that grew after the start: n/a",
            "  quick lifts (lifted under 0.5 days, no battle): towns 0 of 1, castles 0 of 1",
            "  storms with walls under 0.01: n/a",
            "  storms with relief nearby: n/a",
            "  armies ended: n/a",
            "  armies that were besieging a fort, by reason: n/a",
        ])

    def test_report_prints_storms_and_armies(self):
        lines = [sg_storm(10, "a", days="10.0", camp="2000", dstr="1000", walls="0.00"),
                 sg_battle(10, "a", "assault", "att"),
                 sg_storm(20, "b", days="20.0", camp="500", dstr="1000", walls="0.50"),
                 sg_battle(20, "b", "assault", "def"),
                 sg_storm(30, "c", days="3.0", kind="castle"),
                 ar_end(1, reason="CohesionDepleted", f="a", days="10.0"), ar_end(2, reason="CohesionDepleted"),
                 ar_end(3, reason="FoodProblem", f="b", days="20.0")]
        out = awl.format_report("c1", metrics(lines)).splitlines()
        i = out.index("  storms: 3 (won 1, lost 1, undecided 1)")
        self.assertEqual(out[i:i + 14], [
            "  storms: 3 (won 1, lost 1, undecided 1)",
            "  storms, towns, won: count 1, median siege day 10.0, median camp/dstr 2.00 (n=1)",
            "  storms, towns, lost: count 1, median siege day 20.0, median camp/dstr 0.50 (n=1)",
            "  storms, castles, won: n/a",
            "  storms, castles, lost: n/a",
            "  storms before siege day 10: 1 of 3, lowest camp/dstr 1.50",
            "  early storms by cause: town 0, starving castle 0, empty castle 0, fed castle 1, unknown 0",
            "    fed castle c day 30 siege day 3.0 camp/dstr 1.50 by empire_s",
            "  camps that grew after the start: n/a",
            "  quick lifts (lifted under 0.5 days, no battle): n/a",
            "  storms with walls under 0.01: count 1, earliest siege day 10.0",
            "  storms with relief nearby: n/a",
            "  armies ended: 3 (CohesionDepleted 2, FoodProblem 1)",
            "  armies that were besieging a fort, by reason: CohesionDepleted 1 (median siege age 10.0 days), "
            "FoodProblem 1 (median siege age 20.0 days)",
        ])

    def test_report_prints_early_causes_and_camp_growth(self):
        lines = [
            sg_start(1, "c1", kind="castle", camp="1000"),
            sg_storm(5, "c1", days="4.0", kind="castle", camp="2000", dstr="1000", food="400", by="mordor"),
            sg_start(10, "c2", kind="castle", camp="1000"),
            sg_storm(25, "c2", days="15.0", kind="castle", camp="1200", dstr="1000", food="0"),
            sg_start(2, "t1", kind="town", camp="1000"),
            sg_storm(6, "t1", days="3.0", kind="town", camp="1100", dstr="1000", food="500"),
        ]
        out = awl.format_report("c1", metrics(lines)).splitlines()
        idx = out.index("  early storms by cause: town 1, starving castle 0, empty castle 0, fed castle 1, unknown 0")
        self.assertEqual(out[idx + 1], "    fed castle c1 day 5 siege day 4.0 camp/dstr 2.00 by mordor")
        self.assertEqual(
            out[idx + 2],
            "  camps that grew after the start: castles 1 of 2 above 1.5 times (median growth 1.60), towns 0 of 1 (median 1.10)",
        )
        castle_only = awl.format_report("c1", metrics([sg_start(1, "c1", kind="castle", camp="1000"), sg_storm(5, "c1", days="12.0", kind="castle", camp="2000")]))
        self.assertIn("  camps that grew after the start: castles 1 of 1 above 1.5 times (median growth 2.00), towns n/a\n", castle_only)
        town_only = awl.format_report("c1", metrics([sg_start(1, "t1", kind="town", camp="1000"), sg_storm(5, "t1", days="12.0", kind="town", camp="1000")]))
        self.assertIn("  camps that grew after the start: castles n/a, towns 0 of 1 (median 1.00)\n", town_only)

    def test_report_prints_storm_relief_line_and_na(self):
        rels = ["0"] + ["200"] * 4 + ["700"] * 3 + ["1100"] * 2 + ["1500"]
        text = awl.format_report("c1", metrics([sg_storm(n, f"f{n}", camp="1000", rel=r) for n, r in enumerate(rels, 1)]))
        self.assertIn("  storms with relief nearby: 10 of 11 (rel/camp <0.50 4, 0.50-1.00 3, 1.00-1.20 2, >=1.20 1)\n", text)
        self.assertIn("  storms with relief nearby: n/a\n", awl.format_report("c1", metrics([sg_storm(1, "a")])))

    def test_a_log_with_only_army_lines_still_prints_the_section(self):
        text = awl.format_report("c1", metrics([sh(1, "0.5"), ar_end(1)]))
        self.assertIn("  armies ended: 1 (CohesionDepleted 1)\n", text)
        self.assertNotIn("Sieges\n  none\n", text)

    def test_report_with_no_length_or_fill_prints_na(self):
        text = awl.format_report("c1", metrics([sg_start(1, "a", men="na")]))
        self.assertIn("  length in days, towns: n/a\n", text)
        self.assertIn("  taken after the food ran out, towns: n/a\n", text)
        self.assertIn("  garrison fill at the start (men / cap), towns: n/a\n", text)
        self.assertIn("  ended within 4 days: n/a\n", text)


class QuickLiftTests(unittest.TestCase):
    def test_town_lift_under_half_day_with_no_battle_counts(self):
        lines = [sg_start(1, "t1", by="mordor"), sg_end(1, "t1", by="mordor", days="0.3", out="lifted")]
        m = metrics(lines)
        rows = dict(awl.flat_metrics(m))
        self.assertEqual((rows["quick_lift_town"], rows["quick_lift_castle"]), (1, None))
        out = awl.format_report("c1", m).splitlines()
        idx = out.index("  camps that grew after the start: n/a")
        self.assertEqual(
            out[idx + 1],
            "  quick lifts (lifted under 0.5 days, no battle): towns 1 of 1, castles 0 of 0; most repeated: t1 by mordor 1",
        )

    def test_relief_battle_between_start_and_end_stops_quick_lift(self):
        lines = [
            sg_start(1, "t1", by="mordor"),
            sg_battle(1, "t1", type_="relief", win="def", by="mordor"),
            sg_end(1, "t1", by="mordor", days="0.3", out="lifted"),
        ]
        m = metrics(lines)
        rows = dict(awl.flat_metrics(m))
        self.assertEqual((rows["quick_lift_town"], rows["quick_lift_castle"]), (0, None))
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 0 of 1, castles 0 of 0\n",
            awl.format_report("c1", m),
        )

    def test_lift_at_or_above_half_day_does_not_count(self):
        lines = [
            sg_start(1, "t1"),
            sg_end(2, "t1", days="0.6", out="lifted"),
            sg_start(3, "t2"),
            sg_end(4, "t2", days="0.5", out="lifted"),
        ]
        m = metrics(lines)
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 0)
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 0 of 2, castles 0 of 0\n",
            awl.format_report("c1", m),
        )

    def test_taken_under_half_day_does_not_count(self):
        lines = [sg_start(1, "t1"), sg_end(1, "t1", days="0.2", out="taken")]
        m = metrics(lines)
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 0)
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 0 of 1, castles 0 of 0\n",
            awl.format_report("c1", m),
        )

    def test_missing_or_non_numeric_days_is_not_counted(self):
        m = metrics([sg_start(1, "t1"), sg_end(1, "t1", days="na", out="lifted")])
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 0)
        raw = [
            (1, {"ev": "end", "f": "t1", "kind": "town", "by": "mordor", "out": "lifted"}),
            (2, {"ev": "end", "f": "t2", "kind": "town", "by": "mordor", "days": "bad", "out": "lifted"}),
        ]
        ql = awl._quick_lifts(raw)
        self.assertEqual(ql["town"], (0, 2))
        self.assertEqual(ql["most_repeated"], [])

    def test_castle_and_town_quick_lifts_are_counted_apart(self):
        lines = [
            sg_start(1, "t1", kind="town", by="mordor"),
            sg_end(1, "t1", kind="town", by="mordor", days="0.3", out="lifted"),
            sg_start(2, "c1", kind="castle", by="isengard"),
            sg_end(2, "c1", kind="castle", by="isengard", days="0.2", out="lifted"),
            sg_start(3, "c2", kind="castle", by="isengard"),
            sg_end(5, "c2", kind="castle", by="isengard", days="2.0", out="lifted"),
        ]
        m = metrics(lines)
        rows = dict(awl.flat_metrics(m))
        self.assertEqual((rows["quick_lift_town"], rows["quick_lift_castle"]), (1, 1))
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 1 of 1, castles 1 of 2; "
            "most repeated: c1 by isengard 1, t1 by mordor 1\n",
            awl.format_report("c1", m),
        )

    def test_most_repeated_orders_most_first(self):
        lines = [
            sg_start(1, "t2", by="mordor"), sg_end(1, "t2", by="mordor", days="0.2", out="lifted"),
            sg_start(2, "t2", by="mordor"), sg_end(2, "t2", by="mordor", days="0.3", out="lifted"),
            sg_start(3, "t2", by="mordor"), sg_end(3, "t2", by="mordor", days="0.1", out="lifted"),
            sg_start(4, "t1", by="isengard"), sg_end(4, "t1", by="isengard", days="0.4", out="lifted"),
        ]
        out = awl.format_report("c1", metrics(lines))
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 4 of 4, castles 0 of 0; "
            "most repeated: t2 by mordor 3, t1 by isengard 1\n",
            out,
        )

    def test_most_repeated_breaks_ties_and_caps_at_five(self):
        entries = [
            ("f6", "z"), ("f6", "z"),
            ("f1", "b"), ("f1", "a"), ("f2", "a"), ("f3", "a"), ("f4", "a"),
        ]
        lines = []
        for day, (fort, by) in enumerate(entries, 1):
            lines += [sg_start(day, fort, by=by), sg_end(day, fort, by=by, days="0.2", out="lifted")]
        out = awl.format_report("c1", metrics(lines))
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 7 of 7, castles 0 of 0; "
            "most repeated: f6 by z 2, f1 by a 1, f1 by b 1, f2 by a 1, f3 by a 1\n",
            out,
        )
        self.assertNotIn("f4 by a", out)

    def test_no_ended_sieges_gives_na_and_none(self):
        open_only = metrics([sg_start(1, "t1")])
        rows = dict(awl.flat_metrics(open_only))
        self.assertEqual((rows["quick_lift_town"], rows["quick_lift_castle"]), (None, None))
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): n/a\n",
            awl.format_report("c1", open_only),
        )
        no_sieges = metrics([sh(1, "0.5")])
        empty_rows = dict(awl.flat_metrics(no_sieges))
        self.assertEqual((empty_rows["quick_lift_town"], empty_rows["quick_lift_castle"]), (None, None))
        cmp_out = awl.format_compare("off", "on", no_sieges, open_only)
        self.assertIn("quick_lift_town", cmp_out)
        self.assertIn("quick_lift_castle", cmp_out)

    def test_battle_of_another_fort_does_not_stop_quick_lift(self):
        lines = [
            sg_start(1, "t1", by="mordor"),
            sg_start(1, "t2", by="isengard"),
            sg_battle(1, "t2", type_="relief", win="def", by="isengard"),
            sg_end(1, "t1", by="mordor", days="0.3", out="lifted"),
            sg_end(1, "t2", by="isengard", days="0.3", out="lifted"),
        ]
        m = metrics(lines)
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 1)
        self.assertIn(
            "  quick lifts (lifted under 0.5 days, no battle): towns 1 of 2, castles 0 of 0; "
            "most repeated: t1 by mordor 1\n",
            awl.format_report("c1", m),
        )

    def test_end_with_no_start_counts_under_its_own_besieger(self):
        m = metrics([sg_end(1, "t1", by="mordor", days="0.3", out="lifted")])
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 1)
        self.assertIn("most repeated: t1 by mordor 1\n", awl.format_report("c1", m))

    def test_a_new_start_drops_the_battle_of_the_siege_it_replaced(self):
        lines = [
            sg_start(1, "t1", by="isengard"),
            sg_battle(1, "t1", type_="relief", win="def", by="isengard"),
            sg_start(2, "t1", by="mordor"),
            sg_end(2, "t1", by="mordor", days="0.3", out="lifted"),
        ]
        m = metrics(lines)
        self.assertEqual(dict(awl.flat_metrics(m))["quick_lift_town"], 1)
        self.assertIn("most repeated: t1 by mordor 1\n", awl.format_report("c1", m))


if __name__ == "__main__":
    unittest.main()
