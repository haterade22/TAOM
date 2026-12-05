#!/usr/bin/env python3
"""Downloads a player's crash report from the report server and unpacks it in the layout of the player's PC (#1757).

The TAOM launcher's "Send crash report" packs the crashed session's files under their PC folders:
  game/Logs/...                    <game>/bin/Win64_Shipping_Client/Logs (the taom_debug logs)
  programdata/logs/...             %ProgramData%/Mount and Blade II Bannerlord/logs (rgl, errors and watchdog logs)
  programdata/crashes/<time>/...   the engine crash folder; dump.dmp there is the small dump (all memory blanked
                                   except the thread stacks, so it keeps its size but zips small)
  taom_crash_summary.json          versions, the TaleWorlds.Native.dll hash, file sizes, files left out
  player-notes.txt                 what the player wrote
This tool downloads <code>, unpacks it into <out>/<code>/, prints the summary, and runs native_crash_triage.py --dump
on each dump it finds, saving the output beside the dump as <dump>.triage.txt. --full also downloads the full dump
when the player sent it, into <out>/<code>/full-dump/. The co-op tools' reports unpack the same way, in their own layout.

Access: a GitHub login the report server approves for TAOM report downloads (`gh auth token`, the default), or the
server's admin key in the TAOM_REPORTS_ADMIN_KEY environment variable. Neither is printed or written to disk.

The zip comes from a player, so it is data: entries that would land outside the folder are skipped, the unpack stops
at --max-gb, and the triage tool runs from this repo with the dump path as an argument.

Usage:
  python tools/fetch_crash_report.py CR-7KQ2M
  python tools/fetch_crash_report.py CR-7KQ2M --full --out E:/Temp/player-crashes
  python tools/fetch_crash_report.py CR-7KQ2M --done "Fixed in abc1234 (#1800)"
  python tools/fetch_crash_report.py CR-7KQ2M --done "Fixed in abc1234 (#1800)" --apply
Exit: 0 done, 1 the server refused, has no such report, or a --done step failed, 2 bad input or no access, 3 crash.
"""
import argparse
import hashlib
import http.client
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
import zipfile
from dataclasses import dataclass, field
from pathlib import Path

BASE = "https://reports.lotraom.com"
DEFAULT_OUT = Path(r"E:\Temp\player-crashes")
CODE = re.compile(r"^CR-[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{5}$")
TOOLS = Path(__file__).resolve().parent
TRIAGE = TOOLS / "native_crash_triage.py"
USER_AGENT = "taom-fetch-crash-report"
CHUNK = 1024 * 1024
CONTROL = re.compile(r"[\x00-\x08\x0b-\x1f\x7f\x9b]")
TRIAGE_EXIT = re.compile(r"(?m)^\[triage exit (-?\d+)\]\s*\Z")
REPO = re.compile(r"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\Z")
MAX_JSON_BODY = 64 * 1024
MAX_NOTE_LEN = 2000
ISSUE_LIMIT = 100
# The second paragraph of every cleanup comment. Its first words mark the comment, so a second run sees it.
DELETED_LINE = "Cleanup of {code}: its report files are deleted from the report server."
GONE_LINE = "Cleanup of {code}: the report server has no copy of it left."


class NoAccess(Exception):
    """Neither an admin key nor a GitHub login is available."""


@dataclass
class Extracted:
    files: list = field(default_factory=list)
    skipped: list = field(default_factory=list)


def parse_code(text):
    """The report code in upper case, or None when it cannot be a server code (no 0, O, 1, I or L)."""
    code = (text or "").strip().upper()
    return code if CODE.match(code) else None


def default_gh_token():
    """The GitHub CLI's token, or None. The token stays in memory."""
    gh = shutil.which("gh")
    if not gh:
        return None
    try:
        done = subprocess.run([gh, "auth", "token", "-h", "github.com"], capture_output=True, text=True, timeout=30)
    except (OSError, subprocess.TimeoutExpired):
        return None
    token = done.stdout.strip()
    return token if done.returncode == 0 and token else None


