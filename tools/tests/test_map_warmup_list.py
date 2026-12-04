"""Tests for tools/map_warmup_list.py: which compiled methods become lines of map_warmup.txt (#1714)."""
import ctypes
import datetime
import io
import os
import pickle
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import uuid
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import map_warmup_list as mw  # noqa: E402

# A local noon, so the log's clock times need no date and no timezone in the test.
NOON = datetime.datetime(2026, 12, 2, 12, 0, 0).timestamp()


def recording(compiles, present=NOON):
    """compiles: (second after noon, thread, method id, name, ms spent compiling). Each gets a start and a load event."""
    jit, jitstart, mid = [], [], []
    for at, tid, method_id, name, ms in compiles:
        jitstart.append((NOON + at - ms / 1000, tid, method_id, 100))
        jit.append((NOON + at, tid, 0, 100, name))
        mid.append(method_id)
    return dict(present=[(present, 1)], jit=jit, jitstart=jitstart, mid=mid)


def log(*times):
    return "".join(f"[{t}] Before Daily tick\n" for t in times)


class SplitNameTests(unittest.TestCase):
    def test_a_plain_method(self):
        self.assertEqual(mw.split_name("TaleWorlds.Core.Game.Initialize"), ("TaleWorlds.Core.Game", "Initialize"))

    def test_a_nested_type_keeps_its_plus(self):
        self.assertEqual(mw.split_name("A.Outer+Inner.Run"), ("A.Outer+Inner", "Run"))

    def test_a_constructor_keeps_its_dot(self):
        self.assertEqual(mw.split_name("A.B..ctor"), ("A.B", ".ctor"))

    def test_a_lambda_keeps_its_angle_brackets(self):
        self.assertEqual(mw.split_name("A.B+<>c__DisplayClass19_0.<Refresh>b__2"), ("A.B+<>c__DisplayClass19_0", "<Refresh>b__2"))


class SelectionTests(unittest.TestCase):
    def test_a_harmony_dynamic_method_is_not_plain(self):
        self.assertFalse(mw.is_plain("dynamicClass.lambda_method"))

    def test_a_generic_instantiation_is_not_plain(self):
        self.assertFalse(mw.is_plain("A.List`1[[System.Int32]].Add"))
        self.assertFalse(mw.is_plain("A.B.Get[System.Int32]"))

    def test_an_ordinary_name_is_plain(self):
        self.assertTrue(mw.is_plain("A.B.Get"))

    def test_a_static_constructor_is_not_map_code(self):
        self.assertFalse(mw.is_map_code("A.B..cctor"))

    def test_a_lambda_inside_a_static_constructor_is_not_map_code(self):
        self.assertFalse(mw.is_map_code("A.B+<>c.<.cctor>b__85_0"))

    def test_a_mission_type_is_not_map_code(self):
        self.assertFalse(mw.is_map_code("TaleWorlds.MountAndBlade.Mission.Tick"))

    def test_a_mission_namespace_view_or_gauntlet_type_stays(self):
        self.assertTrue(mw.is_map_code("TaleWorlds.MountAndBlade.View.Screens.Foo.Tick"))
        self.assertTrue(mw.is_map_code("TaleWorlds.MountAndBlade.GauntletUI.Foo.Tick"))

    def test_a_campaign_method_is_map_code(self):
        self.assertTrue(mw.is_map_code("TaleWorlds.CampaignSystem.Campaign.Tick"))

    def test_candidates_need_both_recordings_and_keep_the_first_ms_largest_first(self):
        first = {"A.B.Small": 1.0, "A.B.Big": 9.0, "A.B.OnlyFirst": 5.0, "dynamicClass.x": 8.0}
        second = {"A.B.Small": 7.0, "A.B.Big": 2.0, "A.B.OnlySecond": 5.0, "dynamicClass.x": 3.0}

        self.assertEqual(mw.candidates(first, second), [(9.0, "A.B.Big"), (1.0, "A.B.Small")])


