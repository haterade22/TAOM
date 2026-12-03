#!/usr/bin/env python3
"""Apply the diffs and whole files in an outside model's report to a checkout.

A model writes LF diffs and often wrong hunk counts; the checkout holds LF and CRLF files. Each file is patched by itself with
`git apply --recount` and keeps its line ends, so one bad file does not stop the others.

  python tools/apply_model_report.py <report.md> --cwd <checkout> --list
  python tools/apply_model_report.py <report.md> --cwd <checkout> [--only PREFIX ...] [--skip PREFIX ...]

A diff is a fenced ```diff block. A whole file is any other fenced block whose line before it holds only a path, with or without
backticks; a markdown file may hold fences, so its block ends at the last bare fence before the next heading, diff or file.
Nothing outside --cwd is written. It stages nothing. Exit 0: all applied; 1: a file failed (named, left as it was); 2: no block
matched.
"""
import argparse
import re
import subprocess
import sys
from pathlib import Path

PATH_LINE = re.compile(r"^[`*]*([\w.-]+(?:/[\w.-]+)+)[`*:]*$")


def parse(text):
    """[(kind, rel, body)] in the report's order: kind is `diff` (body is one file's hunks) or `file` (body is the file)."""
    lines = text.replace("\r\n", "\n").split("\n")
    out, i = [], 0
    while i < len(lines):
        path = PATH_LINE.match(lines[i].strip())
        if lines[i].startswith("```diff"):
            end = next((j for j in range(i + 1, len(lines)) if lines[j].rstrip() == "```"), len(lines))
            out += [("diff", rel, part) for rel, part in split_diff("\n".join(lines[i + 1:end]) + "\n")]
            i = end
        elif path and i + 1 < len(lines) and re.match(r"```\w", lines[i + 1]):
            end = file_end(lines, i + 2, path.group(1).endswith(".md"))
            out.append(("file", path.group(1), "\n".join(lines[i + 2:end]) + "\n"))
            i = end
        i += 1
    return out


def file_end(lines, start, markdown):
    fences = []
    for j in range(start, len(lines)):
        if lines[j].rstrip() == "```":
            fences.append(j)
            if not markdown:
                break
        elif markdown and fences and (lines[j].startswith("```diff") or (PATH_LINE.match(lines[j].strip()) and lines[j + 1:j + 2] and re.match(r"```\w", lines[j + 1]))):
            break
    return fences[-1] if fences else len(lines)


def split_diff(diff):
    for part in re.split(r"(?m)^(?=--- (?:a/|/dev/null))", diff):
        head = re.match(r"--- (?:a/)?(\S+)[^\n]*\n\+\+\+ (?:b/)?(\S+)[^\n]*\n", part)
        if head:
            yield (head.group(2) if head.group(2) != "/dev/null" else head.group(1)), re.sub(r"(?m)^(?:diff --git|index |new file mode).*\n", "", part)


def uses_crlf(path):
    """The line ends to write: the file's own, else those of a neighbour with the same extension."""
    if path.exists():
        return b"\r\n" in path.read_bytes()
    mate = next((p for p in sorted(path.parent.glob("*" + path.suffix)) if p.is_file()), None) if path.parent.is_dir() else None
    return mate is not None and b"\r\n" in mate.read_bytes()


def write(path, data, crlf):
    data = data.replace(b"\r\n", b"\n")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data.replace(b"\n", b"\r\n") if crlf else data)


def apply(root, kind, rel, body):
    """None when it applied, else the reason. A file that fails is left as it was."""
    path = (root / rel).resolve()
    if root not in path.parents:
        return "outside the checkout"
    crlf = uses_crlf(path)
    if kind == "file":
        write(path, body.encode("utf-8"), crlf)
        return None
    raw = path.read_bytes() if path.exists() else None
    if raw is not None:
        write(path, raw, False)
    done = subprocess.run(["git", "apply", "--recount", "--whitespace=nowarn", "-"], cwd=root, input=body.encode("utf-8"), capture_output=True)
    if done.returncode:
        if raw is not None:
            path.write_bytes(raw)
        return done.stderr.decode("utf-8", "replace").strip() or "git apply failed"
    if path.exists():
        write(path, path.read_bytes(), crlf)
    return None


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("report", type=Path)
    parser.add_argument("--cwd", type=Path, required=True, help="the checkout to write to")
    parser.add_argument("--list", action="store_true", help="print what the report holds and write nothing")
    parser.add_argument("--only", nargs="+", default=[""], metavar="PREFIX", help="only paths that start with one of these")
    parser.add_argument("--skip", nargs="+", default=[], metavar="PREFIX", help="no path that starts with one of these")
    args = parser.parse_args(argv)
    root = args.cwd.resolve()
    found = [p for p in parse(args.report.read_text(encoding="utf-8")) if p[1].startswith(tuple(args.only)) and not p[1].startswith(tuple(args.skip))]
    failed = 0
    for kind, rel, body in found:
        size = "%d hunks" % len(re.findall(r"(?m)^@@", body)) if kind == "diff" else "%d lines" % body.count("\n")
        why = None if args.list else apply(root, kind, rel, body)
        failed += why is not None
        print("%s %s (%s, %s)%s" % ("holds" if args.list else "FAILED" if why else "applied", rel, kind, size, ": " + why if why else ""))
    if not found:
        print("no diff and no file block matched")
        return 2
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
