#!/usr/bin/env python3
"""Append, validate, and summarize review ledger lines and escape records.

Subcommands:
  add <json_file|->   validate one JSON review record and append to <ledger-dir>/<yyyy-mm>.jsonl
  check               validate every ledger JSONL line and every escape TOML file
  stats               print per-check findings, verdicts, and escapes as a markdown table

Exit codes:
  0  succeeded
  1  validation failure or malformed ledger/escape data
  2  usage error, missing input file, or unreadable git root
"""

import argparse
import datetime
import glob
import json
import re
import shutil
import subprocess
import sys
import tomllib
from pathlib import Path

NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
DEFAULT_LEDGER_DIR = "docs/reviews/ledger"
DEFAULT_ESCAPES_GLOB = "docs/reviews/escapes/*.toml"
DATE_RE = re.compile(r"^\d{4}-\d{2}-\d{2}$")
FILENAME_DATE_RE = re.compile(r"(\d{4}-\d{2}-\d{2})")
ROLES = frozenset({"checklist", "whole", "verifier"})
SEVERITIES = frozenset({"CRITICAL", "HIGH", "MEDIUM", "LOW"})
VERDICTS = frozenset({"CONFIRMED", "REFUTED", "UNVERIFIED"})
FOUND_BY = frozenset({"user", "test", "audit", "review", "run", "unknown"})
YES_NO_UNKNOWN = frozenset({"yes", "no", "unknown"})


class LedgerUsageError(Exception):
    """CLI usage or environment error."""


class LedgerDataError(Exception):
    """Invalid ledger entry or escape file."""


def git_root(cwd: Path) -> Path:
    exe = shutil.which("git") or "git"
    try:
        proc = subprocess.run(
            [exe, "-c", "core.quotePath=false", "rev-parse", "--show-toplevel"],
            cwd=cwd,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            stdin=subprocess.DEVNULL,
            creationflags=NO_WINDOW,
            timeout=120,
        )
    except (OSError, subprocess.TimeoutExpired) as ex:
        raise LedgerUsageError(f"git rev-parse failed: {ex}")
    out = proc.stdout.decode("utf-8", "replace").strip()
    if proc.returncode != 0 or not out:
        err = proc.stderr.decode("utf-8", "replace").strip()
        raise LedgerUsageError(f"cannot find git root from {cwd}: {err}")
    return Path(out)


def resolve_root(raw_root: str | None) -> Path:
    root = Path(raw_root).resolve() if raw_root else git_root(Path.cwd())
    if not root.is_dir():
        raise LedgerUsageError(f"root is not a directory: {root}")
    return root


def resolve_ledger_dir(root: Path, ledger_dir: str) -> Path:
    path = Path(ledger_dir)
    return path if path.is_absolute() else (root / path)


def find_escape_files(root: Path, escapes_glob: str) -> list[Path]:
    if Path(escapes_glob).is_absolute():
        return sorted(Path(p) for p in glob.glob(escapes_glob, recursive=True) if Path(p).is_file())
    return sorted(p for p in root.glob(escapes_glob) if p.is_file())


def is_int(value) -> bool:
    return isinstance(value, int) and not isinstance(value, bool)


def is_nonempty_str(value) -> bool:
    return isinstance(value, str) and bool(value.strip())


def one_of(value, allowed) -> bool:
    """A list or a table is no name: test the type first, because `[] in frozenset()` raises TypeError."""
    return isinstance(value, str) and value in allowed


def is_valid_date(value) -> bool:
    if not isinstance(value, str) or not DATE_RE.match(value):
        return False
    try:
        datetime.date.fromisoformat(value)
    except ValueError:
        return False
    return True