def parse_repo(value):
    """A valid owner/name GitHub repository, or None."""
    if not isinstance(value, str) or not REPO.fullmatch(value):
        return None
    owner, name = value.split("/", 1)
    # Reject dot segments and leading hyphens that gh would treat as flags.
    if owner in (".", "..") or name in (".", "..") or owner.startswith("-"):
        return None
    return value


def _check_note(note):
    """Returns the stripped note, or None when empty or over MAX_NOTE_LEN characters."""
    if not isinstance(note, str) or len(note) > MAX_NOTE_LEN:
        return None
    cleaned = note.strip()
    return cleaned if cleaned else None


def default_gh_run(args):
    """Runs the GitHub CLI with an argument list (without 'gh'). Returns (returncode, stdout, stderr)."""
    gh = shutil.which("gh")
    if not gh:
        return 1, "", "gh CLI not found on PATH"
    try:
        done = subprocess.run(
            [gh, *args],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=60,
        )
    except (OSError, subprocess.TimeoutExpired) as error:
        return 1, "", str(error)
    return done.returncode, done.stdout or "", done.stderr or ""


def _check_header_value(value, source):
    if not re.fullmatch(r"[!-~]+", value):
        raise NoAccess(f"{source} holds a character that cannot go in an HTTP header")
    return value


def access_headers(environ, gh_token=default_gh_token):
    """The header that opens a report: the admin key when TAOM_REPORTS_ADMIN_KEY is set, else the GitHub login."""
    key = environ.get("TAOM_REPORTS_ADMIN_KEY", "").strip()
    if key:
        return {"X-Admin-Key": _check_header_value(key, "TAOM_REPORTS_ADMIN_KEY")}
    token = gh_token()
    if token:
        return {"Authorization": f"Bearer {_check_header_value(token, 'gh auth token')}"}
    raise NoAccess("no TAOM_REPORTS_ADMIN_KEY and no GitHub login (run: gh auth login -h github.com)")


