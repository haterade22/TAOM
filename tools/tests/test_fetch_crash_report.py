#!/usr/bin/env python3
"""Tests for fetch_crash_report.py (#1757): the code check, the access header, the safe unpack of a player's zip,
the engine build check, and the whole run with a fake server and a fake triage runner. Pure stdlib, no network."""
import contextlib
import io
import json
import os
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


if __name__ == "__main__":
    unittest.main()
