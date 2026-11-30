"""Decision ledger (#1654): a session records why it chose, a review marks a short list, the maintainer judges it.

    python tools/decisions.py log --what "<the fork>" --options "A | B" --chose A --why "<reason>"
        --evidence "<path, command or none>" --confidence certain|likely|guessing
        --expect "<what is true later if this was right>" [--kind K] [--issue N] [--undo "<how>"] [--agent NAME]
    python tools/decisions.py outcome <id> --result held|reversed|corrected --ref "<commit, issue or words>"
    python tools/decisions.py verdict <id> --verdict good|wrong|weak-reason|make-rule [--words "..."] [--promoted "<path>"]
    python tools/decisions.py review [--since DAYS] [--judged] [--add ID ...] [--out FOLDER] | review --stats
    python tools/decisions.py coverage [--ledger FOLDER]

A decision is a point where a second workable option existed. Lines are JSON, one file per session, append-only, in
<git common dir>/taom-decisions/, which every worktree shares and git never tracks. A record is never edited: an outcome
or a verdict is a later line that names the record's id, written to the file of the session that learned it.

review joins the lines, marks records (MARKS, strongest first) and writes pack.json and review.html to a folder outside
the repo. The same fork is the same --what text once case, punctuation and spacing are folded; the /decision-review
skill groups forks that differ in wording. coverage compares the sessions in a checkout's edit ledger
(.claude/logs/sessions/*.edits, kept seven days) with the sessions that wrote a record.

A client with no Claude session passes --session. Exit codes: 0 done; 1 the store could not be read or written;
2 usage, a refused field, an unknown id, no session; 3 coverage UNCHECKED (no edit ledger).
"""

import argparse
import html
import json
import os
import re
import secrets
import subprocess
import sys
import tempfile
import time
from dataclasses import dataclass
from pathlib import Path

KINDS = ("design", "scope", "tool", "assumption", "deviation", "other")
CONFIDENCES = ("certain", "likely", "guessing")
RESULTS = ("held", "reversed", "corrected")
VERDICTS = ("good", "wrong", "weak-reason", "make-rule")
MARKS = ("outcome-bad", "inconsistent", "weak-basis", "deviation", "repeated", "picked")
MARK_TEXT = {
    "outcome-bad": "the result was reversed or corrected",
    "inconsistent": "another record answers the same fork differently",
    "weak-basis": "a guess, or no evidence",
    "deviation": "went against a rule or a plan",
    "repeated": "same answer in three or more sessions: a rule candidate",
    "picked": "added by the sorting pass (review --add)",
}
MAX_TEXT = 1000
REPEAT_SESSIONS = 3
USAGE = 2
STORE_ERROR = 1
UNCHECKED = 3


@dataclass(frozen=True)
class Me:
    session: str
    agent: str
    worktree: str
    branch: str
    head: str
    claim: str


@dataclass(frozen=True)
class Loaded:
    lines: list
    bad: int


class Refused(ValueError):
    pass


def _clean_session(raw):
    return re.sub(r"[^A-Za-z0-9_-]+", "-", raw or "").strip("-")[:64]


def _text(flag, value, required=True):
    value = (value or "").strip()
    if required and not value:
        raise Refused(f"{flag} is empty")
    if len(value) > MAX_TEXT:
        raise Refused(f"{flag} is {len(value)} characters; the limit is {MAX_TEXT}. Put the detail in a file and name it in --evidence.")
    return value


def new_record(args, me, now, token):
    options = [o.strip() for o in args.options.split("|") if o.strip()]
    if len(options) < 2:
        raise Refused("--options needs two or more options, separated by |: a decision is a point where a second workable option existed")
    chosen = [o for o in options if o.lower() == args.chose.strip().lower()]
    if not chosen:
        raise Refused(f"--chose {args.chose.strip()!r} is not one of the options: {' | '.join(options)}")
    return {
        "v": 1, "type": "decision", "id": f"d-{time.strftime('%Y%m%d%H%M%S', time.gmtime(now))}-{token}", "ts": now,
        "session": me.session, "agent": args.agent or me.agent, "worktree": me.worktree, "branch": me.branch, "head": me.head, "claim": me.claim,
        "kind": args.kind, "what": _text("--what", args.what), "options": [_text("--options", o) for o in options], "chose": chosen[0],
        "why": _text("--why", args.why), "evidence": _text("--evidence", args.evidence), "confidence": args.confidence,
        "expect": _text("--expect", args.expect), "issue": _text("--issue", args.issue, required=False), "undo": _text("--undo", args.undo, required=False),
    }