class NoRedirectHandler(urllib.request.HTTPRedirectHandler):
    """Refuses every redirect so credentials are never sent to another URL."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


DEFAULT_OPENER = urllib.request.build_opener(NoRedirectHandler()).open


def _content_length(response):
    resp_headers = getattr(response, "headers", None)
    if not resp_headers:
        return None
    raw = resp_headers.get("Content-Length")
    if raw is None and isinstance(resp_headers, dict):
        raw = next((v for k, v in resp_headers.items() if k.lower() == "content-length"), None)
    if raw is None:
        return None
    try:
        return int(str(raw).strip())
    except ValueError:
        return None


def download(url, headers, target, opener=None):
    """Streams url to target through a .part file. Returns the HTTP status; on error neither file is left."""
    target = Path(target)
    part = target.with_suffix(target.suffix + ".part")
    if opener is None:
        opener = DEFAULT_OPENER
    request = urllib.request.Request(url, headers={**headers, "User-Agent": USER_AGENT})
    try:
        with opener(request, timeout=120) as response:
            written = 0
            with open(part, "wb") as out:
                while True:
                    chunk = response.read(CHUNK)
                    if not chunk:
                        break
                    out.write(chunk)
                    written += len(chunk)
            expected = _content_length(response)
            if expected is not None and written != expected:
                raise OSError(f"truncated download: {written} of {expected} bytes")
            status = getattr(response, "status", 200)
        part.replace(target)
        return status
    except urllib.error.HTTPError as error:
        if error.fp is not None:
            with error:
                return error.code
        return error.code
    except BaseException:
        part.unlink(missing_ok=True)
        raise


def _read_bounded(stream, limit):
    chunks = []
    remaining = limit
    while remaining > 0:
        chunk = stream.read(remaining)
        if not chunk:
            break
        chunks.append(chunk)
        remaining -= len(chunk)
    return b"".join(chunks)


def _parse_json_body(raw):
    if not raw:
        return None
    try:
        data = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, ValueError):
        return None
    return data if isinstance(data, dict) else None


def delete_request(url, headers, opener=None):
    """Sends HTTP DELETE and returns (status, parsed_json_or_None), reading at most 64 KiB of the body."""
    if opener is None:
        opener = DEFAULT_OPENER
    request = urllib.request.Request(url, headers={**headers, "User-Agent": USER_AGENT}, method="DELETE")
    try:
        with opener(request, timeout=60) as response:
            status = getattr(response, "status", 200)
            body = _parse_json_body(_read_bounded(response, MAX_JSON_BODY))
        return status, body
    except urllib.error.HTTPError as error:
        if error.fp is not None:
            with error:
                try:
                    raw = _read_bounded(error, MAX_JSON_BODY)
                except OSError:
                    raw = b""
                return error.code, _parse_json_body(raw)
        return error.code, None


def _member_target(out_dir, name):
    """The path for a zip member inside out_dir, or None when the name could leave it or is not a plain path."""
    if not name or name.endswith("/") or "\\" in name or name.startswith("/") or re.match(r"^[A-Za-z]:", name):
        return None
    parts = name.split("/")
    if any(part in ("", ".", "..") for part in parts):
        return None
    target = (out_dir / Path(*parts)).resolve()
    root = out_dir.resolve()
    return target if root in target.parents else None


def safe_extract(zip_path, out_dir, max_total):
    """Extracts zip_path into out_dir. Skips a name that would leave out_dir, and every member once max_total bytes
    are written. Returns the written paths and the skipped names."""
    result = Extracted()
    written = 0
    with zipfile.ZipFile(zip_path) as archive:
        for info in archive.infolist():
            if info.is_dir():
                continue
            target = _member_target(out_dir, info.filename)
            if target is None or written + info.file_size > max_total:
                result.skipped.append(info.filename)
                continue
            try:
                target.parent.mkdir(parents=True, exist_ok=True)
                with archive.open(info) as source, open(target, "wb") as sink:
                    shutil.copyfileobj(source, sink, CHUNK)
            except OSError as error:
                try:
                    target.unlink(missing_ok=True)
                except OSError:
                    pass
                reason = error.strerror or str(error)
                result.skipped.append(f"{info.filename} ({reason})")
                continue
            written += info.file_size
            result.files.append(target)
    return result


def file_sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(CHUNK), b""):
            digest.update(chunk)
    return digest.hexdigest()


def engine_build_note(summary, local_dll):
    """Says whether the player's TaleWorlds.Native.dll is ours: crash offsets name our code only when it is."""
    raw = summary.get("nativeDllSha256") if isinstance(summary, dict) else None
    theirs = raw.lower() if isinstance(raw, str) else ""
    if not theirs:
        return "engine build: the report has no engine hash; check the game version before you trust offsets"
    if not Path(local_dll).exists():
        return f"engine build: local {local_dll} not found, so the offsets are not checked"
    if file_sha256(local_dll) == theirs:
        return "engine build: same engine build as this PC; offsets are valid for native_crash_triage --rva"
    return "engine build: DIFFERENT engine build from this PC; offsets do not match our TaleWorlds.Native.dll"


def default_triage(dump_path):
    """native_crash_triage.py --dump on one dump, run from this repo with the path as an argument."""
    env = {**os.environ, "PYTHONIOENCODING": "utf-8"}
    done = subprocess.run([sys.executable, str(TRIAGE), "--dump", str(dump_path)], capture_output=True,
                          encoding="utf-8", errors="replace", env=env, cwd=str(TOOLS.parent), timeout=600)
    text = (done.stdout or "") + (f"\n[stderr]\n{done.stderr}" if (done.stderr or "").strip() else "")
    if done.returncode != 0:
        text = (text.rstrip("\n") + "\n" if text else "") + f"[triage exit {done.returncode}]\n"
    return text


def _clean_text(value):
    return CONTROL.sub("?", str(value))


def _read_json(path):
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}
    return data if isinstance(data, dict) else {}


