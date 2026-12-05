#!/usr/bin/env python3
"""Tests for fetch_crash_report.py (#1757): the code check, the access header, the safe unpack of a player's zip,
the engine build check, and the whole run with a fake server and a fake triage runner. Pure stdlib, no network."""
import contextlib
import http.client
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
import urllib.error
import urllib.request
import zipfile
from pathlib import Path
from unittest import mock

_TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(_TESTS_DIR))
if _TESTS_DIR not in sys.path:
    sys.path.insert(0, _TESTS_DIR)

import fetch_crash_report as fcr  # noqa: E402
from test_native_crash_triage_dump import DumpBuilder, FAULT_RVA, MOD_BASE, MOD_SIZE, TID  # noqa: E402


def make_zip(entries):
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as z:
        for name, data in entries.items():
            z.writestr(name, data)
    return buffer.getvalue()


class FakeResponse(io.BytesIO):
    def __init__(self, data, status=200, headers=None):
        super().__init__(data)
        self.status = status
        self.headers = headers or {}

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()


class FakeOpener:
    """Answers each URL from a dict: bytes for 200, an int for an HTTP error status, an Exception, or a FakeResponse."""

    def __init__(self, answers):
        self.answers = answers
        self.requests = []

    def __call__(self, request, timeout=None):
        self.requests.append(request)
        answer = self.answers.get(request.full_url, 404)
        if isinstance(answer, BaseException):
            raise answer
        if isinstance(answer, int):
            raise urllib.error.HTTPError(request.full_url, answer, "error", {}, None)
        if isinstance(answer, FakeResponse):
            return answer
        return FakeResponse(answer)


class ParseCodeTests(unittest.TestCase):
    def test_accepts_the_server_alphabet_in_any_case(self):
        self.assertEqual(fcr.parse_code("cr-7kq2m"), "CR-7KQ2M")
        self.assertEqual(fcr.parse_code(" CR-ZZZZZ "), "CR-ZZZZZ")

    def test_refuses_letters_the_server_never_uses(self):
        for bad in ("CR-7KQ2", "CR-7KQ2MM", "CR-0KQ2M", "CR-1KQ2M", "CR-IKQ2M", "CR-LKQ2M", "CR-OKQ2M", "7KQ2M", ""):
            self.assertIsNone(fcr.parse_code(bad), bad)


class AccessTests(unittest.TestCase):
    def test_the_admin_key_wins_when_it_is_set(self):
        headers = fcr.access_headers({"TAOM_REPORTS_ADMIN_KEY": "k"}, gh_token=lambda: "gho_x")
        self.assertEqual(headers, {"X-Admin-Key": "k"})

    def test_a_github_login_is_the_default(self):
        self.assertEqual(fcr.access_headers({}, gh_token=lambda: "gho_abc"), {"Authorization": "Bearer gho_abc"})

    def test_no_access_at_all_is_an_error(self):
        with self.assertRaises(fcr.NoAccess):
            fcr.access_headers({}, gh_token=lambda: None)

    def test_invalid_header_characters_raise_without_leaking_value(self):
        with self.assertRaises(fcr.NoAccess) as ctx:
            fcr.access_headers({"TAOM_REPORTS_ADMIN_KEY": "a\r\nb"}, gh_token=lambda: None)
        self.assertIn("TAOM_REPORTS_ADMIN_KEY", str(ctx.exception))
        self.assertNotIn("a\r\nb", str(ctx.exception))
        with self.assertRaises(fcr.NoAccess) as ctx:
            fcr.access_headers({}, gh_token=lambda: "gho_secret\r\nval")
        self.assertIn("gh auth token", str(ctx.exception))
        self.assertNotIn("gho_secret", str(ctx.exception))


class DownloadTests(unittest.TestCase):
    def test_truncated_download_raises_and_leaves_no_files(self):
        url = "https://reports.example/crash/CR-7KQ2M"
        opener = FakeOpener({url: FakeResponse(b"abc", headers={"Content-Length": "100"})})
        with tempfile.TemporaryDirectory() as tmp:
            target = Path(tmp) / "CR-7KQ2M.zip"
            with self.assertRaises(OSError) as ctx:
                fcr.download(url, {}, target, opener=opener)
            self.assertIn("truncated", str(ctx.exception))
            self.assertFalse(target.exists())
            self.assertFalse(target.with_suffix(target.suffix + ".part").exists())

    def test_http_error_is_closed_before_returning_code(self):
        url = "https://reports.example/crash/CR-7KQ2M"
        fp = io.BytesIO(b"nope")
        err = urllib.error.HTTPError(url, 404, "Not Found", {}, fp)
        with tempfile.TemporaryDirectory() as tmp:
            status = fcr.download(url, {}, Path(tmp) / "CR-7KQ2M.zip", opener=FakeOpener({url: err}))
        self.assertEqual(status, 404)
        self.assertTrue(fp.closed)

    def test_no_redirect_handler_returns_none(self):
        req = urllib.request.Request("https://reports.example/crash/CR-7KQ2M", headers={"X-Admin-Key": "k"})
        self.assertIsNone(fcr.NoRedirectHandler().redirect_request(req, None, 302, "Found", {}, "https://other.example/"))


class SafeExtractTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def extract(self, entries, max_total=10_000_000):
        path = self.root / "in.zip"
        path.write_bytes(make_zip(entries))
        out = self.root / "out"
        out.mkdir()
        return out, fcr.safe_extract(path, out, max_total=max_total)

    def test_keeps_the_pc_layout(self):
        out, result = self.extract({"game/Logs/taom_debug_a.log": b"x", "programdata/logs/rgl_log_1.txt": b"y"})
        self.assertEqual((out / "game" / "Logs" / "taom_debug_a.log").read_bytes(), b"x")
        self.assertEqual((out / "programdata" / "logs" / "rgl_log_1.txt").read_bytes(), b"y")
        self.assertEqual(result.skipped, [])

    def test_never_writes_outside_the_folder(self):
        # zipfile turns a backslash into "/" on Windows, so "..\\evil2.txt" arrives as "../evil2.txt".
        bad = ["../evil.txt", "/abs.txt", "C:/drive.txt", "game/../../up.txt", "..\\evil2.txt", ""]
        out, result = self.extract({name or "x/": b"z" for name in bad} | {"ok.txt": b"fine"})
        self.assertEqual((out / "ok.txt").read_bytes(), b"fine")
        self.assertFalse((self.root / "evil.txt").exists())
        self.assertFalse((self.root / "up.txt").exists())
        self.assertFalse((self.root / "evil2.txt").exists())
        for name in ("../evil.txt", "/abs.txt", "C:/drive.txt", "game/../../up.txt"):
            self.assertIn(name, result.skipped, name)

    def test_stops_at_the_size_cap(self):
        out, result = self.extract({"a.bin": b"a" * 600, "b.bin": b"b" * 600}, max_total=1000)
        self.assertTrue((out / "a.bin").exists())
        self.assertFalse((out / "b.bin").exists())
        self.assertIn("b.bin", result.skipped)

    def test_skips_names_the_os_refuses(self):
        probe = self.root / "probe?.tmp"
        try:
            probe.write_bytes(b"")
        except OSError:
            pass
        else:
            probe.unlink(missing_ok=True)
            self.skipTest("this filesystem accepts '?' in file names")
        out, result = self.extract({"game/Logs/a?.log": b"bad", "dump.dmp": b"MDMP"})
        self.assertEqual((out / "dump.dmp").read_bytes(), b"MDMP")
        self.assertTrue(any(s.startswith("game/Logs/a?.log (") and s.endswith(")") for s in result.skipped), result.skipped)


class EngineBuildTests(unittest.TestCase):
    def test_same_and_different_and_missing(self):
        with tempfile.TemporaryDirectory() as tmp:
            dll = Path(tmp) / "TaleWorlds.Native.dll"
            dll.write_bytes(b"engine")
            same = fcr.file_sha256(dll)
            self.assertIn("same engine build", fcr.engine_build_note({"nativeDllSha256": same}, dll))
            self.assertIn("DIFFERENT engine build", fcr.engine_build_note({"nativeDllSha256": "00" * 32}, dll))
            self.assertIn("no engine hash", fcr.engine_build_note({}, dll))
            self.assertIn("not found", fcr.engine_build_note({"nativeDllSha256": same}, Path(tmp) / "none.dll"))


class TriageTests(unittest.TestCase):
    def test_default_triage_decodes_non_ascii_module_path(self):
        with tempfile.TemporaryDirectory() as tmp:
            dump = Path(tmp) / "cjk.dmp"
            builder = DumpBuilder()
            builder.add_modules([(MOD_BASE, MOD_SIZE, r"D:\游戏\Other.dll")])
            builder.add_exception(TID, 0xC0000005, MOD_BASE + FAULT_RVA, (0, 0x24C))
            builder.write(dump)
            with mock.patch.dict(os.environ, {"PYTHONIOENCODING": "utf-8"}):
                out_utf8 = fcr.default_triage(dump)
            self.assertIn("游戏", out_utf8)
            self.assertIn("faulting module", out_utf8)
            env_without = {k: v for k, v in os.environ.items() if k != "PYTHONIOENCODING"}
            with mock.patch.dict(os.environ, env_without, clear=True):
                out_plain = fcr.default_triage(dump)
            self.assertIn("游戏", out_plain)
            self.assertIn("faulting module", out_plain)

    def test_default_triage_marks_nonzero_exit(self):
        with tempfile.TemporaryDirectory() as tmp:
            bad = Path(tmp) / "bad.dmp"
            bad.write_bytes(b"not a minidump")
            self.assertIn("[triage exit 1]", fcr.default_triage(bad))


