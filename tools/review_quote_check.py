#!/usr/bin/env python3
"""Verify refutation QUOTE lines from a review verifier against files in a checkout.

Each refutation quote is one line: QUOTE <path>:<line> | <text>. The line may
stand in a list item, in bold (**QUOTE**) or in one pair of backticks, and the
text may stand in one pair of backticks. Any other line that names QUOTE with a
<path>:<line> | is VOID, also when bold or code marks wrap its parts: a quote the
tool cannot read must never pass as no quote. Every quote must point to a file
inside --root, and the quoted text (whitespace collapsed to single spaces,
stripped, compared case-sensitively, at least 6 characters without spaces) must
appear in one line or two to three joined adjacent lines within 3 lines of <line>.

Exit codes:
  0  all QUOTE lines are OK, or no QUOTE lines exist
  1  one or more QUOTE lines are VOID
  2  usage error, unreadable answer file, or invalid --root
"""

import argparse
import re
import sys
from pathlib import Path, PurePosixPath

QUOTE_LINE_RE = re.compile(r"^QUOTE\s+(.*)$")
LIST_MARK_RE = re.compile(r"^(?:[-*+>]|\d+[.)])\s+")
LOOSE_QUOTE_RE = re.compile(r"\bQUOTE\b\W*\S+:\d+\s*\|")  # tested on the line without bold and code marks
MARKUP_RE = re.compile(r"[*`_]")  # `_` too: in __QUOTE__ it is a word character, and \bQUOTE\b never matches
MIN_QUOTE_CHARS = 6  # a token such as ")" stands near almost any line


def quote_body(raw_line: str) -> str | None:
    """The '<path>:<line> | <text>' part of a QUOTE line in plain, list, bold or code form, else None."""
    text = raw_line.strip()
    while mark := LIST_MARK_RE.match(text):
        text = text[mark.end():]
    if len(text) > 1 and text.startswith("`") and text.endswith("`"):
        text = text[1:-1].strip()
    hit = QUOTE_LINE_RE.match(re.sub(r"^\*\*QUOTE\*\*", "QUOTE", text))
    return hit.group(1) if hit else None


def normalize(text: str) -> str:
    """Collapse runs of whitespace to single spaces and strip ends."""
    return " ".join(text.split())


def parse_quote_line(raw_body: str) -> tuple[str | None, int | None, str | None, str | None]:
    """Parse '<path>:<line> | <text>' into (path, line, normalized_text, error)."""
    left, sep, text = raw_body.partition("|")
    if not sep:
        return None, None, None, "missing '|' separator"
    left = left.strip()
    if ":" not in left:
        return None, None, None, "missing '<path>:<line>'"
    path_str, line_str = left.rsplit(":", 1)
    path_str, line_str = path_str.strip(), line_str.strip()
    if not path_str:
        return None, None, None, "empty path"
    if not re.fullmatch(r"\d+", line_str) or int(line_str) < 1:
        return path_str, None, None, f"invalid line number: {line_str}"
    quote_norm = normalize(text)
    if len(quote_norm) > 1 and quote_norm[0] == quote_norm[-1] == "`":  # the text in code marks
        quote_norm = quote_norm[1:-1].strip()
    if not quote_norm:
        return path_str, int(line_str), None, "empty quote text"
    if len(quote_norm.replace(" ", "")) < MIN_QUOTE_CHARS:
        return path_str, int(line_str), None, f"quote too short to prove a line (under {MIN_QUOTE_CHARS} characters)"
    return path_str, int(line_str), quote_norm, None


def resolve_safe_path(root: Path, path_str: str) -> tuple[Path | None, str | None]:
    """Resolve a repository-relative path and refuse traversal or absolute paths."""
    if path_str.startswith(("/", "\\")) or (len(path_str) >= 2 and path_str[1] == ":") or Path(path_str).is_absolute():
        return None, "absolute path"
    parts = PurePosixPath(path_str.replace("\\", "/")).parts
    if ".." in parts:
        return None, "path leaves root"
    root_resolved = root.resolve()
    candidate = (root_resolved / Path(*parts)).resolve()
    if not candidate.is_relative_to(root_resolved):
        return None, "path leaves root"
    if not candidate.is_file():
        return None, "file not found"
    return candidate, None


def quote_matches(file_lines: list[str], line_no: int, quote_norm: str) -> bool:
    """Check whether quote_norm is in 1 to 3 adjacent lines within 3 lines of line_no."""
    lo = max(1, line_no - 3)
    hi = min(len(file_lines), line_no + 3)
    if lo > hi:
        return False
    window = file_lines[lo - 1 : hi]
    for span in (1, 2, 3):
        for start in range(len(window) - span + 1):
            if quote_norm in normalize(" ".join(window[start : start + span])):
                return True
    return False


def check_one(body: str, root: Path, cache: dict[Path, list[str]]) -> tuple[str, str]:
    """(label, error) of one '<path>:<line> | <text>' body; the error is empty when the text stands in its file."""
    path_str, line_no, quote_norm, error = parse_quote_line(body)
    label = f"{path_str}:{line_no}" if path_str and line_no is not None else body.strip()
    if error:
        return label, error
    target, error = resolve_safe_path(root, path_str)
    if error:
        return label, error
    if target not in cache:
        try:
            cache[target] = target.read_text(encoding="utf-8", errors="replace").splitlines()
        except OSError as ex:
            return label, f"unreadable file: {ex}"
    return label, "" if quote_matches(cache[target], line_no, quote_norm) else "quote not found within 3 lines"


def check_answer(answer_text: str, root: Path) -> tuple[list[tuple[bool, str, str]], int]:
    """Validate every QUOTE line in answer_text against files under root; returns the results and the VOID count."""
    results: list[tuple[bool, str, str]] = []
    cache: dict[Path, list[str]] = {}
    for raw_line in answer_text.splitlines():
        if (body := quote_body(raw_line)) is not None:
            label, error = check_one(body, root, cache)
        elif LOOSE_QUOTE_RE.search(MARKUP_RE.sub("", raw_line)):
            label, error = raw_line.strip()[:120], "not in the form QUOTE <path>:<line> | <text>"
        else:
            continue
        results.append((not error, label, error))
    return results, sum(1 for ok, _, _ in results if not ok)


def main(argv=None) -> int:
    for stream in (sys.stdout, sys.stderr):  # a path that the console code page cannot show must not crash the check
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("answer", help="path to the verifier answer file")
    parser.add_argument("--root", default=".", help="checkout root folder (default: current folder)")
    try:
        args = parser.parse_args(argv)
    except SystemExit as ex:
        return ex.code if isinstance(ex.code, int) else 2
    answer_path = Path(args.answer)
    root_path = Path(args.root)
    if not answer_path.is_file():
        print(f"review_quote_check: answer file not found: {answer_path}", file=sys.stderr)
        return 2
    if not root_path.is_dir():
        print(f"review_quote_check: root is not a directory: {root_path}", file=sys.stderr)
        return 2
    try:
        answer_text = answer_path.read_text(encoding="utf-8", errors="replace")
    except OSError as ex:
        print(f"review_quote_check: cannot read {answer_path}: {ex}", file=sys.stderr)
        return 2
    results, void_count = check_answer(answer_text, root_path)
    if not results:
        print("no QUOTE lines")
        return 0
    for is_ok, label, reason in results:
        if is_ok:
            print(f"OK {label}")
        else:
            print(f"VOID {label}: {reason}")
    ok_count = len(results) - void_count
    print(f"Summary: {ok_count} OK, {void_count} VOID ({len(results)} total)")
    return 1 if void_count else 0


if __name__ == "__main__":
    sys.exit(main())