def append(store, session, line):
    store = Path(store)
    store.mkdir(parents=True, exist_ok=True)
    with open(store / f"{session}.jsonl", "a", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(line, ensure_ascii=False) + "\n")


def load(store):
    """Every readable line of every session file, and the count of lines that were not a JSON object with a type."""
    lines, bad = [], 0
    for path in sorted(Path(store).glob("*.jsonl")) if Path(store).is_dir() else []:
        for raw in path.read_text(encoding="utf-8").splitlines():
            if not raw.strip():
                continue
            try:
                line = json.loads(raw)
            except ValueError:
                line = None
            if isinstance(line, dict) and line.get("type") in ("decision", "outcome", "verdict") and isinstance(line.get("id"), str):
                lines.append(line)
            else:
                bad += 1
    return Loaded(lines, bad)


def join(lines):
    """The decisions in time order, each with its outcomes, its verdicts and the latest verdict as the current one."""
    found = {}
    for line in lines:
        if line["type"] == "decision":
            found[line["id"]] = dict(line, outcomes=[], verdicts=[], verdict=None, marks=[])
    for line in sorted((x for x in lines if x["type"] != "decision"), key=lambda x: x.get("ts", 0)):
        target = found.get(line["id"])
        if target is None:
            continue
        if line["type"] == "outcome":
            target["outcomes"].append(line)
        else:
            target["verdicts"].append(line)
            target["verdict"] = line
    return sorted(found.values(), key=lambda d: (d.get("ts", 0), d["id"]))


def fork_key(what):
    return " ".join(re.findall(r"[a-z0-9]+", (what or "").lower()))


def mark(decisions):
    """Sets each decision's marks, strongest first. Judge the whole store: a twin outside a review window still counts."""
    forks = {}
    for d in decisions:
        forks.setdefault(fork_key(d.get("what")), []).append(d)
    for d in decisions:
        twins = forks[fork_key(d.get("what"))]
        answers = {str(t.get("chose", "")).lower() for t in twins}
        got = set()
        if any(o.get("result") in ("reversed", "corrected") for o in d["outcomes"]):
            got.add("outcome-bad")
        if len(answers) > 1:
            got.add("inconsistent")
        elif len({t.get("session") for t in twins}) >= REPEAT_SESSIONS:
            got.add("repeated")
        if d.get("confidence") == "guessing" or str(d.get("evidence", "")).strip().lower() == "none":
            got.add("weak-basis")
        if d.get("kind") == "deviation":
            got.add("deviation")
        d["marks"] = [m for m in MARKS if m in got]
    return decisions


def short_list(decisions, judged=False):
    """The marked decisions without a verdict (with one too, when judged), strongest mark first, then oldest first."""
    picked = [d for d in decisions if d["marks"] and (judged or d["verdict"] is None)]
    return sorted(picked, key=lambda d: (MARKS.index(d["marks"][0]), d.get("ts", 0), d["id"]))


def stats_lines(decisions):
    head = f"{'kind':<12}{'total':>7}" + "".join(f"{v:>13}" for v in VERDICTS) + f"{'unjudged':>10}"
    lines = [head]
    for kind in KINDS:
        rows = [d for d in decisions if d.get("kind") == kind]
        counts = [sum(1 for d in rows if d["verdict"] and d["verdict"].get("verdict") == v) for v in VERDICTS]
        lines.append(f"{kind:<12}{len(rows):>7}" + "".join(f"{c:>13}" for c in counts) + f"{sum(1 for d in rows if d['verdict'] is None):>10}")
    return lines


def coverage(ledger, decisions):
    """(sessions that edited files, those of them with no decision record)."""
    edited = sorted(p.name[: -len(".edits")] for p in Path(ledger).glob("*.edits"))
    recorded = {d.get("session") for d in decisions}
    return edited, [s for s in edited if s not in recorded]


def _when(ts):
    return time.strftime("%Y-%m-%d %H:%M UTC", time.gmtime(ts or 0))