class RunTests(unittest.TestCase):
    def test_downloads_unpacks_summarises_and_triages_each_dump(self):
        code = "CR-7KQ2M"
        summary = {"gameVersion": "v1.5.7", "taomVersion": "v2.0.43", "crashLine": "Exception code: c0000005",
                   "dropped": [{"name": "game/Logs/taom_debug_old.log", "reason": "over the size budget"}]}
        report = make_zip({
            "taom_crash_summary.json": json.dumps(summary),
            "player-notes.txt": "I was in a siege",
            "programdata/crashes/2026-12-04_21.00.00/dump.dmp": b"MDMP" + b"\0" * 60,
            "game/Logs/taom_debug_2026-12-04_20-00-00.log": "line",
        })
        full = make_zip({"dump.dmp": b"MDMP" + b"\1" * 60})
        base = "https://reports.example"
        opener = FakeOpener({f"{base}/crash/{code}": report, f"{base}/crash/{code}/dump": full})
        triaged = []

        def runner(dump_path):
            triaged.append(Path(dump_path))
            return "exception c0000005 in TaleWorlds.Native.dll"

        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={"Authorization": "Bearer t"}, opener=opener,
                         full=True, triage=runner, native_dll=Path(tmp) / "none.dll", say=lines.append)
            self.assertEqual(rc, 0)
            folder = out / code
            self.assertTrue((folder / "game" / "Logs" / "taom_debug_2026-12-04_20-00-00.log").exists())
            small = folder / "programdata" / "crashes" / "2026-12-04_21.00.00" / "dump.dmp"
            self.assertTrue(small.exists())
            self.assertTrue((folder / "full-dump" / "dump.dmp").exists())
            self.assertEqual(sorted(p.name for p in triaged), ["dump.dmp", "dump.dmp"])
            self.assertTrue(small.with_name("dump.dmp.triage.txt").exists())
            self.assertFalse((folder / f"{code}.zip").exists(), "the downloaded zip is removed after the unpack")
        text = "\n".join(lines)
        self.assertIn("Exception code: c0000005", text)
        self.assertIn("I was in a siege", text)
        self.assertIn("taom_debug_old.log", text)
        self.assertIn("Bearer t", opener.requests[0].headers.get("Authorization"))
        self.assertNotIn("Bearer t", text, "the token is never printed")

    def test_an_unknown_code_is_exit_1_and_no_full_dump_is_fine(self):
        base = "https://reports.example"
        report = make_zip({"taom_crash_summary.json": "{}"})
        with tempfile.TemporaryDirectory() as tmp:
            lines = []
            rc = fcr.run("CR-22222", Path(tmp), base=base, headers={}, opener=FakeOpener({}), full=False,
                         triage=lambda p: "", native_dll=Path(tmp) / "x.dll", say=lines.append)
            self.assertEqual(rc, 1)
            self.assertIn("CR-22222: the server answered 404", "\n".join(lines))
            self.assertFalse((Path(tmp) / "CR-22222").exists(), "a failed fetch leaves no empty folder")
            kept = Path(tmp) / "CR-44444"
            kept.mkdir()
            (kept / "notes.txt").write_bytes(b"earlier fetch")
            fcr.run("CR-44444", Path(tmp), base=base, headers={}, opener=FakeOpener({}), full=False,
                    triage=lambda p: "", native_dll=Path(tmp) / "x.dll", say=lines.append)
            self.assertTrue((kept / "notes.txt").exists(), "a folder with files stays")
            rc = fcr.run("CR-33333", Path(tmp), base=base, headers={},
                         opener=FakeOpener({f"{base}/crash/CR-33333": report}), full=True,
                         triage=lambda p: "", native_dll=Path(tmp) / "x.dll", say=lines.append)
            self.assertEqual(rc, 0, "a report without a full dump is still a result")
            self.assertIn("no full dump", "\n".join(lines))

    def test_run_reports_triage_nonzero_exit(self):
        code = "CR-7KQ2M"
        report = make_zip({
            "taom_crash_summary.json": "{}",
            "programdata/crashes/2026-12-04_21.00.00/dump.dmp": b"MDMP" + b"\0" * 60,
        })
        base = "https://reports.example"
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={},
                         opener=FakeOpener({f"{base}/crash/{code}": report}), full=False,
                         triage=lambda p: "[stderr]\nbad dump\n[triage exit 2]\n",
                         native_dll=out / "none.dll", say=lines.append)
            self.assertEqual(rc, 0)
        self.assertIn("triage failed (exit 2)", "\n".join(lines))

    def test_skipped_full_dump_is_named_and_keeps_zip(self):
        code = "CR-7KQ2M"
        report = make_zip({"taom_crash_summary.json": "{}"})
        full = make_zip({"dump.dmp": b"MDMP" + b"\0" * 4996})
        base = "https://reports.example"
        opener = FakeOpener({f"{base}/crash/{code}": report, f"{base}/crash/{code}/dump": full})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={}, opener=opener, full=True,
                         triage=lambda p: "", native_dll=out / "none.dll", say=lines.append, max_total=1000)
            self.assertEqual(rc, 0)
            folder = out / code
            full_zip = folder / f"{code}-dump.zip"
            self.assertTrue(full_zip.exists())
            self.assertFalse((folder / f"{code}.zip").exists())
        text = "\n".join(lines)
        self.assertIn("dump.dmp", text)
        self.assertIn("dump not unpacked (over --max-gb or an unsafe name)", text)
        self.assertNotIn("no dump in the report", text)
        self.assertIn(str(full_zip), text)

    def test_triage_file_starts_with_engine_build_note(self):
        code = "CR-7KQ2M"
        report = make_zip({
            "taom_crash_summary.json": json.dumps({"nativeDllSha256": "00" * 32}),
            "programdata/crashes/2026-12-04_21.00.00/dump.dmp": b"MDMP" + b"\0" * 60,
        })
        base = "https://reports.example"
        opener = FakeOpener({f"{base}/crash/{code}": report})
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            dll = out / "TaleWorlds.Native.dll"
            dll.write_bytes(b"engine")
            rc = fcr.run(code, out, base=base, headers={}, opener=opener, full=False,
                         triage=lambda p: "faulting module: TaleWorlds.Native.dll+0x10",
                         native_dll=dll, say=lambda _: None)
            self.assertEqual(rc, 0)
            triage_file = out / code / "programdata" / "crashes" / "2026-12-04_21.00.00" / "dump.dmp.triage.txt"
            content = triage_file.read_text(encoding="utf-8")
            self.assertTrue(content.startswith("engine build: DIFFERENT engine build"), content)
            self.assertIn("faulting module: TaleWorlds.Native.dll+0x10", content)

    def test_failed_full_download_keeps_small_dump_triage_and_cleans_up(self):
        code = "CR-7KQ2M"
        report = make_zip({
            "taom_crash_summary.json": "{}",
            "programdata/crashes/2026-12-04_21.00.00/dump.dmp": b"MDMP" + b"\0" * 60,
        })
        base = "https://reports.example"
        opener = FakeOpener({
            f"{base}/crash/{code}": report,
            f"{base}/crash/{code}/dump": urllib.error.URLError("reset"),
        })
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={}, opener=opener, full=True,
                         triage=lambda p: "small dump triage", native_dll=out / "none.dll", say=lines.append)
            self.assertEqual(rc, 0)
            folder = out / code
            triage_file = folder / "programdata" / "crashes" / "2026-12-04_21.00.00" / "dump.dmp.triage.txt"
            self.assertTrue(triage_file.exists())
            self.assertIn("small dump triage", triage_file.read_text(encoding="utf-8"))
            self.assertEqual(list(folder.rglob("*.zip")), [])
            self.assertEqual(list(folder.rglob("*.part")), [])
        self.assertIn("reset", "\n".join(lines))

    def test_main_maps_network_error_to_exit_1(self):
        with tempfile.TemporaryDirectory() as tmp:
            for exc in (urllib.error.URLError("offline"), TimeoutError("timed out")):
                stderr = io.StringIO()
                with mock.patch.dict(os.environ, {"TAOM_REPORTS_ADMIN_KEY": "k"}):
                    with mock.patch.object(fcr, "run", side_effect=exc):
                        with contextlib.redirect_stderr(stderr):
                            rc = fcr.main(["CR-7KQ2M", "--out", tmp])
                self.assertEqual(rc, 1)
                self.assertTrue(stderr.getvalue().strip())

    def test_malformed_summary_does_not_stop_triage(self):
        code = "CR-7KQ2M"
        report = make_zip({
            "taom_crash_summary.json": "[1]",
            "programdata/crashes/2026-12-04_21.00.00/dump.dmp": b"MDMP" + b"\0" * 60,
        })
        base = "https://reports.example"
        triaged = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={},
                         opener=FakeOpener({f"{base}/crash/{code}": report}), full=False,
                         triage=lambda p: (triaged.append(Path(p)), "ok")[1],
                         native_dll=out / "none.dll", say=lambda _: None)
            self.assertEqual(rc, 0)
            self.assertEqual([p.name for p in triaged], ["dump.dmp"])
            bad_dropped = make_zip({
                "taom_crash_summary.json": json.dumps({
                    "dropped": [1, "bad", {"name": "old.log", "reason": "big"}],
                }),
            })
            lines = []
            rc = fcr.run("CR-88888", out, base=base, headers={},
                         opener=FakeOpener({f"{base}/crash/CR-88888": bad_dropped}), full=False,
                         triage=lambda p: "", native_dll=out / "none.dll", say=lines.append)
            self.assertEqual(rc, 0)
            self.assertIn("old.log", "\n".join(lines))

    def test_control_characters_in_player_text_are_replaced(self):
        code = "CR-7KQ2M"
        report = make_zip({
            "taom_crash_summary.json": json.dumps({
                "crashLine": "bad\x1b[31mred\x07",
                "dropped": [{"name": "a\x9bb.log", "reason": "r\x00"}],
            }),
            "player-notes.txt": "\x1b]0;x\x07",
        })
        base = "https://reports.example"
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            rc = fcr.run(code, out, base=base, headers={},
                         opener=FakeOpener({f"{base}/crash/{code}": report}), full=False,
                         triage=lambda p: "", native_dll=out / "none.dll", say=lines.append)
            self.assertEqual(rc, 0)
        text = "\n".join(lines)
        self.assertIn("player wrote: ?]0;x?", text)
        self.assertIn("crash line: bad?[31mred?", text)
        self.assertIn("a?b.log (r?)", text)
        for ch in ("\x1b", "\x07", "\x9b", "\x00"):
            self.assertNotIn(ch, text)


