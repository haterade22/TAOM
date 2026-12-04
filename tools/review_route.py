#!/usr/bin/env python3
"""Route a git change to its review tier and checklists using routing.toml.

Reads tracked changes against <base> plus untracked files, evaluates each rule
in routing.toml (glob match plus optional line-pattern match), and prints the
lowest matching tier and the union of checklists with the rule and file that
selected each.

Exit codes:
  0  change routed
  2  usage error, git failure, or missing/invalid routing file
  3  no changed files (prints UNCHECKED: no change)
"""

import argparse
import json
import re
import shutil
import subprocess
import sys
import tomllib
from pathlib import Path

NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
DEFAULT_ROUTING = ".claude/skills/deep-review/routing.toml"


class RouteError(Exception):
    """Usage, git, or routing configuration error."""


def matches(path: str, globs) -> bool:
    """`**` matches any depth, `*` stays inside one folder."""
    path = path.replace("\\", "/")
    for glob in globs:
        pattern = re.escape(glob).replace(r"\*\*/", "(?:.*/)?").replace(r"\*\*", ".*").replace(r"\*", "[^/]*").replace(r"\?", "[^/]")
        if re.fullmatch(pattern, path):
            return True
    return False


def run_git(cwd: Path, *args: str) -> tuple[int, str]:
    """Run git with core.quotePath=false and return (exit_code, text)."""
    exe = shutil.which("git") or "git"
    try:
        proc = subprocess.run(
            [exe, "-c", "core.quotePath=false", *args],
            cwd=cwd,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            stdin=subprocess.DEVNULL,
            creationflags=NO_WINDOW,
            timeout=120,
        )
    except (OSError, subprocess.TimeoutExpired) as ex:
        return 127, str(ex)
    raw = proc.stdout if proc.returncode == 0 else proc.stdout + proc.stderr
    return proc.returncode, raw.decode("utf-8", "replace")


def git_root(cwd: Path) -> Path:
    rc, out = run_git(cwd, "rev-parse", "--show-toplevel")
    if rc != 0 or not out.strip():
        raise RouteError(f"cannot find git root from {cwd}: {out.strip()}")
    return Path(out.strip())


def is_tier(value) -> bool:
    return isinstance(value, int) and not isinstance(value, bool) and value in (1, 2, 3)


def is_str_list(value) -> bool:
    return isinstance(value, list) and all(isinstance(item, str) and bool(item.strip()) for item in value)


def load_routing(path: Path) -> dict:
    """Load and validate routing.toml."""
    if not path.is_file():
        raise RouteError(f"routing file not found: {path}")
    try:
        data = tomllib.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeDecodeError, tomllib.TOMLDecodeError) as ex:
        raise RouteError(f"invalid routing file {path}: {ex}")
    docs = data.get("docs")
    if not isinstance(docs, dict) or not is_str_list(docs.get("globs")):
        raise RouteError(f"{path}: [docs] must define globs as a list of strings")
    default = data.get("default")
    if not isinstance(default, dict) or not is_tier(default.get("tier")) or not is_str_list(default.get("checklists")):
        raise RouteError(f"{path}: [default] must define tier (1, 2 or 3) and checklists")
    raw_rules = data.get("rule", [])
    if not isinstance(raw_rules, list):
        raise RouteError(f"{path}: [[rule]] must be a list of tables")
    rules = []
    for idx, rule in enumerate(raw_rules, 1):
        if not isinstance(rule, dict):
            raise RouteError(f"{path}: rule {idx} must be a table")
        name = rule.get("name")
        if not isinstance(name, str) or not name.strip():
            raise RouteError(f"{path}: rule {idx} needs a non-empty name")
        globs = rule.get("globs")
        if not is_str_list(globs) or not globs:
            raise RouteError(f"{path}: rule {name!r} needs a non-empty globs list")
        if not is_tier(rule.get("tier")):
            raise RouteError(f"{path}: rule {name!r} needs tier 1, 2 or 3")
        if not is_str_list(rule.get("checklists")):
            raise RouteError(f"{path}: rule {name!r} needs checklists as a list of strings")
        compiled = None
        if "pattern" in rule:
            if not isinstance(rule["pattern"], str):
                raise RouteError(f"{path}: rule {name!r} pattern must be a string")
            if rule["pattern"]:
                try:
                    compiled = re.compile(rule["pattern"])
                except re.error as ex:
                    raise RouteError(f"{path}: rule {name!r} has invalid regex: {ex}")
        rules.append({
            "name": name,
            "globs": list(globs),
            "tier": rule["tier"],
            "checklists": list(rule["checklists"]),
            "compiled": compiled,
        })
    whole = data.get("whole_change", {})
    if not isinstance(whole, dict):
        raise RouteError(f"{path}: [whole_change] must be a table")
    whole_tiers = whole.get("tiers", [])
    if not isinstance(whole_tiers, list) or not all(is_tier(t) for t in whole_tiers):
        raise RouteError(f"{path}: [whole_change].tiers must be a list of tier numbers")
    whole_model = whole.get("model", "")
    if not isinstance(whole_model, str):
        raise RouteError(f"{path}: [whole_change].model must be a string")
    return {
        "docs": {"globs": list(docs["globs"])},
        "default": {"tier": default["tier"], "checklists": list(default["checklists"])},
        "rules": rules,
        "whole_change": {"tiers": list(whole_tiers), "model": whole_model},
    }