def _report_lines(folder, extracted):
    summary = _read_json(folder / "taom_crash_summary.json")
    lines = [f"files: {len(extracted.files)} unpacked into {folder}"]
    if extracted.skipped:
        lines.append(f"skipped (unsafe name or over the size cap): {', '.join(_clean_text(s) for s in extracted.skipped)}")
    for key, label in (("gameVersion", "game"), ("taomVersion", "TAOM"), ("launcherVersion", "launcher"),
                       ("crashLine", "crash line")):
        if summary.get(key):
            lines.append(f"{label}: {_clean_text(summary[key])}")
    dropped = summary.get("dropped")
    if isinstance(dropped, list):
        for item in dropped:
            if isinstance(item, dict):
                lines.append(f"left out by the launcher: {_clean_text(item.get('name'))} ({_clean_text(item.get('reason'))})")
    if summary.get("dumpGone"):
        lines.append("no dump: the game's crash window sent it to TaleWorlds and deleted it")
    notes = folder / "player-notes.txt"
    if notes.exists():
        lines.append("player wrote: " + _clean_text(notes.read_text(encoding="utf-8", errors="replace").strip()))
    return summary, lines


def _skipped_has_dump(skipped):
    for item in skipped:
        name = item.rsplit(" (", 1)[0] if item.endswith(")") and " (" in item else item
        if item.lower().endswith(".dmp") or name.lower().endswith(".dmp"):
            return True
    return False


def _triage_dumps(dumps, triage, build_note, say):
    for dump in dumps:
        text = triage(dump)
        report = dump.with_name(dump.name + ".triage.txt")
        body = f"{build_note}\n\n{text}" if text else f"{build_note}\n"
        report.write_text(body, encoding="utf-8")
        failed = TRIAGE_EXIT.search(text)
        if failed:
            say(f"triage failed (exit {failed.group(1)}): {report}")
        else:
            say(f"triage: {report}")
        for line in text.splitlines()[:12]:
            say("  " + line)


def run(code, out, base, headers, opener, full, triage, native_dll, say, max_total=4 * 1024 ** 3):
    """The whole fetch. Returns the exit code."""
    folder = Path(out) / code
    folder.mkdir(parents=True, exist_ok=True)
    zip_path = folder / f"{code}.zip"
    status = download(f"{base}/crash/{code}", headers, zip_path, opener)
    if status != 200:
        say(f"{code}: the server answered {status} (401: no access; 404: unknown, expired, or this login may not read it)")
        try:
            folder.rmdir()  # only when empty: a fetch that found nothing leaves no folder behind
        except OSError:
            pass
        return 1
    extracted = safe_extract(zip_path, folder, max_total)
    if not extracted.skipped:
        zip_path.unlink()
    summary, lines = _report_lines(folder, extracted)
    for line in lines:
        say(line)
    if extracted.skipped:
        say(f"kept zip because some entries were skipped: {zip_path}")
    build_note = engine_build_note(summary, native_dll)
    say(build_note)

    dumps = sorted(p for p in extracted.files if p.suffix.lower() == ".dmp")
    _triage_dumps(dumps, triage, build_note, say)
    skipped_all = list(extracted.skipped)
    if full:
        full_zip = folder / f"{code}-dump.zip"
        full_part = full_zip.with_suffix(full_zip.suffix + ".part")
        kept_full_zip = False
        try:
            status = download(f"{base}/crash/{code}/dump", headers, full_zip, opener)
            if status == 200:
                full_dir = folder / "full-dump"
                full_dir.mkdir(exist_ok=True)
                got = safe_extract(full_zip, full_dir, max_total)
                skipped_all.extend(got.skipped)
                if got.skipped:
                    kept_full_zip = True
                    say(f"skipped (unsafe name or over the size cap): {', '.join(_clean_text(s) for s in got.skipped)}")
                    say(f"kept zip because some entries were skipped: {full_zip}")
                else:
                    full_zip.unlink()
                full_dumps = sorted(p for p in got.files if p.suffix.lower() == ".dmp")
                say(f"full dump: {len(got.files)} file(s) in {full_dir}")
                dumps.extend(full_dumps)
                _triage_dumps(full_dumps, triage, build_note, say)
            else:
                say(f"no full dump for {code} (the server answered {status}: not sent, not finished, or expired)")
        except (urllib.error.URLError, OSError, zipfile.BadZipFile) as error:
            full_part.unlink(missing_ok=True)
            if not kept_full_zip:
                full_zip.unlink(missing_ok=True)
            say(f"full dump failed: {type(error).__name__}: {error}")
    if not dumps:
        if _skipped_has_dump(skipped_all):
            say("dump not unpacked (over --max-gb or an unsafe name)")
        else:
            say("no dump in the report: read the logs (the rgl errors and watchdog logs first)")
    return 0