class CountingResponse(FakeResponse):
    """Tracks how many bytes were read from the stream."""

    def __init__(self, data, status=200, headers=None):
        super().__init__(data, status=status, headers=headers)
        self.bytes_read = 0

    def read(self, size=-1):
        chunk = super().read(size)
        self.bytes_read += len(chunk)
        return chunk


class FakeDeleteOpener:
    """Answers DELETE requests from a dict: dict/bytes for 200, int for HTTPError, Exception, or FakeResponse."""

    def __init__(self, answers):
        self.answers = answers
        self.requests = []

    def __call__(self, request, timeout=None):
        self.requests.append(request)
        answer = self.answers.get(request.full_url, 404)
        if isinstance(answer, BaseException):
            raise answer
        if isinstance(answer, int):
            raise urllib.error.HTTPError(request.full_url, answer, "error", {}, None)
        if isinstance(answer, FakeResponse):
            return answer
        if isinstance(answer, dict):
            return FakeResponse(json.dumps(answer).encode("utf-8"))
        return FakeResponse(answer)


class FakeGh:
    """Records gh_run calls and answers from a dict keyed by argument prefix tuple."""

    def __init__(self, answers):
        self.answers = answers
        self.calls = []

    def __call__(self, args):
        call = list(args)
        self.calls.append(call)
        for length in range(len(call), 0, -1):
            key = tuple(call[:length])
            if key in self.answers:
                return self.answers[key]
        raise AssertionError(f"unexpected gh call: {call!r}")