class CompileMsTests(unittest.TestCase):
    def test_a_compile_inside_the_window_counts_its_start_to_load_span(self):
        rec = recording([(20, 7, 1, "A.B.Run", 4.0), (21, 7, 2, "A.B.Other", 1.0), (22, 8, 3, "A.B.Run", 1.0)])

        ms = mw.compile_ms(rec, log("12:00:30.000", "12:01:00.000"))

        self.assertAlmostEqual(ms["A.B.Run"], 4.0, places=3)

    def test_only_the_thread_with_most_compiles_counts(self):
        rec = recording([(20, 7, 1, "A.Main.One", 1.0), (21, 7, 2, "A.Main.Two", 1.0), (22, 8, 3, "A.Other.Three", 1.0)])

        self.assertEqual(sorted(mw.compile_ms(rec, log("12:00:30.000", "12:01:00.000"))), ["A.Main.One", "A.Main.Two"])

    def test_a_compile_before_the_lead_or_after_the_last_tick_is_outside(self):
        rec = recording([(10, 7, 1, "A.B.Early", 1.0), (20, 7, 2, "A.B.In", 1.0), (61, 7, 3, "A.B.Late", 1.0)])

        # the first tick at 30 s opens the window 12 s earlier, at 18 s; the last tick at 60 s closes it.
        self.assertEqual(list(mw.compile_ms(rec, log("12:00:30.000", "12:01:00.000"))), ["A.B.In"])

    def test_the_window_ends_at_the_last_tick_to_the_millisecond(self):
        rec = recording([(60.05, 7, 1, "A.B.In", 1.0), (60.15, 7, 2, "A.B.Teardown", 1.0)])

        # the last tick is at 60.100 s: 60.050 s is inside (dropped if ms were truncated), 60.150 s is outside
        self.assertEqual(sorted(mw.compile_ms(rec, log("12:00:30.000", "12:01:00.100"))), ["A.B.In"])

    def test_a_repeated_name_adds_its_spans(self):
        rec = recording([(20, 7, 1, "A.B.Run", 2.0), (25, 7, 2, "A.B.Run", 3.0)])

        self.assertAlmostEqual(mw.compile_ms(rec, log("12:00:30.000", "12:01:00.000"))["A.B.Run"], 5.0, places=3)

    def test_a_load_event_without_a_start_is_skipped(self):
        rec = recording([(20, 7, 1, "A.B.Run", 2.0), (21, 7, 2, "A.B.NoStart", 2.0)])
        rec["jitstart"] = [s for s in rec["jitstart"] if s[2] == 1]

        self.assertEqual(list(mw.compile_ms(rec, log("12:00:30.000", "12:01:00.000"))), ["A.B.Run"])

    def test_a_log_with_no_daily_tick_is_refused(self):
        with self.assertRaises(ValueError):
            mw.compile_ms(recording([(20, 7, 1, "A.B.Run", 2.0)]), "no tick here\n")

    def test_a_run_over_midnight_ends_the_window_on_the_next_day(self):
        rec = recording([(100, 7, 1, "A.B.Run", 1.0)])

        # the last tick reads 00:00:10, earlier on the clock than the first (12:00:30): it belongs to the next day
        self.assertEqual(list(mw.compile_ms(rec, log("12:00:30.000", "00:00:10.000"))), ["A.B.Run"])

    def test_a_recording_starting_before_midnight_gives_the_first_daily_tick_the_next_day(self):
        start = datetime.datetime(2026, 12, 2, 23, 59, 30).timestamp()
        # first daily tick is at 00:00:20 (+50 s; 12 s lead opens at +38 s), last at 00:01:00 (+90 s)
        jitstart = [(start + 19.999, 7, 1, 100), (start + 39.999, 7, 2, 100), (start + 59.999, 7, 3, 100)]
        jit = [(start + 20.0, 7, 0, 100, "A.B.TooEarly"), (start + 40.0, 7, 0, 100, "A.B.InLead"), (start + 60.0, 7, 0, 100, "A.B.AfterMidnight")]
        rec = dict(present=[(start, 1)], jit=jit, jitstart=jitstart, mid=[1, 2, 3])

        self.assertEqual(sorted(mw.compile_ms(rec, log("00:00:20.000", "00:01:00.000"))), ["A.B.AfterMidnight", "A.B.InLead"])