def _is_link_or_junction(path):
    if os.path.islink(path):
        return True
    is_junction = getattr(path, "is_junction", None)
    return bool(is_junction and is_junction())


def _folder_stats(folder):
    files = 0
    total_bytes = 0
    for dirpath, dirnames, filenames in os.walk(folder, followlinks=False):
        # os.walk goes into a junction (it is no symlink); rmtree removes only the link, so count only that.
        dirnames[:] = [name for name in dirnames if not _is_link_or_junction(Path(dirpath, name))]
        for name in filenames:
            files += 1
            try:
                total_bytes += os.lstat(os.path.join(dirpath, name)).st_size
            except OSError:
                pass
    return files, total_bytes


def _format_size(num_bytes):
    size = float(num_bytes)
    for unit in ("B", "KiB", "MiB", "GiB"):
        if size < 1024 or unit == "GiB":
            return f"{int(size)} B" if unit == "B" else f"{size:.1f} {unit}"
        size /= 1024
    return f"{size:.1f} GiB"


def _local_folder_state(out, code):
    """Returns (state, folder, detail) where state is 'missing', 'refuse', or 'ok'."""
    out_dir = Path(out)
    folder = out_dir / code
    if _is_link_or_junction(folder):
        return "refuse", folder, "symlink or junction"
    if not folder.exists():
        return "missing", folder, ""
    if not folder.is_dir():
        return "refuse", folder, "not a directory"
    if folder.resolve().parent != out_dir.resolve():
        return "refuse", folder, f"resolves outside {out_dir.resolve()}"
    return "ok", folder, ""


def _delete_local_folder(out, code, say):
    state, folder, reason = _local_folder_state(out, code)
    if state == "missing":
        say(f"local: {folder} does not exist")
        return True
    if state == "refuse":
        say(f"local: refused to delete {folder} ({reason})")
        return False
    file_count, total_bytes = _folder_stats(folder)
    try:
        shutil.rmtree(folder)
    except OSError as error:
        say(f"local: failed to delete {folder}: {error}")
        return False
    say(f"deleted {folder} ({file_count} files, {_format_size(total_bytes)})")
    return True


def _has_cleanup_comment(code, number, target_repo, gh_run, say):
    """True or False when the issue's comments were read, None when gh failed."""
    rc, stdout, stderr = gh_run(["issue", "view", str(number), "-R", target_repo, "--json", "comments"])
    if rc != 0:
        detail = _clean_text((stderr or stdout).strip())
        say(f"issue: gh issue view failed on {target_repo}#{number} (exit {rc}): {detail}")
        return None
    try:
        comments = json.loads(stdout).get("comments")
    except (ValueError, AttributeError):
        comments = None
    if not isinstance(comments, list):
        say(f"issue: unexpected JSON from gh issue view on {target_repo}#{number}")
        return None
    marker = f"Cleanup of {code}:"
    return any(isinstance(c, dict) and marker in str(c.get("body", "")) for c in comments)


