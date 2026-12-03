#!/usr/bin/env python
"""Reviewer benchmark: measure how well a model reviews two fixed TAOM changes, blind.

    python tools/review_bench.py prepare --work-dir E:/repos/taom-review-bench
    python tools/review_bench.py run     --work-dir E:/repos/taom-review-bench --reps 3
    python tools/review_bench.py score   --work-dir E:/repos/taom-review-bench --others
    python tools/review_bench.py clean   --work-dir E:/repos/taom-review-bench

`run` is a paid dispatch to every provider in tools/review_bench_packets/providers.json: run it only
on the maintainer's word (.ai/policy.md "Paid dispatch authority"). `prepare` makes one throwaway git
worktree for each packet at the packet's own commit, so the result does not move with trunk, and
removes the client loader files there so every model gets the project rules through the prompt only.
`score` marks each report against the packet's labels; a finding that matches no label is listed for
a manual check, and that check is part of the method. Method, results and limits:
docs/features/review-benchmark.md.
"""
import argparse
import json
import os
import re
import shutil
import statistics
import subprocess
import sys
import threading
import time
from pathlib import Path

import gemini_review
import grok_review

TOOLS_DIR = Path(__file__).resolve().parent
PACKETS_DIR = str(TOOLS_DIR / "review_bench_packets")
PROVIDERS_PATH = str(TOOLS_DIR / "review_bench_packets" / "providers.json")
PROMPT_LINE = gemini_review.prompt_line("_bench/PROMPT.md")
# Files that make one client load project context the others do not get.
LOADER_FILES = ("CLAUDE.md", ".mcp.json")
LOADER_DIRS = (".codex", ".agents")
CLAUDE_SETTINGS = ("settings.json", "settings.local.json")


def load_packet(packet_id):
    return json.loads((Path(PACKETS_DIR) / packet_id / "packet.json").read_text(encoding="utf-8"))


def packet_ids():
    return sorted(p.parent.name for p in Path(PACKETS_DIR).glob("*/packet.json"))


def load_providers():
    return json.loads(Path(PROVIDERS_PATH).read_text(encoding="utf-8"))["providers"]


# ---- reading a client's output ----

def _last_report(text):
    """The last top-level JSON object in the text that has a findings list, or None."""
    decoder = json.JSONDecoder()
    best, index = None, 0
    while True:
        start = text.find("{", index)
        if start < 0:
            return best
        try:
            value, end = decoder.raw_decode(text[start:])
        except ValueError:
            index = start + 1
            continue
        if isinstance(value, dict) and isinstance(value.get("findings"), list):
            best = value
        index = start + end


def _field(raw, name):
    try:
        data = json.loads(raw)
    except ValueError:
        return ""
    return str(data.get(name) or "") if isinstance(data, dict) else ""


def _last_assistant(raw):
    last = ""
    for line in raw.splitlines():
        try:
            event = json.loads(line)
        except ValueError:
            continue
        if isinstance(event, dict) and event.get("role") == "assistant" and str(event.get("content") or "").strip():
            last = str(event["content"])
    return last


EXTRACTORS = {
    "agy-json": lambda raw: _field(raw, "response"),
    "claude-json": lambda raw: _field(raw, "result"),
    "grok-json": lambda raw: _field(raw, "text"),
    "jsonl-assistant": _last_assistant,
    "text": lambda raw: raw,
}


def extract_report(kind, raw):
    """The model's review report from a client's raw output, or None when there is none."""
    return _last_report(EXTRACTORS[kind](raw))


# ---- scoring ----

