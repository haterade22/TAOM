#!/usr/bin/env python
"""Run one headless, read-only Grok session on a prompt file and write its answer.

    python tools/grok_review.py --cwd <checkout> --prompt-file <file inside it> --out <file>

The command line and the environment are the `grok` row of tools/review_bench_packets/providers.json,
so the settings the benchmark measured are the settings that run. Grok has no OS sandbox on Windows:
the guard is three read tools, deny rules, and a `git status` compare. The dispatch sends the prompt
and the files the model reads to xAI, under the maintainer's standing word and its limits (docs/reference/outside-models.md).

Exit 0 a usable answer, 2 grok missing (installs nothing), 3 no usable answer, 4 the working tree changed.
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

import gemini_review

PROVIDERS_PATH = Path(__file__).resolve().parent / "review_bench_packets" / "providers.json"


def find_grok():
    """The grok executable, or None. A shell opened before the install does not have it on PATH."""
    found = shutil.which("grok")
    if found:
        return found
    candidate = Path.home() / ".grok" / "bin" / "grok.exe"
    return str(candidate) if candidate.exists() else None


def load_row():
    rows = json.loads(PROVIDERS_PATH.read_text(encoding="utf-8"))["providers"]
    return next(row for row in rows if row["id"] == "grok")


def judge(envelope):
    """(usable, reason) for the object grok prints with --output-format json."""
    if envelope.get("type") == "error":
        return False, f"error: {envelope.get('message')}"
    if not str(envelope.get("text") or "").strip():
        return False, "empty answer"
    if envelope.get("stopReason") != "end_turn":
        return False, f"stopped early: {envelope.get('stopReason')}"
    return True, ""


def run_grok(argv, cwd, env, timeout_s):
    try:
        done = subprocess.run(argv, cwd=cwd, env=env, capture_output=True, text=True, encoding="utf-8",
                              errors="replace", stdin=subprocess.DEVNULL, timeout=timeout_s)
    except subprocess.TimeoutExpired:
        return -1, "", f"no answer in {timeout_s} s"
    return done.returncode, done.stdout, done.stderr


def run_review(cwd, prompt_file, out, grok, timeout_s, runner=run_grok, tree_state=gemini_review.git_tree_state):
    root = Path(cwd).resolve()
    prompt = (root / prompt_file).resolve()
    if Path(prompt_file).is_absolute() or root not in prompt.parents or not prompt.is_file():
        raise SystemExit(f"--prompt-file must be an existing file inside {root}, given relative to it: {prompt_file}")

    row = load_row()
    values = {"{grok}": grok, "{line}": gemini_review.prompt_line(Path(prompt_file).as_posix())}
    argv = [values.get(part, part) for part in row["argv"]]
    before = tree_state(str(root))
    started = time.time()
    code, stdout, stderr = runner(argv, str(root), {**os.environ, **row["env"]}, timeout_s)
    seconds = int(time.time() - started)
    try:
        envelope = gemini_review.parse_envelope(stdout)
        usable, reason = judge(envelope)
    except ValueError:
        envelope, usable, reason = {}, False, f"grok printed no JSON (exit {code}): {(stdout + stderr).strip()[:300]}"

    target = Path(out)
    target.parent.mkdir(parents=True, exist_ok=True)
    Path(str(target) + ".envelope.json").write_text(stdout, encoding="utf-8")
    header = [] if usable else [f"INVALID: {reason}"]
    header += [f"model asked: {row['model']}", f"models used: {', '.join(envelope.get('modelUsage') or {}) or 'not reported'}",
               f"effort asked: {row['effort']}", f"seconds: {seconds}",
               f"total_tokens: {(envelope.get('usage') or {}).get('total_tokens')}"]
    target.write_text("\n".join(header) + "\n---\n" + str(envelope.get("text") or ""), encoding="utf-8")
    print(f"{target}: {'ok' if usable else 'INVALID: ' + reason} ({seconds} s)")
    if tree_state(str(root)) != before:
        print("STOP: the working tree changed during the run. Read `git status` before anything else.")
        return 4
    return 0 if usable else 3


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--prompt-file", required=True, help="prompt file, relative to --cwd")
    parser.add_argument("--out", required=True, help="where the answer goes; never a default path")
    parser.add_argument("--cwd", default=".", help="the checkout the model reads (default: the current directory)")
    parser.add_argument("--timeout", type=int, default=3600, help="seconds for the run")
    args = parser.parse_args(argv)

    grok = find_grok()
    if not grok:
        print("grok was not found on PATH or at ~/.grok/bin. This tool does not install it: "
              "see docs/features/review-benchmark.md \"Grok traps\".")
        return 2
    return run_review(args.cwd, args.prompt_file, args.out, grok, args.timeout)


if __name__ == "__main__":
    sys.exit(main())