def _update_issues(code, target_repo, comment, not_planned, gh_run, say):
    if not target_repo:
        say("no repository known: close the issue by hand, or run again with --repo OWNER/NAME")
        return False
    rc, stdout, stderr = gh_run([
        "issue", "list", "-R", target_repo, "--state", "open",
        "--search", f'"{code}" in:title,body,comments',
        "--json", "number,title", "--limit", str(ISSUE_LIMIT),
    ])
    if rc != 0:
        detail = _clean_text((stderr or stdout).strip())
        say(f"issue: gh issue list on {target_repo} failed (exit {rc}): {detail}")
        return False
    try:
        issues = json.loads(stdout)
    except ValueError as error:
        say(f"issue: unparsable JSON from gh issue list: {error}")
        return False
    if not isinstance(issues, list):
        say("issue: unexpected JSON from gh issue list (expected a list)")
        return False
    if not issues:
        say(f"issue: no open issue in {target_repo} names {code}")
        return True
    if len(issues) >= ISSUE_LIMIT:
        say(f"issue: {ISSUE_LIMIT} or more open issues in {target_repo} name {code}; nothing changed, handle them by hand")
        return False
    reason = "not planned" if not_planned else "completed"
    suffix = f"[{code}]"
    all_ok = True
    closed = commented = already = 0
    for item in issues:
        if not isinstance(item, dict):
            say("issue: unexpected item in gh issue list output")
            all_ok = False
            continue
        number = item.get("number")
        title = item.get("title")
        if isinstance(number, bool) or not isinstance(number, int) or number <= 0 or not isinstance(title, str):
            say("issue: invalid issue entry in gh issue list output")
            all_ok = False
            continue
        closing = title.strip().endswith(suffix)
        if closing:
            cmd = ["issue", "close", str(number), "-R", target_repo, "--reason", reason, "--comment", comment]
            action = f"closed {target_repo}#{number} ({reason})"
        else:
            done_before = _has_cleanup_comment(code, number, target_repo, gh_run, say)
            if done_before is None:
                all_ok = False
                continue
            if done_before:
                say(f"issue: {target_repo}#{number} has the cleanup comment already")
                already += 1
                continue
            cmd = ["issue", "comment", str(number), "-R", target_repo, "--body", comment]
            action = f"commented on {target_repo}#{number}"
        step_rc, step_out, step_err = gh_run(cmd)
        if step_rc != 0:
            detail = _clean_text((step_err or step_out).strip())
            say(f"issue: failed on {target_repo}#{number} (exit {step_rc}): {detail}")
            all_ok = False
        else:
            say(f"issue: {action}")
            if closing:
                closed += 1
            else:
                commented += 1
    say(f"issue: closed {closed}, commented {commented}, already commented {already}")
    return all_ok


def _is_delete_answer(body, code):
    """True when a 200 body is the report server's answer to deleting this code's report."""
    if not isinstance(body, dict) or body.get("ok") is not True or body.get("code") != code:
        return False
    deleted = body.get("deleted")
    return isinstance(deleted, dict) and deleted.get("report") is True