class DoneTests(unittest.TestCase):
    BASE = "https://reports.example"
    CODE = "CR-7KQ2M"

    def _make_folder(self, root, code=None):
        folder = Path(root) / (code or self.CODE)
        (folder / "sub").mkdir(parents=True)
        (folder / "a.txt").write_bytes(b"0123456789")
        (folder / "sub" / "b.log").write_bytes(b"x" * 25)
        return folder

    def test_dry_run_changes_nothing_and_prints_folder_file_count(self):
        opener = FakeDeleteOpener({})
        gh = FakeGh({})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._make_folder(tmp)
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {"X-Admin-Key": "k"}, opener,
                              "Fixed in abc1234 (#1800)", apply=False, not_planned=False,
                              repo=None, gh_run=gh, say=lines.append)
            self.assertEqual(rc, 0)
            self.assertEqual(opener.requests, [])
            self.assertEqual(gh.calls, [])
            self.assertTrue((folder / "a.txt").exists())
            self.assertTrue((folder / "sub" / "b.log").exists())
            stdout = io.StringIO()
            with mock.patch.dict(os.environ, {}, clear=True):
                with mock.patch.object(fcr, "access_headers", side_effect=AssertionError("no access lookup on dry run")):
                    with mock.patch.object(fcr, "default_gh_run", side_effect=AssertionError("no gh on dry run")):
                        with mock.patch.object(fcr, "DEFAULT_OPENER", side_effect=AssertionError("no HTTP on dry run")):
                            with contextlib.redirect_stdout(stdout):
                                main_rc = fcr.main([self.CODE, "--done", "Fixed in abc1234", "--out", tmp])
            self.assertEqual(main_rc, 0)
            self.assertIn("2 files", stdout.getvalue())
        self.assertIn("2 files", "\n".join(lines))
        self.assertEqual(lines[-1], "dry run: nothing changed; add --apply to do it")

    def test_200_with_repo_closes_matching_comments_tracking_and_deletes_local(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        note = "Fixed in abc1234 (#1800)"
        opener = FakeDeleteOpener({
            url: {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": True}},
        })
        issues = [
            {"number": 1801, "title": f"Siege crash [{self.CODE}]  "},
            {"number": 1700, "title": "Siege crash tracking issue"},
        ]
        gh = FakeGh({
            ("issue", "list"): (0, json.dumps(issues), ""),
            ("issue", "close", "1801"): (0, "", ""),
            ("issue", "view", "1700"): (0, json.dumps({"comments": [{"body": "Same crash as before"}]}), ""),
            ("issue", "comment", "1700"): (0, "", ""),
        })
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._make_folder(tmp)
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {"Authorization": "Bearer t"}, opener,
                              note, apply=True, not_planned=False, repo=None, gh_run=gh, say=lines.append)
            self.assertEqual(rc, 0)
            self.assertFalse(folder.exists())
        self.assertEqual(len(opener.requests), 1)
        req = opener.requests[0]
        self.assertEqual(req.get_method(), "DELETE")
        self.assertEqual(req.full_url, url)
        req_headers = {k.lower(): v for k, v in req.header_items()}
        self.assertEqual(req_headers.get("authorization"), "Bearer t")
        self.assertEqual(req_headers.get("user-agent"), fcr.USER_AGENT)
        expected_text = f"{note}\n\nCleanup of {self.CODE}: its report files are deleted from the report server."
        self.assertEqual(gh.calls, [
            ["issue", "list", "-R", "org/taom", "--state", "open",
             "--search", f'"{self.CODE}" in:title,body,comments', "--json", "number,title", "--limit", "100"],
            ["issue", "close", "1801", "-R", "org/taom", "--reason", "completed", "--comment", expected_text],
            ["issue", "view", "1700", "-R", "org/taom", "--json", "comments"],
            ["issue", "comment", "1700", "-R", "org/taom", "--body", expected_text],
        ])
        self.assertIn("server: the report's issues are in org/taom", lines)
        self.assertIn("issue: closed 1, commented 1, already commented 0", lines)
        self.assertTrue(any(line.startswith(f"deleted {folder} (2 files, ") for line in lines), lines)

    def test_not_planned_closes_with_not_planned_reason(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        note = "Duplicate report"
        opener = FakeDeleteOpener({
            url: {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": False}},
        })
        gh = FakeGh({
            ("issue", "list"): (0, json.dumps([{"number": 1802, "title": f"Crash [{self.CODE}]"}]), ""),
            ("issue", "close", "1802"): (0, "", ""),
        })
        with tempfile.TemporaryDirectory() as tmp:
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, note, apply=True,
                              not_planned=True, repo=None, gh_run=gh, say=lambda _: None)
            self.assertEqual(rc, 0)
        expected_text = f"{note}\n\nCleanup of {self.CODE}: its report files are deleted from the report server."
        self.assertEqual(
            gh.calls[1],
            ["issue", "close", "1802", "-R", "org/taom", "--reason", "not planned", "--comment", expected_text],
        )

    def test_404_with_repo_uses_cli_repo_and_exits_0(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        fp = io.BytesIO(json.dumps({"ok": False, "error": "not found"}).encode("utf-8"))
        opener = FakeDeleteOpener({url: urllib.error.HTTPError(url, 404, "Not Found", {}, fp)})
        gh = FakeGh({
            ("issue", "list"): (0, json.dumps([{"number": 1803, "title": f"Crash [{self.CODE}]"}]), ""),
            ("issue", "close", "1803"): (0, "", ""),
        })
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._make_folder(tmp)
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                              not_planned=False, repo="org/taom", gh_run=gh, say=lambda _: None)
            self.assertEqual(rc, 0)
            self.assertFalse(folder.exists())
        self.assertTrue(fp.closed)
        self.assertEqual(gh.calls[0][3], "org/taom")
        self.assertEqual(gh.calls[1][:5], ["issue", "close", "1803", "-R", "org/taom"])
        self.assertEqual(gh.calls[1][-1], f"Fixed\n\nCleanup of {self.CODE}: the report server has no copy of it left.")

    def test_404_without_repo_stops_before_issue_and_local(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        opener = FakeDeleteOpener({url: 404})
        gh = FakeGh({})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._make_folder(tmp)
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {"Authorization": "Bearer t"}, opener, "Fixed",
                              apply=True, not_planned=False, repo=None, gh_run=gh, say=lines.append)
            self.assertEqual(rc, 1)
            self.assertTrue((folder / "a.txt").exists(), "a 404 may be a refused login: nothing is deleted")
        self.assertEqual(gh.calls, [])
        text = "\n".join(lines)
        self.assertIn("may not read it", text)
        self.assertIn("--repo", text)

    def test_401_and_503_stop_before_gh_and_local_delete(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        for status in (401, 503):
            opener = FakeDeleteOpener({url: status})
            gh = FakeGh({})
            with tempfile.TemporaryDirectory() as tmp:
                folder = self._make_folder(tmp)
                rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                                  not_planned=False, repo="org/taom", gh_run=gh, say=lambda _: None)
                self.assertEqual(rc, 1, status)
                self.assertEqual(gh.calls, [], status)
                self.assertTrue((folder / "a.txt").exists(), status)

    def test_invalid_server_repo_counts_as_null(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        for bad_repo in ("../x", "a/b/c", "owner/..", "owner/name\n", "-bad/name", "", 123):
            opener = FakeDeleteOpener({
                url: {"ok": True, "code": self.CODE, "repo": bad_repo, "deleted": {"report": True, "dump": False}},
            })
            gh = FakeGh({})
            lines = []
            with tempfile.TemporaryDirectory() as tmp:
                rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                                  not_planned=False, repo=None, gh_run=gh, say=lines.append)
                self.assertEqual(rc, 1, bad_repo)
            self.assertEqual(gh.calls, [], bad_repo)
            self.assertIn("no repository known: close the issue by hand, or run again with --repo OWNER/NAME",
                          lines, bad_repo)

    def test_server_repo_wins_over_differing_cli_repo(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        opener = FakeDeleteOpener({
            url: {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": False}},
        })
        gh = FakeGh({("issue", "list"): (0, "[]", "")})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                              not_planned=False, repo="other/repo", gh_run=gh, say=lines.append)
            self.assertEqual(rc, 0)
        self.assertEqual(gh.calls[0][3], "org/taom")
        self.assertIn("org/taom", "\n".join(lines))
        self.assertIn("other/repo", "\n".join(lines))

    def test_symlink_or_junction_local_folder_stays_and_exits_1(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        opener = FakeDeleteOpener({
            url: {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": False}},
        })
        gh = FakeGh({("issue", "list"): (0, "[]", "")})
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            target = root / "real-target"
            target.mkdir()
            (target / "keep.txt").write_bytes(b"safe")
            out = root / "out"
            out.mkdir()
            link = out / self.CODE
            made_junction = False
            try:
                os.symlink(target, link, target_is_directory=True)
            except OSError:
                if os.name == "nt":
                    done = subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(target)],
                                          capture_output=True, text=True, check=False)
                    made_junction = done.returncode == 0 and os.path.lexists(link)
                if not made_junction:
                    self.skipTest("OS refused to create a symlink or junction")
            try:
                rc = fcr.run_done(self.CODE, out, self.BASE, {}, opener, "Fixed", apply=True,
                                  not_planned=False, repo=None, gh_run=gh, say=lambda _: None)
                self.assertEqual(rc, 1)
                self.assertTrue(os.path.lexists(link))
                self.assertTrue((target / "keep.txt").exists())
            finally:
                if made_junction:
                    os.rmdir(link)
                elif os.path.islink(link):
                    link.unlink()

    def test_gh_list_failure_still_deletes_local_and_exits_1(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        opener = FakeDeleteOpener({
            url: {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": False}},
        })
        gh = FakeGh({("issue", "list"): (1, "", "gh failed")})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._make_folder(tmp)
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                              not_planned=False, repo=None, gh_run=gh, say=lines.append)
            self.assertEqual(rc, 1)
            self.assertFalse(folder.exists())
        self.assertEqual(len(gh.calls), 1)
        self.assertIn("server: the report's issues are in org/taom", lines, "the second run needs it for --repo")

    def test_done_with_full_and_bad_notes_refuse_without_sending(self):
        with mock.patch.object(fcr, "DEFAULT_OPENER", side_effect=AssertionError("must not send")):
            with contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit) as ctx:
                    fcr.main([self.CODE, "--done", "Fixed", "--full"])
            self.assertEqual(ctx.exception.code, 2)
            for bad_note in ("", "   ", "x" * 2001):
                with contextlib.redirect_stderr(io.StringIO()):
                    rc = fcr.main([self.CODE, "--done", bad_note, "--apply"])
                self.assertEqual(rc, 2, repr(bad_note[:10]))

    def test_delete_body_over_64kib_is_not_read_past_cap(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        payload = b'{"ok": true, "pad": "' + b"a" * (128 * 1024) + b'"}'
        resp = CountingResponse(payload)
        status, body = fcr.delete_request(url, {"X-Admin-Key": "k"}, opener=FakeDeleteOpener({url: resp}))
        self.assertEqual(status, 200)
        self.assertIsNone(body)
        self.assertEqual(resp.bytes_read, 64 * 1024)
        self.assertTrue(resp.closed)

    def _ok(self, **over):
        body = {"ok": True, "code": self.CODE, "repo": "org/taom", "deleted": {"report": True, "dump": False}}
        body.update(over)
        return body

    def _junction(self, target, link):
        if os.name != "nt":
            self.skipTest("junctions exist on Windows only")
        import _winapi
        _winapi.CreateJunction(str(target), str(link))

    def test_a_200_that_is_not_this_delete_stops_before_issue_and_local(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        answers = {
            "ok false": self._ok(ok=False),
            "other code": self._ok(code="CR-99999"),
            "report not deleted": self._ok(deleted={"report": False, "dump": False}),
            "no deleted block": {"ok": True, "code": self.CODE, "repo": "org/taom"},
            "not JSON": b"<html>a proxy page</html>",
            "empty": b"",
        }
        for name, answer in answers.items():
            opener = FakeDeleteOpener({url: answer})
            gh = FakeGh({})
            lines = []
            with tempfile.TemporaryDirectory() as tmp:
                folder = self._make_folder(tmp)
                rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                                  not_planned=False, repo="org/taom", gh_run=gh, say=lines.append)
                self.assertEqual(rc, 1, name)
                self.assertTrue((folder / "a.txt").exists(), name)
            self.assertEqual(gh.calls, [], name)
            self.assertIn("unexpected answer", "\n".join(lines), name)

    def test_network_errors_stop_before_issue_and_local(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        for error in (urllib.error.URLError("down"), TimeoutError("slow"), ConnectionResetError("reset"),
                      http.client.RemoteDisconnected("closed"), http.client.IncompleteRead(b"")):
            name = type(error).__name__
            opener = FakeDeleteOpener({url: error})
            gh = FakeGh({})
            lines = []
            with tempfile.TemporaryDirectory() as tmp:
                folder = self._make_folder(tmp)
                rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, opener, "Fixed", apply=True,
                                  not_planned=False, repo="org/taom", gh_run=gh, say=lines.append)
                self.assertEqual(rc, 1, name)
                self.assertTrue((folder / "a.txt").exists(), name)
            self.assertEqual(gh.calls, [], name)
            self.assertIn("run the same line again", "\n".join(lines), name)

    def test_an_issue_list_at_the_limit_fails_before_any_issue_is_touched(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        many = [{"number": n, "title": f"Report {n}"} for n in range(1, 101)]
        gh = FakeGh({("issue", "list"): (0, json.dumps(many), "")})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, FakeDeleteOpener({url: self._ok()}), "Fixed",
                              apply=True, not_planned=False, repo=None, gh_run=gh, say=lines.append)
        self.assertEqual(rc, 1)
        self.assertEqual(len(gh.calls), 1, "no close or comment when the list may be cut")
        self.assertIn("by hand", "\n".join(lines))

    def test_a_tracking_issue_that_has_the_cleanup_comment_gets_no_second_one(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        earlier = f"Fixed in abc1234\n\nCleanup of {self.CODE}: its report files are deleted from the report server."
        gh = FakeGh({
            ("issue", "list"): (0, json.dumps([{"number": 1700, "title": "Siege crash tracking issue"}]), ""),
            ("issue", "view", "1700"): (0, json.dumps({"comments": [{"body": earlier}]}), ""),
        })
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, FakeDeleteOpener({url: self._ok()}),
                              "Fixed again", apply=True, not_planned=False, repo=None, gh_run=gh, say=lines.append)
        self.assertEqual(rc, 0)
        self.assertEqual([call[:2] for call in gh.calls], [["issue", "list"], ["issue", "view"]])
        self.assertIn("issue: closed 0, commented 0, already commented 1", lines)

    def test_failed_issue_steps_give_exit_1(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        title = f"Crash [{self.CODE}]"
        tracking = json.dumps([{"number": 1700, "title": "Tracking"}])
        cases = {
            "close fails": ({("issue", "list"): (0, json.dumps([{"number": 1801, "title": title}]), ""),
                             ("issue", "close", "1801"): (1, "", "HTTP 403")}, "failed on org/taom#1801"),
            "view fails": ({("issue", "list"): (0, tracking, ""),
                            ("issue", "view", "1700"): (1, "", "HTTP 502")}, "org/taom#1700"),
            "comment fails": ({("issue", "list"): (0, tracking, ""),
                               ("issue", "view", "1700"): (0, json.dumps({"comments": []}), ""),
                               ("issue", "comment", "1700"): (1, "", "HTTP 403")}, "failed on org/taom#1700"),
            "bad entry": ({("issue", "list"): (0, json.dumps([{"number": "x", "title": title}]), "")},
                          "invalid issue entry"),
            "not a list": ({("issue", "list"): (0, json.dumps({"number": 1}), "")}, "expected a list"),
            "not JSON": ({("issue", "list"): (0, "<html>", "")}, "unparsable JSON"),
        }
        for name, (answers, expected) in cases.items():
            lines = []
            with tempfile.TemporaryDirectory() as tmp:
                rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, FakeDeleteOpener({url: self._ok()}), "Fixed",
                                  apply=True, not_planned=False, repo=None, gh_run=FakeGh(answers), say=lines.append)
            self.assertEqual(rc, 1, name)
            self.assertIn(expected, "\n".join(lines), name)

    def test_main_refuses_before_any_request_without_access_or_with_a_bad_repo(self):
        with mock.patch.object(fcr, "DEFAULT_OPENER", side_effect=AssertionError("must not send")):
            with mock.patch.object(fcr, "access_headers", side_effect=fcr.NoAccess("no key and no gh login")):
                err = io.StringIO()
                with contextlib.redirect_stderr(err):
                    rc = fcr.main([self.CODE, "--done", "Fixed", "--apply"])
                self.assertEqual(rc, 2)
                self.assertIn("no key and no gh login", err.getvalue())
            with mock.patch.object(fcr, "access_headers", side_effect=AssertionError("the repo is checked first")):
                for bad in ("-bad/x", "a/b/c", "../x"):
                    with contextlib.redirect_stderr(io.StringIO()):
                        rc = fcr.main([self.CODE, "--done", "Fixed", f"--repo={bad}", "--apply"])
                    self.assertEqual(rc, 2, bad)

    def test_a_file_in_place_of_the_folder_is_refused_and_the_dry_run_says_so(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            (out / self.CODE).write_bytes(b"a file, not a report folder")
            self.assertEqual(fcr._local_folder_state(out, self.CODE)[0::2], ("refuse", "not a directory"))
            lines = []
            rc = fcr.run_done(self.CODE, out, self.BASE, {}, FakeDeleteOpener({}), "Fixed", apply=False,
                              not_planned=False, repo=None, gh_run=FakeGh({}), say=lines.append)
            self.assertEqual(rc, 0)
            self.assertIn("would refuse", "\n".join(lines))
            self.assertTrue((out / self.CODE).is_file())

    def test_each_link_guard_refuses_on_its_own(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            target = root / "elsewhere"
            target.mkdir()
            (target / "keep.txt").write_bytes(b"safe")
            out = root / "out"
            out.mkdir()
            link = out / self.CODE
            self._junction(target, link)
            try:
                self.assertEqual(fcr._local_folder_state(out, self.CODE)[0::2], ("refuse", "symlink or junction"))
                with mock.patch.object(fcr, "_is_link_or_junction", return_value=False):
                    state, _folder, detail = fcr._local_folder_state(out, self.CODE)
                self.assertEqual(state, "refuse")
                self.assertIn("resolves outside", detail)
            finally:
                os.rmdir(link)
            self.assertTrue((target / "keep.txt").exists())

    def test_the_file_count_does_not_follow_a_junction_inside_the_folder(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            target = root / "elsewhere"
            target.mkdir()
            (target / "keep.txt").write_bytes(b"not counted")
            folder = root / self.CODE
            folder.mkdir()
            (folder / "a.txt").write_bytes(b"x")
            self._junction(target, folder / "j")
            try:
                self.assertEqual(fcr._folder_stats(folder), (1, 1))
            finally:
                os.rmdir(folder / "j")

    def test_the_repository_compare_ignores_case(self):
        url = f"{self.BASE}/crash/{self.CODE}"
        gh = FakeGh({("issue", "list"): (0, "[]", "")})
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            rc = fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, FakeDeleteOpener({url: self._ok(repo="Org/Taom")}),
                              "Fixed", apply=True, not_planned=False, repo="org/taom", gh_run=gh, say=lines.append)
        self.assertEqual(rc, 0)
        self.assertNotIn("instead of", "\n".join(lines))

    def test_the_dry_run_names_the_server_repository_first(self):
        lines = []
        with tempfile.TemporaryDirectory() as tmp:
            fcr.run_done(self.CODE, Path(tmp), self.BASE, {}, FakeDeleteOpener({}), "Fixed", apply=False,
                         not_planned=False, repo="org/taom", gh_run=FakeGh({}), say=lines.append)
        self.assertIn("the server's repo, else org/taom", "\n".join(lines))


if __name__ == "__main__":
    unittest.main()