def validate_ledger_entry(entry) -> list[str]:
    """Return a list of validation errors for one ledger JSON object."""
    if not isinstance(entry, dict):
        return ["ledger entry must be a JSON object"]
    errors: list[str] = []
    if not is_nonempty_str(entry.get("id")):
        errors.append("id must be a non-empty string")
    if not is_valid_date(entry.get("date")):
        errors.append("date must be a valid YYYY-MM-DD string")
    if not is_nonempty_str(entry.get("base")):
        errors.append("base must be a non-empty string")
    if not is_nonempty_str(entry.get("head")):
        errors.append("head must be a non-empty string")
    tier = entry.get("tier")
    if not is_int(tier) or tier not in (1, 2, 3):
        errors.append("tier must be 1, 2 or 3")
    checklists = entry.get("checklists")
    if not isinstance(checklists, list) or not all(is_nonempty_str(c) for c in checklists):
        errors.append("checklists must be a list of non-empty strings")
    reviewers = entry.get("reviewers")
    if not isinstance(reviewers, list):
        errors.append("reviewers must be a list")
    else:
        for idx, rev in enumerate(reviewers):
            if not isinstance(rev, dict):
                errors.append(f"reviewers[{idx}] must be an object")
                continue
            if not one_of(rev.get("role"), ROLES):
                errors.append(f"reviewers[{idx}].role must be one of {sorted(ROLES)}")
            if not is_nonempty_str(rev.get("model")):
                errors.append(f"reviewers[{idx}].model must be a non-empty string")
            if "checklist" in rev and rev["checklist"] is not None and not is_nonempty_str(rev["checklist"]):
                errors.append(f"reviewers[{idx}].checklist must be a non-empty string or null")
            if "seconds" in rev and rev["seconds"] is not None:
                if not ((is_int(rev["seconds"]) or isinstance(rev["seconds"], float)) and rev["seconds"] >= 0):
                    errors.append(f"reviewers[{idx}].seconds must be a non-negative number or null")
            if "tokens" in rev and rev["tokens"] is not None:
                if not (is_int(rev["tokens"]) and rev["tokens"] >= 0):
                    errors.append(f"reviewers[{idx}].tokens must be a non-negative integer or null")
    findings = entry.get("findings")
    if not isinstance(findings, list):
        errors.append("findings must be a list")
    else:
        for idx, fnd in enumerate(findings):
            if not isinstance(fnd, dict):
                errors.append(f"findings[{idx}] must be an object")
                continue
            if not is_nonempty_str(fnd.get("check")):
                errors.append(f"findings[{idx}].check must be a non-empty string")
            if not one_of(fnd.get("severity"), SEVERITIES):
                errors.append(f"findings[{idx}].severity must be one of {sorted(SEVERITIES)}")
            if not is_nonempty_str(fnd.get("file")):
                errors.append(f"findings[{idx}].file must be a non-empty string")
            if "line" not in fnd:
                errors.append(f"findings[{idx}].line is required (int or null)")
            elif fnd["line"] is not None and not (is_int(fnd["line"]) and fnd["line"] >= 1):
                errors.append(f"findings[{idx}].line must be a positive integer or null")
            if not one_of(fnd.get("verdict"), VERDICTS):
                errors.append(f"findings[{idx}].verdict must be one of {sorted(VERDICTS)}")
            if "verdict_by" in fnd and fnd["verdict_by"] is not None and not isinstance(fnd["verdict_by"], str):
                errors.append(f"findings[{idx}].verdict_by must be a string or null")
            if "fixed_by" in fnd and fnd["fixed_by"] is not None and not isinstance(fnd["fixed_by"], str):
                errors.append(f"findings[{idx}].fixed_by must be a string or null")
    if "baseline_failures" in entry and entry["baseline_failures"] is not None:
        bf = entry["baseline_failures"]
        if not isinstance(bf, list) or not all(isinstance(item, str) for item in bf):
            errors.append("baseline_failures must be a list of strings")
    if "corrects" in entry and not isinstance(entry["corrects"], bool):
        errors.append("corrects must be a boolean")
    return errors


def validate_escape(data) -> list[str]:
    """Return a list of validation errors for one escape TOML table."""
    if not isinstance(data, dict):
        return ["escape file must be a TOML table"]
    errors: list[str] = []
    for key in ("introduced", "fixed", "mechanism", "review", "should_have"):
        if not is_nonempty_str(data.get(key)):
            errors.append(f"{key} must be a non-empty string")
    files = data.get("files")
    if not isinstance(files, list) or not files or not all(is_nonempty_str(f) for f in files):
        errors.append("files must be a non-empty list of non-empty strings")
    if not one_of(data.get("severity"), SEVERITIES):
        errors.append(f"severity must be one of {sorted(SEVERITIES)}")
    if not isinstance(data.get("reached_user"), bool):
        errors.append("reached_user must be a boolean")
    if not one_of(data.get("found_by"), FOUND_BY):
        errors.append(f"found_by must be one of {sorted(FOUND_BY)}")
    if not one_of(data.get("exposed"), YES_NO_UNKNOWN):
        errors.append(f"exposed must be one of {sorted(YES_NO_UNKNOWN)}")
    if not one_of(data.get("gate_possible"), YES_NO_UNKNOWN):
        errors.append(f"gate_possible must be one of {sorted(YES_NO_UNKNOWN)}")
    return errors