class KeepScannedTests(unittest.TestCase):
    def row(self, name, status, hits="", ms="1.0", own="0", assembly="TaleWorlds.Core.dll"):
        return "\t".join(("A.B", name, status, hits, ms, own, assembly))

    def test_a_clean_method_is_kept_with_its_assembly_name(self):
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1")]), [("TaleWorlds.Core", "A.B", "Run", 1.0)])

    def test_a_missing_type_method_or_a_generic_is_dropped(self):
        rows = [self.row("A", "NOTYPE"), self.row("B", "NOMETHOD"), self.row("C", "GENERIC")]

        self.assertEqual(mw.keep_scanned(rows), [])

    def test_a_method_that_reads_a_static_of_an_initialised_type_is_dropped(self):
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1", hits="X.Y:1")]), [])

    def test_several_overloads_all_clean_are_kept(self):
        self.assertEqual(len(mw.keep_scanned([self.row("Run", "OK3")])), 1)

    def test_the_rows_come_largest_first(self):
        rows = [self.row("Small", "OK1", ms="1.0"), self.row("Big", "OK1", ms="9.0")]

        self.assertEqual([r[2] for r in mw.keep_scanned(rows)], ["Big", "Small"])

    def test_a_short_line_is_skipped(self):
        self.assertEqual(mw.keep_scanned(["A.B\tRun"]), [])

    def test_own_explicit_cctor_is_dropped_everywhere_and_beforefieldinit_only_for_taom(self):
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1", own="2", assembly="TaleWorlds.Core.dll")]), [])
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1", own="1", assembly="TaleWorlds.Core.dll")]), [("TaleWorlds.Core", "A.B", "Run", 1.0)])
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1", own="1", assembly="TAOM.dll")]), [])
        self.assertEqual(mw.keep_scanned([self.row("Run", "OK1", own="1", assembly="TAOM.Client.dll")]), [])

    def test_allow_list_keeps_allowed_hits_and_never_allows_unknowns(self):
        rows = [
            self.row("Allowed", "OK1", hits="X.Y:1"),
            self.row("Mixed", "OK1", hits="X.Y:1,Z.W:2"),
            self.row("Unknown", "OK1", hits="X.Y:-1"),
        ]

        self.assertEqual(mw.keep_scanned(rows, allowed={"X.Y"}), [("TaleWorlds.Core", "A.B", "Allowed", 1.0)])

    def test_dropped_types_counts_methods_and_ms_largest_first(self):
        rows = [
            self.row("M1", "OK1", hits="Small:1", ms="1.5"),
            self.row("M2", "OK1", hits="Big:2", ms="4.0"),
            self.row("M3", "OK1", hits="Big:2,Allowed:1", ms="3.0"),
            self.row("M4", "NOMETHOD", hits="Big:2", ms="99.0"),
        ]

        self.assertEqual(mw.dropped_types(rows, allowed={"Allowed"}), [("Big", 2, 7.0), ("Small", 1, 1.5)])