def run_done(code, out, base, headers, opener, note, apply, not_planned, repo, gh_run, say):
    """Cleans up a resolved crash report: server copy, GitHub issue(s), and local folder. Returns the exit code."""
    cleaned_note = _check_note(note)
    if cleaned_note is None:
        say(f"note must be non-empty and at most {MAX_NOTE_LEN} characters")
        return 2
    cli_repo = parse_repo(repo)
    if repo is not None and cli_repo is None:
        say(f"invalid --repo {repo!r}: expected OWNER/NAME")
        return 2
    if not apply:
        reason = "not planned" if not_planned else "completed"
        say(f"1. server: DELETE {base}/crash/{code}")
        repo_hint = f"the server's repo, else {cli_repo}" if cli_repo else "the server's repo"
        say(f"2. issue: search open issues in {repo_hint} for {code}, close [{code}] as {reason}, comment on others")
        state, folder, detail = _local_folder_state(out, code)
        if state == "missing":
            say(f"3. local: {folder} does not exist")
        elif state == "refuse":
            say(f"3. local: would refuse to delete {folder} ({detail})")
        else:
            file_count, total_bytes = _folder_stats(folder)
            say(f"3. local: delete {folder} ({file_count} files, {_format_size(total_bytes)})")
        say("dry run: nothing changed; add --apply to do it")
        return 0

    try:
        status, body = delete_request(f"{base}/crash/{code}", headers, opener)
    except (OSError, http.client.HTTPException) as error:
        say(f"server: {code}: network error: {type(error).__name__}: {error}; the server may have deleted it, "
            "so run the same line again")
        return 1

    if status == 200:
        if not _is_delete_answer(body, code):
            say(f"server: {code}: unexpected answer to DELETE (HTTP 200 without a deleted report); "
                "stopped before issue and local cleanup")
            return 1
        if body["deleted"].get("dump") is True:
            say(f"server: deleted report and full dump for {code}")
        else:
            say(f"server: deleted report for {code}")
        server_repo = parse_repo(body.get("repo"))
        say(f"server: the report's issues are in {server_repo}" if server_repo else "server: the answer names no repository")
        if server_repo and cli_repo and server_repo.lower() != cli_repo.lower():
            say(f"server: using repository {server_repo} from server instead of --repo {cli_repo}")
        target_repo = server_repo or cli_repo
        server_line = DELETED_LINE
    elif status == 404 and cli_repo:
        say(f"server: no copy of {code} (HTTP 404); --repo says it is gone, so the issue and local steps run")
        target_repo = cli_repo
        server_line = GONE_LINE
    elif status == 404:
        say(f"server: {code}: HTTP 404: no copy these credentials may delete (deleted before, expired, or this login "
            "may not read it); stopped before issue and local cleanup")
        say("if an earlier run printed 'server: deleted', or the report is older than 30 days, run again with "
            "--repo OWNER/NAME (the repository that run printed)")
        return 1
    else:
        hints = {
            400: "malformed code",
            401: "no or wrong access",
            503: "not configured or try again",
        }
        hint = hints.get(status, "server error")
        say(f"server: {code}: HTTP {status} ({hint}); stopped before issue and local cleanup")
        return 1

    comment = f"{cleaned_note}\n\n{server_line.format(code=code)}"
    issue_ok = _update_issues(code, target_repo, comment, not_planned, gh_run, say)
    local_ok = _delete_local_folder(out, code, say)
    return 0 if (issue_ok and local_ok) else 1


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("code", help="the report code the player posted, for example CR-7KQ2M")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="the parent folder (default %(default)s)")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--full", action="store_true", help="also download the full dump when the player sent it")
    mode.add_argument("--done", metavar="NOTE",
                      help="clean up a resolved report (server, GitHub issue, local folder); dry run unless --apply")
    parser.add_argument("--apply", action="store_true",
                        help="with --done, perform the server delete, GitHub update and local removal")
    parser.add_argument("--not-planned", action="store_true",
                        help="with --done, close matching GitHub issues as not planned instead of completed")
    parser.add_argument("--repo", metavar="OWNER/NAME",
                        help="with --done, fallback GitHub repository when the server has no copy")
    parser.add_argument("--base", default=BASE, help=argparse.SUPPRESS)
    parser.add_argument("--max-gb", type=float, default=4.0, help="skip entries over this many GB per zip (default 4)")
    args = parser.parse_args(argv)
    if args.done is None and (args.apply or args.not_planned or args.repo is not None):
        parser.error("--apply, --not-planned and --repo require --done")
    code = parse_code(args.code)
    if code is None:
        print(f"not a report code: {args.code!r} (CR- and five letters or digits)", file=sys.stderr)
        return 2
    if args.done is not None:
        if _check_note(args.done) is None:
            print(f"note must be non-empty and at most {MAX_NOTE_LEN} characters", file=sys.stderr)
            return 2
        if args.repo is not None and parse_repo(args.repo) is None:
            print(f"invalid --repo {args.repo!r}: expected OWNER/NAME", file=sys.stderr)
            return 2
        if args.apply:
            try:
                headers = access_headers(os.environ)
            except NoAccess as error:
                print(str(error), file=sys.stderr)
                return 2
        else:
            headers = {}
        return run_done(code, args.out, args.base, headers, DEFAULT_OPENER, args.done, args.apply,
                        args.not_planned, args.repo, default_gh_run, print)
    try:
        headers = access_headers(os.environ)
    except NoAccess as error:
        print(str(error), file=sys.stderr)
        return 2
    sys.path.insert(0, str(TOOLS))
    from _gamedir import game_dir  # noqa: E402  (the same install lookup as native_crash_triage.py)
    native_dll = Path(game_dir(r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord")) / "bin" / "Win64_Shipping_Client" / "TaleWorlds.Native.dll"
    try:
        return run(code, args.out, args.base, headers, DEFAULT_OPENER, args.full, default_triage, native_dll,
                   print, max_total=int(args.max_gb * 1024 ** 3))
    except (urllib.error.URLError, TimeoutError) as error:
        print(f"{code}: network error: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as error:  # noqa: BLE001  (exit 3 means the tool itself failed)
        print(f"fetch_crash_report crashed: {type(error).__name__}: {error}", file=sys.stderr)
        sys.exit(3)