def load_ledger_lines(ledger_dir: Path) -> list[tuple[Path, int, dict]]:
    """Read and validate every JSONL line under ledger_dir in sorted order."""
    if not ledger_dir.is_dir():
        return []
    rows: list[tuple[Path, int, dict]] = []
    seen_ids: set[str] = set()
    for path in sorted(ledger_dir.glob("*.jsonl")):
        try:  # "\n" only: `add` writes U+2028 raw, and splitlines() would cut a line there
            lines = path.read_text(encoding="utf-8").split("\n")
        except (OSError, UnicodeDecodeError) as ex:
            raise LedgerDataError(f"{path}: cannot read: {ex}")
        for lineno, line in enumerate(lines, 1):
            if not line.strip():  # the end of the file, or a blank line an editor left
                continue
            try:
                obj = json.loads(line)
            except json.JSONDecodeError as ex:
                raise LedgerDataError(f"{path}:{lineno}: invalid JSON: {ex}")
            errors = validate_ledger_entry(obj)
            if errors:
                raise LedgerDataError(f"{path}:{lineno}: {errors[0]}")
            if path.stem != obj["date"][:7]:  # corrections are read in file order, so a line in the wrong month misleads
                raise LedgerDataError(f"{path}:{lineno}: date {obj['date']} belongs in {obj['date'][:7]}.jsonl")
            if obj["id"] in seen_ids and obj.get("corrects") is not True:
                raise LedgerDataError(f"{path}:{lineno}: duplicate id {obj['id']!r} without corrects=true")
            seen_ids.add(obj["id"])
            rows.append((path, lineno, obj))
    return rows


def load_escapes(root: Path, escapes_glob: str, skip_example: bool = False) -> list[tuple[Path, dict]]:
    """Read and validate every escape TOML file matching escapes_glob."""
    rows: list[tuple[Path, dict]] = []
    for path in find_escape_files(root, escapes_glob):
        if path.name == "example.toml":
            if skip_example:
                continue
        elif not FILENAME_DATE_RE.search(path.name):  # the refresh counts and packs an escape by the date in its name
            raise LedgerDataError(f"{path}: the name holds no date (YYYY-MM-DD), so the review refresh never reads it")
        try:
            data = tomllib.loads(path.read_text(encoding="utf-8"))
        except (OSError, UnicodeDecodeError, tomllib.TOMLDecodeError) as ex:
            raise LedgerDataError(f"{path}: invalid TOML: {ex}")
        errors = validate_escape(data)
        if errors:
            raise LedgerDataError(f"{path}: {errors[0]}")
        rows.append((path, data))
    return rows


def cmd_add(ledger_dir: Path, input_path: str) -> int:
    if input_path == "-":  # bytes: the console code page must not decide how the JSON is read
        try:
            raw = sys.stdin.buffer.read().decode("utf-8-sig")
        except UnicodeDecodeError as ex:
            raise LedgerUsageError(f"standard input is not UTF-8: {ex}")
    else:
        src = Path(input_path)
        if not src.is_file():
            raise LedgerUsageError(f"input file not found: {src}")
        try:
            raw = src.read_text(encoding="utf-8-sig")  # as standard input: an editor may save the JSON with a byte order mark
        except (OSError, UnicodeDecodeError) as ex:
            raise LedgerUsageError(f"cannot read {src}: {ex}")
    try:
        entry = json.loads(raw)
    except json.JSONDecodeError as ex:
        raise LedgerDataError(f"invalid JSON: {ex}")
    errors = validate_ledger_entry(entry)
    if errors:
        raise LedgerDataError("; ".join(errors))
    months = {obj["id"]: obj["date"][:7] for _, _, obj in load_ledger_lines(ledger_dir)}
    if entry["id"] in months and entry.get("corrects") is not True:
        raise LedgerDataError(f"id {entry['id']!r} already exists; set corrects=true to append a correction")
    if entry["id"] in months and months[entry["id"]] != entry["date"][:7]:  # the files are read by month
        raise LedgerDataError(f"a correction keeps the month of the review it corrects ({months[entry['id']]}), "
                              f"not {entry['date'][:7]}")
    ledger_dir.mkdir(parents=True, exist_ok=True)
    target = ledger_dir / f"{entry['date'][:7]}.jsonl"
    with target.open("a", encoding="utf-8") as handle:
        handle.write(json.dumps(entry, ensure_ascii=False) + "\n")
    print(f"added {entry['id']} to {target}")
    return 0


def cmd_check(root: Path, ledger_dir: Path, escapes_glob: str) -> int:
    ledger_rows = load_ledger_lines(ledger_dir)
    escape_rows = load_escapes(root, escapes_glob, skip_example=False)
    print(f"OK: {len(ledger_rows)} ledger lines, {len(escape_rows)} escape files")
    return 0