class AllowListTests(unittest.TestCase):
    def test_missing_file_returns_empty_set(self):
        with tempfile.TemporaryDirectory() as d:
            self.assertEqual(mw.read_allow_list(Path(d) / "map_warmup_allow.txt"), set())

    def test_reads_type_and_reason_and_skips_comments(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "map_warmup_allow.txt"
            path.write_text("# header\n\nTAOM.Foo\tpure constants\nTAOM.Bar\tstatic lookup table\n", encoding="utf-8")

            self.assertEqual(mw.read_allow_list(path), {"TAOM.Foo", "TAOM.Bar"})

    def test_line_without_reason_raises(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "map_warmup_allow.txt"
            path.write_text("TAOM.Foo\n", encoding="utf-8")

            with self.assertRaises(ValueError):
                mw.read_allow_list(path)

    def test_line_with_blank_reason_raises(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "map_warmup_allow.txt"
            path.write_text("TAOM.Foo\t   \n", encoding="utf-8")

            with self.assertRaises(ValueError):
                mw.read_allow_list(path)


class ListFileTests(unittest.TestCase):
    def test_a_list_reads_back_what_was_written_and_skips_its_header(self):
        rows = [("TaleWorlds.Core", "A.B", "Run", 9.5), ("TAOM", "T.U+V", ".ctor", 0.25)]
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "map_warmup.txt"
            path.write_text(mw.format_list(rows), encoding="utf-8")

            self.assertEqual(mw.read_list(path), rows)

    def test_the_header_is_comment_lines_only(self):
        self.assertTrue(all(line.startswith("#") for line in mw.HEADER.splitlines()))

    def test_a_line_has_four_tab_separated_fields(self):
        line = mw.format_list([("TaleWorlds.Core", "A.B", "Run", 9.5)]).splitlines()[-1]

        self.assertEqual(line, "TaleWorlds.Core\tA.B\tRun\t9.50")


class MainTests(unittest.TestCase):
    def test_make_needs_an_explicit_out(self):
        with self.assertRaises(SystemExit):
            mw.build_parser().parse_args(["make", "--recording", "a.pickle", "a", "--recording", "b.pickle", "b"])

    def test_refilter_rewrites_the_list_with_only_the_rows_the_filter_clears(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "list.txt"
            path.write_text(mw.format_list([("TaleWorlds.Core", "A.B", "Keep", 5.0), ("TaleWorlds.Core", "A.B", "Gone", 4.0)]), encoding="utf-8")
            scan = ["A.B\tKeep\tOK1\t\t5.0000\t0\tTaleWorlds.Core.dll", "A.B\tGone\tNOMETHOD\t\t4.0000\t\t"]

            with mock.patch.object(mw, "run_scan", return_value=scan) as run, mock.patch.object(mw, "ensure_exists"):
                code = mw.main(["refilter", "--out", str(path)])

            self.assertEqual(code, 0)
            self.assertEqual(mw.read_list(path), [("TaleWorlds.Core", "A.B", "Keep", 5.0)])
            self.assertEqual(run.call_args[0][0], [("A.B", "Keep", 5.0), ("A.B", "Gone", 4.0)])

    def test_a_failed_filter_leaves_the_list_untouched(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "list.txt"
            before = mw.format_list([("TaleWorlds.Core", "A.B", "Keep", 5.0)])
            path.write_text(before, encoding="utf-8")

            with mock.patch.object(mw, "run_scan", side_effect=RuntimeError("no pwsh")), mock.patch.object(mw, "ensure_exists"):
                code = mw.main(["refilter", "--out", str(path)])

            self.assertEqual(code, 2)
            self.assertEqual(path.read_text(encoding="utf-8"), before)

    def test_an_empty_filter_result_is_refused_not_written_as_an_empty_list(self):
        # An empty list switches the warm-up off. A filter run that found nothing is a fault, not a wish.
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "list.txt"
            before = mw.format_list([("TaleWorlds.Core", "A.B", "Keep", 5.0)])
            path.write_text(before, encoding="utf-8")

            with mock.patch.object(mw, "run_scan", return_value=["A.B\tKeep\tNOTYPE\t\t5.0\t\t"]), mock.patch.object(mw, "ensure_exists"):
                code = mw.main(["refilter", "--out", str(path)])

            self.assertEqual(code, 2)
            self.assertEqual(path.read_text(encoding="utf-8"), before)

    def test_refilter_reads_allow_list_beside_list_and_prints_dropped_types(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "map_warmup.txt"
            (Path(d) / "map_warmup_allow.txt").write_text("TAOM.Safe\tconstants only\n", encoding="utf-8")
            path.write_text(mw.format_list([("TAOM", "TAOM.Safe", "Run", 5.0), ("TAOM", "TAOM.Drop", "Work", 4.5)]), encoding="utf-8")
            scan = [
                "TAOM.Safe\tRun\tOK1\tTAOM.Safe:1\t5.0000\t1\tTAOM.dll",
                "TAOM.Drop\tWork\tOK1\tTAOM.Drop:1\t4.5000\t1\tTAOM.dll",
            ]
            out = io.StringIO()

            with mock.patch.object(mw, "run_scan", return_value=scan), mock.patch.object(mw, "ensure_exists"), mock.patch("sys.stdout", out):
                code = mw.main(["refilter", "--out", str(path)])

            self.assertEqual(code, 0)
            self.assertEqual(mw.read_list(path), [("TAOM", "TAOM.Safe", "Run", 5.0)])
            printed = out.getvalue()
            self.assertIn("TAOM.Drop", printed)
            self.assertIn("1 methods", printed)
            self.assertIn("4.50 ms", printed)

    def test_missing_or_broken_input_files_exit_2_with_one_line_no_traceback(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            good_run = root / "good_run"
            good_run.mkdir()
            (good_run / "rgl_log_1.txt").write_text("[12:00:30.000] Before Daily tick\n", encoding="utf-8")
            good_pkl = root / "good.pickle"
            with open(good_pkl, "wb") as f:
                pickle.dump(recording([(20, 7, 1, "A.B.Run", 1.0)]), f)
            bad_pkl = root / "bad.pickle"
            bad_pkl.write_bytes(b"not a pickle")
            empty_run = root / "empty_run"
            empty_run.mkdir()
            bad_list = root / "bad_list.txt"
            bad_list.write_text("only_two\tcolumns\n", encoding="utf-8")
            out_list = root / "out.txt"

            cases = [
                ["make", "--recording", str(root / "missing.pickle"), str(good_run), "--recording", str(good_pkl), str(good_run), "--out", str(out_list)],
                ["make", "--recording", str(bad_pkl), str(good_run), "--recording", str(good_pkl), str(good_run), "--out", str(out_list)],
                ["make", "--recording", str(good_pkl), str(empty_run), "--recording", str(good_pkl), str(good_run), "--out", str(out_list)],
                ["refilter", "--list", str(root / "missing.txt"), "--out", str(out_list)],
                ["refilter", "--list", str(bad_list), "--out", str(out_list)],
            ]
            for argv in cases:
                err = io.StringIO()
                with mock.patch.object(mw, "ensure_exists"), mock.patch("sys.stderr", err):
                    code = mw.main(argv)
                lines = err.getvalue().strip().splitlines()
                self.assertEqual(code, 2, argv)
                self.assertEqual(len(lines), 1, (argv, lines))
                self.assertNotIn("Traceback", lines[0])

    def test_load_recording_closes_the_pickle_file(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            pkl = root / "rec.pickle"
            with open(pkl, "wb") as f:
                pickle.dump(recording([(20, 7, 1, "A.B.Run", 1.0)]), f)
            (root / "rgl_log_1.txt").write_text("[12:00:30.000] Before Daily tick\n[12:01:00.000] Before Daily tick\n", encoding="utf-8")
            opened = []
            real_open = open

            def track_open(file, *args, **kwargs):
                handle = real_open(file, *args, **kwargs)
                if Path(file) == pkl:
                    opened.append(handle)
                return handle

            with mock.patch("builtins.open", side_effect=track_open):
                ms = mw.load_recording(str(pkl), str(root))

            self.assertAlmostEqual(ms["A.B.Run"], 1.0, places=3)
            self.assertEqual(len(opened), 1)
            self.assertTrue(opened[0].closed)


class ExtractTests(unittest.TestCase):
    def test_read_utf16z_reads_terminated_string_and_stops_at_end_of_payload(self):
        self.assertEqual(mw.read_utf16z("Ab\0".encode("utf-16le"), 0), ("Ab", 6))
        self.assertEqual(mw.read_utf16z(b"\0\0", 0), ("", 2))
        with self.assertRaises(ValueError):
            mw.read_utf16z("Ab".encode("utf-16le"), 0)
        with self.assertRaises(ValueError):
            mw.read_utf16z(b"A\0\0", 0)
        with self.assertRaises(ValueError):
            mw.read_utf16z(b"A\0\0\0", 6)

    def test_parse_method_load_reads_valid_payload_and_reports_broken_one(self):
        payload = struct.pack("<QQQI8x", 99, 0, 0x1000, 32) + "Ns.T\0Run\0".encode("utf-16le")
        self.assertEqual(mw.parse_method_load(payload), (99, 0x1000, 32, "Ns.T.Run"))
        with self.assertRaises(ValueError):
            mw.parse_method_load(b"\0" * 20)
        with self.assertRaises(ValueError):
            mw.parse_method_load(struct.pack("<QQQI8x", 99, 0, 0x1000, 32) + "Ns.T".encode("utf-16le"))

    @unittest.skipUnless(sys.platform == "win32", "extract uses Windows advapi32")
    def test_extract_nonzero_processtrace_fails_before_writing_pickle_and_closes_handle(self):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d) / "out.pickle"
            advapi = mock.MagicMock()
            advapi.OpenTraceW.return_value = 42
            advapi.ProcessTrace.return_value = 87

            with mock.patch("ctypes.WinDLL", return_value=advapi), self.assertRaises(OSError):
                mw.extract_recording(d, str(out), 123)

            advapi.CloseTrace.assert_called_once_with(42)
            self.assertFalse(out.exists())

    @unittest.skipUnless(sys.platform == "win32", "extract uses Windows advapi32")
    def test_extract_closes_handle_in_finally_when_processtrace_raises(self):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d) / "out.pickle"
            advapi = mock.MagicMock()
            advapi.OpenTraceW.return_value = 42
            advapi.ProcessTrace.side_effect = RuntimeError("boom")

            with mock.patch("ctypes.WinDLL", return_value=advapi), self.assertRaises(RuntimeError):
                mw.extract_recording(d, str(out), 123)

            advapi.CloseTrace.assert_called_once_with(42)
            self.assertFalse(out.exists())

    @unittest.skipUnless(sys.platform == "win32", "extract uses Windows advapi32")
    def test_extract_only_dxgi_provider_counts_as_present(self):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d) / "out.pickle"
            advapi = mock.MagicMock()
            advapi.OpenTraceW.return_value = 42
            header = struct.Struct("<HHHHIIq16sHBBBBHQ")
            other_prov = uuid.UUID("11111111-2222-3333-4444-555555555555").bytes_le
            dxgi_prov = uuid.UUID("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9").bytes_le

            def emit_events(*_args):
                buf = advapi.OpenTraceW.call_args[0][0]
                cb_ptr = struct.unpack_from("<Q", buf, 424)[0]
                cb = ctypes.WINFUNCTYPE(None, ctypes.c_void_p)(cb_ptr)
                for prov, sec in ((other_prov, 100), (dxgi_prov, 200)):
                    ts = (11644473600 + sec) * 10_000_000
                    raw = header.pack(56, 0, 0, 0, 7, 123, ts, prov, 42, 0, 0, 0, 1, 0, 0)
                    ev = ctypes.create_string_buffer(raw, len(raw))
                    cb(ctypes.addressof(ev))
                return 0

            advapi.ProcessTrace.side_effect = emit_events
            with mock.patch("ctypes.WinDLL", return_value=advapi):
                mw.extract_recording(d, str(out), 123)

            with open(out, "rb") as f:
                data = pickle.load(f)
            self.assertEqual(len(data["present"]), 1)
            self.assertAlmostEqual(data["present"][0][0], 200.0, places=3)
            self.assertEqual(data["present"][0][1], 7)

    @unittest.skipUnless(sys.platform == "win32", "extract uses Windows advapi32")
    def test_extract_opentrace_or_processtrace_error_exits_2_and_writes_no_file(self):
        for open_rv, proc_rv in ((0xFFFFFFFFFFFFFFFF, 0), (42, 87)):
            with tempfile.TemporaryDirectory() as d:
                out = Path(d) / "out.pickle"
                advapi = mock.MagicMock()
                advapi.OpenTraceW.return_value = open_rv
                advapi.ProcessTrace.return_value = proc_rv
                err = io.StringIO()

                with mock.patch("ctypes.WinDLL", return_value=advapi), mock.patch("sys.stderr", err):
                    code = mw.main(["extract", d, str(out), "123"])

                self.assertEqual(code, 2)
                self.assertFalse(out.exists())
                self.assertEqual(len(err.getvalue().strip().splitlines()), 1)


FIXTURE = """
using System;
public static class WithInitialiser { public static readonly int Value = Compute(); static int Compute() { return 7; } }
public static class WithPreciseConstructor { public static int Value; static WithPreciseConstructor() { Value = 3; } }
public static class NoInitialiser { public static int Value; }
public static class GenericWithInitialiser<T> { public static readonly int Value = Compute(); static int Compute() { return 7; } }
public static class GenericNoInitialiser<T> { public static int Value; }
public class GenericType<T> { public int Run() { return 1; } }
public class OwnPrecise { public static int Value; static OwnPrecise() { Value = 1; } public int Run() { return 1; } }
public class OwnBeforeFieldInit { public static readonly int Value = Compute(); static int Compute() { return 1; } public int Run() { return 1; } }
public static class Callees
{
    public static int SmallGetter() { return WithInitialiser.Value; }
    public static int MiddleGetter() { return SmallGetter(); }
    public static int BigGetter(int x)
    {
        int a = x + 1;
        int b = a * 3 + x;
        int c = b * 5 + a;
        int d = c * 7 + b;
        int e = d * 11 + c;
        int f = e * 13 + d;
        return f + WithInitialiser.Value;
    }
}
public class Subject
{
    public int ReadsInitialised() { return WithInitialiser.Value; }
    public int WritesPrecise() { WithPreciseConstructor.Value = 1; return 0; }
    public int ReadsPlain() { return NoInitialiser.Value; }
    public int NoStatics() { return 1; }
    public int GenericMethod<T>(T x) { return 1; }
    public int Overloaded(int a) { return a; }
    public int Overloaded(string s) { return WithInitialiser.Value; }
    public int Lambda() { Func<int> f = () => NoInitialiser.Value; return f(); }
    public int CallsSmallGetter() { return Callees.SmallGetter(); }
    public int CallsBigGetter() { return Callees.BigGetter(1); }
    public int CallsTwoLevels() { return Callees.MiddleGetter(); }
    public int ReadsGenericInitialised() { return GenericWithInitialiser<int>.Value; }
    public int ReadsGenericPlain() { return GenericNoInitialiser<int>.Value; }
}
"""

ENGINE_FIXTURE = """
public class EngineOwnPrecise { public static int Value; static EngineOwnPrecise() { Value = 1; } public int Run() { return 1; } }
public class EngineOwnBeforeFieldInit
{
    public static readonly int Value = Compute();
    static int Compute() { return 1; }
    public int Run() { return 1; }
}
"""


@unittest.skipUnless(sys.platform == "win32" and shutil.which("pwsh") and shutil.which("powershell"),
                     "needs Windows PowerShell (builds the .NET Framework fixture) and PowerShell 7 (runs the filter)")
class IlScanTests(unittest.TestCase):
    """The real filter over a small assembly built here: one method for each rule it owns."""

    @classmethod
    def setUpClass(cls):
        cls.dir = tempfile.mkdtemp()
        taom = Path(cls.dir) / "taom"
        game = Path(cls.dir) / "game" / "bin" / "Win64_Shipping_Client"
        taom.mkdir()
        game.mkdir(parents=True)
        source = Path(cls.dir) / "fixture.cs"
        source.write_text(FIXTURE, encoding="utf-8")
        build = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
                                "Add-Type -Path '%s' -OutputAssembly '%s' -OutputType Library" % (source, taom / "TAOM.dll")],
                               capture_output=True, text=True)
        if build.returncode != 0:
            raise RuntimeError("the fixture did not build: " + build.stderr[-400:])
        shutil.copy(taom / "TAOM.dll", taom / "TAOM.Client.dll")
        engine_source = Path(cls.dir) / "engine_fixture.cs"
        engine_source.write_text(ENGINE_FIXTURE, encoding="utf-8")
        engine_build = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
                                       "Add-Type -Path '%s' -OutputAssembly '%s' -OutputType Library" % (engine_source, game / "TaleWorlds.Fake.dll")],
                                      capture_output=True, text=True)
        if engine_build.returncode != 0:
            raise RuntimeError("the engine fixture did not build: " + engine_build.stderr[-400:])
        cls.taom, cls.game = taom, Path(cls.dir) / "game"

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.dir, ignore_errors=True)

    def scan(self, *pairs):
        rows = [(t, m, 1.0) for t, m in pairs]
        with tempfile.TemporaryDirectory() as scratch:
            lines = mw.run_scan(rows, str(self.game), self.taom, scratch)
        return {(c[0], c[1]): (c[2], c[3]) for c in (line.split("	") for line in lines)}

    def test_each_rule_on_its_own_method(self):
        got = self.scan(("Subject", "ReadsInitialised"), ("Subject", "WritesPrecise"), ("Subject", "ReadsPlain"),
                        ("Subject", "NoStatics"), ("Subject", "GenericMethod"), ("GenericType`1", "Run"),
                        ("Subject", "Lambda"), ("Subject", "Missing"), ("Gone", "Run"))

        self.assertEqual(got[("Subject", "ReadsInitialised")], ("OK1", "WithInitialiser:1"))
        self.assertEqual(got[("Subject", "WritesPrecise")], ("OK1", "WithPreciseConstructor:2"))
        self.assertEqual(got[("Subject", "ReadsPlain")], ("OK1", ""))
        self.assertEqual(got[("Subject", "NoStatics")], ("OK1", ""))
        self.assertEqual(got[("Subject", "GenericMethod")][0], "GENERIC")
        self.assertEqual(got[("GenericType`1", "Run")][0], "GENERIC")
        self.assertEqual(got[("Subject", "Lambda")], ("OK1", ""), "a lambda that reads a plain static is clean")
        self.assertEqual(got[("Subject", "Missing")][0], "NOMETHOD")
        self.assertEqual(got[("Gone", "Run")][0], "NOTYPE")

    def test_own_type_callees_and_constructed_generics(self):
        got = self.scan(
            ("OwnPrecise", "Run"), ("OwnBeforeFieldInit", "Run"),
            ("EngineOwnPrecise", "Run"), ("EngineOwnBeforeFieldInit", "Run"),
            ("Subject", "CallsSmallGetter"), ("Subject", "CallsBigGetter"), ("Subject", "CallsTwoLevels"),
            ("Subject", "ReadsGenericInitialised"), ("Subject", "ReadsGenericPlain"),
        )

        self.assertEqual(got[("OwnPrecise", "Run")], ("OK1", "OwnPrecise:2"))
        self.assertEqual(got[("OwnBeforeFieldInit", "Run")], ("OK1", "OwnBeforeFieldInit:1"))
        self.assertEqual(got[("EngineOwnPrecise", "Run")], ("OK1", "EngineOwnPrecise:2"))
        self.assertEqual(got[("EngineOwnBeforeFieldInit", "Run")], ("OK1", ""))
        self.assertEqual(got[("Subject", "CallsSmallGetter")], ("OK1", "WithInitialiser:1"))
        self.assertEqual(got[("Subject", "CallsBigGetter")], ("OK1", ""))
        self.assertEqual(got[("Subject", "CallsTwoLevels")], ("OK1", ""))
        self.assertEqual(got[("Subject", "ReadsGenericInitialised")], ("OK1", "GenericWithInitialiser`1:1"))
        self.assertEqual(got[("Subject", "ReadsGenericPlain")], ("OK1", ""))

    def test_one_overload_that_hits_marks_the_name(self):
        got = self.scan(("Subject", "Overloaded"))

        self.assertEqual(got[("Subject", "Overloaded")], ("OK2", "WithInitialiser:1"))

    def test_the_filter_output_goes_through_keep_scanned_to_the_clean_rows_only(self):
        rows = [("Subject", "NoStatics", 1.0), ("Subject", "ReadsInitialised", 2.0), ("Subject", "GenericMethod", 3.0)]
        with tempfile.TemporaryDirectory() as scratch:
            kept = mw.keep_scanned(mw.run_scan(rows, str(self.game), self.taom, scratch))

        self.assertEqual(kept, [("TAOM", "Subject", "NoStatics", 1.0)])

    def test_a_taom_folder_without_both_assemblies_is_an_error_not_an_empty_scan(self):
        empty = Path(self.dir) / "empty"
        empty.mkdir(exist_ok=True)

        with tempfile.TemporaryDirectory() as scratch, self.assertRaises(RuntimeError):
            mw.run_scan([("Subject", "NoStatics", 1.0)], str(self.game), empty, scratch)

    def test_an_unreadable_non_native_dll_fails_the_scan_while_a_native_image_is_skipped(self):
        with tempfile.TemporaryDirectory() as d:
            bad_bin = Path(d) / "bad" / "bin" / "Win64_Shipping_Client"
            bad_bin.mkdir(parents=True)
            (bad_bin / "TaleWorlds.Broken.dll").write_bytes(b"not a valid pe image")
            with tempfile.TemporaryDirectory() as scratch, self.assertRaises(RuntimeError):
                mw.run_scan([("Subject", "NoStatics", 1.0)], str(Path(d) / "bad"), self.taom, scratch)

            native_dll = Path(os.environ.get("SystemRoot", r"C:\Windows")) / "System32" / "version.dll"
            if native_dll.exists():
                good_bin = Path(d) / "good" / "bin" / "Win64_Shipping_Client"
                good_bin.mkdir(parents=True)
                shutil.copy(native_dll, good_bin / "TaleWorlds.Native.dll")
                with tempfile.TemporaryDirectory() as scratch:
                    lines = mw.run_scan([("Subject", "NoStatics", 1.0)], str(Path(d) / "good"), self.taom, scratch)
                self.assertEqual(len(lines), 1)


if __name__ == "__main__":
    unittest.main()