def labels_for(packet, finding):
    """The packet labels one finding matches. Patterns see the text fields; evidence only where a label asks."""
    text = " ".join(str(finding.get(k, "")) for k in packet["text_fields"]).lower()
    both = text + " " + str(finding.get("evidence", "")).lower()
    path = str(finding.get("path", "")).lower()

    for label in packet["labels"]:
        if label.get("exclusive") and label.get("path_contains") and label["path_contains"] in path:
            return [label["id"]]

    found = []
    for label in packet["labels"]:
        if "pattern" in label:
            hit = re.search(label["pattern"], text) and (
                "also_requires" not in label or re.search(label["also_requires"], both))
        elif "evidence_pattern" in label:
            hit = re.search(label["evidence_pattern"], both)
        else:
            hit = False
        if hit:
            found.append(label["id"])

    for label in packet["labels"]:
        if label["id"] in found and any(other in found for other in label.get("dropped_by", [])):
            if not (label.get("unless_text") and label["unless_text"] in text):
                found.remove(label["id"])
    return found


def score_run(packet, report):
    """One run's score, or None for a run with no report (invalid is never zero)."""
    if report is None:
        return None
    kinds = {label["id"]: label for label in packet["labels"]}
    labels, unmatched = set(), 0
    for finding in report.get("findings") or []:
        got = labels_for(packet, finding)
        unmatched += not got
        labels.update(got)
    inline = {kinds[l]["alias_of"] for l in labels if kinds[l]["kind"] == "inline"}
    defects = {l for l in labels if kinds[l]["kind"] == "defect"}
    score = {"labels": sorted(labels), "findings": len(report.get("findings") or []), "unmatched": unmatched,
             "defects": len(defects), "weighted": sum(kinds[l]["weight"] for l in defects),
             "weighted_with_inline": sum(kinds[l]["weight"] for l in defects | inline)}
    for kind, name in (("decoy", "decoys"), ("bonus", "bonus"), ("true", "true"), ("not_defect", "not_defect"),
                       ("undecided", "undecided"), ("arguable", "arguable")):
        score[name] = sum(1 for l in labels if kinds[l]["kind"] == kind)
    return score


# ---- the throwaway worktrees ----

def neutralize(root):
    """Remove the files through which one client would load project context the others do not get."""
    root = Path(root)
    for name in LOADER_FILES:
        (root / name).unlink(missing_ok=True)
    for name in LOADER_DIRS:
        shutil.rmtree(root / name, ignore_errors=True)
    if (root / ".claude").is_dir():
        (root / ".claude").rename(root / "_claude")
    for name in CLAUDE_SETTINGS:
        (root / "_claude" / name).unlink(missing_ok=True)