def cmd_stats(root: Path, ledger_dir: Path, escapes_glob: str, since: str | None) -> int:
    if since is not None and not is_valid_date(since):
        raise LedgerUsageError(f"invalid --since date: {since!r} (expected YYYY-MM-DD)")
    latest: dict[str, dict] = {}
    for _, _, obj in load_ledger_lines(ledger_dir):
        latest[obj["id"]] = obj
    entries = [obj for obj in latest.values() if not since or obj["date"] >= since]
    escapes = []
    for path, data in load_escapes(root, escapes_glob, skip_example=True):
        if since:
            found = FILENAME_DATE_RE.search(path.name)
            if not found or found.group(1) < since:
                continue
        escapes.append(data)
    rows: dict[str, dict[str, int]] = {}

    def bucket(check_id: str) -> dict[str, int]:
        return rows.setdefault(
            check_id,
            {"findings": 0, "CONFIRMED": 0, "REFUTED": 0, "UNVERIFIED": 0, "escapes": 0, "exposed_no": 0},
        )

    for entry in entries:
        for fnd in entry["findings"]:
            item = bucket(fnd["check"])
            item["findings"] += 1
            item[fnd["verdict"]] += 1
    for esc in escapes:
        item = bucket(esc["should_have"])
        item["escapes"] += 1
        if esc["exposed"] == "no":
            item["exposed_no"] += 1
    print("| Check | Findings | CONFIRMED | REFUTED | UNVERIFIED | Escapes | Exposed=no |")
    print("|---|---:|---:|---:|---:|---:|---:|")
    for check_id in sorted(rows):
        r = rows[check_id]
        print(
            f"| {check_id} | {r['findings']} | {r['CONFIRMED']} | {r['REFUTED']} "
            f"| {r['UNVERIFIED']} | {r['escapes']} | {r['exposed_no']} |"
        )
    keys = ("findings", "CONFIRMED", "REFUTED", "UNVERIFIED", "escapes", "exposed_no")
    totals = {k: sum(r[k] for r in rows.values()) for k in keys}
    print()
    print(
        f"Totals: {len(entries)} reviews, {totals['findings']} findings "
        f"({totals['CONFIRMED']} CONFIRMED, {totals['REFUTED']} REFUTED, {totals['UNVERIFIED']} UNVERIFIED), "
        f"{totals['escapes']} escapes ({totals['exposed_no']} exposed=no)"
    )
    return 0


def main(argv=None) -> int:
    for stream in (sys.stdout, sys.stderr):  # a path that the console code page cannot show must not crash the ledger
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="backslashreplace")
    common = argparse.ArgumentParser(add_help=False)
    common.add_argument("--root", default=argparse.SUPPRESS, help="checkout root folder (default: git top level)")
    common.add_argument("--ledger-dir", default=argparse.SUPPRESS, help=f"ledger folder (default: {DEFAULT_LEDGER_DIR})")
    common.add_argument("--escapes-glob", default=argparse.SUPPRESS, help=f"escapes glob (default: {DEFAULT_ESCAPES_GLOB})")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", default=None, help="checkout root folder (default: git top level)")
    parser.add_argument("--ledger-dir", default=DEFAULT_LEDGER_DIR, help=f"ledger folder (default: {DEFAULT_LEDGER_DIR})")
    parser.add_argument("--escapes-glob", default=DEFAULT_ESCAPES_GLOB, help=f"escapes glob (default: {DEFAULT_ESCAPES_GLOB})")
    sub = parser.add_subparsers(dest="command", required=True)
    add_p = sub.add_parser("add", parents=[common], help="append one JSON ledger entry")
    add_p.add_argument("input", help="path to JSON file, or '-' for stdin")
    sub.add_parser("check", parents=[common], help="validate all ledger lines and escape files")
    stats_p = sub.add_parser("stats", parents=[common], help="print per-check statistics")
    stats_p.add_argument("--since", default=None, help="include only entries and escapes on or after YYYY-MM-DD")
    try:
        args = parser.parse_args(argv)
    except SystemExit as ex:
        return ex.code if isinstance(ex.code, int) else 2
    try:
        root = resolve_root(args.root)
        ledger_dir = resolve_ledger_dir(root, args.ledger_dir)
        if args.command == "add":
            return cmd_add(ledger_dir, args.input)
        if args.command == "check":
            return cmd_check(root, ledger_dir, args.escapes_glob)
        return cmd_stats(root, ledger_dir, args.escapes_glob, args.since)
    except LedgerDataError as ex:
        print(f"review_ledger: {ex}", file=sys.stderr)
        return 1
    except LedgerUsageError as ex:
        print(f"review_ledger: {ex}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