def _card(d):
    e = html.escape
    options = " | ".join(f"<b>{e(o)}</b>" if o == d.get("chose") else e(o) for o in d.get("options", []))
    outcomes = "".join(f"<li>{e(o.get('result', '?'))}: {e(o.get('ref', ''))} ({e(_when(o.get('ts')))})</li>" for o in d["outcomes"])
    marks = "".join(f'<span class="mark" title="{e(MARK_TEXT[m])}">{e(m)}</span>' for m in d["marks"])
    radios = "".join(f'<label><input type="radio" name="{e(d["id"])}" value="{v}"> {v}</label>' for v in VERDICTS)
    rows = [("Options", options), ("Why", e(d.get("why", ""))), ("Evidence", e(d.get("evidence", ""))),
            ("Confidence", e(d.get("confidence", ""))), ("Expected", e(d.get("expect", "")))]
    if outcomes:
        rows.append(("Outcome", f"<ul>{outcomes}</ul>"))
    if d.get("undo"):
        rows.append(("Undo", e(d["undo"])))
    body = "".join(f"<dt>{k}</dt><dd>{v}</dd>" for k, v in rows)
    where = " ".join(x for x in (d.get("kind", ""), d.get("branch", ""), f"#{d['issue']}" if d.get("issue") else "", _when(d.get("ts")),
                                 "session " + str(d.get("session", ""))[:8]) if x)
    return (f'<section class="card" data-id="{e(d["id"])}"><h2>{e(d.get("what", ""))}</h2><p class="meta">{marks} {e(d["id"])} &middot; {e(where)}</p>'
            f'<dl>{body}</dl><div class="judge">{radios}<input type="text" placeholder="your words (optional)"></div></section>')


PAGE = """<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Decision review</title><style>
:root{color-scheme:light dark;--bg:#fafaf7;--fg:#1c1c1a;--dim:#66665f;--line:#d8d8d0;--card:#fff;--mark:#8a3b12;--markbg:#fbe9dc}
@media(prefers-color-scheme:dark){:root{--bg:#161614;--fg:#e8e8e2;--dim:#9a9a90;--line:#33332e;--card:#1e1e1b;--mark:#f0b089;--markbg:#3a2417}}
body{background:var(--bg);color:var(--fg);font:15px/1.5 system-ui,sans-serif;max-width:860px;margin:0 auto;padding:16px}
h1{font-size:1.3rem;margin:0 0 4px}h2{font-size:1.05rem;margin:0 0 4px}.meta,.sum{color:var(--dim);font-size:.85rem;margin:0 0 8px}
.card{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:14px;margin:14px 0}
dl{display:grid;grid-template-columns:6.5em 1fr;gap:4px 10px;margin:0 0 10px}dt{color:var(--dim)}dd{margin:0;overflow-wrap:anywhere}ul{margin:0;padding-left:1.1em}
.mark{background:var(--markbg);color:var(--mark);border-radius:4px;padding:1px 6px;margin-right:4px;font-size:.8rem}
.judge{display:flex;flex-wrap:wrap;gap:6px 14px;align-items:center;border-top:1px solid var(--line);padding-top:10px}
.judge input[type=text]{flex:1 1 220px;padding:5px 8px;border:1px solid var(--line);border-radius:5px;background:var(--bg);color:var(--fg)}
textarea{width:100%;box-sizing:border-box;min-height:7em;background:var(--card);color:var(--fg);border:1px solid var(--line);border-radius:6px;padding:8px}
button{padding:7px 14px;border-radius:6px;border:1px solid var(--line);background:var(--card);color:var(--fg);cursor:pointer}
</style></head><body><h1>Decision review</h1><p class="sum">__SUMMARY__</p>__CARDS__
<h2>Your answers</h2><p class="sum">Choose a verdict on each card. Copy this text into the chat.</p>
<textarea id="answers" readonly></textarea><p><button id="copy" type="button">Copy answers</button></p>
<script>
const box=document.getElementById('answers');
function build(){const out=[];document.querySelectorAll('.card').forEach(c=>{const r=c.querySelector('input[type=radio]:checked');
if(!r)return;const w=c.querySelector('input[type=text]').value.trim();out.push(c.dataset.id+' '+r.value+(w?' | '+w:''));});box.value=out.join('\\n');}
document.addEventListener('input',build);
document.getElementById('copy').addEventListener('click',()=>{box.select();if(navigator.clipboard)navigator.clipboard.writeText(box.value).catch(()=>{});});
</script></body></html>
"""