def _git(args, cwd, check=True):
    done = subprocess.run(["git"] + args, cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if check and done.returncode != 0:
        raise SystemExit(f"git {' '.join(args)} failed in {cwd}:\n{done.stderr.strip()}")
    return done.stdout


def _state_path(work_dir):
    return Path(work_dir) / "state.json"


def cmd_prepare(args):
    work = Path(args.work_dir)
    if _state_path(work).exists():
        raise SystemExit(f"{work} is already prepared; run `clean` first")
    work.mkdir(parents=True, exist_ok=True)
    repo = str(TOOLS_DIR.parent)
    state = {"worktrees": {}}
    for packet_id in packet_ids():
        packet = load_packet(packet_id)
        source = Path(PACKETS_DIR) / packet_id
        tree = work / packet_id
        _git(["worktree", "add", "--detach", str(tree), packet["base_commit"]], repo)
        bench = tree / "_bench"
        bench.mkdir()
        if packet.get("seed_patch"):
            _git(["apply", "--whitespace=nowarn", str(source / packet["seed_patch"])], str(tree))
            shutil.copyfile(source / packet["seed_patch"], bench / "task.patch")
        else:
            (bench / "task.patch").write_bytes(subprocess.run(
                ["git", "show", packet["patch_from_commit"]], cwd=str(tree), capture_output=True, check=True).stdout)
        shutil.copyfile(source / "PROMPT.md", bench / "PROMPT.md")
        neutralize(tree)
        state["worktrees"][packet_id] = {"path": tree.as_posix(), "baseline": gemini_review.git_tree_state(str(tree))}
        print(f"prepared {packet_id} at {packet['base_commit']}: {tree}")
    _state_path(work).write_text(json.dumps(state, indent=1), encoding="utf-8")
    return 0


def cmd_clean(args):
    state_file = _state_path(args.work_dir)
    if not state_file.exists():
        raise SystemExit(f"nothing prepared in {args.work_dir}")
    repo = str(TOOLS_DIR.parent)
    for packet_id, entry in json.loads(state_file.read_text(encoding="utf-8"))["worktrees"].items():
        _git(["worktree", "remove", "--force", entry["path"]], repo, check=False)
        print(f"removed worktree {entry['path']}")
    state_file.unlink()
    print(f"the run outputs stay in {Path(args.work_dir) / 'runs'}")
    return 0


# ---- running ----

def find_clients():
    """Placeholder to executable, for the clients whose installer does not put them on every shell's PATH."""
    return {"{agy}": gemini_review.find_agy(), "{grok}": grok_review.find_grok()}


def client_path(provider, clients):
    """The provider's executable, or None. An npm client is a .cmd file, which Popen does not find by its bare name."""
    name = provider["argv"][0]
    return clients[name] if name in clients else shutil.which(name)


def fill_argv(argv, line, out, settings):
    values = {"{line}": line, "{out}": out, "{settings}": settings}
    return [values.get(part, part) for part in argv]


def _run_series(provider, packet_id, entry, runs_dir, reps, client, log):
    for rep in range(1, reps + 1):
        base = runs_dir / packet_id / f"{provider['id']}-{rep}"
        if base.with_suffix(".meta.json").exists():
            continue
        base.parent.mkdir(parents=True, exist_ok=True)
        out_file = str(base) + ".final.txt"
        argv = [client] + fill_argv(provider["argv"][1:], PROMPT_LINE, out_file, gemini_review.SETTINGS_PATH)
        started = time.time()
        done = subprocess.run(argv, cwd=entry["path"], capture_output=True, text=True, encoding="utf-8",
                              errors="replace", stdin=subprocess.DEVNULL, env={**os.environ, **provider.get("env", {})})
        raw = done.stdout
        if provider["capture"] == "out-file":  # a client that failed wrote no file: an invalid run, not a crash
            raw = Path(out_file).read_text(encoding="utf-8", errors="replace") if Path(out_file).exists() else ""
        base.with_suffix(".raw").write_text(raw, encoding="utf-8")
        base.with_suffix(".stderr").write_text(done.stderr, encoding="utf-8")
        changed = gemini_review.git_tree_state(entry["path"]) != entry["baseline"]
        meta = {"provider": provider["id"], "model": provider["model"], "effort": provider["effort"], "packet": packet_id,
                "rep": rep, "exit": done.returncode, "seconds": int(time.time() - started), "tree_changed": changed}
        base.with_suffix(".meta.json").write_text(json.dumps(meta), encoding="utf-8")
        log(f"{packet_id} {provider['id']} rep {rep}: exit {done.returncode}, {meta['seconds']} s"
            + (", THE WORKING TREE CHANGED: series stopped" if changed else ""))
        if changed:
            return


def cmd_run(args):
    state_file = _state_path(args.work_dir)
    if not state_file.exists():
        raise SystemExit(f"run `prepare --work-dir {args.work_dir}` first")
    state = json.loads(state_file.read_text(encoding="utf-8"))
    wanted = set(args.providers.split(",")) if args.providers else None
    providers = [p for p in load_providers() if wanted is None or p["id"] in wanted]
    if not providers:
        raise SystemExit(f"no provider matches {args.providers}")
    found = find_clients()
    clients = {p["id"]: client_path(p, found) for p in providers}
    missing = [name for name, path in clients.items() if not path]
    if missing:
        raise SystemExit(f"no client on this machine for: {', '.join(missing)}; this tool does not install one")
    lock = threading.Lock()

    def log(message):
        with lock:
            print(message, flush=True)

    runs_dir = Path(args.work_dir) / "runs"
    threads = [threading.Thread(target=_run_series, args=(p, packet_id, entry, runs_dir, args.reps, clients[p["id"]], log))
               for p in providers for packet_id, entry in state["worktrees"].items()]
    for thread in threads:
        thread.start()
    for thread in threads:
        thread.join()
    return 0


def cmd_score(args):
    runs_dir = Path(args.work_dir) / "runs"
    providers = {p["id"]: p for p in load_providers()}
    for packet_id in packet_ids():
        packet = load_packet(packet_id)
        kinds = {label["id"]: label for label in packet["labels"]}
        seeded = any(label["kind"] == "defect" for label in packet["labels"])
        print(f"\n===== {packet['title']} =====")
        unmatched = []
        ids = sorted({p.name.rsplit("-", 1)[0] for p in (runs_dir / packet_id).glob("*.meta.json")})
        for provider_id in ids:
            scores, invalid, seconds = [], [], []
            for meta_file in sorted((runs_dir / packet_id).glob(f"{provider_id}-*.meta.json")):
                meta = json.loads(meta_file.read_text(encoding="utf-8"))
                raw = meta_file.with_name(meta_file.name.replace(".meta.json", ".raw")).read_text(encoding="utf-8", errors="replace")
                kind = providers[provider_id]["extract"] if provider_id in providers else "text"
                report = extract_report(kind, raw)
                score = score_run(packet, report)
                if score is None or meta.get("tree_changed"):
                    invalid.append(meta["rep"])
                    continue
                scores.append(score)
                seconds.append(meta["seconds"])
                unmatched += [(provider_id, meta["rep"], f) for f in report["findings"] if not labels_for(packet, f)]
            line = f"{provider_id:8} valid {len(scores)}" + (f", INVALID reps {invalid}" if invalid else "")
            if scores:
                main_key = "weighted" if seeded else "true"
                values = [s[main_key] for s in scores]
                top = sum(l["weight"] for l in packet["labels"] if l["kind"] == "defect") if seeded else \
                    sum(1 for l in packet["labels"] if l["kind"] == "true")
                line += (f" | {'weighted recall' if seeded else 'verified problems'} of {top}: "
                         f"mean {statistics.mean(values):.1f}, min {min(values)}, max {max(values)}")
                if seeded:
                    line += f" | with inline credit {statistics.mean(s['weighted_with_inline'] for s in scores):.1f}"
                    line += f" | decoys {sum(s['decoys'] for s in scores)}"
                else:
                    line += f" | known non-defects {sum(s['not_defect'] for s in scores)} | undecided {sum(s['undecided'] for s in scores)}"
                line += f" | unmatched {sum(s['unmatched'] for s in scores)} | seconds mean {statistics.mean(seconds):.0f}"
            print(line)
            if scores:
                print("   hit rate: " + "  ".join(
                    f"{label} {sum(1 for s in scores if label in s['labels'])}/{len(scores)}"
                    for label in kinds if kinds[label]["kind"] != "inline"))
        if args.others and unmatched:
            print("\n--- unmatched findings: verify each in the code, then add a label to packet.json ---")
            for provider_id, rep, f in unmatched:
                print(f"[{provider_id}-{rep}] {f.get('severity')} {f.get('path')}:{f.get('line')}\n   {f.get('claim')}")
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    for name, handler in (("prepare", cmd_prepare), ("run", cmd_run), ("score", cmd_score), ("clean", cmd_clean)):
        p = sub.add_parser(name)
        p.add_argument("--work-dir", required=True, help="a folder outside the checkout for the worktrees and outputs")
        p.set_defaults(handler=handler)
        if name == "run":
            p.add_argument("--reps", type=int, default=3, help="runs for each provider and packet (one run is one sample)")
            p.add_argument("--providers", help="comma-separated provider ids (default: every row)")
        if name == "score":
            p.add_argument("--others", action="store_true", help="list the findings that match no label")
    args = parser.parse_args(argv)
    return args.handler(args)


if __name__ == "__main__":
    sys.exit(main())