def changed_files(root: Path, base: str) -> tuple[list[str], set[str]]:
    """Return (sorted_all_paths, untracked_paths) relative to root."""
    if base.startswith("-"):  # git would read it as an option, and `--output=<file>` writes a file
        raise RouteError(f"--base must name a commit, not an option: {base}")
    rc, diff_out = run_git(root, "diff", "--name-only", "--no-renames", "-z", base)  # a move keeps its old path in the route
    if rc != 0:
        raise RouteError(f"git diff --name-only {base} failed: {diff_out.strip()}")
    rc, untracked_out = run_git(root, "ls-files", "-z", "--others", "--exclude-standard")
    if rc != 0:
        raise RouteError(f"git ls-files failed: {untracked_out.strip()}")
    # -z: git quotes no name, so a tab, a quote or a backslash in a name stays as it is
    tracked = {name for name in diff_out.split("\0") if name}
    untracked = {name for name in untracked_out.split("\0") if name}
    return sorted(tracked | untracked), untracked


def changed_lines(root: Path, base: str, path: str, is_untracked: bool) -> list[str]:
    """Return added or removed lines for a tracked file, or all lines for an untracked file."""
    if is_untracked:
        target = root / path
        if not target.is_file():
            return []
        return target.read_text(encoding="utf-8", errors="replace").splitlines()
    rc, out = run_git(root, "diff", "-U0", base, "--", path)
    if rc != 0:
        raise RouteError(f"git diff failed for {path}: {out.strip()}")
    lines, in_hunk = [], False
    for line in out.splitlines():  # the file header ends at the first @@: an added "++x" is "+++x" in a hunk
        if line.startswith("@@"):
            in_hunk = True
        elif in_hunk and line[:1] in ("+", "-"):
            lines.append(line[1:])
    return lines


def route_change(root: Path, cfg: dict, base: str) -> dict | None:
    """Compute the tier, checklists, and file breakdown, or None when no file changed."""
    files, untracked = changed_files(root, base)
    if not files:
        return None
    checklist_reasons: dict[str, dict[str, str]] = {}
    file_rows = []
    for path in files:
        lines_cache = None
        matched = []
        for rule in cfg["rules"]:
            if not matches(path, rule["globs"]):
                continue
            if rule["compiled"] is not None:
                if lines_cache is None:
                    lines_cache = changed_lines(root, base, path, path in untracked)
                if not any(rule["compiled"].search(line) for line in lines_cache):
                    continue
            matched.append(rule)
        if matched:
            file_tier = min(r["tier"] for r in matched)
            rule_names = [r["name"] for r in matched]
            for rule in matched:
                for cl in rule["checklists"]:
                    checklist_reasons.setdefault(cl, {}).setdefault(rule["name"], path)
        elif matches(path, cfg["docs"]["globs"]):
            file_tier = 3
            rule_names = ["docs"]
        else:
            file_tier = cfg["default"]["tier"]
            rule_names = ["default"]
            for cl in cfg["default"]["checklists"]:
                checklist_reasons.setdefault(cl, {}).setdefault("default", path)
        file_rows.append({"path": path, "tier": file_tier, "rules": rule_names})
    overall_tier = min(row["tier"] for row in file_rows)
    checklists = [
        {"name": name, "why": [f"{rname}: {fpath}" for rname, fpath in reasons.items()]}
        for name, reasons in sorted(checklist_reasons.items())
    ]
    return {
        "tier": overall_tier,
        "checklists": checklists,
        "whole_change": overall_tier in cfg["whole_change"]["tiers"],
        "whole_change_model": cfg["whole_change"]["model"],
        "files": file_rows,
    }


def format_text(result: dict) -> str:
    """Format a routing result as plain text."""
    lines = [f"Tier: {result['tier']}"]
    if result["whole_change"]:
        model = result["whole_change_model"] or "default"
        lines.append(f"Whole-change reviewer: yes (model: {model})")
    else:
        lines.append("Whole-change reviewer: no")
    if result["checklists"]:
        lines.append("Checklists:")
        for item in result["checklists"]:
            lines.append(f"  - {item['name']} ({'; '.join(item['why'])})")
    else:
        lines.append("Checklists: none")
    lines.append("Files:")
    for item in result["files"]:
        lines.append(f"  - {item['path']} [tier {item['tier']}: {', '.join(item['rules'])}]")
    return "\n".join(lines)


def main(argv=None) -> int:
    for stream in (sys.stdout, sys.stderr):  # a path that the console code page cannot show must not crash the route
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--base", default="HEAD", help="git ref to diff against (default: HEAD)")
    parser.add_argument("--routing", "--config", dest="routing", help=f"routing.toml path (default: <root>/{DEFAULT_ROUTING})")
    parser.add_argument("--root", help="checkout root folder (default: git top level)")
    parser.add_argument("--json", action="store_true", help="print result as JSON")
    try:
        args = parser.parse_args(argv)
    except SystemExit as ex:
        return ex.code if isinstance(ex.code, int) else 2
    try:
        if args.root and not Path(args.root).is_dir():
            raise RouteError(f"root is not a directory: {args.root}")
        root = git_root(Path(args.root).resolve() if args.root else Path.cwd())  # git names paths from the top level
        if args.routing:
            raw_routing = Path(args.routing)
            routing_path = raw_routing if (raw_routing.is_absolute() or raw_routing.exists()) else (root / raw_routing)
        else:
            routing_path = root / DEFAULT_ROUTING
        cfg = load_routing(routing_path)
        result = route_change(root, cfg, args.base)
    except RouteError as ex:
        print(f"review_route: {ex}", file=sys.stderr)
        return 2
    if result is None:
        print("UNCHECKED: no change")
        return 3
    if args.json:
        print(json.dumps(result, indent=2))
    else:
        print(format_text(result))
    return 0


if __name__ == "__main__":
    sys.exit(main())