def write_review(out, window, picked, bad, since_days):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    counts = {"records": len(window), "short_list": len(picked), "judged": sum(1 for d in window if d["verdict"] is not None), "bad_lines": bad}
    pack = {"v": 1, "since_days": since_days, "counts": counts, "marks": MARK_TEXT, "short_list": picked, "records": window}
    (out / "pack.json").write_text(json.dumps(pack, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    summary = (f"{counts['records']} records in the last {since_days} days, {counts['short_list']} marked for you, {counts['judged']} judged before."
               + (f" {bad} unreadable lines in the store." if bad else ""))
    cards = "".join(_card(d) for d in picked) or "<p>No record is marked in this window.</p>"
    (out / "review.html").write_text(PAGE.replace("__SUMMARY__", html.escape(summary)).replace("__CARDS__", cards), encoding="utf-8")
    return counts


def _git(*args):
    try:
        out = subprocess.run(["git", *args], capture_output=True, text=True, timeout=10, check=False)
    except (OSError, subprocess.SubprocessError):
        return ""
    return out.stdout.strip() if out.returncode == 0 else ""


def default_store():
    common = _git("rev-parse", "--path-format=absolute", "--git-common-dir")
    return Path(common) / "taom-decisions" if common else None


def _default_ledger(repo):
    """The edit ledger of this checkout, else the main checkout's: a session that started there and entered a worktree keeps its ledger there."""
    common = _git("rev-parse", "--path-format=absolute", "--git-common-dir")
    roots = [repo] if repo else [_git("rev-parse", "--show-toplevel"), str(Path(common).parent) if common else ""]
    found = [Path(r) / ".claude" / "logs" / "sessions" for r in roots if r]
    return next((f for f in found if f.is_dir()), found[0] if found else None)


def _claim_keys(session):
    """The work-claim keys this session holds (tools/work_claims.py), joined by a comma."""
    common = _git("rev-parse", "--path-format=absolute", "--git-common-dir")
    keys = []
    for path in sorted((Path(common) / "taom-work-claims").glob("*.json")) if common and session else []:
        try:
            claim = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            continue
        if isinstance(claim, dict) and claim.get("session") == session:
            keys.append(str(claim.get("key", path.stem)))
    return ",".join(keys)


def current_me():
    session = _clean_session(os.environ.get("CLAUDE_CODE_SESSION_ID", ""))
    return Me(session=session, agent="", worktree=_git("rev-parse", "--show-toplevel") or os.getcwd().replace("\\", "/"),
              branch=_git("branch", "--show-current"), head=_git("rev-parse", "--short", "HEAD"), claim=_claim_keys(session))


def _say(text, stream=None):
    """Prints as ASCII: a console on a Windows code page dies on a character outside it."""
    print(text.encode("ascii", "backslashreplace").decode("ascii"), file=stream or sys.stdout)


def _parser():
    parser = argparse.ArgumentParser(description="Decision ledger: record why a session chose, review the records, keep the verdicts (#1654).")
    sub = parser.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("log", help="record one decision")
    for flag in ("--what", "--options", "--chose", "--why", "--evidence", "--expect"):
        p.add_argument(flag, required=True)
    p.add_argument("--confidence", required=True, choices=CONFIDENCES)
    p.add_argument("--kind", default="other", choices=KINDS)
    for flag in ("--issue", "--undo", "--agent"):
        p.add_argument(flag, default="")
    p = sub.add_parser("outcome", help="record what happened to a decision")
    p.add_argument("id")
    p.add_argument("--result", required=True, choices=RESULTS)
    p.add_argument("--ref", required=True)
    p = sub.add_parser("verdict", help="record the maintainer's verdict on a decision")
    p.add_argument("id")
    p.add_argument("--verdict", required=True, choices=VERDICTS)
    p.add_argument("--words", default="")
    p.add_argument("--promoted", default="")
    p = sub.add_parser("review", help="write the review pack and page, or print verdicts by kind")
    p.add_argument("--since", type=int, default=7, help="days back from now (default 7)")
    p.add_argument("--judged", action="store_true", help="keep records that have a verdict in the short list")
    p.add_argument("--add", action="append", default=[], metavar="ID", help="put this record on the short list too (repeatable)")
    p.add_argument("--out", type=Path, default=None, help="a folder outside the repo")
    p.add_argument("--stats", action="store_true", help="print verdicts by kind over the whole store and write nothing")
    p = sub.add_parser("coverage", help="list the sessions that edited files and wrote no record")
    p.add_argument("--ledger", type=Path, default=None)
    for name in ("log", "outcome", "verdict"):
        sub.choices[name].add_argument("--session", default="", help="the session to write as, for a client with no Claude session")
    return parser


def main(argv=None, me=None, store=None, repo=None, now=None, token=None):
    args = _parser().parse_args(argv)
    store = store or default_store()
    if store is None:
        _say("decisions: not inside a git checkout", sys.stderr)
        return USAGE
    me = me or current_me()
    if getattr(args, "session", ""):
        me = Me(_clean_session(args.session), me.agent, me.worktree, me.branch, me.head, me.claim)
    now = int(time.time()) if now is None else now
    try:
        if args.cmd in ("log", "outcome", "verdict"):
            if not me.session:
                raise Refused("no session: CLAUDE_CODE_SESSION_ID is not set, so pass --session <name>")
            if args.cmd == "log":
                line = new_record(args, me, now, token or secrets.token_hex(2))
            else:
                if args.id not in {x["id"] for x in load(store).lines if x["type"] == "decision"}:
                    raise Refused(f"no decision record has the id {args.id}")
                line = {"v": 1, "type": args.cmd, "id": args.id, "ts": now, "session": me.session}
                if args.cmd == "outcome":
                    line.update(result=args.result, ref=_text("--ref", args.ref))
                else:
                    line.update(verdict=args.verdict, words=_text("--words", args.words, required=False),
                                promoted=_text("--promoted", args.promoted, required=False))
            append(store, me.session, line)
            _say(f"recorded {line['id']}" + ("" if args.cmd == "log" else f" {args.cmd}"))
            return 0

        loaded = load(store)
        decisions = mark(join(loaded.lines))
        if args.cmd == "coverage":
            ledger = args.ledger or _default_ledger(repo)
            if ledger is None or not Path(ledger).is_dir():
                _say(f"NOTE: decision coverage UNCHECKED (no edit ledger at {ledger})")
                return UNCHECKED
            edited, missing = coverage(ledger, decisions)
            _say(f"decision records in {len(edited) - len(missing)} of {len(edited)} sessions that edited files in this checkout (the ledger keeps seven days)")
            for sid in missing:
                _say(f"  no record: {sid}")
            return 0
        if args.stats:
            for row in stats_lines(decisions):
                _say(row)
            return 0
        out = (args.out or Path(tempfile.gettempdir()) / "taom-decision-review" / time.strftime("%Y-%m-%d", time.gmtime(now))).resolve()
        repo = repo or _git("rev-parse", "--show-toplevel")
        if repo and (out == Path(repo).resolve() or Path(repo).resolve() in out.parents):
            raise Refused(f"--out {out} is inside the repo {repo}; the review must stay outside the repo")
        by_id = {d["id"]: d for d in decisions}
        for rid in args.add:
            if rid not in by_id:
                raise Refused(f"no decision record has the id {rid}")
            by_id[rid]["marks"].append("picked")
        window = [d for d in decisions if d.get("ts", 0) >= now - args.since * 86400 or d["id"] in args.add]
        counts = write_review(out, window, short_list(window, judged=args.judged), loaded.bad, args.since)
        _say(f"{counts['records']} records, {counts['short_list']} marked, {counts['judged']} judged"
             + (f", {loaded.bad} unreadable line{'s' if loaded.bad != 1 else ''} in the store" if loaded.bad else ""))
        _say(f"page: {out / 'review.html'}")
        _say(f"data: {out / 'pack.json'}")
        return 0
    except Refused as e:
        _say(f"decisions: {e}", sys.stderr)
        return USAGE
    except OSError as e:
        _say(f"decisions: {e}", sys.stderr)
        return STORE_ERROR


if __name__ == "__main__":
    sys.exit(main())
