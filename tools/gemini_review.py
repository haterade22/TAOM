#!/usr/bin/env python
"""Run one headless, read-only Gemini review through the Antigravity CLI (agy).

    python tools/gemini_review.py --prompt-file docs/reviews/x.prompt.md --out docs/reviews/raw/x.md
    python tools/gemini_review.py --prompt-file <file> --out <file> --runs 2      # tier 1: two samples

The prompt file must be inside the working directory, because agy takes the prompt as an argument
only: this tool passes one line that names the file. The outcome goes to --out (one file for each run
when --runs is above 1) with a run record on top, and the raw agy envelope beside it.

Exit codes: 0 every run gave an answer; 2 agy is missing; 3 a run gave no usable answer; 4 the working
tree changed during a run (a reviewer wrote a file).

Three traps of agy 1.5 are closed here and tested (docs/features/review-benchmark.md "Gemini traps"):
headless mode denies every shell command and one denial ends the run empty, so the session gets
allow rules for read commands (tools/agy_readonly.settings.json, never saved to the user's config);
`--mode plan` puts `/plan` in front of the prompt, so no mode is passed; the old `gemini` CLI is not
used, because its README says not to benchmark Gemini 4 with it.
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
SETTINGS_PATH = (TOOLS_DIR / "agy_readonly.settings.json").as_posix()
DEFAULT_MODEL = "gemini-4-neon-high"


def find_agy():
    """The agy executable, or None. The installer does not put it on PATH."""
    found = shutil.which("agy")
    if found:
        return found
    local = os.environ.get("LOCALAPPDATA")
    candidate = Path(local) / "agy" / "bin" / "agy.exe" if local else None
    return str(candidate) if candidate and candidate.exists() else None


def prompt_line(prompt_file):
    return f"Read the file {prompt_file} in this directory and follow it exactly."


def build_command(agy, prompt_file, model, settings_path, timeout_s):
    return [agy, "-p", prompt_line(prompt_file), "--model", model, "--settings", settings_path,
            "--output-format", "json", "--print-timeout", f"{int(timeout_s)}s"]


def parse_envelope(text):
    """The JSON object agy prints in --output-format json. Raises ValueError on anything else."""
    data = json.loads(text)
    if not isinstance(data, dict):
        raise ValueError("agy output is not a JSON object")
    return data


def judge(envelope):
    """(usable, reason). A denied action beside a full answer stays usable: headless soft-denies and goes on."""
    if envelope.get("status") != "SUCCESS":
        return False, f"status {envelope.get('status')}: {envelope.get('error', 'no error text')}"
    if not str(envelope.get("response") or "").strip():
        denied = envelope.get("denied_actions")
        return False, f"empty response, denied actions: {json.dumps(denied)}" if denied else "empty response"
    return True, ""


def git_tree_state(cwd):
    done = subprocess.run(["git", "status", "--porcelain"], cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return "\n".join(sorted(done.stdout.splitlines()))


def run_agy(argv, cwd):
    done = subprocess.run(argv, cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace", stdin=subprocess.DEVNULL)
    return done.stdout if done.stdout.strip() else done.stderr


def _out_path(out, run, runs):
    path = Path(out)
    return path if runs == 1 else path.with_name(f"{path.stem}-{run}{path.suffix}")


def run_review(cwd, prompt_file, out, model, runs, timeout_s, agy, runner=run_agy, tree_state=git_tree_state):
    root = Path(cwd).resolve()
    prompt = (root / prompt_file).resolve()
    if Path(prompt_file).is_absolute() or root not in prompt.parents or not prompt.is_file():
        raise SystemExit(f"--prompt-file must be an existing file inside {root}, given relative to it: {prompt_file}")

    argv = build_command(agy, Path(prompt_file).as_posix(), model, SETTINGS_PATH, timeout_s)
    before = tree_state(str(root))
    worst = 0
    for run in range(1, runs + 1):
        target = _out_path(out, run, runs)
        target.parent.mkdir(parents=True, exist_ok=True)
        started = time.time()
        raw = runner(argv, str(root))
        seconds = int(time.time() - started)
        Path(str(target) + ".envelope.json").write_text(raw, encoding="utf-8")
        try:
            envelope = parse_envelope(raw)
            usable, reason = judge(envelope)
        except ValueError:
            envelope, usable, reason = {}, False, f"agy printed no JSON: {raw.strip()[:300]}"
        usage = envelope.get("usage") or {}
        header = [f"model: {model}", f"run: {run} of {runs}", f"seconds: {seconds}", f"status: {envelope.get('status')}",
                  f"total_tokens: {usage.get('total_tokens')}", f"denied_actions: {json.dumps(envelope.get('denied_actions') or [])}"]
        if not usable:
            header.insert(0, f"INVALID: {reason}")
            worst = max(worst, 3)
        target.write_text("\n".join(header) + "\n---\n" + str(envelope.get("response") or ""), encoding="utf-8")
        print(f"{target}: {'ok' if usable else 'INVALID: ' + reason} ({seconds} s)")
        if tree_state(str(root)) != before:
            print("STOP: the working tree changed during the run. Read `git status` before anything else.")
            return 4
    return worst


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--prompt-file", required=True, help="prompt file, relative to --cwd")
    parser.add_argument("--out", required=True, help="where the answer goes; never a default path")
    parser.add_argument("--cwd", default=".", help="the checkout the reviewer reads (default: the current directory)")
    parser.add_argument("--model", default=DEFAULT_MODEL, help=f"agy model slug, `agy models` lists them (default {DEFAULT_MODEL})")
    parser.add_argument("--runs", type=int, default=1, help="independent samples; each is a fresh session")
    parser.add_argument("--timeout", type=int, default=3600, help="seconds for one run")
    args = parser.parse_args(argv)

    agy = find_agy()
    if not agy:
        print("agy (Antigravity CLI) was not found on PATH or under %LOCALAPPDATA%/agy/bin. "
              "This tool does not install it: see docs/features/review-benchmark.md \"Gemini traps\".")
        return 2
    return run_review(args.cwd, args.prompt_file, args.out, args.model, args.runs, args.timeout, agy)


if __name__ == "__main__":
    sys.exit(main())
