#!/usr/bin/env bash
# test_hooks.sh — contract regression test for every Claude Code hook in this repo.
#
# WHY THIS EXISTS
# On 2026-08-31 every JSON-parsing hook wedged: they parsed stdin with `jq`, falling back
# to `python3`, and on the dev machine `python3` is a Microsoft Store App Execution Alias
# that prints nothing, never exits and ignores SIGTERM. No registration carried a
# `timeout`, so a Bash tool call paid one 600s PreToolUse batch plus one 600s PostToolUse
# batch: the 20.0-minute stalls in the overnight transcripts.
#
# The repair pass that followed introduced a second, quieter failure: timeouts were sized
# against each hook's FAST path, so `check-moduledata-validation` (27.0s of work) was
# registered at 5s. A harness timeout kill DISCARDS the hook's output, so an overrun is
# indistinguishable from a clean pass, and the gate was silently dead.
#
# Both classes are mechanical and both are caught here. Run before committing any change
# under .claude/hooks/, .claude/skills/*/\*.sh, or .claude/settings.json.
#
#   bash tools/test_hooks.sh            # all checks
#   bash tools/test_hooks.sh --verbose  # show every hook/payload result
#
# Exit 0 = all checks pass. Exit 1 = at least one failed.

set -uo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO" || exit 1

VERBOSE=0
[[ "${1:-}" == "--verbose" || "${1:-}" == "-v" ]] && VERBOSE=1

PASS=0; FAIL=0; FAILED_DETAIL=()

ok()   { PASS=$((PASS+1)); [[ $VERBOSE -eq 1 ]] && printf '  \033[32mok\033[0m   %s\n' "$1"; return 0; }
bad()  { FAIL=$((FAIL+1)); FAILED_DETAIL+=("$1"); printf '  \033[31mFAIL\033[0m %s\n' "$1"; return 0; }
head2() { printf '\n\033[1m%s\033[0m\n' "$1"; }

# A real interpreter for the harness itself.
#
# `python3` IS in this list, deliberately: the WindowsApps rejection below is what makes it
# safe, not the spelling. Omitting it would make this script exit 1 on any Linux box that
# ships only python3, which is most of them, and CI would then fail for the wrong reason.
HPY=""
for c in python python3 py; do
    p=$(command -v "$c" 2>/dev/null) || continue
    case "${p,,}" in *windowsapps*) continue ;; esac
    HPY="$p"; break
done
[[ -z "$HPY" ]] && { echo "test_hooks: no safe python for the harness itself; cannot run."; exit 1; }

# A PreToolUse gate's decision, read the way Claude Code reads it: only
# hookSpecificOutput.permissionDecision counts (hooks docs, "PreToolUse decision control").
# Empty output and {} are allow. A top-level permissionDecision or decision is BADSHAPE: the
# harness ignores it, which left nine gates inert until #647 while every text-matching test
# here passed.
decision_of() {
    printf '%s' "$1" | "$HPY" -c '
import json, sys
raw = sys.stdin.read().strip() or "{}"
try:
    d = json.loads(raw)
except Exception:
    print("invalid"); sys.exit()
if not isinstance(d, dict) or "permissionDecision" in d or "decision" in d:
    print("BADSHAPE"); sys.exit()
h = d.get("hookSpecificOutput")
if h is None:
    print("allow"); sys.exit()
ok = isinstance(h, dict) and h.get("hookEventName") == "PreToolUse"
if ok and "permissionDecision" not in h and h.get("additionalContext"):
    print("note"); sys.exit()
ok = ok and h.get("permissionDecision") in ("allow", "deny", "ask")
print(h["permissionDecision"] if ok else "BADSHAPE")'
}

# ---------------------------------------------------------------------------
# 1. No hook may ever spell it `python3`.
# ---------------------------------------------------------------------------
head2 "1. no UNGUARDED python3 (.claude/ and tools/*.sh)"
# The rule is not "never mention python3". On Linux `python3` is the correct spelling and
# `python` may not exist, so a portable candidate list may legitimately include it. What
# must never happen is EXECUTING it without first rejecting a WindowsApps path, because
# `command -v` succeeding proves only that a file exists at that name.
#
# So: a file may reference python3 only if it also carries a WindowsApps rejection, or
# delegates to _pybin.sh which does. Comments are ignored. (.github/workflows/ was exempt
# until the Linux CI workflows were removed, 2026-10-05.)
HITS=$("$HPY" - <<'PY'
import pathlib, re
bad = []
roots = [pathlib.Path('.claude'), pathlib.Path('tools')]
for root in roots:
    if not root.exists():
        continue
    for p in root.rglob('*'):
        if p.suffix not in ('.sh', '.md', '.json') or not p.is_file():
            continue
        if p.name in ('_pybin.sh', 'test_hooks.sh'):
            continue
        if root.name == 'tools' and p.suffix != '.sh':
            continue
        try:
            txt = p.read_text(encoding='utf-8', errors='replace')
        except OSError:
            continue
        code = [l for l in txt.splitlines() if not l.lstrip().startswith('#')]
        if not any('python3' in l for l in code):
            continue
        guarded = ('WindowsApps' in txt) or ('windowsapps' in txt.lower()) or ('_pybin.sh' in txt)
        if not guarded:
            for i, l in enumerate(txt.splitlines(), 1):
                if 'python3' in l and not l.lstrip().startswith('#'):
                    bad.append(f"{p}:{i}: {l.strip()[:90]}")
for b in bad:
    print(b)
PY
)
if [[ -z "$HITS" ]]; then
    ok "every python3 reference is behind a WindowsApps guard"
else
    bad "unguarded python3 (the Store alias hangs forever from Git Bash):"
    printf '       %s\n' "$HITS"
fi

# ---------------------------------------------------------------------------
# 2. Every hook registration carries an explicit timeout.
#    Covers settings.json AND skill-frontmatter registrations, which the
#    2026-08-31 pass missed entirely (5 in freeze/ and investigate/).
# ---------------------------------------------------------------------------
head2 "2. every registration has an explicit timeout"
CENSUS=$("$HPY" - <<'PY'
import json, re, sys, pathlib
missing, total = [], 0
d = json.load(open('.claude/settings.json', encoding='utf-8'))
for ev, groups in d.get('hooks', {}).items():
    for g in groups:
        for h in g.get('hooks', []):
            total += 1
            if 'timeout' not in h:
                missing.append(f"settings.json {ev} {h.get('command','?')}")
# Skill frontmatter: a YAML-free scan, so this runs without pyyaml installed.
for p in pathlib.Path('.claude/skills').glob('*/SKILL.md'):
    txt = p.read_text(encoding='utf-8', errors='replace')
    m = re.match(r'^---\n(.*?)\n---\n', txt, re.S)
    if not m or 'hooks:' not in m.group(1):
        continue
    fm = m.group(1)
    for blk in re.finditer(r'-\s*type:\s*command\n(?:\s+.*\n)*?(?=\s*-\s|\Z)', fm):
        total += 1
        if 'timeout:' not in blk.group(0):
            missing.append(f"{p} (frontmatter)")
print(total)
for x in missing:
    print("MISSING", x)
PY
)
TOTAL_REG=$(printf '%s' "$CENSUS" | head -1)
MISSING=$(printf '%s' "$CENSUS" | grep '^MISSING' || true)
if [[ -z "$MISSING" ]]; then
    ok "all $TOTAL_REG registrations have a timeout"
else
    bad "registrations with no timeout (they inherit the 600s default):"
    printf '       %s\n' "$MISSING"
fi

# 2a. A hook the harness kills loses its answer in silence. On a loaded machine the 5 s and 10 s
# registrations were killed 29 times and cancelled 436 times in one week (harness retro 2026-12-02, P1).
# SubagentStart only writes a log line, so it stays out.
SHORT=$("$HPY" - <<'PYEOF'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
for ev in ('SessionStart', 'PreToolUse', 'PostToolUse', 'PostToolUseFailure', 'SubagentStop', 'Stop'):
    for g in d['hooks'].get(ev, []):
        for h in g['hooks']:
            if h.get('timeout', 600) < 30:
                print(ev, h['command'].rsplit('/', 1)[-1], h['timeout'])
PYEOF
)
if [[ -z "$SHORT" ]]; then
    ok "every registration but SubagentStart has 30 s or more"
else
    bad "registrations under 30 s (a loaded machine kills them in silence):"
    printf '       %s\n' "$SHORT"
fi

# ---------------------------------------------------------------------------
# 3. Every hook's registered timeout must exceed its measured slow path.
#    This is the check that would have caught the dead ModuleData gate.
# ---------------------------------------------------------------------------
head2 "3. registered timeout vs measured slow path"
# DISCOVERED, not hardcoded. This check first shipped with a four-name array while the
# CHANGELOG, the RCA and hook-authoring.md all claimed it caught "any hook running an
# external tool with no inner bound". A confident instruction that outlives its truth is
# the exact shape of the old catalog sentence ("use the python3 fallback") that caused the original outage, so
# the list is derived from the hooks themselves and cannot rot.
TOOL_HOOKS=$(grep -lE '"\$PY(BIN)?" +[^ ]*tools/[A-Za-z0-9_]+\.py|tools/[A-Za-z0-9_]+\.py' .claude/hooks/*.sh 2>/dev/null              | xargs -r grep -lE '\$\{?PY' 2>/dev/null || true)
if [[ -z "$TOOL_HOOKS" ]]; then
    bad "discovery found no tool-invoking hooks at all; the check 3 pattern is broken"
fi
for hookfile in $TOOL_HOOKS; do
    hook=$(basename "$hookfile")
    REG=$("$HPY" - "$hook" <<'PYEOF'
import json, sys
name = sys.argv[1]
d = json.load(open('.claude/settings.json', encoding='utf-8'))
for ev, gs in d['hooks'].items():
    for g in gs:
        for h in g['hooks']:
            if h['command'].endswith(name):
                print(h.get('timeout', 600)); sys.exit()
print(0)
PYEOF
)
    [[ "$REG" == "0" ]] && { ok "$hook not registered in settings.json, skipped"; continue; }
    # Accept fractional bounds (timeout -k 0.2 0.8) as well as integers.
    INNER=$(grep -oE 'timeout -k [0-9.]+ [0-9.]+' "$hookfile" 2>/dev/null | head -1 | awk '{print $4}')
    # A bound counted from the hook's first command is a variable (timeout -k 0.5 "$UP_BUDGET"); the hook
    # then declares its ceiling in microseconds as <VAR>_MAX_US=<n> (upstream-watch.sh, 2026-10-16).
    if [[ -z "$INNER" ]]; then
        VAR=$(grep -oE 'timeout -k [0-9.]+ "\$\{?[A-Za-z_]+\}?"' "$hookfile" 2>/dev/null | head -1 | sed -E 's/.*"\$\{?([A-Za-z_]+)\}?"/\1/')
        CEIL_US=""
        [[ -n "$VAR" ]] && CEIL_US=$(grep -oE "^[[:space:]]*${VAR}_MAX_US=[0-9]+" "$hookfile" 2>/dev/null | head -1 | sed -E 's/.*=//')
        [[ -n "$CEIL_US" ]] && INNER=$("$HPY" -c "import sys; print(int(sys.argv[1]) / 1e6)" "$CEIL_US")
    fi
    if [[ -z "$INNER" ]]; then
        bad "$hook invokes a tools/*.py but has NO inner timeout: a harness kill would be silent"
    elif "$HPY" -c "import sys; sys.exit(0 if float(sys.argv[1]) >= float(sys.argv[2]) else 1)" "$INNER" "$REG"; then
        bad "$hook inner bound ${INNER}s >= registered ${REG}s (harness kills first, silently)"
    else
        ok "$hook inner ${INNER}s < registered ${REG}s"
    fi
done

# ---------------------------------------------------------------------------
# 3b. Every skill, agent and rule frontmatter must parse as YAML.
#     Four SKILL.md files shipped with an unquoted `argument-hint: [a] [b]`, which is
#     not valid YAML, so the WHOLE frontmatter was dropped and those skills lost their
#     eager description from the model's routing surface. Nothing detected it. For a
#     rule the failure is worse than a lost field: Claude Code loads a rule whose
#     frontmatter does not parse in EVERY session, as if it had no `paths:` (ADR-011).
# ---------------------------------------------------------------------------
head2 "3b. skill, agent and rule frontmatter parses as YAML"
fm_check() {   # $1 the directory holding .claude; prints COUNT n and one BAD line per defect
"$HPY" - "$1" <<'PYEOF'
import pathlib, sys
try:
    import yaml
except ImportError:
    print("SKIP no pyyaml"); sys.exit(0)

def frontmatter(txt):
    """Line-based, deliberately. A regex here needs escaped newlines, and this file is
    a shell heredoc inside a shell script: the escaping was wrong the first time and the
    resulting SyntaxError was swallowed into a PASS."""
    lines = txt.splitlines()
    if not lines or lines[0].strip() != '---':
        return None
    for i in range(1, len(lines)):
        if lines[i].strip() == '---':
            return "\n".join(lines[1:i])
    return None

# Allowlists: harness-skills-agents.md "Skill load semantics" and "Agent (subagent) load semantics".
# Source: claude-directory, Frontmatter fields by file (2026-11-03).
SKILL_KEYS = {'name', 'description', 'when_to_use', 'argument-hint', 'arguments',
              'disable-model-invocation', 'user-invocable', 'allowed-tools', 'disallowed-tools',
              'model', 'effort', 'context', 'agent', 'background', 'hooks', 'paths', 'shell',
              'metadata', 'license', 'compatibility'}   # https://code.claude.com/docs/en/skills
AGENT_KEYS = {'name', 'description', 'tools', 'disallowedTools', 'model', 'permissionMode',
              'maxTurns', 'autoCompactWindow', 'skills', 'mcpServers', 'hooks', 'memory',
              'background', 'omitClaudeMd', 'effort', 'isolation', 'color', 'initialPrompt',
              'experimental'}   # https://code.claude.com/docs/en/sub-agents
root = pathlib.Path(sys.argv[1])
bad = []
n = 0
for p in (list(root.glob('.claude/skills/*/SKILL.md'))
          + list(root.glob('.claude/agents/*.md'))
          + list(root.glob('.claude/rules/**/*.md'))):   # rules load recursively
    txt = p.read_text(encoding='utf-8', errors='replace')
    fm = frontmatter(txt)
    if fm is None:
        continue
    n += 1
    try:
        d = yaml.safe_load(fm)
    except Exception as e:
        bad.append(f"{p}: {type(e).__name__}: {str(e).splitlines()[0][:80]}")
        continue
    if not isinstance(d, dict):
        bad.append(f"{p}: frontmatter parsed as {type(d).__name__}, expected a mapping")
        continue
    # An unquoted `#` silently truncates a description into a YAML comment. That one is
    # PROVEN: /release's description was cut at "Enforces the" in the live skill listing,
    # and quoting it restored the full text in the same session.
    #
    # argument-hint is deliberately NOT type-checked. 16 skills write
    # `argument-hint: [feature-name]`, which YAML reads as a list. That is the conventional
    # way the hint is written and there is no evidence the harness mishandles it, so
    # failing on it would make this suite permanently red over an unverified claim. The
    # real defect in that field is a PARSE failure (`[--quick] [--write-report]` is two
    # flow sequences and takes the whole frontmatter down), and the try/except above
    # already catches exactly that.
    v = d.get('description')
    if v is not None and not isinstance(v, str):
        bad.append(f"{p}: description parsed as {type(v).__name__}, expected a quoted string")

    # The `#` truncation yields a VALID, SHORTER string, so no type check can see it.
    # Catch it in the raw text instead: an unquoted scalar containing " #" loses
    # everything from the # onward to a YAML comment. /release lost "the #371
    # Dependencies pairing." this way and read as "...Enforces the" in the live listing.
    for raw in fm.splitlines():
        stripped = raw.strip()
        for field in ('description:', 'argument-hint:'):
            if not stripped.startswith(field):
                continue
            val = stripped[len(field):].strip()
            if val[:1] in ('"', "'"):
                continue  # quoted, the # is safe
            if ' #' in val:
                bad.append(f"{p}: unquoted '#' in {field[:-1]} truncates it at that point (YAML comment); quote the value")

    # Claude Code silently ignores an unrecognised frontmatter key, so a typo such as
    # `disable-model-invocaton` or `allowed_tools` turns a setting off with no error.
    # Rules are not checked: harness-loading.md says Claude Code reads only `paths` there.
    # The kind is the first part of the path under .claude, never the file or folder name: a
    # future .claude/rules/agents/ folder holds rules.
    kind = p.relative_to(root / '.claude').parts[0]
    if kind == 'skills':
        allowed, stem = SKILL_KEYS, p.parent.name
    elif kind == 'agents':
        allowed, stem = AGENT_KEYS, p.stem
    else:
        continue
    for k in d:
        if k not in allowed:
            bad.append(f"{p}: frontmatter key '{k}' is not on the allowlist. A misspelled key is ignored by Claude Code; if the key is documented, add it to the allowlist in tools/test_hooks.sh section 3b and to .claude/rules/harness-skills-agents.md")
    nm = d.get('name')
    if nm is not None and str(nm) != stem:
        bad.append(f"{p}: name '{nm}' must equal '{stem}' ({'its directory' if kind == 'skills' else 'its file stem'})")
    # Descriptions are capped at 30 words (CLAUDE.md "Where new knowledge goes" item 4): every
    # description is paid in every session, and creep came back twice before this check.
    words = len(str(v).split()) if isinstance(v, str) else 0
    if words > 30:
        bad.append(f"{p}: description is {words} words, over the 30-word cap")
print(f"COUNT {n}")
for b in bad:
    print("BAD " + b)
PYEOF
}
FM=$(fm_check .)
# The check must be able to FAIL. The first version of this block died on a SyntaxError,
# $FM came back empty, and the else-branch reported a pass with a blank count: a broken
# check reading as a green one, which is the whole defect class this suite exists to catch.
if printf '%s' "$FM" | grep -q '^SKIP'; then
    # Loud, not silent: an unrun check must never read as a pass.
    echo "  note: pyyaml unavailable, frontmatter parse check SKIPPED (not passed)"
elif ! printf '%s' "$FM" | grep -q '^COUNT [1-9]'; then
    bad "frontmatter check did not run (no COUNT line). Output was: $(printf '%s' "$FM" | head -c 200)"
elif printf '%s' "$FM" | grep -q '^BAD '; then
    while IFS= read -r line; do
        [[ "$line" == BAD\ * ]] && bad "frontmatter: ${line#BAD }"
    done <<< "$FM"
else
    ok "all $(printf '%s' "$FM" | sed -n 's/^COUNT //p') frontmatters parse; description/argument-hint are strings"
fi
# Self-test: the same check over a synthetic tree with four planted defects (a misspelled skill key,
# an agent name that differs from its stem, a broken YAML frontmatter, an unquoted # in a skill
# description) and one negative case (a rule under a folder named agents) must report each.
# Without this, a change that made 3b vacuous (a wrong glob, a swallowed error) would stay green.
if ! printf '%s' "$FM" | grep -q '^SKIP'; then
    FMT="$(mktemp -d 2>/dev/null || echo "/tmp/taom-3b-$$")"
    mkdir -p "$FMT/.claude/skills/good" "$FMT/.claude/skills/typo" "$FMT/.claude/skills/hash" "$FMT/.claude/agents" \
             "$FMT/.claude/rules/agents" "$FMT/.claude/rules/broken"
    printf -- '---\nname: good\ndescription: fine\n---\nbody\n' > "$FMT/.claude/skills/good/SKILL.md"
    printf -- '---\nname: typo\ndescription: fine\ndisable-model-invocaton: true\n---\nbody\n' > "$FMT/.claude/skills/typo/SKILL.md"
    printf -- '---\nname: hash\ndescription: cut # here\n---\nbody\n' > "$FMT/.claude/skills/hash/SKILL.md"
    printf -- '---\nname: other-name\ndescription: fine\n---\nbody\n' > "$FMT/.claude/agents/stem.md"
    printf -- '---\ndescription: [unclosed\n---\nbody\n' > "$FMT/.claude/rules/broken/r.md"
    # A rule inside a folder called agents is a rule: its name and keys are not agent-checked.
    printf -- '---\nname: not-the-stem\nbogus-key: 1\n---\nbody\n' > "$FMT/.claude/rules/agents/r.md"
    FMS=$(fm_check "$FMT")
    printf '%s' "$FMS" | grep -q '^COUNT 6$' \
        && ok "3b self-test: the synthetic tree is read (6 frontmatters)" \
        || bad "3b self-test: expected COUNT 6 over the synthetic tree, got: $(printf '%s' "$FMS" | head -c 300)"
    printf '%s' "$FMS" | grep -q "^BAD .*typo.*disable-model-invocaton.*not on the allowlist" \
        && ok "3b self-test: a misspelled skill key is reported" \
        || bad "3b self-test: a misspelled skill key was not reported"
    printf '%s' "$FMS" | grep -q "^BAD .*stem.md: name 'other-name' must equal 'stem'" \
        && ok "3b self-test: an agent whose name differs from its file stem is reported" \
        || bad "3b self-test: an agent name that differs from its file stem was not reported"
    printf '%s' "$FMS" | grep -q "^BAD .*hash.*unquoted '#' in description" \
        && ok "3b self-test: an unquoted # in a skill description is reported" \
        || bad "3b self-test: an unquoted # in a skill description was not reported"
    printf '%s' "$FMS" | grep -q '^BAD .*broken.*r.md' \
        && ok "3b self-test: a broken YAML frontmatter is reported" \
        || bad "3b self-test: a broken YAML frontmatter was not reported"
    printf '%s' "$FMS" | grep -q '^BAD .*rules.agents' \
        && bad "3b self-test: a rule under .claude/rules/agents/ was checked as an agent" \
        || ok "3b self-test: a rule under .claude/rules/agents/ is not checked as an agent"
    # A description of 31 words is reported; 30 words pass.
    W31="w1 w2 w3 w4 w5 w6 w7 w8 w9 w10 w11 w12 w13 w14 w15 w16 w17 w18 w19 w20 w21 w22 w23 w24 w25 w26 w27 w28 w29 w30 w31"
    mkdir -p "$FMT/.claude/skills/long" "$FMT/.claude/skills/edge"
    printf -- '---\nname: long\ndescription: %s\n---\nbody\n' "$W31" > "$FMT/.claude/skills/long/SKILL.md"
    printf -- '---\nname: edge\ndescription: %s\n---\nbody\n' "${W31% w31}" > "$FMT/.claude/skills/edge/SKILL.md"
    FMS=$(fm_check "$FMT")
    printf '%s' "$FMS" | grep -q "^BAD .*long.*description is 31 words" \
        && ok "3b self-test: a 31-word description is reported" \
        || bad "3b self-test: a 31-word description was not reported"
    printf '%s' "$FMS" | grep -q "^BAD .*edge" \
        && bad "3b self-test: a 30-word description was reported" \
        || ok "3b self-test: a 30-word description passes"
    rm -rf "$FMT"
fi

# ---------------------------------------------------------------------------
# 4. Contract test: every hook, every payload shape, in a sandbox.
#    Asserts: terminates fast, exit in {0,2}, stdout empty or valid JSON.
# ---------------------------------------------------------------------------
head2 "4. hook contract (exit code, JSON, no hang)"
SANDBOX=$(mktemp -d 2>/dev/null) || SANDBOX="/tmp/taom-hooktest-$$"
mkdir -p "$SANDBOX/.claude/logs" "$SANDBOX/.claude/hooks" "$SANDBOX/Main"
cp .claude/hooks/_pybin.sh "$SANDBOX/.claude/hooks/" 2>/dev/null
cleanup() { rm -rf "$SANDBOX"; }
trap cleanup EXIT
# A shared checkout with a change of its own: both git hooks deny a sweep there (docs/features/git-guard.md).
GUARD="$SANDBOX/guard"
mkdir -p "$GUARD" && git -C "$GUARD" init -q 2>/dev/null && printf 'x\n' > "$GUARD/tracked.txt" && git -C "$GUARD" add tracked.txt 2>/dev/null
git -C "$GUARD" -c core.hooksPath=/none -c user.name=t -c user.email=t@example.invalid commit -q -m base 2>/dev/null
printf 'theirs\n' > "$GUARD/tracked.txt"; printf 'x\n' > "$GUARD/theirs.txt"

# Only PreToolUse, PostToolUse and PostToolUseFailure hooks must print JSON (PreToolUse under
# hookSpecificOutput, PRE_GATES below). SessionStart, PreCompact, PostCompact, SubagentStart and
# SessionEnd hooks print plain text, and Stop hooks print a top-level {"decision":"block"}
# (section 7a checks it). Applying the JSON rule to the plain-text hooks would be a false
# positive, so classify from settings.json first.
GATE_HOOKS=$("$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
names = set()
for ev, groups in d.get('hooks', {}).items():
    if ev not in ('PreToolUse', 'PostToolUse', 'PostToolUseFailure'):
        continue
    for g in groups:
        for h in g.get('hooks', []):
            names.add(h['command'].rsplit('/', 1)[-1])
print(' '.join(sorted(names)))
PY
)
# check-freeze.sh is registered from skill frontmatter, not settings.json, but is a gate.
GATE_HOOKS="$GATE_HOOKS check-freeze.sh"
is_gate() { [[ " $GATE_HOOKS " == *" $1 "* ]]; }
# The PreToolUse subset: only these must use hookSpecificOutput. PostToolUse keeps the
# top-level `decision` field as its current format, so it is judged by validity alone.
PRE_GATES=$("$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(' '.join(sorted({h['command'].rsplit('/', 1)[-1]
                       for g in d.get('hooks', {}).get('PreToolUse', [])
                       for h in g.get('hooks', [])})))
PY
)
PRE_GATES="$PRE_GATES check-freeze.sh"
is_pre_gate() { [[ " $PRE_GATES " == *" $1 "* ]]; }

# bash-trigger holds every Bash hook's prefilter text (git, dotnet, commit, push, no-verify)
# but matches no hook's trigger (`committed` and `pushed` are not the subcommands, and
# `no-verify` lacks its `--`), so the contract covers the parse path behind each prefilter;
# `echo hi` alone now stops at the prefilter in every Bash hook (review of plan 013).
# powershell-trigger runs the same parse paths through the PowerShell reader (plan 027).
PAYLOADS=(
  'bash|{"tool_name":"Bash","tool_input":{"command":"echo hi"},"hook_event_name":"PreToolUse"}'
  'bash-trigger|{"tool_name":"Bash","tool_input":{"command":"git status && dotnet --info && echo committed pushed no-verify"},"hook_event_name":"PreToolUse"}'
  'powershell-trigger|{"tool_name":"PowerShell","tool_input":{"command":"git status; dotnet --info; Write-Output committed pushed no-verify"},"hook_event_name":"PreToolUse"}'
  'edit|{"tool_name":"Edit","tool_input":{"file_path":"'"$SANDBOX"'/Main/Thing.cs"},"hook_event_name":"PreToolUse"}'
  'mcp|{"tool_name":"mcp__serena__find_symbol","tool_input":{},"hook_event_name":"PreToolUse"}'
  'session|{"hook_event_name":"SessionStart","session_id":"test","source":"startup"}'
  'empty|{}'
)

for hookfile in .claude/hooks/*.sh .claude/skills/freeze/check-freeze.sh; do
    name=$(basename "$hookfile")
    [[ "$name" == _*.sh ]] && continue
    for entry in "${PAYLOADS[@]}"; do
        label="${entry%%|*}"; payload="${entry#*|}"
        S=$(date +%s%N)
        OUT=$(printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$hookfile" 2>/dev/null)
        RC=$?
        E=$(date +%s%N); MS=$(( (E-S)/1000000 ))

        if [[ $RC -eq 124 || $RC -eq 137 ]]; then
            bad "$name [$label] HUNG (killed at 10s) — this is the 2026-08-31 bug class"
            continue
        fi
        if [[ $RC -ne 0 && $RC -ne 2 ]]; then
            bad "$name [$label] exit $RC (contract allows only 0=allow or 2=block)"
            continue
        fi
        if [[ -n "$OUT" ]] && is_gate "$name"; then
            if ! printf '%s' "$OUT" | "$HPY" -c 'import sys,json; json.loads(sys.stdin.read())' 2>/dev/null; then
                bad "$name [$label] stdout is not valid JSON: $(printf '%s' "$OUT" | head -c 80)"
                continue
            fi
            if is_pre_gate "$name" && [[ "$(decision_of "$OUT")" == BADSHAPE ]]; then
                bad "$name [$label] prints a decision Claude Code ignores (not under hookSpecificOutput): $(printf '%s' "$OUT" | head -c 80)"
                continue
            fi
        fi
        if (( MS > 3000 )); then
            bad "$name [$label] took ${MS}ms on a trivial payload (expected <3000ms)"
            continue
        fi
        ok "$name [$label] rc=$RC ${MS}ms"
    done
done

# ---------------------------------------------------------------------------
# 4b. Every PreToolUse gate answers a commit payload on the REAL repo well inside its
#     registration. Check 3 times only hooks that launch a tools/*.py; check-claude-files-
#     tracked.sh ran git two or three times per file instead, took 6 s against its 5 s
#     registration, and was killed on every commit (Codex review 2026-09-23). The payload is
#     read-only for every gate: nothing is staged or written.
# ---------------------------------------------------------------------------
head2 "4b. every PreToolUse gate answers a commit inside 80% of its registration"
for name in $PRE_GATES; do
    [[ "$name" == check-freeze.sh ]] && continue
    REG=$("$HPY" - "$name" <<'PYEOF'
import json, sys
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(next((h.get('timeout', 600) for g in d['hooks'].get('PreToolUse', []) for h in g['hooks']
            if h['command'].endswith(sys.argv[1])), 0))
PYEOF
)
    S=$(date +%s%N)
    printf '%s' '{"tool_name":"Bash","tool_input":{"command":"git commit -m \"docs: v0.0.0 - timing probe\""},"hook_event_name":"PreToolUse"}' \
        | timeout -k 2 65 env CLAUDE_PROJECT_DIR="$REPO" bash ".claude/hooks/$name" >/dev/null 2>&1
    MS=$(( ($(date +%s%N) - S) / 1000000 ))
    if (( MS * 10 >= REG * 1000 * 8 )); then
        bad "$name took ${MS}ms on a commit payload against its ${REG}s registration: the harness kills it (silently) under load"
    else
        ok "$name ${MS}ms of ${REG}s"
    fi
done

# ---------------------------------------------------------------------------
# 4c. A Bash call that cannot concern a hook starts no Python in it.
#     Every Bash-path hook used to source _pybin.sh (one Python start, the probe) and
#     parse the payload (a second) before it looked at the command: 256 to 451 ms per
#     hook on an `ls`, for 13 hooks on every Bash call. Each now tests the RAW payload
#     for its trigger text first. Each row runs the hook under `bash -x` and reads the
#     trace for its `source` of _pybin.sh, the only road to Python in these hooks. The
#     first oracle counted starts of a fake interpreter pinned through TAOM_PYBIN, and
#     it flaked under load: _pybin.sh drops a pin that misses its 0.8 s probe and finds
#     the real python, which counted nothing (review of plan 013). The trace does not
#     depend on timing; the fake stays to keep the parse cheap, and its count is a
#     second witness on the negative row. The trigger rows are multi-line on purpose: a
#     newline before `git` arrives as the two characters \n, which is how a token regex
#     over the raw JSON would have skipped a real commit. Hooks are discovered from
#     settings.json, so a new Bash hook that sources _pybin.sh before it filters fails.
# ---------------------------------------------------------------------------
head2 "4c. the Bash hooks start no Python on a payload that cannot concern them"
PF="$SANDBOX/prefilter"
mkdir -p "$PF"
FAKEPY="$PF/fakepy"
printf '#!/bin/sh\necho started >> "%s/starts"\nprintf taompy\n' "$PF" > "$FAKEPY"
chmod +x "$FAKEPY" 2>/dev/null
pf_payload() {  # $1 event, $2 command already JSON-escaped, $3 tool (default Bash); printf %s keeps its backslashes
    printf '{"tool_name":"%s","session_id":"taom-prefilter-test","hook_event_name":"%s","tool_input":{"command":"%s","description":"prefilter probe"},"tool_response":{"stdout":"ok","stderr":""}}' "${3:-Bash}" "$1" "$2"
}
pf_run() {      # $1 hook file name, $2 payload; prints "<times _pybin.sh was sourced> <fake starts>"
    rm -f "$PF/starts" "$PF/trace"
    printf '%s' "$2" | timeout -k 2 10 env PS4='+ ' CLAUDE_PROJECT_DIR="$SANDBOX" TAOM_PYBIN="$FAKEPY" \
        bash -x ".claude/hooks/$1" >/dev/null 2>"$PF/trace"
    local s n=0
    s=$(grep -cE '^\++ (source|\.) .*_pybin\.sh$' "$PF/trace" 2>/dev/null)
    [[ -f "$PF/starts" ]] && n=$(grep -c . "$PF/starts")
    echo "${s:-0} $n"
}
PF_ROWS=$("$HPY" - <<'PY'
import json, re
d = json.load(open('.claude/settings.json', encoding='utf-8'))
def matches_bash(m):  # the harness treats a matcher as a regex; '' and '*' mean every tool
    if m in ('', '*'):
        return True
    try:
        return re.fullmatch(m, 'Bash') is not None
    except re.error:
        return False
rows = set()
for ev in ('PreToolUse', 'PostToolUse', 'PostToolUseFailure'):
    for g in d.get('hooks', {}).get(ev, []):
        if matches_bash(g.get('matcher', '')):
            for h in g.get('hooks', []):
                rows.add(ev + ':' + h['command'].rsplit('/', 1)[-1])
print(' '.join(sorted(rows)))
PY
)
# The gates whose prefilter is their own word rather than `git`: each must also skip
# `git status`, `git diff` and `git log`.
PF_NARROWED_LIST=(check-claude-files-tracked.sh check-commit-subject-version.sh
                  check-moduledata-validation.sh check-doc-config-drift.sh
                  validate-push.sh block-no-verify.sh check-graphify-usage.sh)
PF_NARROWED="${PF_NARROWED_LIST[*]}"
PF_U='\'u    # the two characters backslash and u: a JSON escape prefix, as the raw payload holds it
if [[ -z "$PF_ROWS" ]]; then
    bad "4c discovery found no Bash-matched hooks in settings.json; the check is broken"
else
    for row in $PF_ROWS; do
        ev="${row%%:*}"; name="${row#*:}"
        [[ -f ".claude/hooks/$name" ]] || { bad "4c: $name is registered but missing from .claude/hooks/"; continue; }
        read -r s n <<< "$(pf_run "$name" "$(pf_payload "$ev" 'ls docs')")"
        if [[ "$s" == 0 && "$n" == 0 ]]; then
            ok "$name [$ev] no interpreter on a non-trigger payload"
        else
            bad "$name [$ev] reached _pybin.sh ($s source, $n start) on a payload that cannot concern it (ls docs): test the raw payload before sourcing _pybin.sh"
        fi
        if [[ "$ev" == PostToolUse* ]]; then
            triggers=('cd /x\ndotnet test TAOM.Tests')
            [[ "$name" == mark-verification-run.sh ]] && triggers+=('cd /x\npwsh ./build.ps1 -RunTests')
        else
            # Each gate's own word (maintainer decision D39): validate-push.sh filters on
            # `push`, block-no-verify.sh on `no-ver`, `commit` and `hooksPath`, the commit gates on `commit`,
            # block-broad-git-add.sh on `git`, block-dangerous-git.sh on git with a verb that discards and on a GitHub client with a delete.
            case "$name" in
                # validate-push.sh finds `push` by token, so `git -C <dir> push` is its trigger too.
                validate-push.sh)   triggers=('cd /x\ngit push origin x' 'cd /x\ngit -C /y push origin x') ;;
                block-no-verify.sh) triggers=('cd /x\ngit commit --no-verify -m x' 'cd /x\ngit commit -n -m x' 'cd /x\ngit -c core.hooksPath=/y status') ;;
                check-graphify-usage.sh) triggers=('cd /x\ngraphify update /y' 'echo a; graphify extract .') ;;
                block-dangerous-git.sh) triggers=('cd /x\ngit reset --hard' 'cd /x\ngh repo delete x/y' 'curl -X DELETE https://api.github.com/repos/x/y') ;;
                # Its trigger is length, not a word: a long command must reach the parser.
                check-bash-length.sh) triggers=("cd /x\\necho $(printf 'x%.0s' {1..6000})") ;;
                # The commit gates also trigger on `git -C <dir> commit`, which holds `commit`
                # but not `git commit`: its own row keeps a prefilter from narrowing to the latter.
                *)                  triggers=('cd /x\ngit commit -m x' 'cd /x\ngit -C /y commit -m x') ;;
            esac
        fi
        for cmd in "${triggers[@]}"; do
            read -r s n <<< "$(pf_run "$name" "$(pf_payload "$ev" "$cmd")")"
            if [[ "$s" -ge 1 ]]; then
                ok "$name [$ev] reaches _pybin.sh on a multi-line trigger payload [$cmd]"
            else
                bad "$name [$ev] never reached _pybin.sh on a trigger payload [$cmd]: the prefilter is narrower than the hook's own trigger"
            fi
        done
        # The hook's word spelled with a JSON \u escape must still reach the parser
        # (maintainer decision D40): the raw test cannot read an escaped letter, so a
        # payload holding any \u takes the full path.
        esc=""
        case "$name" in
            validate-push.sh)       esc="cd /x\ngit ${PF_U}0070ush origin x" ;;
            block-no-verify.sh)     esc="cd /x\ngit commit --${PF_U}006eo-verify -m x" ;;
            check-graphify-usage.sh) esc="cd /x\n${PF_U}0067raphify update /y" ;;
            mark-verification-run.sh)
                                    esc="cd /x\n${PF_U}0064otnet test TAOM.Tests" ;;
            # A \u escape only lengthens the raw payload, so it cannot hide a length.
            check-bash-length.sh)   esc="" ;;
            # The commit gates, the two confirm gates and any new Bash hook: the row holds no
            # literal `git` or `commit`, so a hook filtering on either word without the
            # escape arm skips it and fails here.
            *)                      esc="cd /x\n${PF_U}0067it ${PF_U}0063ommit -m x" ;;
        esac
        if [[ -n "$esc" ]]; then
            read -r s n <<< "$(pf_run "$name" "$(pf_payload "$ev" "$esc")")"
            if [[ "$s" -ge 1 ]]; then
                ok "$name [$ev] reaches _pybin.sh when its word is escaped [$esc]"
            else
                bad "$name [$ev] never reached _pybin.sh when its word is escaped [$esc]: an escaped letter hid the gated word from the prefilter"
            fi
        fi
        # A gate narrowed to its own word starts no Python on a git call it does not judge.
        if [[ " $PF_NARROWED " == *" $name "* ]]; then
            for cmd in 'git status --short' 'git diff --stat' 'git log --oneline -5'; do
                read -r s n <<< "$(pf_run "$name" "$(pf_payload "$ev" "$cmd")")"
                if [[ "$s" == 0 && "$n" == 0 ]]; then
                    ok "$name [$ev] no interpreter on a git call it does not gate [$cmd]"
                else
                    bad "$name [$ev] reached _pybin.sh ($s source, $n start) on a git call it does not gate [$cmd]: prefilter on the gate's own word, not \`git\`"
                fi
            done
        fi
    done
fi

# ---------------------------------------------------------------------------
# 4d. An escaped letter cannot hide a blocked command. JSON allows `\u0063` for `c`, and
#     the prefilters read the raw payload, so six of the ten blocking gates
#     (check-commit-subject-version.sh, validate-push.sh, block-no-verify.sh,
#     block-dangerous-git.sh, block-broad-git-add.sh, check-graphify-usage.sh) are each fed their blocked command
#     twice, plain and with the gated word's first letter escaped, and must answer both the
#     same way (maintainer decision D40; Codex's counter-payload in the plan 013 review).
#     The other three (check-claude-files-tracked.sh,
#     check-moduledata-validation.sh, check-doc-config-drift.sh)
#     get 4c's escaped-word reach row only.
# ---------------------------------------------------------------------------
head2 "4d. a blocking gate answers the same when its word arrives escaped"
esc_verdict() {  # $1 hook, $2 project dir, $3 command already JSON-escaped: "rc=<n> <decision>"
    local out rc
    out=$(printf '{"tool_name":"Bash","tool_input":{"command":"%s"},"hook_event_name":"PreToolUse"}' "$3" \
          | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$2" bash ".claude/hooks/$1" 2>/dev/null)
    rc=$?
    echo "rc=$rc $(decision_of "$out")"
}
for row in "check-commit-subject-version.sh|$REPO|rc=0 deny|cd /x\ngit commit -m \\\"no label here\\\"|cd /x\ngit ${PF_U}0063ommit -m \\\"no label here\\\"" \
           "validate-push.sh|$SANDBOX|rc=2 allow|git push --force origin master|git ${PF_U}0070ush --force origin master" \
           "block-no-verify.sh|$SANDBOX|rc=2 allow|git commit --no-verify -m x|git commit --${PF_U}006eo-verify -m x" \
           "block-dangerous-git.sh|$GUARD|rc=0 deny|cd .\ngh repo delete x/y|cd .\n${PF_U}0067h repo delete x/y" \
           "block-broad-git-add.sh|$GUARD|rc=0 deny|git add -A|${PF_U}0067it add -A" \
           "check-graphify-usage.sh|$SANDBOX|rc=0 deny|graphify update x|${PF_U}0067raphify update x"; do
    IFS='|' read -r hook dir want plain escaped <<< "$row"
    got_plain=$(esc_verdict "$hook" "$dir" "$plain")
    got_esc=$(esc_verdict "$hook" "$dir" "$escaped")
    if [[ "$got_plain" != "$want" ]]; then
        bad "$hook answered '$got_plain' to its plain blocked command [$plain], expected '$want': the row no longer proves anything"
    elif [[ "$got_esc" == "$want" ]]; then
        ok "$hook blocks [$escaped] as it blocks [$plain] ($want)"
    else
        bad "$hook answered '$got_esc' to [$escaped] but '$want' to [$plain]: an escaped letter got past the prefilter"
    fi
done

# ---------------------------------------------------------------------------
# 4e. No here-string, and no expanding here-document, in any script a hook registration runs (#681).
#     Git Bash 5.3 on the desktop hangs forever writing a here-string or here-document whose document
#     is 65,537 to 65,664 bytes into its own pipe (a smaller one fits the 64 KiB pipe, a larger one
#     goes to a temp file), and a killed gate fails open. Split text with `set -f; IFS=$'\n'; A=($X);
#     IFS=$' \t\n'; set +f` (no fork; drops empty lines) or word-split it under set -f; never
#     `< <(printf ...)` on a payload, which forks and reads a pipe a byte at a time (1 MB took 5.5 s).
#     A quoted here-document (<<'PY') is static text; its body must stay at or under 65,536 bytes.
#     Every line counts, comments included: a line that opens with # can continue a quoted string. A
#     here-document body is skipped only when it is expanding text, or quoted and fed to Python; a
#     quoted body that a shell runs (bash -s <<'SH') is scanned as code. The scripts are
#     .claude/hooks/*.sh, every script a registration names (settings.json and skill or agent
#     frontmatter, whatever its path prefix), each file those source one level down, and an inline
#     registration's own text; a registration naming a script that is not there fails. The self-test
#     proves the scan still sees each form.
# ---------------------------------------------------------------------------
head2 "4e. no here-string or expanding here-document in a hook script (#681)"
HS_OUT=$("$HPY" - <<'PY'
import json, pathlib, re
PIPE_MAX = 65536
OP = re.compile(r"(?<!<)<<(?!<)(-?)[ \t]*([^\s;&|()<>]*)")
QUOTE = re.compile(r"['\"\\]")
FEEDS_PY = re.compile(r'python|"\$PYBIN"|"\$PY"')

def scan(name, text):
    out, pending, body = [], [], None
    for i, line in enumerate(text.split('\n'), 1):
        line = line.rstrip('\r')
        if body:
            delim, strip, quoted, code, start, size = body
            if (line.lstrip('\t') if strip else line) == delim:
                if quoted and size > PIPE_MAX:
                    out.append(f'{name}:{start}: static here-document body of {size} bytes (over {PIPE_MAX})')
                body = pending.pop(0) if pending else None
                continue
            body = (delim, strip, quoted, code, start, size + len(line.encode('utf-8')) + 1)
            if not code:
                continue
        if '<<<' in line:
            out.append(f'{name}:{i}: here-string: {line.strip()[:90]}')
        for m in OP.finditer(line):
            word = m.group(2)
            if word in ('', '\\'):
                out.append(f'{name}:{i}: here-document operator with no delimiter on its line: {line.strip()[:90]}')
                continue
            quoted = bool(QUOTE.search(word))
            if not quoted:
                out.append(f'{name}:{i}: expanding here-document <<{word}: {line.strip()[:90]}')
            if not body:      # inside a body a shell runs, it is that shell's: scanned, not tracked
                pending.append((QUOTE.sub('', word), m.group(1) == '-', quoted,
                                quoted and not FEEDS_PY.search(line[:m.start()]), i, 0))
        if pending and not body:
            body = pending.pop(0)
    if body:
        out.append(f'{name}:{body[4]}: here-document <<{body[0]} never closes')
    return out

SELF = ['# a comment naming <<< counts too: a line opening with # can continue a string',
        'done <<< "$X"',
        '"$PY" - <<\'PY\'', 'print("<<< in a quoted body fed to python is not shell")', 'PY',
        'cat <<EOF', '$X', 'EOF',
        'cat <<!', '!', 'cat <<1', '1', 'cat <<%%', '%%', 'cat <<.', '.',
        'cat <<\\', 'EOF',
        'M="first', '#x"; read -r a <<< "$X"',
        "bash -s <<'SH'", 'read -r a <<< "$1"', 'SH',
        ": '<< \"Z\"'", 'read -r a <<< "$X"', 'Z',
        'cat <<']
print('SELF ' + ' '.join(str(n) for n in sorted({int(h.split(': ', 1)[0].rsplit(':', 1)[1])
                                                  for h in scan('self', '\n'.join(SELF))})))

root = pathlib.Path('.')
found = set((root / '.claude' / 'hooks').glob('*.sh'))
regs = []
d = json.load(open('.claude/settings.json', encoding='utf-8'))
for ev, groups in d.get('hooks', {}).items():
    for g in groups:
        regs += [('settings.json ' + ev, h.get('command', '')) for h in g.get('hooks', [])]
for src in sorted((root / '.claude' / 'skills').glob('*/SKILL.md')) + sorted((root / '.claude' / 'agents').glob('*.md')):
    text = src.read_text(encoding='utf-8', errors='replace').replace('\r\n', '\n')
    fm = text[3:].split('\n---', 1)[0] if text.startswith('---') else ''
    regs += [(src.as_posix(), m.group(1).strip('"\''))
             for m in re.finditer(r'^\s*(?:-\s*)?command:\s*(.+?)\s*$', fm, re.M)]
inline = []
for where, cmd in regs:
    scripts = re.findall(r"[^\s\"'`;&|()<>]+\.sh(?![\w.])", re.sub(r'"?\$\{?CLAUDE_PROJECT_DIR\}?"?/', '', cmd))
    if not scripts:
        inline.append((where, cmd))
    for s in scripts:
        if (root / s).is_file():
            found.add(root / s)
        else:
            print(f'REG {where}: {cmd} names {s}, which is no file 4e can scan')
SOURCE = re.compile(r'(?:^[ \t]*|[;&|{(][ \t]*)(?:source|\.)[ \t]+"?(\$\(dirname "\$\{BASH_SOURCE\[0\]\}"\)/)?([^"\s;&|)]+)', re.M)
for p in sorted(found):
    for m in SOURCE.finditer(p.read_text(encoding='utf-8', errors='replace')):
        q = (p.parent if m.group(1) else root) / m.group(2)
        if q.is_file():
            found.add(q)
print(f'COUNT {len(found)} {len(regs)}')
for p in sorted(found):
    for h in scan(p.as_posix(), p.read_text(encoding='utf-8', errors='replace')):
        print(h)
for where, cmd in inline:
    for h in scan(where + ' (inline command)', cmd):
        print(h)
PY
)
HS_SELFLINE=$(printf '%s\n' "$HS_OUT" | grep '^SELF ')
HS_COUNT=$(printf '%s\n' "$HS_OUT" | grep '^COUNT ')
HS_REG=$(printf '%s\n' "$HS_OUT" | grep '^REG ')
HS_HITS=$(printf '%s\n' "$HS_OUT" | grep -v -e '^SELF ' -e '^COUNT ' -e '^REG ')
read -r _ HS_FILES HS_REGS <<< "${HS_COUNT:-COUNT 0 0}"
if [[ "$HS_SELFLINE" != "SELF 1 2 6 9 11 13 15 17 20 22 25 27" ]]; then
    bad "4e's scan no longer sees every here-string and expanding here-document form (self-test found: ${HS_SELFLINE#SELF })"
elif (( HS_REGS == 0 )); then
    bad "4e found no hook registration at all; its discovery is broken"
elif [[ -n "$HS_REG" ]]; then
    bad "a hook registration names a script 4e cannot find, so the scan never reads it:"
    printf '%s\n' "$HS_REG" | sed 's/^REG /       /'
elif [[ -n "$HS_HITS" ]]; then
    bad "here-string or expanding here-document in a hook script (#681: Git Bash hangs on a document of 65,537 to 65,664 bytes, and a killed gate fails open):"
    printf '%s\n' "$HS_HITS" | sed 's/^/       /'
else
    ok "no hook script feeds text through a here-string or an expanding here-document ($HS_FILES scripts, $HS_REGS registrations)"
fi

# ---------------------------------------------------------------------------
# 4f. No payload field and no session-id variable reaches bash arithmetic (#998).
#     Bash evaluates the operands of $(( )), (( )) and -eq/-gt inside [[ ]] as expressions, so a value
#     holding an array subscript with a command substitution runs that command (hook-authoring.md
#     "Digits only into bash arithmetic"). Every hook gets one probe in every payload field and in the
#     session-id variables; the probe touches a marker file if anything evaluates it. The probe is
#     assembled from parts so no literal attack string sits in this file. Values from git output or
#     state files are not reachable from here and stay covered by the rule and review.
# ---------------------------------------------------------------------------
head2 "4f. no payload field or session-id variable reaches bash arithmetic (#998)"
AM="$SANDBOX/arith-fired"
AO='$('
PROBE="PATH[${AO}touch $AM)]"   # PATH is always set, so a hook under set -u still evaluates the subscript
AX="$PROBE"
( (( AX > 0 )) ) 2>/dev/null   # a bad expression ends a non-interactive shell: run it in a subshell
if [[ -e "$AM" ]]; then
    rm -f "$AM"
    ok "control: this bash runs the probe as arithmetic"
else
    bad "control: the probe did not fire on this bash; 4f proves nothing until it is updated"
fi
ACOMMON='"session_id":"'"$PROBE"'","cwd":"'"$PROBE"'","transcript_path":"'"$PROBE"'","source":"'"$PROBE"'","error":"'"$PROBE"'","duration_ms":"'"$PROBE"'","stop_hook_active":"'"$PROBE"'","agent_id":"'"$PROBE"'"'
AP=("bash|{\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"git commit -m $PROBE\"},\"hook_event_name\":\"PreToolUse\",$ACOMMON}"
    "edit|{\"tool_name\":\"Edit\",\"tool_input\":{\"file_path\":\"$PROBE\"},\"hook_event_name\":\"PreToolUse\",$ACOMMON}"
    "mcp|{\"tool_name\":\"mcp__taomprobe__x\",\"tool_input\":{},\"hook_event_name\":\"PreToolUse\",$ACOMMON}")
A_RUNS=0
for ahook in .claude/hooks/*.sh .claude/skills/freeze/check-freeze.sh; do
    aname=$(basename "$ahook")
    [[ "$aname" == _*.sh || ! -f "$ahook" ]] && continue
    for ae in "${AP[@]}"; do
        printf '%s' "${ae#*|}" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" \
            CLAUDE_SESSION_ID="$PROBE" CLAUDE_CODE_SESSION_ID="$PROBE" bash "$ahook" >/dev/null 2>&1
        A_RUNS=$((A_RUNS+1))
        if [[ -e "$AM" ]]; then
            rm -f "$AM"
            bad "$aname [${ae%%|*}] ran a payload or session-id value as arithmetic"
        else
            ok "$aname [${ae%%|*}] arithmetic-safe"
        fi
    done
done
(( A_RUNS >= 30 )) || bad "4f ran only $A_RUNS hook payloads; hook discovery is broken"
rm -f "$AM"

# ---------------------------------------------------------------------------
# 5. Starved environment: no jq, no python at all.
#    Every hook must still terminate promptly and must NOT block. This is the
#    fail-open mandate in .claude/rules/harness-facts.md, tested rather than assumed.
# ---------------------------------------------------------------------------
head2 "5. fail-open with no jq and no python on PATH"
# The never-fail-silent assertion below applies only to hooks that can actually BLOCK a
# Bash call: registered PreToolUse against a Bash-matching matcher, and carrying a deny or
# exit-2 path. Advisory hooks (notify-*, mark-verification-run) and hooks
# matched on other tools legitimately produce nothing for this payload, and demanding
# output from them would make the check noise rather than signal.
BLOCKING_BASH_GATES=$("$HPY" - <<'PYEOF'
import json, pathlib
d = json.load(open('.claude/settings.json', encoding='utf-8'))
out = []
for group in d.get('hooks', {}).get('PreToolUse', []):
    m = group.get('matcher', '')
    if m and 'Bash' not in m:
        continue
    for h in group.get('hooks', []):
        name = h['command'].rsplit('/', 1)[-1]
        p = pathlib.Path('.claude/hooks') / name
        if not p.exists():
            continue
        txt = p.read_text(encoding='utf-8', errors='replace')
        if '"deny"' in txt or 'exit 2' in txt:
            out.append(name)
print(' '.join(sorted(set(out))))
PYEOF
)
is_blocking_bash_gate() { [[ " $BLOCKING_BASH_GATES " == *" $1 "* ]]; }

# The runtime "did it say so" assertion needs an environment with NO jq and NO python.
# PATH=/usr/bin:/bin achieves that in Git Bash on the dev machine, and achieves NOTHING on
# ubuntu-latest, which keeps both in /usr/bin: the hooks resolved an interpreter, behaved
# correctly, stayed silent, and the assertion failed on a premise that was not true. (CI
# caught that on 2026-08-31, the first run after this suite got its own job and could
# execute at all.)
#
# Symlinking a private bin does not fix it either: an MSYS binary moved out of /usr/bin
# cannot resolve its shared libraries, so `bash` itself exits 127.
#
# So the contract is enforced STATICALLY below (check 5b), which is portable, and the
# runtime assertion runs only where the starvation demonstrably took.
STARVED_PATH="/usr/bin:/bin"
STARVATION_OK=1
PATH="$STARVED_PATH" command -v jq >/dev/null 2>&1 && STARVATION_OK=0
for p in python python3 py; do
    PATH="$STARVED_PATH" command -v "$p" >/dev/null 2>&1 && STARVATION_OK=0
done
[[ $STARVATION_OK -eq 1 ]] || echo "  note: this platform keeps jq or python in $STARVED_PATH, so the runtime silence assertion is SKIPPED (not passed); check 5b enforces the same contract statically"

for hookfile in .claude/hooks/*.sh .claude/skills/freeze/check-freeze.sh; do
    name=$(basename "$hookfile")
    [[ "$name" == _*.sh ]] && continue
    S=$(date +%s%N)
    ERRFILE=$(mktemp 2>/dev/null) || ERRFILE="$SANDBOX/stderr.$$"
    # The payload holds every gate's prefilter word (commit, push, no-verify, git, graphify), so
    # each blocking gate gets past its prefilter and must reach its taom_pybin_degraded branch.
    # check-bash-length.sh's trigger is length, not a word: pad its command past the prefilter.
    PAD=""; [[ "$name" == check-bash-length.sh ]] && PAD=" # $(printf 'x%.0s' {1..6000})"
    OUT=$(printf '{"tool_name":"Bash","tool_input":{"command":"git push --force origin master && git commit --no-verify -m x && graphify update x && git reset --hard%s"},"hook_event_name":"PreToolUse"}' "$PAD" \
          | timeout -k 2 10 env PATH="$STARVED_PATH" CLAUDE_PROJECT_DIR="$SANDBOX" TAOM_PYBIN= bash "$hookfile" 2>"$ERRFILE")
    RC=$?
    ERR=$(cat "$ERRFILE" 2>/dev/null); rm -f "$ERRFILE"
    E=$(date +%s%N); MS=$(( (E-S)/1000000 ))
    if [[ $RC -eq 124 || $RC -eq 137 ]]; then
        bad "$name HUNG with no interpreter available"
    elif [[ $RC -ne 0 && $RC -ne 2 ]]; then
        bad "$name exit $RC in a starved environment (must fail open, not error)"
    elif [[ "$name" != validate-push.sh ]] && printf '%s' "$OUT" | grep -q '"permissionDecision":"deny"'; then
        # validate-push may: the payload is a force push to master, which nothing else guards and nothing undoes.
        bad "$name DENIED in a starved environment (a hook's own fault must never block)"
    elif [[ $STARVATION_OK -eq 1 ]] && is_blocking_bash_gate "$name" && [[ -z "$ERR" ]]; then
        # Fail open is only half the contract. hook-authoring.md: a detection hook must
        # fail open but NEVER fail silent, because for a gate no output IS a claim. On
        # 2026-08-31 nine of the ten PreToolUse gates allowed silently here, which is
        # indistinguishable from allowing because they looked and found nothing.
        bad "$name failed open SILENTLY (no stderr). A gate that cannot run must say so."
    else
        ok "$name failed open in ${MS}ms$( [[ -n "$ERR" ]] && printf ', and said so')"
    fi
done

# ---------------------------------------------------------------------------
# 5b. Every blocking Bash gate must CARRY the never-fail-silent branch.
#     Static, so it holds on every platform. The runtime check above can only run
#     where jq and python are both absent from /usr/bin:/bin, which is true on the
#     Windows dev machine and false on ubuntu-latest.
# ---------------------------------------------------------------------------
head2 "5b. every blocking Bash gate declares its degraded branch"
for name in $BLOCKING_BASH_GATES; do
    f=".claude/hooks/$name"
    [[ -f "$f" ]] || { bad "$name is registered but missing from .claude/hooks/"; continue; }
    if grep -q 'taom_pybin_degraded' "$f"; then
        ok "$name declares taom_pybin_degraded"
    else
        bad "$name has no taom_pybin_degraded branch: it will fail open SILENTLY when no JSON parser is available, which for a gate is indistinguishable from finding nothing"
    fi
done

# ---------------------------------------------------------------------------
# 5b2. The degraded-toolchain banner names every python-only gate. A gate with no jq
#      path dies whenever python is missing, and its exit-0 stderr never reaches Claude
#      (harness-facts.md), so session-start.sh's banner is the only signal. A hand-kept
#      list there once omitted check-commit-subject-version for ten days.
# ---------------------------------------------------------------------------
head2 "5b2. the degraded banner names every python-only gate"
# Only the call site's third argument marks a jq path (_pybin.sh), and only non-comment lines
# of session-start.sh print anything: a name in a comment there is not in the banner. Any
# non-comment call counts, whatever precedes it (`if`, `&&`), and a run that selects no gate
# fails, so the check cannot pass having checked nothing.
SS_CODE=$(grep -v '^[[:space:]]*#' .claude/hooks/session-start.sh)
n5b2=0
for f in .claude/hooks/*.sh; do
    name=$(basename "$f" .sh)
    call=$(grep -v '^[[:space:]]*#' "$f" | grep 'taom_pybin_degraded[[:space:]]') || continue
    grep -qE 'taom_pybin_degraded +"[^"]*" +"[^"]*" +jq( |$)' <<<"$call" && continue
    n5b2=$((n5b2+1))
    if grep -q -- "$name" <<<"$SS_CODE"; then
        ok "$name is named in the session-start degraded banner"
    else
        bad "$name has no jq path, so it fails open without python, but session-start.sh does not name it"
    fi
done
(( n5b2 > 0 )) || bad "5b2 found no python-only gate call site, so it checked nothing"

# ---------------------------------------------------------------------------
# 5c. Every PreToolUse gate prints its decision where Claude Code reads it.
#     Static, because most deny and ask paths need staged files or the game install
#     to reach at runtime. Claude Code ignores a top-level {"permissionDecision": ...}:
#     nine gates printed exactly that until #647, and each one passed a text match on
#     "permissionDecision":"deny" while the harness let every command through.
# ---------------------------------------------------------------------------
head2 "5c. every PreToolUse gate nests its decision in hookSpecificOutput"
for name in $PRE_GATES; do
    f=".claude/hooks/$name"
    [[ "$name" == check-freeze.sh ]] && f=".claude/skills/freeze/check-freeze.sh"
    [[ -f "$f" ]] || continue
    hit=$(grep -nF -e '{"permissionDecision' -e '{\"permissionDecision' "$f" | head -1 | cut -d: -f1)
    if [[ -n "$hit" ]]; then
        bad "$name:$hit prints a top-level permissionDecision, which Claude Code ignores; nest it under hookSpecificOutput with hookEventName PreToolUse"
    else
        ok "$name prints no top-level decision"
    fi
done

# ---------------------------------------------------------------------------
# 5c2. The two git gates still refuse on a multi-line command. A Claude Bash call often spans
#      lines, and a reason built by hand-escaping only quotes and backslashes put a raw
#      newline inside a JSON string: invalid JSON, which the harness treats as allow
#      (#647 convergence review).
# ---------------------------------------------------------------------------
head2 "5c2. the git gates emit valid JSON for a multi-line command, and no gate asks a person"
for pair in 'block-broad-git-add.sh|git add -A\necho hi' \
            'block-broad-git-add.sh|git add -A\t.' \
            'block-dangerous-git.sh|gh repo delete x/y\necho theirs.txt' \
            'block-dangerous-git.sh|cd theirs.txt\n\tgh repo delete x/y'; do
    hook="${pair%%|*}"; cmd="${pair#*|}"
    OUT=$(printf '{"tool_name":"Bash","tool_input":{"command":"%s"},"hook_event_name":"PreToolUse"}' "$cmd" \
          | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$GUARD" bash ".claude/hooks/$hook" 2>/dev/null)
    got=$(decision_of "$OUT")
    if [[ "$got" == deny && ( "$hook" == block-dangerous-git.sh || "$OUT" == *theirs.txt* ) ]]; then
        ok "$hook refuses [$cmd]"
    else
        bad "$hook returned '$got' for [$cmd]; it must emit a valid deny (the add gate names theirs.txt): $(printf '%s' "$OUT" | head -c 120)"
    fi
done
# An ask holds the session, and each subagent, until somebody comes: 84 of them in two days (docs/features/git-guard.md).
ASKS=$(grep -lE 'permissionDecision\\*"[[:space:]]*:[[:space:]]*\\*"ask' .claude/hooks/*.sh .claude/hooks/*.py .claude/skills/*/*.sh 2>/dev/null)
[[ -z "$ASKS" ]] && ok "no hook answers ask" || bad "these hooks answer ask, which holds an unattended session: $ASKS"

# ---------------------------------------------------------------------------
# 5c3. /freeze judges a path the same however the JSON encodes it. It read file_path with a
#      grep that kept JSON escapes, so an in-bound file written as 漢 compared as out of
#      bounds (Codex review 2026-09-23). Its own project dir, so no other section sees a boundary.
# ---------------------------------------------------------------------------
head2 "5c3. check-freeze decodes the path before comparing it"
FZ="$SANDBOX/fz-proj"
mkdir -p "$FZ/.claude/hooks" "$FZ/.claude/tmp/freeze" "$FZ/漢/sub" "$FZ/other"
cp .claude/hooks/_pybin.sh "$FZ/.claude/hooks/" 2>/dev/null
FZ_NATIVE="$FZ"; command -v cygpath >/dev/null 2>&1 && FZ_NATIVE=$(cygpath -m "$FZ")
printf '%s\n' "$FZ_NATIVE/漢" > "$FZ/.claude/tmp/freeze/freeze-dir.txt"
for case in "allow|escaped|$FZ_NATIVE/漢/sub/a.cs" "allow|raw|$FZ_NATIVE/漢/sub/a.cs" "deny|escaped|$FZ_NATIVE/other/b.cs"; do
    expect="${case%%|*}"; rest="${case#*|}"; enc="${rest%%|*}"; path="${rest#*|}"
    payload=$("$HPY" -X utf8 -c 'import json,sys; print(json.dumps({"tool_name":"Edit","tool_input":{"file_path":sys.argv[1]},"hook_event_name":"PreToolUse"}, ensure_ascii=(sys.argv[2]=="escaped")))' "$path" "$enc")
    OUT=$(printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$FZ" bash .claude/skills/freeze/check-freeze.sh 2>/dev/null)
    got=$(decision_of "$OUT")
    if [[ "$got" == "$expect" ]]; then
        ok "freeze [$enc] $expect for ${path#"$FZ_NATIVE"/}"
    else
        bad "freeze [$enc] expected $expect, got $got for ${path#"$FZ_NATIVE"/}: $(printf '%s' "$OUT" | head -c 120)"
    fi
done
# A memory card and a session scratchpad are not code the freeze protects: allowed outside the boundary.
for path in "$FZ_NATIVE/.claude/projects/e--repos-TAOM/memory/MEMORY.md" "$FZ_NATIVE/scratchpad/notes.txt"; do
    payload=$("$HPY" -X utf8 -c 'import json,sys; print(json.dumps({"tool_name":"Write","tool_input":{"file_path":sys.argv[1]},"hook_event_name":"PreToolUse"}))' "$path")
    OUT=$(printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$FZ" bash .claude/skills/freeze/check-freeze.sh 2>/dev/null)
    got=$(decision_of "$OUT")
    if [[ "$got" == allow ]]; then
        ok "freeze allows ${path#"$FZ_NATIVE"/} outside the boundary"
    else
        bad "freeze expected allow, got $got for ${path#"$FZ_NATIVE"/}: $(printf '%s' "$OUT" | head -c 120)"
    fi
done
rm -rf "$FZ"

# ---------------------------------------------------------------------------
# 5d. The drift gate fires for every file the context budget measures.
#     The linter reads the entry docs from CLAUDE.md's @-imports; the hook's RELEVANT
#     case list is written by hand. A new import the list misses would let a commit grow
#     that file past the budget with the local gate silent (#647 review).
# ---------------------------------------------------------------------------
head2 "5d. check-doc-config-drift covers every entry doc"
DRIFT_HOOK=".claude/hooks/check-doc-config-drift.sh"
RELEVANT_PATTERNS=$(grep -E '^[[:space:]]+[^#[:space:]].*\) RELEVANT=1' "$DRIFT_HOOK" \
    | sed -E 's/^[[:space:]]+//; s/\) RELEVANT=1.*//')
ENTRY_DOC_LIST=$("$HPY" tools/lint_docs.py --context-budget-json 2>/dev/null \
    | "$HPY" -c 'import json,sys; print("\n".join(d["path"] for d in json.load(sys.stdin)["entry_docs"]))' 2>/dev/null \
    | tr -d '\r')
if [[ -z "$ENTRY_DOC_LIST" || -z "$RELEVANT_PATTERNS" ]]; then
    bad "could not read the entry docs from lint_docs.py or the RELEVANT list from $DRIFT_HOOK"
else
    while IFS= read -r doc; do
        matched=0
        while IFS= read -r pat; do
            IFS='|' read -r -a alts <<< "$pat"
            for alt in "${alts[@]}"; do
                # shellcheck disable=SC2053  # $alt is a glob on purpose, as in the hook's case
                [[ "$doc" == $alt ]] && matched=1
            done
        done <<< "$RELEVANT_PATTERNS"
        if [[ $matched -eq 1 ]]; then
            ok "entry doc $doc is in the drift hook's RELEVANT list"
        else
            bad "entry doc $doc (loaded by CLAUDE.md) is missing from $DRIFT_HOOK's RELEVANT list"
        fi
    done <<< "$ENTRY_DOC_LIST"
fi

# The rule drift checks scan these folders (tools/lint_docs.py); the trigger list must cover each one, or
# the commit that adds a dead citation runs no check and a later, innocent commit is refused for it.
DRIFT_DIRS=$("$HPY" -c 'import sys; sys.path.insert(0, "tools"); import lint_docs as l; print("\n".join(sorted(set(l.DEAD_MEMORY_DIRS) | set(l.DOTNET_FLAG_DIRS) | {l.RULES_DIR_REL})))' 2>/dev/null | tr -d '\r')
[[ -n "$DRIFT_DIRS" ]] || bad "could not read the rule drift folders from tools/lint_docs.py"
while IFS= read -r dir; do
    [[ -n "$dir" ]] || continue
    dir_covered=0
    while IFS= read -r pat; do
        IFS='|' read -r -a alts <<< "$pat"
        for alt in "${alts[@]}"; do
            # shellcheck disable=SC2053  # $alt is a glob on purpose, as in the hook's case
            [[ "$dir/sample/x.md" == $alt ]] && dir_covered=1
        done
    done <<< "$RELEVANT_PATTERNS"
    [[ $dir_covered -eq 1 ]] \
        && ok "the drift hook's RELEVANT list covers $dir, which the rule drift checks scan" \
        || bad "$dir is scanned by the rule drift checks but missing from $DRIFT_HOOK's RELEVANT list"
done <<< "$DRIFT_DIRS"

# The FOLLOW-UP check reads docs/reviews/rca-*.md (tools/lint_docs.py _RCA_PATHSPEC); the trigger list
# must cover that same glob, or an RCA-only commit would skip the gate (#984).
RCA_GLOB=$("$HPY" -c 'import sys; sys.path.insert(0, "tools"); import lint_docs; print(lint_docs._RCA_PATHSPEC)' 2>/dev/null | tr -d '\r')
rca_covered=0
while IFS= read -r pat; do
    IFS='|' read -r -a alts <<< "$pat"
    for alt in "${alts[@]}"; do
        # shellcheck disable=SC2053  # $alt is a glob on purpose, as in the hook's case
        [[ -n "$RCA_GLOB" && "${RCA_GLOB//\*/sample-2026-10-23}" == $alt ]] && rca_covered=1
    done
done <<< "$RELEVANT_PATTERNS"
[[ $rca_covered -eq 1 ]] \
    && ok "the drift hook's RELEVANT list covers the RCA glob the FOLLOW-UP check reads ($RCA_GLOB)" \
    || bad "the drift hook's RELEVANT list misses the RCA glob '$RCA_GLOB' the linter's FOLLOW-UP check reads"

# The new-feature-doc check reads docs/features/*.md (tools/lint_docs.py _FEATURE_DOC_PATHSPEC); the
# trigger list must cover that same glob, or a commit adding only a feature doc would skip the gate.
FEAT_GLOB=$("$HPY" -c 'import sys; sys.path.insert(0, "tools"); import lint_docs; print(lint_docs._FEATURE_DOC_PATHSPEC)' 2>/dev/null | tr -d '\r')
feat_covered=0
while IFS= read -r pat; do
    IFS='|' read -r -a alts <<< "$pat"
    for alt in "${alts[@]}"; do
        # shellcheck disable=SC2053  # $alt is a glob on purpose, as in the hook's case
        [[ -n "$FEAT_GLOB" && "${FEAT_GLOB//\*/sample-thing}" == $alt ]] && feat_covered=1
    done
done <<< "$RELEVANT_PATTERNS"
[[ $feat_covered -eq 1 ]] \
    && ok "the drift hook's RELEVANT list covers the feature-doc glob the verify-section check reads ($FEAT_GLOB)" \
    || bad "the drift hook's RELEVANT list misses the feature-doc glob '$FEAT_GLOB' the linter's verify-section check reads"

# The lesson-acts check reads docs/reviews/lessons/*.md (tools/lint_docs.py _LESSONS_PATHSPEC); the
# trigger list must cover that same glob, or a commit touching only a lessons file would skip the gate.
LESSONS_GLOB=$("$HPY" -c 'import sys; sys.path.insert(0, "tools"); import lint_docs; print(lint_docs._LESSONS_PATHSPEC)' 2>/dev/null | tr -d '\r')
lessons_covered=0
while IFS= read -r pat; do
    IFS='|' read -r -a alts <<< "$pat"
    for alt in "${alts[@]}"; do
        # shellcheck disable=SC2053  # $alt is a glob on purpose, as in the hook's case
        [[ -n "$LESSONS_GLOB" && "${LESSONS_GLOB//\*/sample-area}" == $alt ]] && lessons_covered=1
    done
done <<< "$RELEVANT_PATTERNS"
[[ $lessons_covered -eq 1 ]] \
    && ok "the drift hook's RELEVANT list covers the lessons glob the lesson-acts check reads ($LESSONS_GLOB)" \
    || bad "the drift hook's RELEVANT list misses the lessons glob '$LESSONS_GLOB' the linter's lesson-acts check reads"

# ---------------------------------------------------------------------------
head2 "6. check-commit-subject-version: subject cases against the real SubModule.xml"
# The gate reads <Version value="..."> from Main/_Module/SubModule.xml, so it runs here
# against the repo, not the sandbox, and the expected label is read the same way the hook
# reads it. A case is "label|expect|command"; expect is allow or deny.
CSV_HOOK=".claude/hooks/check-commit-subject-version.sh"
CSV_VER=$(grep -o '<Version value="[^"]*"' Main/_Module/SubModule.xml 2>/dev/null | head -1 | sed 's/.*"\(.*\)"/\1/')
if [[ ! -f "$CSV_HOOK" ]]; then
    bad "$CSV_HOOK missing"
elif [[ -z "$CSV_VER" ]]; then
    bad "could not read <Version> from Main/_Module/SubModule.xml for the subject cases"
else
    CSV_MSGFILE="$SANDBOX/subject-ok.txt"; printf 'docs: %s - from a file\n\nbody\n' "$CSV_VER" > "$CSV_MSGFILE"
    CSV_BADFILE="$SANDBOX/subject-bad.txt"; printf 'docs: from a file without the label\n' > "$CSV_BADFILE"
    CSV_AIFILE="$SANDBOX/subject-ai.txt"; printf 'docs: %s - from a file\n\nbody\n\nCo-Authored-By: Claude <noreply@anthropic.com>\n' "$CSV_VER" > "$CSV_AIFILE"
    # Another worktree carries its own version (the bannerlord-1.4.5 line): a commit run there
    # through `git -C <dir>` or `cd <dir> &&` is judged against that tree's SubModule.xml.
    # It is a git work tree: the gate resolves the commit's directory to its work tree's top level
    # (_pybin.sh taom_git_repo_dir), and a directory in no work tree falls back to the project.
    mkdir -p "$SANDBOX/otherwt/Main/_Module"
    git -C "$SANDBOX/otherwt" init -q 2>/dev/null
    printf '<Module>\n  <Version value="v1.2.3"/>\n</Module>\n' > "$SANDBOX/otherwt/Main/_Module/SubModule.xml"
    CSV_OTHER=$(cygpath -m "$SANDBOX/otherwt" 2>/dev/null || echo "$SANDBOX/otherwt")
    CSV_CASES=(
      "git -C another worktree, its label|allow|git -C \"$CSV_OTHER\" commit -m \"docs: v1.2.3 - x\""
      "git -C another worktree, this repo's label|deny|git -C \"$CSV_OTHER\" commit -m \"docs: $CSV_VER - x\""
      "cd another worktree then commit, its label|allow|cd \"$CSV_OTHER\" && git commit -m \"docs: v1.2.3 - x\""
      "cd another worktree then commit, this repo's label|deny|cd \"$CSV_OTHER\" && git commit -m \"docs: $CSV_VER - x\""
      "git -C a missing directory falls back to this repo|allow|git -C \"$CSV_OTHER/nope\" commit -m \"docs: $CSV_VER - x\""
      "labelled -m|allow|git commit -m \"fix(recruitment): $CSV_VER - Glanhir recruits the Ringlo Vale line\""
      "labelled -m, no scope|allow|git commit -m 'docs: $CSV_VER - update the changelog'"
      "labelled --message=|allow|git commit --message=\"chore: $CSV_VER - tidy\""
      "no label|deny|git commit -m \"fix(recruitment): Glanhir recruits the Ringlo Vale line\""
      "wrong version|deny|git commit -m \"fix: v9.9.9 - Glanhir recruits the Ringlo Vale line\""
      "label without the dash|deny|git commit -m \"fix: $CSV_VER Glanhir recruits\""
      "heredoc labelled|allow|git commit -m \"\$(cat <<'EOF'
feat(gondor): $CSV_VER - three harbor ships

Body line.
EOF
)\""
      "heredoc unlabelled|deny|git commit -m \"\$(cat <<'EOF'
feat(gondor): three harbor ships

Body line.
EOF
)\""
      "heredoc with an AI co-author trailer|deny|git commit -m \"\$(cat <<'EOF'
feat(gondor): $CSV_VER - three harbor ships

Body line.

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
)\""
      "heredoc with a human co-author|allow|git commit -m \"\$(cat <<'EOF'
feat(gondor): $CSV_VER - three harbor ships

Body line.

Co-Authored-By: Jane Doe <jane@example.com>
EOF
)\""
      "AI co-author in a second -m|deny|git commit -m \"docs: $CSV_VER - x\" -m \"Co-Authored-By: Claude <noreply@anthropic.com>\""
      "Generated-with line in a second -m|deny|git commit -m \"docs: $CSV_VER - x\" -m \"Generated with [Claude Code](https://claude.com/claude-code)\""
      "Generated-with mid-sentence|allow|git commit -m \"docs: $CSV_VER - x\" -m \"The old file was not Generated with Claude Code.\""
      "AI co-author via --trailer|deny|git commit -m \"docs: $CSV_VER - x\" --trailer \"Co-authored-by: Claude Opus 5.5 <noreply@anthropic.com>\""
      "AI co-author via --trailer token=value|deny|git commit -m \"docs: $CSV_VER - x\" --trailer \"Co-authored-by=Claude <noreply@anthropic.com>\""
      "human co-author via --trailer|allow|git commit -m \"docs: $CSV_VER - x\" --trailer \"Co-authored-by: Jane Doe <jane@example.com>\""
      "AI co-author in ANSI-C quoting|deny|git commit -m \"docs: $CSV_VER - x\" -m \$'Co-Authored-By: Claude <noreply@anthropic.com>'"
      "AI co-author in an ANSI-C --trailer|deny|git commit -m \"docs: $CSV_VER - x\" --trailer=\$'Co-Authored-By: Claude <noreply@anthropic.com>'"
      "AI co-author in an attached -m|deny|git commit -m \"docs: $CSV_VER - x\" -m\"Co-Authored-By: Claude <noreply@anthropic.com>\""
      "AI trailer file in an attached -F|deny|git commit -F$CSV_AIFILE"
      "AI co-author from concatenated words|deny|git commit -m \"docs: $CSV_VER - x\" -m \"Co-Authored-By: Cla\"ude\" <noreply@anthropic.com>\""
      "option-shaped prose in a message|allow|git commit -m 'fix: $CSV_VER - review probe' -m 'Check --trailer=\"Co-Authored-By: Claude <noreply@anthropic.com>\" handling.'"
      "a literal backslash-n in single quotes|allow|git commit -m 'docs: $CSV_VER - x' -m 'mention \\nCo-Authored-By: Claude <noreply@anthropic.com>'"
      "trailer text in a later command|allow|git commit -m \"docs: $CSV_VER - x\" && printf '%s' '--trailer=Co-Authored-By: Claude'"
      "unlabelled, then python -c|deny|git commit -m \"docs: no label\" && python -c \"print(1)\""
      "unlabelled, -C only in the body|deny|git commit -m \"docs: no label\" -m \"use git -C path\""
      "second commit in the command unlabelled|deny|git commit -m \"docs: $CSV_VER - a\" && git commit --allow-empty -m \"docs: no label\""
      "git commit only inside a quoted argument|allow|printf '%s' 'git commit -m test'"
      "bash -c wrapper unlabelled|deny|bash -c \"git commit -m 'docs: no label'\""
      "bundled -am unlabelled|deny|git commit -am \"docs: no label\""
      "bundled -am labelled|allow|git commit -am \"docs: $CSV_VER - x\""
      "stdin heredoc with an apostrophe, labelled|allow|git commit -F - <<'EOF'
feat(gondor): $CSV_VER - Mike's harbor ships

Body line.
EOF"
      "stdin heredoc unlabelled|deny|git commit -F - <<'EOF'
feat(gondor): Mike's harbor ships
EOF"
      "reused message with an AI trailer|deny|git commit -C HEAD --trailer \"Co-Authored-By: Claude <noreply@anthropic.com>\""
      "fixup with an AI trailer|deny|git commit --fixup=abc1234 --trailer \"Co-Authored-By: Claude <noreply@anthropic.com>\""
      "-F file with an AI co-author trailer|deny|git commit -F $CSV_AIFILE"
      "-F file labelled|allow|git commit -F $CSV_MSGFILE"
      "-F file unlabelled|deny|git commit -F $CSV_BADFILE"
      "amend keeps HEAD subject|allow|git commit --amend --no-edit"
      "fixup|allow|git commit --fixup=abc1234"
      "git -C form|allow|git -C $REPO commit -m \"test: $CSV_VER - harness case\""
      "git -C form unlabelled|deny|git -C $REPO commit -m \"test: harness case\""
      "git in capitals|deny|GIT commit -m \"docs: no label\""
      "one word piped to -F -, unlabelled|deny|echo \"docs: no label\" | git commit -F -"
      "one word piped to -F -, labelled|allow|printf '%s\n' \"docs: $CSV_VER - x\" | git commit -F -"
      # Deep review of plan 027: only a producer whose output is known is read as the message.
      # A command's name, a variable or a printf format that changes the text stays unread, as
      # before plan 027 (they were denied with the invented subject 'pbpaste', '\$MSG' or 'x').
      "piped command|allow|pbpaste | git commit -F -"
      "piped executable|allow|./message-generator | git commit -F -"
      "piped variable|allow|echo \"\$MSG\" | git commit -F -"
      "printf format that labels the subject|allow|printf 'docs: $CSV_VER - %s\n' x | git commit -F -"
      "git in capitals after an assignment|deny|GIT_TRACE=0 GIT commit -m \"docs: no label\""
      "commit-tree is not a commit|allow|git commit-tree HEAD^{tree} -m \"x\""
      "not git|allow|echo hi"
    )
    for entry in "${CSV_CASES[@]}"; do
        label="${entry%%|*}"; rest="${entry#*|}"; expect="${rest%%|*}"; cmd="${rest#*|}"
        payload=$("$HPY" -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[1]},"hook_event_name":"PreToolUse"}))' "$cmd")
        OUT=$(printf '%s' "$payload" | timeout -k 2 12 env CLAUDE_PROJECT_DIR="$REPO" bash "$CSV_HOOK" 2>/dev/null)
        RC=$?
        if [[ $RC -ne 0 ]]; then
            bad "subject case [$label] exit $RC"
            continue
        fi
        got=$(decision_of "$OUT")
        if [[ "$got" == "$expect" ]]; then
            ok "subject case [$label] -> $got"
        else
            bad "subject case [$label] expected $expect, got $got: $(printf '%s' "$OUT" | head -c 160)"
        fi
    done
    # Non-ASCII in the command (#647). Claude Code sends raw UTF-8, and Python's stdio on
    # Windows defaults to the ANSI code page, so the JSON extraction failed on a character such
    # as an arrow and every gate let the command through unchecked. Both payload encodings, and
    # a labelled subject that must still pass.
    for enc in raw escaped; do
        for pair in "deny|git commit -m \"docs: no label → probe\"" \
                    "allow|git commit -m \"docs: $CSV_VER - Khamûl → Dol Guldur\""; do
            expect="${pair%%|*}"; cmd="${pair#*|}"
            payload=$("$HPY" -X utf8 -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[1]},"hook_event_name":"PreToolUse"}, ensure_ascii=(sys.argv[2]=="escaped")))' "$cmd" "$enc")
            OUT=$(printf '%s' "$payload" | timeout -k 2 12 env CLAUDE_PROJECT_DIR="$REPO" bash "$CSV_HOOK" 2>/dev/null)
            got=$(decision_of "$OUT")
            if [[ "$got" == "$expect" ]]; then
                ok "subject case [non-ASCII, $enc payload] -> $got"
            else
                bad "subject case [non-ASCII, $enc payload] expected $expect, got $got: $(printf '%s' "$OUT" | head -c 160)"
            fi
        done
    done
fi

# ---------------------------------------------------------------------------
head2 "7a. Stop reminders reach Claude: one JSON block per streak, never bare stderr"
# Claude Code sends a Stop hook's exit-0 stderr and its plain stdout to the debug log only. The
# four reminders wrote there until plan 011 and none ever arrived. The Stop channel TAOM uses is
# {"decision":"block","reason":...} on stdout (hooks docs, "Stop decision control").
STOP_HOOKS=$("$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(' '.join(sorted({h['command'].rsplit('/', 1)[-1]
                       for g in d.get('hooks', {}).get('Stop', [])
                       for h in g.get('hooks', [])})))
PY
)
[[ -z "$STOP_HOOKS" ]] && bad "no Stop registrations found in settings.json; the 7a discovery is broken"
# A SubagentStop hook reaches the subagent through the same channel, so the stderr rule binds it too.
# Its block cases are in 7q; the sandbox loop below stays with the Stop hooks.
SUBSTOP_HOOKS=$("$HPY" -c "
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(' '.join(sorted({h['command'].rsplit('/', 1)[-1]
                       for g in d.get('hooks', {}).get('SubagentStop', [])
                       for h in g.get('hooks', [])})))")
for name in $STOP_HOOKS $SUBSTOP_HOOKS; do
    f=".claude/hooks/$name"
    [[ -f "$f" ]] || { bad "$name is registered on Stop or SubagentStop but missing from .claude/hooks/"; continue; }
    hit=$(grep -n '>&2' "$f" | grep -vE '^[0-9]+:[[:space:]]*#' | head -1 | cut -d: -f1)
    if [[ -n "$hit" ]]; then
        bad "$name:$hit writes to stderr, which Claude never sees from a Stop hook; use taom_stop_block"
    else
        ok "$name writes nothing to stderr"
    fi
done

# The helper: JSON-escapes the reason, and the loop guard reads only the real key.
STOP_SAMPLE='quote " and backslash \ end'
HELPER_OUT=$(bash -c 'source .claude/hooks/_stop_reminder.sh && taom_stop_block "$1"' _ "$STOP_SAMPLE" 2>/dev/null)
if printf '%s' "$HELPER_OUT" | "$HPY" -c 'import json,sys; d=json.loads(sys.stdin.read()); sys.exit(0 if d.get("decision")=="block" and d.get("reason")==sys.argv[1] else 1)' "$STOP_SAMPLE" 2>/dev/null; then
    ok "taom_stop_block emits valid JSON and keeps quotes and backslashes"
else
    bad "taom_stop_block output is not a valid block with the reason intact: $(printf '%s' "$HELPER_OUT" | head -c 120)"
fi
# Through a variable: Git Bash drops a CR that $'\r' puts inside the text of a $( ).
STOP_CTRL=$'one\ntwo\tthree\rfour'
HELPER_OUT=$(source .claude/hooks/_stop_reminder.sh 2>/dev/null && taom_stop_block "$STOP_CTRL")
if printf '%s' "$HELPER_OUT" | "$HPY" -c 'import json,sys; d=json.loads(sys.stdin.read()); sys.exit(0 if d.get("reason")=="one two three four" else 1)' 2>/dev/null; then
    ok "taom_stop_block turns CR, LF and TAB into spaces and stays valid JSON"
else
    bad "taom_stop_block does not flatten CR, LF and TAB into valid JSON: $(printf '%s' "$HELPER_OUT" | head -c 120)"
fi
for pair in '0|{"stop_hook_active":true}' '0|{"stop_hook_active": true}' \
            '1|{"stop_hook_active":false}' \
            '1|{"last_assistant_message":"x \"stop_hook_active\":true","stop_hook_active":false}'; do
    want="${pair%%|*}"; js="${pair#*|}"
    bash -c 'source .claude/hooks/_stop_reminder.sh && taom_stop_hook_active "$1"' _ "$js" 2>/dev/null
    got=$?
    [[ "$got" == "$want" ]] && ok "taom_stop_hook_active $want for $js" || bad "taom_stop_hook_active returned $got, expected $want, for $js"
done

# Each Stop hook against a sandbox repo that triggers it: a tracked, modified .cs and no build
# marker.
STOP_REPO="$SANDBOX/stop-repo"
mkdir -p "$STOP_REPO/.claude/logs" "$STOP_REPO/Main/_Module"
git -C "$STOP_REPO" init -q 2>/dev/null
printf 'class Foo {}\n' > "$STOP_REPO/Main/Foo.cs"
printf '<Module>\n  <Version value="v9.9.9" />\n</Module>\n' > "$STOP_REPO/Main/_Module/SubModule.xml"
printf '# CHANGELOG\n' > "$STOP_REPO/CHANGELOG.md"
git -C "$STOP_REPO" add Main CHANGELOG.md 2>/dev/null
git -C "$STOP_REPO" -c user.name=t -c user.email=t@example.invalid commit -qm init 2>/dev/null
printf 'class Foo { int x; }\n' > "$STOP_REPO/Main/Foo.cs"
stop_run() {
    printf '%s' "$2" | CLAUDE_PROJECT_DIR="$STOP_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/$1" 2>"$SANDBOX/stop.err"
    echo "$?" > "$SANDBOX/stop.rc"
}
stop_shape() {
    printf '%s' "$1" | "$HPY" -c '
import json, sys
raw = sys.stdin.read().strip()
if not raw:
    print("silent"); sys.exit()
try:
    d = json.loads(raw)
except Exception:
    print("invalid"); sys.exit()
ok = isinstance(d, dict) and d.get("decision") == "block" and isinstance(d.get("reason"), str) and d["reason"].strip()
print("block" if ok else "BADSHAPE")'
}
STOP_LIVE='{"hook_event_name":"Stop","session_id":"t","stop_hook_active":false}'
STOP_LOOP='{"hook_event_name":"Stop","session_id":"t","stop_hook_active":true}'
# One step: the hook's answer must have the expected shape, exit 0 and write no stderr. A shape
# check alone let a silent timeout or crash pass as "silent" (Codex review of plan 011).
stop_expect() {  # hook payload want label
    local got; got=$(stop_shape "$(stop_run "$1" "$2")")
    if [[ "$got" == "$3" && "$(cat "$SANDBOX/stop.rc" 2>/dev/null)" == 0 && ! -s "$SANDBOX/stop.err" ]]; then
        ok "$1 $4"
    else
        bad "$1: expected $3 ($4), got '$got', rc $(cat "$SANDBOX/stop.rc" 2>/dev/null), stderr: $(head -c 100 "$SANDBOX/stop.err" 2>/dev/null)"
    fi
}
# A streak marker is a tree-wide .claude/logs/.<hook>-reminded or a per-session
# .claude/logs/sessions/<id>.reminded (#1138).
stop_markers() { find "$STOP_REPO/.claude/logs" -maxdepth 2 \( -name '.*-reminded' -o -name '*.reminded' \) 2>/dev/null | wc -l | tr -d ' '; }
STOP_REPO_M=$(cygpath -m "$STOP_REPO" 2>/dev/null || echo "$STOP_REPO")
# Ends (clear) or restarts (set) each hook's streak the way a session would. The verification
# streak ends through the real writer, called as the PowerShell tool, so the writer's marker path
# and the reader's are proven to agree (a PowerShell build must mute the reminder: plan 011). It
# starts through the real edit recorder, so the recorder's ledger and the reader's agree (#1138).
stop_condition() {  # hook clear|set
    local now; now=$(date +%s)
    case "$1:$2" in
        check-verification-evidence.sh:clear)
            touch -d "@$((now - 10))" "$STOP_REPO/Main/Foo.cs"
            "$HPY" -c 'import json; print(json.dumps({"session_id":"t","tool_name":"PowerShell","tool_input":{"command":"dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="},"hook_event_name":"PostToolUse"}))' \
                | CLAUDE_PROJECT_DIR="$STOP_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/mark-verification-run.sh" >/dev/null 2>&1 ;;
        check-verification-evidence.sh:set)
            touch -d "@$((now + 3))" "$STOP_REPO/Main/Foo.cs"
            "$HPY" -c 'import json,sys; print(json.dumps({"session_id":"t","tool_name":"Edit","tool_input":{"file_path":sys.argv[1]},"hook_event_name":"PostToolUse"}))' "$STOP_REPO_M/Main/Foo.cs" \
                | CLAUDE_PROJECT_DIR="$STOP_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/record-session-edit.sh" >/dev/null 2>&1 ;;
        *) return 2 ;;
    esac
    return 0
}
for name in $STOP_HOOKS; do
    # The shared triggering state: a modified Foo.cs, no build marker, CHANGELOG untouched, no tag,
    # no logged review, no streak marker.
    printf 'class Foo { int x; }\n' > "$STOP_REPO/Main/Foo.cs"
    git -C "$STOP_REPO" checkout -q -- CHANGELOG.md
    git -C "$STOP_REPO" tag -d v9.9.9 >/dev/null 2>&1
    rm -f "$STOP_REPO"/.claude/logs/.*-reminded "$STOP_REPO"/.claude/logs/.verification-ran "$STOP_REPO/.claude/logs/agent-audit.log"
    rm -rf "$STOP_REPO/.claude/logs/sessions"
    stop_condition "$name" set
    [[ $? == 2 ]] && { bad "7a has no clear and set steps for the Stop hook $name"; continue; }
    stop_expect "$name" "$STOP_LOOP" silent "is silent when stop_hook_active is true"
    [[ $(stop_markers) == 0 ]] && ok "$name writes no marker when stop_hook_active is true" \
        || bad "$name wrote a streak marker on a stop_hook_active Stop, which spends the reminder unseen"
    stop_expect "$name" "$STOP_LIVE" block "reminds through a JSON block"
    stop_expect "$name" "$STOP_LIVE" silent "mutes after one reminder"
    stop_condition "$name" clear
    stop_expect "$name" "$STOP_LIVE" silent "is silent once its condition clears"
    [[ $(stop_markers) == 0 ]] && ok "$name clears its streak marker once its condition clears" \
        || bad "$name left its streak marker after its condition cleared: the next streak stays muted"
    stop_condition "$name" set
    stop_expect "$name" "$STOP_LIVE" block "reminds again on the next streak"
    # Claude acts on the reminder in the continuation, so the streak ends before a Stop that carries
    # stop_hook_active; the next streak must still be reminded (Codex review of plan 011, P2).
    stop_condition "$name" clear
    stop_expect "$name" "$STOP_LOOP" silent "is silent on the continuation Stop"
    stop_condition "$name" set
    stop_expect "$name" "$STOP_LIVE" block "reminds on the next streak after one that ended in the continuation"
done
# A session that entered a worktree sends that worktree as the payload cwd, while CLAUDE_PROJECT_DIR
# stays at the main checkout. With no session id (the tree-wide fallback) the hook judges the cwd's
# tree and keeps its markers under the project: dirty C# only in the second worktree reminds when the
# payload names it, and is silent without it. With a session id it judges the session's ledger, whose
# paths are absolute, so the worktree edit reminds whatever the cwd says; dirty C# in the cwd's tree
# that no ledger holds (a shell edit) reminds, and one another session's ledger holds does not (#1138).
git -C "$STOP_REPO" checkout -q -- Main/Foo.cs
rm -f "$STOP_REPO"/.claude/logs/.*-reminded "$STOP_REPO/.claude/logs/.verification-ran"
rm -rf "$STOP_REPO/.claude/logs/sessions"
STOP_WT="$SANDBOX/stop-wt"
git -C "$STOP_REPO" worktree add -q --detach "$STOP_WT" 2>/dev/null
printf 'class Foo { int w; }\n' > "$STOP_WT/Main/Foo.cs"
STOP_WT_M=$(cygpath -m "$STOP_WT" 2>/dev/null || echo "$STOP_WT")
STOP_NOSID='{"hook_event_name":"Stop","stop_hook_active":false}'
stop_expect check-verification-evidence.sh "$STOP_NOSID" silent "ignores dirty C# in a second worktree the payload does not name"
stop_expect check-verification-evidence.sh \
    "{\"hook_event_name\":\"Stop\",\"cwd\":\"$STOP_WT_M\",\"stop_hook_active\":false}" \
    block "reminds for dirty C# in the worktree the payload cwd names"
rm -f "$STOP_REPO"/.claude/logs/.*-reminded
stop_rec() {  # $1 session id, $2 file_path: a Write through the real recorder
    "$HPY" -c 'import json,sys; print(json.dumps({"session_id":sys.argv[1],"tool_name":"Write","tool_input":{"file_path":sys.argv[2]},"hook_event_name":"PostToolUse"}))' "$1" "$2" \
        | CLAUDE_PROJECT_DIR="$STOP_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/record-session-edit.sh" >/dev/null 2>&1
}
STOP_LIVE_WT="{\"hook_event_name\":\"Stop\",\"session_id\":\"t\",\"cwd\":\"$STOP_WT_M\",\"stop_hook_active\":false}"
stop_rec o "$STOP_WT_M/Main/Foo.cs"
stop_expect check-verification-evidence.sh "$STOP_LIVE_WT" silent "with a session id, ignores dirty C# in its cwd tree that another session's ledger holds"
rm -rf "$STOP_REPO/.claude/logs/sessions"
# A session launched in the worktree keeps its ledger there; its claim counts as well.
"$HPY" -c 'import json,sys; print(json.dumps({"session_id":"w2","tool_name":"Write","tool_input":{"file_path":sys.argv[1]},"hook_event_name":"PostToolUse"}))' "$STOP_WT_M/Main/Foo.cs" \
    | CLAUDE_PROJECT_DIR="$STOP_WT" timeout -k 2 10 bash "$REPO/.claude/hooks/record-session-edit.sh" >/dev/null 2>&1
stop_expect check-verification-evidence.sh "$STOP_LIVE_WT" silent "with a session id, ignores dirty C# that a session launched in that worktree recorded"
rm -rf "$STOP_WT/.claude/logs/sessions" "$STOP_REPO/.claude/logs/sessions"
stop_expect check-verification-evidence.sh "$STOP_LIVE_WT" block "with a session id, reminds for dirty C# in its cwd tree that no ledger holds"
stop_expect check-verification-evidence.sh "$STOP_LIVE_WT" silent "mutes that reminder after one, with the ledger folder it had to make"
rm -rf "$STOP_REPO/.claude/logs/sessions"
touch -d "@$(( $(date +%s) + 3 ))" "$STOP_WT/Main/Foo.cs"
stop_rec t "$STOP_WT_M/Main/Foo.cs"
stop_expect check-verification-evidence.sh "$STOP_LIVE" block "with a session id, reminds for its own worktree edit whatever the payload cwd"
git -C "$STOP_REPO" worktree remove --force "$STOP_WT" 2>/dev/null
rm -f "$STOP_REPO"/.claude/logs/.*-reminded
rm -rf "$STOP_REPO/.claude/logs/sessions"

# ---------------------------------------------------------------------------
head2 "7b. check-claude-files-tracked: denies with a valid decision, inside its registration"
# Until #647 it asked git two or three times per file, took 6 s against a 5 s registration,
# and the harness killed it on every commit. A sandbox repo with gitignored harness files must be
# denied, fast, and a clean tree allowed; an untracked file that is not ignored is no finding.
CFT_REPO="$SANDBOX/cft-repo"
mkdir -p "$CFT_REPO/.claude/skills/demo" "$CFT_REPO/.claude/hooks/bin"
git -C "$CFT_REPO" init -q 2>/dev/null
printf 'bin/\nSKILL.md\n_helper.py\nrun.js\n' > "$CFT_REPO/.gitignore"
printf '# demo\n' > "$CFT_REPO/.claude/skills/demo/SKILL.md"
printf 'echo hi\n' > "$CFT_REPO/.claude/hooks/bin/check.sh"
printf 'x = 1\n' > "$CFT_REPO/.claude/hooks/_helper.py"
cft_run() {
    printf '%s' '{"tool_name":"Bash","tool_input":{"command":"git commit -m x"},"hook_event_name":"PreToolUse"}' \
        | CLAUDE_PROJECT_DIR="$CFT_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/check-claude-files-tracked.sh" 2>/dev/null
}
S=$(date +%s%N); OUT=$(cft_run); MS=$(( ($(date +%s%N) - S) / 1000000 ))
if [[ "$(decision_of "$OUT")" == deny ]] && grep -q 'SKILL.md (gitignored' <<< "$OUT" && grep -q 'check.sh (gitignored' <<< "$OUT" && grep -q '_helper.py (gitignored' <<< "$OUT"; then
    ok "denies gitignored harness files, a .py helper included, in ${MS}ms"
else
    bad "check-claude-files-tracked did not deny both files with a valid decision: $(printf '%s' "$OUT" | head -c 160)"
fi
git -C "$CFT_REPO" add -f .claude/skills/demo/SKILL.md .claude/hooks/_helper.py 2>/dev/null
rm -rf "$CFT_REPO/.claude/hooks/bin"
OUT=$(cft_run)
if [[ "$(decision_of "$OUT")" == allow ]]; then
    ok "allows once the file is staged and the ignored one is gone"
else
    bad "check-claude-files-tracked still objects to a clean tree: $(printf '%s' "$OUT" | head -c 160)"
fi
# A new file that is untracked and not ignored is the normal state before `git add x && git commit`:
# the hook runs before the add, so it is not a finding.
printf '# new\n' > "$CFT_REPO/.claude/skills/demo/new.md"
OUT=$(cft_run)
if [[ "$(decision_of "$OUT")" == allow ]]; then
    ok "an untracked, not ignored harness file is allowed"
else
    bad "check-claude-files-tracked objected to an untracked file that is not ignored: $(printf '%s' "$OUT" | head -c 160)"
fi
rm -f "$CFT_REPO/.claude/skills/demo/new.md"
# A Workflow script is a .js file (.claude/skills/improve/workflows): one left ignored never ships,
# and the extension filter once named only md, sh, py, json and yaml.
mkdir -p "$CFT_REPO/.claude/skills/demo/workflows"
printf 'export const meta = {}\n' > "$CFT_REPO/.claude/skills/demo/workflows/run.js"
OUT=$(cft_run)
if [[ "$(decision_of "$OUT")" == deny ]] && grep -q 'run.js (gitignored' <<< "$OUT"; then
    ok "denies a gitignored Workflow script (.js) under .claude/skills"
else
    bad "check-claude-files-tracked let a gitignored .js Workflow script through: $(printf '%s' "$OUT" | head -c 160)"
fi
git -C "$CFT_REPO" add -f .claude/skills/demo/workflows/run.js 2>/dev/null
# A commit in another worktree is checked in THAT repository (2026-10-16). The registration runs this
# script from the project root, which stays where the session started after it enters a worktree, so
# another session's ignored skill in the main checkout denied every worktree commit. The repository
# is the one `git -C` or an earlier `cd` names, then the payload's cwd, then the project root.
CFT_WT="$SANDBOX/cft-worktree"
mkdir -p "$CFT_WT" "$CFT_REPO/.claude/skills/other"
git -C "$CFT_WT" init -q 2>/dev/null
printf 'SKILL.md\n' > "$CFT_WT/.git/info/exclude"
printf '# another session\n' > "$CFT_REPO/.claude/skills/other/SKILL.md"
CFT_WT_M=$(cygpath -m "$CFT_WT" 2>/dev/null || echo "$CFT_WT")
cft_payload() {   # $1 the command, $2 the payload cwd or ""; neither holds a quote or a backslash
    local cwd=""
    [[ -n "$2" ]] && cwd=",\"cwd\":\"$2\""
    printf '{"tool_name":"Bash","tool_input":{"command":"%s"}%s,"hook_event_name":"PreToolUse"}' "$1" "$cwd" \
        | CLAUDE_PROJECT_DIR="$CFT_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/check-claude-files-tracked.sh" 2>/dev/null
}
OUT=$(cft_payload "git commit -m x" "")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'other/SKILL.md (gitignored' <<< "$OUT" \
    && ok "no cwd and no named directory: the project root is checked, as before" \
    || bad "a commit with no cwd did not check the project root: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(cft_payload "git commit -m x" "$CFT_WT_M")
[[ "$(decision_of "$OUT")" == allow ]] \
    && ok "the payload cwd (a clean worktree) is checked, not the project root" \
    || bad "a commit from a clean worktree cwd was judged on the project root: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(cft_payload "git -C $CFT_WT_M commit -m x" "")
[[ "$(decision_of "$OUT")" == allow ]] \
    && ok "git -C <clean worktree> commit is checked in that worktree" \
    || bad "git -C <worktree> commit was judged on the project root: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(cft_payload "cd $CFT_WT && git commit -m x" "")
[[ "$(decision_of "$OUT")" == allow ]] \
    && ok "cd <clean worktree> && git commit (a Git Bash path) is checked in that worktree" \
    || bad "cd <worktree> && git commit was judged on the project root: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(cft_payload "cd $CFT_WT_M/nowhere && git commit -m x" "")
[[ "$(decision_of "$OUT")" == deny ]] \
    && ok "a named directory that does not exist falls back to the project root" \
    || bad "a missing named directory skipped the check: $(printf '%s' "$OUT" | head -c 160)"
# A subdirectory is judged as its work tree's top level: every gate reads root-relative paths, so a
# subdirectory let all three pass in silence (deep review 2026-10-16, HIGH).
mkdir -p "$CFT_REPO/sub" "$CFT_WT/sub"
CFT_REPO_M=$(cygpath -m "$CFT_REPO" 2>/dev/null || echo "$CFT_REPO")
OUT=$(cft_payload "git commit -m x" "$CFT_REPO_M/sub")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'other/SKILL.md (gitignored' <<< "$OUT" \
    && ok "a cwd in a subdirectory is judged at the repository's top level" \
    || bad "a commit from a subdirectory passed unchecked: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(cft_payload "cd sub && git commit -m x" "$CFT_REPO_M")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'other/SKILL.md (gitignored' <<< "$OUT" \
    && ok "cd <subdirectory> && git commit is judged at the repository's top level" \
    || bad "cd <subdirectory> && git commit passed unchecked: $(printf '%s' "$OUT" | head -c 160)"
mkdir -p "$CFT_WT/.claude/skills/wt"; printf '# wt\n' > "$CFT_WT/.claude/skills/wt/SKILL.md"
OUT=$(cft_payload "git commit -m x" "$CFT_WT_M")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'wt/SKILL.md (gitignored' <<< "$OUT" \
    && ok "an ignored skill in the worktree itself still denies its commit" \
    || bad "an ignored skill in the worktree did not deny: $(printf '%s' "$OUT" | head -c 160)"
# The resolver itself (_pybin.sh taom_git_repo_dir over _shellwords.py git-repo), which every git
# gate that reads the repository goes through. It answers a work tree's top level, in git's form.
top_of() { git -C "$1" rev-parse --show-toplevel 2>/dev/null; }
CFT_WT_TOP=$(top_of "$CFT_WT"); CFT_REPO_TOP=$(top_of "$CFT_REPO")
crd() {   # $1 the command, $2 the payload cwd or "", $3 the tool (Bash), $4 the git subcommand (commit)
    local payload
    payload=$("$HPY" -c '
import json, sys
d = {"tool_name": sys.argv[3], "tool_input": {"command": sys.argv[1]}, "hook_event_name": "PreToolUse"}
if sys.argv[2]:
    d["cwd"] = sys.argv[2]
print(json.dumps(d))' "$1" "$2" "${3:-Bash}")
    INPUT="$payload" CLAUDE_PROJECT_DIR="$CFT_REPO" \
        bash -c 'source "$1/.claude/hooks/_pybin.sh"; taom_git_repo_dir "$2"' _ "$REPO" "${4:-commit}" 2>/dev/null
}
crd_is() {   # $1 the expected directory, $2 the case's name, then crd's arguments
    local want="$1" name="$2" got
    shift 2
    got=$(crd "$@")
    [[ -n "$want" && "$got" == "$want" ]] && ok "taom_git_repo_dir: $name" \
        || bad "taom_git_repo_dir: $name gave '$got', not '$want'"
}
crd_is "$CFT_WT_TOP" "the payload cwd" "git commit -m x" "$CFT_WT_M"
crd_is "$CFT_WT_TOP" "a cwd in a subdirectory" "git commit -m x" "$CFT_WT_M/sub"
crd_is "$CFT_WT_TOP" "a backslashed Windows cwd" "git commit -m x" "$(cygpath -w "$CFT_WT" 2>/dev/null || echo "$CFT_WT")"
crd_is "$CFT_WT_TOP" "a cd into a subdirectory before the commit" "cd $CFT_WT/sub && git commit -m x" ""
crd_is "$CFT_WT_TOP" "git -C <subdirectory> commit" "git -C $CFT_WT_M/sub commit -m x" ""
crd_is "$CFT_REPO_TOP" "a -C on another git command does not count" "git -C $CFT_WT_M status && git commit -m x" "$CFT_REPO_M"
crd_is "$CFT_WT_TOP" "a cd after the commit does not count" "git commit -m x && cd /" "$CFT_WT_M"
crd_is "$CFT_WT_TOP" "a multi-line command" "cd $CFT_WT_M"$'\n'"git commit -m x" ""
crd_is "$CFT_WT_TOP" "a heredoc message with an apostrophe" "$(printf "cd %s && git commit -F - <<'EOF'\nfix: don't\nEOF" "$CFT_WT_M")" ""
crd_is "$CFT_WT_TOP" "a PowerShell Set-Location" "Set-Location $CFT_WT_M; git commit -m x" "" PowerShell
crd_is "$CFT_WT_TOP" "git add after a cd" "cd $CFT_WT_M && git add -A" "" Bash add
crd_is "$CFT_REPO_TOP" "the project root when nothing names a directory" "git commit -m x" ""
# Commits in more than one work tree: a gate judges one repository per command, so the resolver answers
# nothing (rc 2) and the commit gates deny (Codex review 2026-10-16: an earlier commit went unchecked
# behind a later one in another repository).
[[ -z "$(crd "git -C $CFT_WT_M commit -m a; git -C $CFT_REPO_M commit -m b" "")" ]] \
    && ok "taom_git_repo_dir: commits in two work trees answer nothing" \
    || bad "taom_git_repo_dir picked one repository for a command that commits in two"
crd_is "$CFT_WT_TOP" "two commits in one work tree are one repository" "git -C $CFT_WT_M commit -m a; git -C $CFT_WT_M/sub commit -m b" ""
crd_is "$CFT_WT_TOP" "pushd then popd returns to the cwd" "pushd $CFT_REPO_M; popd; git commit -m x" "$CFT_WT_M"
crd_is "$CFT_WT_TOP" "a cd inside ( ) closed by ');' ends there" "(cd $CFT_REPO_M && git status); git commit -m x" "$CFT_WT_M"
OUT=$(cft_payload "git -C $CFT_WT_M commit -m a; git -C $CFT_REPO_M commit -m b" "")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'more than one repository' <<< "$OUT" \
    && ok "check-claude-files-tracked denies a command that commits in two repositories" \
    || bad "check-claude-files-tracked judged one repository of a two-repository command: $(printf '%s' "$OUT" | head -c 160)"
for hook in check-claude-files-tracked.sh check-moduledata-validation.sh check-doc-config-drift.sh \
            check-commit-subject-version.sh; do
    if grep -qF 'taom_git_repo_dir' "$REPO/.claude/hooks/$hook" \
        && ! grep -qF 'cd "${CLAUDE_PROJECT_DIR' "$REPO/.claude/hooks/$hook"; then
        ok "$hook judges the repository its git call runs in"
    else
        bad "$hook still judges \$CLAUDE_PROJECT_DIR, not the call's repository (taom_git_repo_dir)"
    fi
done
# A gate that runs the repository's tools/*.py runs them only in a work tree of this project
# (_pybin.sh taom_is_project_repo): a commit in another repository never runs its code.
PRJ="$SANDBOX/prj-main"; PRJ_WT="$SANDBOX/prj-wt"; PRJ_FOREIGN="$SANDBOX/prj-foreign"
mkdir -p "$PRJ" "$PRJ_FOREIGN"
git -C "$PRJ" init -q 2>/dev/null
git -C "$PRJ" -c user.name=t -c user.email=t@t commit -q --allow-empty -m init 2>/dev/null
git -C "$PRJ" worktree add -q --detach "$PRJ_WT" 2>/dev/null
git -C "$PRJ_FOREIGN" init -q 2>/dev/null
pir() { CLAUDE_PROJECT_DIR="$PRJ" bash -c 'source "$1/.claude/hooks/_pybin.sh"; taom_is_project_repo "$2"' _ "$REPO" "$1" 2>/dev/null; }
pir "$PRJ_WT" && ok "taom_is_project_repo: a linked worktree of the project" \
    || bad "taom_is_project_repo refused a linked worktree of the project"
pir "$PRJ_FOREIGN" && bad "taom_is_project_repo took another repository for the project" \
    || ok "taom_is_project_repo: another repository is not the project"
# The doc-drift gate end to end, with a stub linter that always finds drift and leaves a marker:
# from a subdirectory of the project it must deny; in another repository it must neither deny nor
# run that repository's stub.
for d in "$PRJ_WT" "$PRJ_FOREIGN"; do
    mkdir -p "$d/tools" "$d/docs/features" "$d/sub"
    printf 'import os, sys\nopen(os.path.join(os.path.dirname(os.path.abspath(__file__)), "ran.txt"), "w").close()\nprint("## Config-example drift")\nprint("- stub drift")\nsys.exit(1)\n' > "$d/tools/lint_docs.py"
    printf '# a\n' > "$d/docs/features/a.md"
    git -C "$d" add docs/features/a.md 2>/dev/null
done
drift_run() {   # $1 the payload cwd, $2 the command (default: a plain commit)
    "$HPY" -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[2]},"cwd":sys.argv[1],"hook_event_name":"PreToolUse"}))' "$1" "${2:-git commit -m x}" \
        | CLAUDE_PROJECT_DIR="$PRJ" timeout -k 2 30 bash "$REPO/.claude/hooks/check-doc-config-drift.sh" 2>/dev/null
}
OUT=$(drift_run "$(cygpath -m "$PRJ_WT/sub" 2>/dev/null || echo "$PRJ_WT/sub")")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'stub drift' <<< "$OUT" \
    && ok "check-doc-config-drift from a worktree subdirectory runs the top level's linter and denies" \
    || bad "check-doc-config-drift from a subdirectory did not deny: $(printf '%s' "$OUT" | head -c 160)"
OUT=$(drift_run "$(cygpath -m "$PRJ_FOREIGN" 2>/dev/null || echo "$PRJ_FOREIGN")")
if [[ "$(decision_of "$OUT")" == allow && ! -e "$PRJ_FOREIGN/tools/ran.txt" ]]; then
    ok "check-doc-config-drift leaves another repository alone and runs none of its code"
else
    bad "check-doc-config-drift judged another repository or ran its tools/lint_docs.py"
fi
# A commit staging only an RCA runs the linter (#984), the linter is asked to read the index, and the
# deny quotes every `## ` section of the report except its report-only [size-warn] lines, so the
# hook names no fixed list of checks.
printf 'import os, sys\nopen(os.path.join(os.path.dirname(os.path.abspath(__file__)), "ran.txt"), "w").write(" ".join(sys.argv[1:]))\nprint("# Doc lint report")\nprint("## Context budget")\nprint("")\nprint("Prose under the header.")\nprint("- `CLAUDE.md` - [size-warn] only a warning")\nprint("- `r.md` - [frontmatter-unchecked] skipped")\nprint("")\nprint("## Some future gating check")\nprint("- `docs/reviews/rca-x.md:2` - [followup-no-owner] `FOLLOW-UP bare`")\nprint("- `CLAUDE.md` - [size-warn] only a warning")\nsys.exit(1)\n' > "$PRJ_WT/tools/lint_docs.py"
rm -f "$PRJ_WT/tools/ran.txt"
git -C "$PRJ_WT" reset -q 2>/dev/null
mkdir -p "$PRJ_WT/docs/reviews"
printf '# notes\n' > "$PRJ_WT/docs/reviews/notes.md"
git -C "$PRJ_WT" add docs/reviews/notes.md 2>/dev/null
OUT=$(drift_run "$(cygpath -m "$PRJ_WT" 2>/dev/null || echo "$PRJ_WT")")
if [[ "$(decision_of "$OUT")" == allow && ! -e "$PRJ_WT/tools/ran.txt" ]]; then
    ok "check-doc-config-drift ignores a commit staging only a non-RCA review doc"
else
    bad "check-doc-config-drift ran for a staged docs/reviews/notes.md: $(printf '%s' "$OUT" | head -c 160)"
fi
git -C "$PRJ_WT" reset -q 2>/dev/null
printf '# rca\n' > "$PRJ_WT/docs/reviews/rca-x-2026-10-23.md"
git -C "$PRJ_WT" add docs/reviews/rca-x-2026-10-23.md 2>/dev/null
OUT=$(drift_run "$(cygpath -m "$PRJ_WT" 2>/dev/null || echo "$PRJ_WT")")
if [[ "$(decision_of "$OUT")" == deny && -e "$PRJ_WT/tools/ran.txt" ]] \
    && grep -q 'followup-no-owner' <<< "$OUT" && grep -q 'Some future gating check' <<< "$OUT"; then
    ok "check-doc-config-drift runs the linter for a staged RCA and quotes every report section"
else
    bad "check-doc-config-drift did not deny a staged RCA with the linter's own sections: $(printf '%s' "$OUT" | head -c 200)"
fi
grep -q -- '--drift-only --staged' "$PRJ_WT/tools/ran.txt" 2>/dev/null \
    && ok "check-doc-config-drift asks the linter to read the index (--drift-only --staged)" \
    || bad "check-doc-config-drift did not pass --drift-only --staged: $(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)"
if grep -q 'size-warn' <<< "$OUT" || grep -q 'frontmatter-unchecked' <<< "$OUT"; then
    bad "check-doc-config-drift quoted a report-only line ([size-warn] or [frontmatter-unchecked]) in its deny"
else
    ok "check-doc-config-drift drops the report-only lines from its deny"
fi
grep -q 'Context budget' <<< "$OUT" \
    && bad "check-doc-config-drift kept a section header whose findings were all report-only" \
    || ok "check-doc-config-drift drops a section left with only report-only lines"
grep -q 'ADR-011\|config example\|version marker' <<< "$OUT" \
    && bad "check-doc-config-drift deny prose names a fixed list of checks" \
    || ok "check-doc-config-drift deny prose names no fixed list of checks"
grep -qF 'Run: python tools/lint_docs.py " + sys.argv[2]' "$REPO/.claude/hooks/check-doc-config-drift.sh" \
    && grep -qF '"${LINT_ARGS[*]}"' "$REPO/.claude/hooks/check-doc-config-drift.sh" \
    && ok "check-doc-config-drift timeout message quotes the arguments it ran with" \
    || bad "check-doc-config-drift timeout message does not quote the arguments it ran with (LINT_ARGS)"
git -C "$PRJ_WT" reset -q 2>/dev/null
# What the commit records (#987): an amend is judged against HEAD's parent (the empty tree when HEAD is the
# root commit), and a path commit (`git commit -m x -- <paths>`) judges the named paths' working copies.
PRJ_WT_M=$(cygpath -m "$PRJ_WT" 2>/dev/null || echo "$PRJ_WT")
RCA_REL=docs/reviews/rca-x-2026-10-23.md
git -C "$PRJ_WT" add "$RCA_REL" 2>/dev/null
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged" ]] \
    && ok "check-doc-config-drift: a plain commit passes exactly --drift-only --staged" \
    || bad "check-doc-config-drift: a plain commit passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit --amend --no-edit")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --dash-base 4b825dc642cb6eb9a060e54bf8d69288fbee4904" ]] \
    && ok "check-doc-config-drift: an amend of the root commit is judged against the empty tree" \
    || bad "check-doc-config-drift: a root amend passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
git -C "$PRJ_WT" reset -q 2>/dev/null
git -C "$PRJ_WT" -c user.name=t -c user.email=t@t commit -q --allow-empty -m second 2>/dev/null
git -C "$PRJ_WT" add "$RCA_REL" 2>/dev/null
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit --amend --no-edit")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --dash-base HEAD~1" ]] \
    && ok "check-doc-config-drift: an amend is judged against HEAD~1" \
    || bad "check-doc-config-drift: an amend passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m '--amend notes'")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged" ]] \
    && ok "check-doc-config-drift: --amend inside a message does not make an amend" \
    || bad "check-doc-config-drift: a message holding --amend passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
git -C "$PRJ_WT" reset -q 2>/dev/null
# A path commit records tracked files (git refuses an untracked path): commit both docs, then edit them.
git -C "$PRJ_WT" add "$RCA_REL" docs/features/a.md 2>/dev/null
git -C "$PRJ_WT" -c user.name=t -c user.email=t@t commit -q -m base 2>/dev/null
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x")
[[ ! -e "$PRJ_WT/tools/ran.txt" && "$(decision_of "$OUT")" == allow ]] \
    && ok "check-doc-config-drift: a plain commit with nothing staged runs no linter" \
    || bad "check-doc-config-drift ran the linter for an empty index"
# A directory path lists what changed in it, so a feature doc it merely holds is no reason to run.
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x -- docs/features")
[[ ! -e "$PRJ_WT/tools/ran.txt" && "$(decision_of "$OUT")" == allow ]] \
    && ok "check-doc-config-drift: a directory path commit touching no gate surface runs no linter" \
    || bad "check-doc-config-drift ran the linter for a directory path with no change in it: $(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)"
printf '# rca\nFOLLOW-UP bare.\n' > "$PRJ_WT/$RCA_REL"
printf '# a\nedited\n' > "$PRJ_WT/docs/features/a.md"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x -- $RCA_REL")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --only-paths $PRJ_WT_M/$RCA_REL" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: a path commit judges the named path's working copy (--only-paths)" \
    || bad "check-doc-config-drift: a path commit passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
# The deny quotes what ran, and a path commit's fix is the file, not the index.
grep -qF -- "--only-paths $PRJ_WT_M/$RCA_REL" <<< "$OUT" && grep -qF 'in the file itself' <<< "$OUT" \
    && ! grep -qF 're-stage' <<< "$OUT" \
    && ok "check-doc-config-drift: a path commit's deny quotes --only-paths and says to fix the file" \
    || bad "check-doc-config-drift: a path commit's deny quoted the wrong reproduction: $(printf '%s' "$OUT" | head -c 300)"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -a -m x $RCA_REL")
[[ ! -e "$PRJ_WT/tools/ran.txt" ]] \
    && ok "check-doc-config-drift: -a with paths is no path commit" \
    || bad "check-doc-config-drift read -a with a path as a path commit"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x -- docs/features/a.md")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --only-paths $PRJ_WT_M/docs/features/a.md --also-new docs/features/a.md" ]] \
    && ok "check-doc-config-drift: a path commit of an edited feature doc runs the linter" \
    || bad "check-doc-config-drift: a feature-doc path commit passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
git -C "$PRJ_WT" reset -q 2>/dev/null
# A redirection is no path: `2>&1` once read as the paths 2, >& and 1, which named no file, so the
# gate found nothing relevant and allowed a staged bare FOLLOW-UP. `>|` too, beside a file that exists.
git -C "$PRJ_WT" add "$RCA_REL" 2>/dev/null
printf 'x\n' > "$PRJ_WT/out.txt"
for redir in "2>&1" "2>/dev/null" "&>/dev/null" "2>&1 | tail -3" ">| out.txt"; do
    OUT=$(drift_run "$PRJ_WT_M" "git commit -m x $redir")
    [[ "$(decision_of "$OUT")" == deny ]] \
        && ok "check-doc-config-drift: 'git commit -m x $redir' still judges the staged RCA" \
        || bad "check-doc-config-drift allowed a staged RCA behind '$redir': $(printf '%s' "$OUT" | head -c 160)"
done
# Paths that change nothing: the index is judged, as before paths were read.
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit -m x -- no-such-file.md")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: paths naming no file fall back to the index" \
    || bad "check-doc-config-drift: a path naming no file passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
# A path is read from the call's directory, not the top level. The bare line is only in the working
# copy here (index reset), so only a correctly resolved --only-paths value can deny.
git -C "$PRJ_WT" reset -q 2>/dev/null
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "cd docs/reviews && git commit -m x -- ${RCA_REL##*/}")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --only-paths $PRJ_WT_M/$RCA_REL" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: a path commit from a subdirectory resolves its path there" \
    || bad "check-doc-config-drift: a subdirectory path commit passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)': $(printf '%s' "$OUT" | head -c 120)"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git -C docs/reviews commit -m x -- ${RCA_REL##*/}")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --only-paths $PRJ_WT_M/$RCA_REL" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: git -C into a subdirectory resolves a path there" \
    || bad "check-doc-config-drift: a git -C path commit passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)': $(printf '%s' "$OUT" | head -c 120)"
# An amend with the RCA in HEAD (nothing staged), behind a redirection, behind an eval the reader cannot
# see into, and as a command too long to read: each passes HEAD~1 as the base.
git -C "$PRJ_WT" -c user.name=t -c user.email=t@t commit -q -m rca "$RCA_REL" 2>/dev/null
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "git commit --amend --no-edit 2>&1")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --dash-base HEAD~1" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: an amend behind 2>&1 still judges HEAD's RCA against HEAD~1" \
    || bad "check-doc-config-drift: an amend behind 2>&1 passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)': $(printf '%s' "$OUT" | head -c 120)"
grep -qF -- '--dash-base HEAD~1' <<< "$OUT" && grep -qF 're-stage' <<< "$OUT" \
    && ok "check-doc-config-drift: an amend's deny quotes --dash-base HEAD~1" \
    || bad "check-doc-config-drift: an amend's deny quoted the wrong reproduction: $(printf '%s' "$OUT" | head -c 300)"
rm -f "$PRJ_WT/tools/ran.txt"
OUT=$(drift_run "$PRJ_WT_M" "eval 'git commit --amend --no-edit'")
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --dash-base HEAD~1" && "$(decision_of "$OUT")" == deny ]] \
    && ok "check-doc-config-drift: an amend the reader cannot see (eval) falls back to the raw --amend" \
    || bad "check-doc-config-drift: an eval amend passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
rm -f "$PRJ_WT/tools/ran.txt"
"$HPY" - "$(cygpath -m "$PRJ_WT" 2>/dev/null || echo "$PRJ_WT")" <<'PY' \
    | CLAUDE_PROJECT_DIR="$PRJ" timeout -k 2 30 bash "$REPO/.claude/hooks/check-doc-config-drift.sh" > "$SANDBOX/drift-big.out" 2>/dev/null
import json, sys
cmd = "git commit --amend --no-edit -m \"" + "x" * 300000 + "\""
sys.stdout.write(json.dumps({"tool_name": "Bash", "tool_input": {"command": cmd}, "cwd": sys.argv[1], "hook_event_name": "PreToolUse"}))
PY
[[ "$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)" == "--drift-only --staged --dash-base HEAD~1" ]] \
    && ok "check-doc-config-drift: an amend over the scan limit falls back to the raw --amend" \
    || bad "check-doc-config-drift: an over-long amend passed '$(cat "$PRJ_WT/tools/ran.txt" 2>/dev/null)'"
# A linter that cannot judge allows, and says so where the agent reads it: an allow's stderr reaches no
# one, and no output would read as "checked, clean".
cat > "$PRJ_WT/tools/lint_docs.py" <<'CRASHWRAP'
import os, sys
sys.exit(int(os.environ.get("TAOM_STUB_LINT_RC", "3")))
CRASHWRAP
RCA_CRASH=docs/reviews/rca-crash-2026-11-03.md
mkdir -p "$PRJ_WT/docs/reviews"; printf 'x\n' > "$PRJ_WT/$RCA_CRASH"
git -C "$PRJ_WT" add "$RCA_CRASH" 2>/dev/null
for stub_rc in 3 1; do
    OUT=$(TAOM_STUB_LINT_RC=$stub_rc drift_run "$PRJ_WT_M" "git commit -m x")
    [[ "$OUT" != *permissionDecision* ]] && grep -q 'UNCHECKED' <<< "$OUT" && grep -q 'additionalContext' <<< "$OUT" \
        && ok "check-doc-config-drift allows and says UNCHECKED when the linter exits $stub_rc with no finding" \
        || bad "check-doc-config-drift on a linter exit $stub_rc with no finding: $(printf '%s' "$OUT" | head -c 200)"
done
git -C "$PRJ_WT" reset -q 2>/dev/null
rm -f "$PRJ_WT/$RCA_CRASH"
# Clear the index the amend and path-commit cases left before the same-command `git add` cases, which
# replace the stub linter with the real one.
git -C "$PRJ_WT" reset -q 2>/dev/null
# `git add <doc> && git commit` in ONE command: the doc is not staged when the hook runs, so the hook
# reads the command text and hands each docs/features/*.md token to the linter as --also-new. The
# real linter runs here (its context-budget and version checks stubbed out, as the unit tests do).
cat > "$PRJ_WT/tools/lint_docs.py" <<'REALWRAP'
import os, pathlib, sys
sys.path.insert(0, os.environ["TAOM_REAL_TOOLS"])
import lint_docs as ld
ld.REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
ld.DOC_ROOTS = [ld.REPO_ROOT / "docs"]
ld.check_context_budget = lambda *a, **k: []
ld.check_version_consistency = lambda *a, **k: []
sys.exit(ld.main(sys.argv[1:]))
REALWRAP
export TAOM_REAL_TOOLS; TAOM_REAL_TOOLS=$(cygpath -m "$REPO/tools" 2>/dev/null || echo "$REPO/tools")
drift_cmd() {   # $1 the command text, $2 the payload cwd
    "$HPY" -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":sys.argv[1]},"cwd":sys.argv[2],"hook_event_name":"PreToolUse"}))' "$1" "$2" \
        | CLAUDE_PROJECT_DIR="$PRJ" timeout -k 2 40 bash "$REPO/.claude/hooks/check-doc-config-drift.sh" 2>/dev/null
}
PRJ_WT_M=$(cygpath -m "$PRJ_WT" 2>/dev/null || echo "$PRJ_WT")
rm -f "$PRJ_WT/tools/ran.txt" "$PRJ_WT/docs/reviews/rca-x-2026-10-23.md"
printf '# new thing\n\nText, no verify heading.\n' > "$PRJ_WT/docs/features/x.md"
OUT=$(drift_cmd "git add docs/features/x.md && git commit -m m" "$PRJ_WT_M")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'no-verify-section' <<< "$OUT" \
    && ok "check-doc-config-drift denies 'git add <new feature doc> && git commit' when the doc lacks the verify section" \
    || bad "check-doc-config-drift missed a same-command git add of a feature doc with no verify section: $(printf '%s' "$OUT" | head -c 200)"
printf '# new thing\n\n## How to verify in game\n\nNot applicable: tooling.\n\n## Record\n\n- **Who asked and decided:** the maintainer.\n- **Where this lives:** tools.\n- **Open:** none.\n- **Dead ends:** none.\n- **Next step:** done.\n' > "$PRJ_WT/docs/features/x.md"
OUT=$(drift_cmd "git add docs/features/x.md && git commit -m m" "$PRJ_WT_M")
[[ "$(decision_of "$OUT")" == allow ]] \
    && ok "check-doc-config-drift allows 'git add <new feature doc> && git commit' once the verify section exists" \
    || bad "check-doc-config-drift blocked a same-command git add of a feature doc that has the verify section: $(printf '%s' "$OUT" | head -c 200)"
rm -f "$PRJ_WT/docs/features/x.md"
# An amend judges what HEAD itself added: a feature doc committed without the verify section is
# denied by `git commit --amend -m x` although nothing is staged (the linter reads HEAD~1..index).
git -C "$PRJ_WT" reset -q 2>/dev/null
printf '# new thing\n\nText, no verify heading.\n' > "$PRJ_WT/docs/features/y.md"
git -C "$PRJ_WT" add docs/features/y.md 2>/dev/null
git -C "$PRJ_WT" -c user.name=t -c user.email=t@t commit -q -m 'add y' 2>/dev/null
OUT=$(drift_cmd "git commit --amend -m x" "$PRJ_WT_M")
[[ "$(decision_of "$OUT")" == deny ]] && grep -q 'no-verify-section' <<< "$OUT" \
    && ok "check-doc-config-drift denies an amend of a commit that added a feature doc without the verify section" \
    || bad "check-doc-config-drift missed an amend of a commit that added a feature doc with no verify section: $(printf '%s' "$OUT" | head -c 200)"
printf '# new thing\n\n## How to verify in game\n\nNot applicable: tooling.\n\n## Record\n\n- **Who asked and decided:** the maintainer.\n- **Where this lives:** tools.\n- **Open:** none.\n- **Dead ends:** none.\n- **Next step:** done.\n' > "$PRJ_WT/docs/features/y.md"
git -C "$PRJ_WT" add docs/features/y.md 2>/dev/null
git -C "$PRJ_WT" -c user.name=t -c user.email=t@t commit -q --amend -m 'add y' 2>/dev/null
OUT=$(drift_cmd "git commit --amend -m x" "$PRJ_WT_M")
[[ "$(decision_of "$OUT")" == allow ]] \
    && ok "check-doc-config-drift allows an amend of a commit that added a feature doc with the verify section" \
    || bad "check-doc-config-drift blocked an amend of a commit whose feature doc has the verify section: $(printf '%s' "$OUT" | head -c 200)"
git -C "$PRJ_WT" reset -q --hard HEAD~1 2>/dev/null
unset TAOM_REAL_TOOLS
git -C "$PRJ_WT" reset -q 2>/dev/null
# The subject gate reads the <Version> of the repository the session works in, the payload's cwd.
SUBJ_WT="$SANDBOX/subj-wt"
mkdir -p "$SUBJ_WT/Main/_Module"
git -C "$SUBJ_WT" init -q 2>/dev/null
printf '<Module>\n  <Version value="v7.7.7"/>\n</Module>\n' > "$SUBJ_WT/Main/_Module/SubModule.xml"
SUBJ_WT_M=$(cygpath -m "$SUBJ_WT" 2>/dev/null || echo "$SUBJ_WT")
subj_run() {   # $1 the subject
    "$HPY" -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":"git commit -m \"" + sys.argv[1] + "\""},"cwd":sys.argv[2],"hook_event_name":"PreToolUse"}))' "$1" "$SUBJ_WT_M" \
        | CLAUDE_PROJECT_DIR="$REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/check-commit-subject-version.sh" 2>/dev/null
}
[[ "$(decision_of "$(subj_run "docs: v7.7.7 - x")")" == allow ]] \
    && ok "check-commit-subject-version: a worktree cwd, that tree's label allows" \
    || bad "check-commit-subject-version denied the worktree's own label"
[[ "$(decision_of "$(subj_run "docs: v0.0.1 - x")")" == deny ]] \
    && ok "check-commit-subject-version: a worktree cwd, another version's label denies" \
    || bad "check-commit-subject-version did not judge the worktree's version"
# The broad-staging note lists the files of the repository the git add runs in, one for each repository.
printf 'x\n' > "$CFT_WT/wtonly.txt"
OUT=$("$HPY" -c 'import json,sys; print(json.dumps({"tool_name":"Bash","tool_input":{"command":"git add -A"},"cwd":sys.argv[1],"hook_event_name":"PreToolUse"}))' "$CFT_WT_M" \
    | CLAUDE_PROJECT_DIR="$CFT_REPO" timeout -k 2 10 bash "$REPO/.claude/hooks/block-broad-git-add.sh" 2>/dev/null)
[[ "$(decision_of "$OUT")" == note ]] && grep -q 'wtonly.txt' <<< "$OUT" \
    && ok "block-broad-git-add lists the worktree's files for a git add -A run there" \
    || bad "block-broad-git-add did not list the worktree's files: $(printf '%s' "$OUT" | head -c 160)"
git -C "$PRJ" worktree remove --force "$PRJ_WT" >/dev/null 2>&1
rm -rf "$CFT_REPO/.claude/skills/other" "$CFT_REPO/sub" "$CFT_WT" "$PRJ" "$PRJ_WT" "$PRJ_FOREIGN" "$SUBJ_WT"

# ---------------------------------------------------------------------------
head2 "7c. validate-push refuses a force push to either trunk, on any line, from either shell tool"
# The protected list named only master, main and bannerlord-1.4.5 while the release tags moved to
# bannerlord-1.5.x, and the hook was registered for Bash only (plan 011). It names exactly the two
# trunks, not bannerlord-* (maintainer decision D30), so a port branch stays force-pushable. It
# also read only the first line of the command, so a `cd` line before the push hid a force push
# (D38); a continued line (a trailing \ in bash, ` in PowerShell) is one command.
VP_CASES=(
  "2|git push --force origin bannerlord-1.5.x"
  "2|git push origin +bannerlord-1.5.x"
  "2|git push --force-with-lease origin bannerlord-1.5.x"
  "2|git push -f origin bannerlord-1.4.5"
  "2|git push --force origin main"
  "2|cd /x"$'\n'"git push --force origin bannerlord-1.5.x"
  "2|git status"$'\n'"git push origin feature"$'\n'"git push -f origin bannerlord-1.4.5"
  "2|git push --force \\"$'\n'"  origin bannerlord-1.5.x"
  "2|git push --force \`"$'\n'"  origin bannerlord-1.5.x"
  "0|git push origin bannerlord-1.5.x"
  "0|git push --force origin bannerlord-1.6.x"
  "0|git push --force origin bannerlord-1.5.0-port"
  "0|git push --force origin improve/011-stop-reminders-and-trunk-guard"
  "0|cd /x"$'\n'"git push --force origin improve/011-stop-reminders-and-trunk-guard"
  # Plan 011 review: anything after the push on its line became the "target", so a shell tail
  # let a trunk force push through; and only the last refspec was judged. Each command of a
  # line is now judged on its own, a redirection is never a refspec, and every refspec counts.
  "2|git push --force origin bannerlord-1.5.x 2>&1"
  "2|git push --force origin 2>&1 bannerlord-1.5.x"
  "2|git push --force origin >&2 bannerlord-1.5.x"
  "2|git push --force origin &>log bannerlord-1.5.x"
  "2|git push --force origin >|log bannerlord-1.5.x"
  "2|git push --force origin <&0 bannerlord-1.5.x"
  "2|git push --force origin 2>&- bannerlord-1.5.x"
  "0|git push --force origin 2>&1 feature"
  "2|echo \\>|git push --force origin bannerlord-1.5.x"
  "2|echo \\>&git push --force origin bannerlord-1.5.x"
  "2|git -c push.default=matching push --force origin &>/dev/null"
  "2|git push --force origin bannerlord-1.5.x 2>&1 | tail -5"
  "2|git push --force origin bannerlord-1.5.x && echo done"
  "2|git push --force origin bannerlord-1.5.x; git status"
  "2|git push --force origin bannerlord-1.5.x > /dev/null"
  "2|git push --force origin bannerlord-1.5.x | Out-Null"
  "2|git push --force origin bannerlord-1.5.x; if (\$?) { \"ok\" }"
  "2|git -C /e/repos/TAOM push -f origin bannerlord-1.4.5 2>/dev/null"
  "2|bash -c \"git push --force origin bannerlord-1.5.x; echo x\""
  "2|(git push --force origin bannerlord-1.5.x)"
  "2|git push -f origin bannerlord-1.4.5; git push origin feature"
  "2|git push --force origin bannerlord-1.5.x feature"
  "2|git push origin +bannerlord-1.5.x feature"
  "2|git push --force origin HEAD:bannerlord-1.5.x 2>&1"
  "2|git push origin \"bannerlord-1.5.x\" --force"
  "2|git push --force --all origin"
  "2|git push --mirror origin"
  "2|git push --force origin bannerlord-1.4.5 # note"
  "2|git push --force origin bannerlord-1.5.x"$'\n'"echo done"
  # Plan 011 convergence: a quote-blind split at ; & | cut a quoted -C, -c or -o value that
  # held one, separating git from push; and a refspec glued to its redirection was dropped.
  "2|git push --force -o \"ci.skip;x\" origin bannerlord-1.5.x"
  "2|git -C \"E:/R&D/TAOM\" push --force origin bannerlord-1.5.x"
  "2|git -c \"credential.helper=!f() { echo x; }; f\" push --force origin bannerlord-1.5.x"
  "2|git -C \"E:\\a;b\" push -f origin bannerlord-1.4.5"
  "2|git push --force origin bannerlord-1.5.x>/dev/null"
  "2|git push --force origin bannerlord-1.5.x>/dev/null 2>&1"
  "2|git push -f origin bannerlord-1.4.5>nul"
  "2|git push --force origin bannerlord-1.5.x>&2"
  # Plan 011 final convergence: an apostrophe in a comment or heredoc line opens a quote that
  # never closes, gluing the later lines into its segment, so the push is anchored on the first
  # `push` with a `git` before it, not on the first `push` word.
  "2|# don't push to the trunk"$'\n'"git -C \"E:/R&D/TAOM\" push --force origin bannerlord-1.5.x"
  "2|git commit -F - <<'EOF'"$'\n'"Don't push yet"$'\n'"EOF"$'\n'"git -C \"E:/R&D/TAOM\" push --force origin bannerlord-1.5.x"
  # Deliberately fail-safe: a gate cannot tell quoted or heredoc text from a command it runs
  # (bash -c "..." and bash <<EOF both run it), so a message that quotes a trunk force push is
  # refused. Write such a message with git commit -F <file>.
  "2|git commit -F - <<'EOF'"$'\n'"git push --force origin bannerlord-1.5.x"$'\n'"EOF"
  "0|git push --force origin feature 2>&1 | tail -5"
  "0|git push --force origin feature && git log --oneline bannerlord-1.5.x"
  "0|git push -f origin feature; git push origin bannerlord-1.5.x"
  "0|git push origin bannerlord-1.5.x 2>&1 | tail -3"
  "0|git push --all origin"
  "0|git push --force-with-lease=bannerlord-1.5.x:abc origin feature"
  "0|echo push"
  # Plan 027: a pattern or DWIM refspec, git by path or in capitals, a bash backtick
  # substitution, a trunk named only in a trailing comment, and a push option's value.
  "2|git push --force origin 'refs/heads/*'"
  "2|git push origin '+refs/heads/*:refs/heads/*'"
  "2|git push --force origin 'refs/heads/bannerlord-*'"
  "2|git push --force origin HEAD:heads/bannerlord-1.5.x"
  "2|git push --prune --force origin 'refs/heads/*:refs/heads/*'"
  "0|git push --force origin 'refs/heads/feature-*'"
  "0|git push --force origin refs/tags/v1"
  "2|GIT push --force origin bannerlord-1.5.x"
  "2|\"/c/Program Files/Git/cmd/git.exe\" push --force origin bannerlord-1.5.x"
  "2|x=\`git push --force origin bannerlord-1.5.x\`"
  "0|git push --force origin feature # bannerlord-1.5.x later"
  "0|git push --force -o bannerlord-1.5.x origin feature"
)
# The table above holds no escape, so PowerShell repeats one case to keep its path covered; the
# tool-tagged table below covers what PowerShell reads differently (its escape, quotes, braces and
# comments, through _shellwords.py), and the PowerShell registration is checked in 7e and live.
pre_payload() {  # $1 tool, $2 command: a PreToolUse payload as the harness sends it
    "$HPY" -c 'import json,sys; print(json.dumps({"tool_name":sys.argv[1],"tool_input":{"command":sys.argv[2]},"hook_event_name":"PreToolUse"}))' "$1" "$2"
}
vp_run() {  # $1 tool, $2 command; returns the hook's rc
    local payload
    payload=$(pre_payload "$1" "$2")
    printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash .claude/hooks/validate-push.sh >/dev/null 2>&1
}
for tool in Bash PowerShell; do
    for entry in "${VP_CASES[@]}"; do
        [[ "$tool" == PowerShell && "$entry" != "${VP_CASES[0]}" ]] && continue
        want="${entry%%|*}"; cmd="${entry#*|}"; shown="${cmd//$'\n'/\\n}"
        vp_run "$tool" "$cmd"; got=$?
        [[ "$got" == "$want" ]] && ok "validate-push [$tool] rc=$got for: $shown" \
            || bad "validate-push [$tool] expected rc=$want, got $got for: $shown"
    done
done
# The quote-aware split uses each shell's own escape (plan 011 final convergence; since plan 027
# _shellwords.py reads the tool_name): PowerShell keeps a backslash literal, so "a\" closes its
# quote and the & in the -C path stays quoted; Bash escapes the quote, so the value runs on to the
# next ". A hook that used one escape for both tools passed every row above.
VP_TOOL_CASES=(
  'PowerShell|2|git -c "user.name=a\" -C "E:/R&D" push --force origin bannerlord-1.5.x'
  'Bash|2|git -c "user.name=a\" b" -C "E:/R&D" push --force origin bannerlord-1.5.x'
  # Plan 027: PowerShell braces, the call operator, capitals, escapes and comments.
  'PowerShell|2|if ($true) {git push --force origin bannerlord-1.5.x}'
  'PowerShell|2|1..1 | ForEach-Object {git push --force origin bannerlord-1.5.x}'
  "PowerShell|2|& 'C:\\Program Files\\Git\\cmd\\git.exe' push --force origin bannerlord-1.5.x"
  'PowerShell|2|GIT push --force origin bannerlord-1.5.x'
  'PowerShell|2|git push --force origin bannerlord-1.5`.x'
  'PowerShell|2|$(git push --force origin bannerlord-1.5.x)'
  "PowerShell|2|git push --force origin 'refs/heads/*'"
  "PowerShell|2|git push \`"$'\n'"  --force origin bannerlord-1.5.x"
  'PowerShell|0|git push --force origin feature # bannerlord-1.5.x later'
  'PowerShell|2|git push --force origin bannerlord-1.4.5 # note'
  "PowerShell|0|git commit -m @'"$'\n'"Don't force push the trunk"$'\n'"'@; git push origin feature"
  'PowerShell|0|git push --force -o ci.skip origin feature'
  # Plan 027 review: refused before plan 027 and still refused. A # inside a quoted value after a
  # heredoc apostrophe must not hide the push, and PowerShell shapes the reader alone would miss
  # (a comma argument list, a parenthesised command) are judged on the raw command too.
  "Bash|2|echo \$'it\\'s'; echo \"a #b\"; git push --force origin bannerlord-1.5.x; echo done"
  "Bash|2|cat <<EOF"$'\n'"it's"$'\n'"EOF"$'\n'"echo \"a #b\"; git push --force origin bannerlord-1.5.x; echo done"
  "Bash|2|git commit -F - <<'EOF'"$'\n'"Don't stop"$'\n'"EOF"$'\n'"git log --grep \"fix #1\"; git push --force origin bannerlord-1.5.x; git log -1"
  "Bash|2|cat <<EOF"$'\n'"it's"$'\n'"EOF"$'\n'"git commit -m \"x"$'\n'"#1\"; git push --force origin bannerlord-1.5.x; echo"
  "PowerShell|2|Start-Process git -ArgumentList 'push','--force','origin','bannerlord-1.5.x' -Wait"
  "PowerShell|2|Start-Process git -ArgumentList 'push', '--force', 'origin', 'bannerlord-1.5.x'"
  "PowerShell|2|[Diagnostics.Process]::Start('git', 'push --force origin bannerlord-1.5.x')"
  "PowerShell|2|& (\"git\") push --force origin bannerlord-1.5.x"
  "PowerShell|2|& (Get-Command git) push --force origin bannerlord-1.5.x"
  # Deep review of plan 027: each was refused at 96afb6fb and passed at 05dbc0d4. A # after a quote
  # may be quoted text, so the quote-blind split keeps what follows it; PowerShell's typographic
  # quotes are quotes.
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"git -c \"user.name=a #b\" push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"Don't stop"$'\n'"EOF"$'\n'"git push --force -o 'ci #1' origin bannerlord-1.5.x"
  "Bash|2|echo \$'it\\'s'"$'\n'"git push --force -o 'ci #1' origin bannerlord-1.5.x"
  "Bash|0|git push --force origin \"feature\""
  # Convergence of plan 027: refused at 96afb6fb, passed after the review fixes. The blind split cuts
  # inside the quoted value, so the piece holding the push starts at the # and its opening quote
  # sits in the piece before; a comment is now dropped only when no quote comes anywhere before it.
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"X=\"a;b #c\" git push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"env \"X=a;b #c\" git push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"X=\"l1"$'\n'"#2\" git push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"X=\"a|#c\" git push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"say \"hi"$'\n'"EOF"$'\n'"X=\"a&#c\" git push --force origin bannerlord-1.5.x"
  "Bash|2|cat <<EOF"$'\n'"Don't stop"$'\n'"EOF"$'\n'"X='a;b #c' git push --force origin bannerlord-1.5.x"
  "Bash|2|echo \$'it\\'s'"$'\n'"X='a;b #c' git push --force origin bannerlord-1.5.x"
  "Bash|2|git commit -m \"x\"; git push --force origin feature # bannerlord-1.5.x later"
)
for entry in "${VP_TOOL_CASES[@]}"; do
    tool="${entry%%|*}"; rest="${entry#*|}"; want="${rest%%|*}"; cmd="${rest#*|}"
    shown="${cmd//$'\n'/\\n}"
    vp_run "$tool" "$cmd"; got=$?
    [[ "$got" == "$want" ]] && ok "validate-push [$tool] rc=$got for: $shown" \
        || bad "validate-push [$tool] expected rc=$want, got $got for: $shown"
done
# PowerShell's typographic quotes (deep review of plan 027): read as ASCII text, the ` #` inside
# them was taken for a comment and the push was dropped. Each shape is sent twice: with the literal
# U+2018 and U+2019 characters, and with the JSON escapes \u2018 and \u2019 (convergence).
# shellcheck disable=SC1112  # the typographic quotes are the test data, as the comment above says
for cmd in 'if (‘a #'\'' -ne '\''x’) { git push --force origin bannerlord-1.5.x }' \
           'git push --force -o ‘ci #1’ origin bannerlord-1.5.x' \
           'if (\u2018a #'\'' -ne '\''x\u2019) { git push --force origin bannerlord-1.5.x }' \
           'git push --force -o \u2018ci #1\u2019 origin bannerlord-1.5.x'; do
    printf '{"tool_name":"PowerShell","tool_input":{"command":"%s"},"hook_event_name":"PreToolUse"}' "$cmd" \
        | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash .claude/hooks/validate-push.sh >/dev/null 2>&1
    got=$?
    [[ "$got" == 2 ]] && ok "validate-push [PowerShell] rc=2 for: $cmd" \
        || bad "validate-push [PowerShell] expected rc=2, got $got for: $cmd"
done
# A push with no refspec pushes the checked-out branch, so a push option's value (-o ci.skip) must
# never be taken for the remote: run on a trunk, `git push --force -o ci.skip origin` passed
# (plan 027). The hook asks git for the branch in its own directory, so these run in scratch repos.
# It also reads push.default there (#689): each repo sets it in its local config, which wins over
# this machine's global and system settings, so a global push.default=matching changes no row.
VP_TRUNK="$SANDBOX/vp-trunk"; VP_FEAT="$SANDBOX/vp-feature"; VP_MATCH="$SANDBOX/vp-matching"
for row in "$VP_TRUNK|bannerlord-1.5.x|simple" "$VP_FEAT|feature|simple" "$VP_MATCH|feature|matching"; do
    IFS='|' read -r d b pd <<< "$row"
    git init -q -b "$b" "$d" 2>/dev/null
    git -C "$d" -c user.name=t -c user.email=t@example.invalid commit -q --allow-empty -m init 2>/dev/null
    git -C "$d" config push.default "$pd"
done
vp_run_in() {  # $1 directory to run in, $2 tool, $3 command; returns the hook's rc
    local payload
    payload=$(pre_payload "$2" "$3")
    ( cd "$1" && printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$REPO/.claude/hooks/validate-push.sh" >/dev/null 2>&1 )
}
VP_BRANCH_CASES=(
  "$VP_TRUNK|2|git push --force -o ci.skip origin"
  "$VP_TRUNK|2|git push --force --push-option ci.skip origin"
  "$VP_TRUNK|2|git push --force origin"
  "$VP_TRUNK|0|git push -o ci.skip origin"
  "$VP_FEAT|0|git push --force -o ci.skip origin"
  # Plan 027 review: a trunk refspec in parentheses. The reader makes ( ) a statement break, so
  # its text alone holds a push with no refspec, which is the feature branch here.
  "$VP_FEAT|2|git push --force origin (\"bannerlord-1.5.x\")"
  "$VP_FEAT|2|git push --force origin \$(\"bannerlord-1.5.x\")"
  # Deep review of plan 027. Refused at 96afb6fb, passed at 05dbc0d4: a separator inside a quoted
  # path with the refspec in parentheses, and an empty option value that the quote flattening
  # dropped, so the skip took the remote and the refspec became the remote.
  "$VP_FEAT|2|git -C \"E:\\R&D\" push --force origin (\"bannerlord-1.5.x\")"
  "$VP_FEAT|2|git -C \"E:\\R;D\" push --force origin \$(\"bannerlord-1.5.x\")"
  "$VP_FEAT|2|git push --force -o \"\" origin HEAD:bannerlord-1.5.x"
  # Passed at 96afb6fb too: every way git hands the next word to an option as its value, and a
  # force flag anywhere in a short-option cluster.
  "$VP_TRUNK|2|git push -fo ci.skip origin"
  "$VP_TRUNK|2|git push --force -uo ci.skip origin"
  "$VP_TRUNK|0|git push -uo ci.skip origin"
  "$VP_FEAT|0|git push -fo ci.skip origin"
  "$VP_TRUNK|2|git push --force --push-opt ci.skip origin"
  "$VP_TRUNK|2|git push --force --recurse-submodules check origin"
  "$VP_TRUNK|2|git push --force --repo origin"
  "$VP_TRUNK|2|git push --force --receive-pack git-receive-pack origin"
  "$VP_TRUNK|2|git push --force --exec git-receive-pack origin"
  # #680 review: git reads a value option by the prefix rule too, so --e is --exec and takes a value.
  "$VP_TRUNK|2|git push --force --e git-receive-pack origin"
  "$VP_TRUNK|2|git push --force -o \"ci variable\" origin"
  "$VP_TRUNK|0|git push --force --push-option=ci.skip origin feature"
  "$VP_FEAT|2|git push -vfu origin bannerlord-1.5.x"
  # #689, each let through on a feature checkout. git 2.55 on a local bare repo reads an unambiguous
  # prefix of a long option as the option: --force-w is --force-with-lease and force-updates the
  # trunk it names, while --mir (--mirror) and a forced --al (--all) force-update both trunks. The
  # refspec : pushes every branch the remote also has (forced by a flag or by +:), and so does a
  # forced push with no refspec under push.default=matching, from -c or from git's own config
  # (vp-matching). --force-i alone is no forced push (git rejects a non-fast-forward), so counting a
  # --force-if-includes prefix as force is a deliberate over-block.
  "$VP_FEAT|2|git push --force-w origin bannerlord-1.5.x"
  "$VP_FEAT|2|git push --force-with origin bannerlord-1.5.x"
  "$VP_FEAT|2|git push --force-i origin bannerlord-1.5.x"
  "$VP_FEAT|2|git push --mir origin"
  "$VP_FEAT|2|git push --mi origin"
  "$VP_FEAT|2|git push -f --al origin"
  "$VP_FEAT|2|git push --force origin :"
  "$VP_FEAT|2|git push origin +:"
  "$VP_FEAT|2|git push -f origin :"
  "$VP_FEAT|2|git -c push.default=matching push --force origin"
  "$VP_MATCH|2|git push --force origin"
  # Still allowed: no force, a force to a feature branch, a long option that is no force prefix.
  "$VP_FEAT|0|git push origin :"
  "$VP_FEAT|0|git push --follow-tags origin bannerlord-1.5.x"
  "$VP_FEAT|0|git push --force-with-lease=feature:abc origin feature"
  "$VP_FEAT|0|git -c push.default=matching push origin"
  "$VP_MATCH|0|git push origin"
  "$VP_MATCH|0|git push --force origin feature"
)
for tool in Bash PowerShell; do
    for entry in "${VP_BRANCH_CASES[@]}"; do
        dir="${entry%%|*}"; rest="${entry#*|}"; want="${rest%%|*}"; cmd="${rest#*|}"
        vp_run_in "$dir" "$tool" "$cmd"; got=$?
        [[ "$got" == "$want" ]] && ok "validate-push [$tool] rc=$got on branch ${dir##*/} for: $cmd" \
            || bad "validate-push [$tool] expected rc=$want, got $got on branch ${dir##*/} for: $cmd"
    done
done
# Every segment is judged under both splits, and a push with no refspec asks git for the current
# branch: once per segment, 100 such lines took 7.9 s against the 5 s registration it then had,
# and a killed gate fails open. The branch is now resolved once per run and a repeated segment judged once.
VP_LINES=""
for i in $(seq 1 100); do VP_LINES+="git -C /x/r$i push origin"$'\n'; done
S=$(date +%s%N); vp_run Bash "$VP_LINES"; got=$?; MS=$(( ($(date +%s%N) - S) / 1000000 ))
[[ "$got" == 0 && $MS -lt 4000 ]] && ok "validate-push judges 100 no-refspec push lines in ${MS}ms" \
    || bad "validate-push took ${MS}ms (rc=$got) on 100 no-refspec push lines; the limit is 4000ms"
VP_REG=$("$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
def has(ev, hook, tool):
    return any(tool in g.get('matcher', '').split('|')
               and any(h['command'].endswith(hook) for h in g.get('hooks', []))
               for g in d.get('hooks', {}).get(ev, []))
# A command that exits non-zero raises PostToolUseFailure, not PostToolUse, so a failed build or
# test marks only while mark-verification-run.sh is registered on both events (plan 011 review).
need = [('PreToolUse', 'validate-push.sh'), ('PostToolUse', 'mark-verification-run.sh'),
        ('PostToolUseFailure', 'mark-verification-run.sh')]
gaps = [f'{hook} ({ev}, {tool})' for ev, hook in need for tool in ('Bash', 'PowerShell')
        if not has(ev, hook, tool)]
print('ok' if not gaps else 'missing: ' + '; '.join(gaps))
PY
)
[[ "$VP_REG" == ok ]] && ok "validate-push (PreToolUse) and mark-verification-run (PostToolUse, PostToolUseFailure) are registered for Bash and PowerShell" \
    || bad "settings.json registration $VP_REG"

# ---------------------------------------------------------------------------
head2 "7d. mark-verification-run marks the repo's own build and test commands, never a quoted mention"
# Its env-prefix strip read `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=` as an
# assignment (a word, then `=`, then a space) and dropped `dotnet`, so the repo's canonical test
# command never marked; and it split on ; & | and newlines inside quotes, so a quoted mention
# marked (maintainer decision D41). A case is "1" for marked, "0" for not.
MVR_DIR="$SANDBOX/mvr"
MVR_CASES=(
  "1|dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="
  "1|dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true -p:ModuleId="
  "1|TEMP=E:/t TMP=E:/t dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="
  "1|cd \"E:/repos/x\" && dotnet test TAOM.Tests"
  "1|dotnet test TAOM.Tests --filter \"FullyQualifiedName~A|FullyQualifiedName~B\""
  "1|pwsh ./build.ps1 -RunTests"
  "1|echo start; dotnet build Main/TAOM.csproj"
  "0|grep -rn \"dotnet test\" docs/"
  "0|grep -rn \"x; dotnet test\" docs/"
  "0|echo 'a | dotnet build'"
  "0|git commit -m \"first line"$'\n'"dotnet test TAOM.Tests\""
  "0|DOTNET_NOLOGO=1 echo dotnet test"
)
for tool in Bash PowerShell; do
    for entry in "${MVR_CASES[@]}"; do
        want="${entry%%|*}"; cmd="${entry#*|}"; shown="${cmd//$'\n'/\\n}"
        rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
        payload=$("$HPY" -c 'import json,sys; print(json.dumps({"tool_name":sys.argv[1],"tool_input":{"command":sys.argv[2]},"hook_event_name":"PostToolUse","tool_response":{"stdout":"ok"}}))' "$tool" "$cmd")
        printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
        got=0; [[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && got=1
        [[ "$got" == "$want" ]] && ok "mark-verification-run [$tool] marked=$got for: $shown" \
            || bad "mark-verification-run [$tool] expected marked=$want, got $got for: $shown"
    done
done
# Each shell's own escape (plan 011 review): PowerShell escapes with a backtick and keeps a
# backslash literal, so a path ending in \ closes its quote, and `" does not. Bash is the reverse.
# A command's non-final lines arrive with a CR, which must not hide a command on them.
MVR_NL=$'\n'
MVR_TOOL_CASES=(
  'PowerShell|0|Write-Output "x`"; dotnet test"'
  'PowerShell|1|Set-Location "E:\repos\TAOM\"; dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId='
  'PowerShell|1|Push-Location E:\repos\TAOM\; dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true -p:ModuleId='
  'Bash|0|echo "a\"; dotnet test"'
  "Bash|1|cd E:/x"$'\n'"./build.ps1"$'\n'"echo done"
  "PowerShell|1|cd E:/x"$'\n'"./build.ps1"$'\n'"echo done"
  # Plan 027: the PowerShell reader splits a script block and drops a comment.
  'PowerShell|1|if ($true) { dotnet test TAOM.Tests }'
  "PowerShell|0|Write-Output @'"$'\n'"dotnet test TAOM.Tests"$'\n'"'@"
  'PowerShell|1|git status; dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true -p:ModuleId= # built here'
  # The reader quotes a word holding \, so PowerShell's everyday .\build.ps1 arrives as '.\build.ps1'.
  'PowerShell|1|.\build.ps1 -RunTests'
  # Codex review of plan 027: a quoted path alone is a string PowerShell prints, not a run.
  "PowerShell|0|'.\\build.ps1'"
  "PowerShell|1|& '.\\build.ps1' -RunTests"
  # #985: the Bash wrappers are peeled; `env` and `timeout` are no PowerShell wrappers (timeout is the
  # Windows timeout.exe, which runs no command), so those do not mark there.
  'Bash|1|env DOTNET_NOLOGO=1 dotnet test TAOM.Tests'
  'Bash|1|timeout 600 dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId='
  'Bash|1|timeout -k 10 600 dotnet build Main/TAOM.csproj'
  'Bash|1|time dotnet test TAOM.Tests'
  'Bash|0|command -v dotnet'
  'Bash|0|echo "timeout 600 dotnet test"'
  'PowerShell|0|env DOTNET_NOLOGO=1 dotnet test TAOM.Tests'
  'PowerShell|0|timeout 600 dotnet test TAOM.Tests'
  # Heredoc text a shell does not run is data: a commit message or a script body never marks (#985
  # review); a body a shell runs does.
  "Bash|0|git commit -m \"\$(cat <<'EOF'${MVR_NL}fix: x${MVR_NL}${MVR_NL}dotnet test TAOM.Tests passes${MVR_NL}EOF${MVR_NL})\""
  "Bash|0|python - <<'EOF'${MVR_NL}dotnet test TAOM.Tests${MVR_NL}EOF"
  "Bash|0|cat > File.cs <<'EOF'${MVR_NL}dotnet build x${MVR_NL}EOF"
  "Bash|1|bash <<'EOF'${MVR_NL}dotnet test TAOM.Tests${MVR_NL}EOF"
  # Known limit, parity with 5c8003b72: text after the delimiter keeps the heredoc inline, so its body marks.
  "Bash|1|cat <<'EOF' > notes.txt${MVR_NL}dotnet test${MVR_NL}EOF"
  "Bash|1|python - <<'EOF' 2>&1${MVR_NL}dotnet test TAOM.Tests${MVR_NL}EOF"
  "Bash|0|bash tools/foo.sh <<'EOF'${MVR_NL}dotnet test TAOM.Tests${MVR_NL}EOF"
  "Bash|0|bash -n -c 'dotnet test TAOM.Tests'"
  "Bash|0|bash -lc \"cat > f.txt <<'EOF'${MVR_NL}dotnet test${MVR_NL}EOF\""
  "Bash|0|bash -c \"git commit -F - <<'EOF'${MVR_NL}fix: x${MVR_NL}${MVR_NL}dotnet test passes${MVR_NL}EOF\""
  "Bash|0|bash script.sh -c 'dotnet test TAOM.Tests'"
  "Bash|0|cat <<A <<B${MVR_NL}a${MVR_NL}A${MVR_NL}dotnet test${MVR_NL}B"
  "Bash|0|bash -c \"echo \\\"; dotnet test; \\\"\""
  "Bash|1|bash -c 'cd x && dotnet test TAOM.Tests'"
)
for entry in "${MVR_TOOL_CASES[@]}"; do
    tool="${entry%%|*}"; rest="${entry#*|}"; want="${rest%%|*}"; cmd="${rest#*|}"; shown="${cmd//$'\n'/\\n}"
    rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
    payload=$("$HPY" -c 'import json,sys; print(json.dumps({"tool_name":sys.argv[1],"tool_input":{"command":sys.argv[2]},"hook_event_name":"PostToolUse","tool_response":{"stdout":"ok"}}))' "$tool" "$cmd")
    printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
    got=0; [[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && got=1
    [[ "$got" == "$want" ]] && ok "mark-verification-run [$tool] marked=$got for: $shown" \
        || bad "mark-verification-run [$tool] expected marked=$want, got $got for: $shown"
done
# A 100 KB command still marks inside 5 s: a per-character bash split took 9.5 s.
rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
S=$(date +%s%N)
"$HPY" -c 'import json; print(json.dumps({"tool_name":"Bash","tool_input":{"command":"echo " + "x" * 100000 + "; dotnet test TAOM.Tests"},"hook_event_name":"PostToolUse"}))' \
    | timeout -k 1 5 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
MS=$(( ($(date +%s%N) - S) / 1000000 ))
[[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && ok "mark-verification-run marks a 100 KB command in ${MS}ms" \
    || bad "mark-verification-run did not mark a 100 KB command inside 5 s (${MS}ms)"
# A failed test run arrives as PostToolUseFailure, with an `error` and no `tool_response`; it must
# mark too, or the Stop hook nags after every red run (7c checks the registration).
rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
printf '%s' '{"tool_name":"PowerShell","tool_input":{"command":"dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="},"hook_event_name":"PostToolUseFailure","error":"Exit code 1"}' \
    | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
[[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && ok "mark-verification-run marks a PostToolUseFailure payload" \
    || bad "mark-verification-run did not mark a PostToolUseFailure payload"
# PostToolUseFailure carries "is_interrupt": true when the tool call was aborted, so there is no
# result to count (plan 027; Claude Code 2.1.241 sets it from an abort error). A command that only
# mentions the field still marks: inside a JSON string its quotes are escaped.
for pair in '0|true' '1|false'; do
    want="${pair%%|*}"; irq="${pair#*|}"
    rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
    printf '{"tool_name":"PowerShell","tool_input":{"command":"dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="},"hook_event_name":"PostToolUseFailure","error":"Interrupted","is_interrupt":%s}' "$irq" \
        | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
    got=0; [[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && got=1
    [[ "$got" == "$want" ]] && ok "mark-verification-run marked=$got for a PostToolUseFailure with is_interrupt $irq" \
        || bad "mark-verification-run expected marked=$want, got $got for a PostToolUseFailure with is_interrupt $irq"
done
rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
"$HPY" -c 'import json; print(json.dumps({"tool_name":"Bash","tool_input":{"command":"dotnet test TAOM.Tests; echo \"is_interrupt\":true"},"hook_event_name":"PostToolUse"}))' \
    | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$MVR_DIR" bash .claude/hooks/mark-verification-run.sh >/dev/null 2>&1
[[ -f "$MVR_DIR/.claude/logs/.verification-ran" ]] && ok "mark-verification-run still marks a command that mentions is_interrupt" \
    || bad "mark-verification-run did not mark a command whose text mentions is_interrupt"
rm -rf "$MVR_DIR"

# ---------------------------------------------------------------------------
head2 "7e. the git gates read a PowerShell command as they read its Bash twin"
# Maintainer decision 61 (plan 027): eight PreToolUse gates were registered for the Bash tool only,
# so a git command run through the PowerShell tool skipped them, and every gate read its command as
# Bash text (a labelled PowerShell here-string commit read as the subject `@` and was denied). One
# `Bash|PowerShell` group now registers all nine, and each gate reads its command through _pybin.sh
# taom_hook_command, which runs _shellwords.py: PowerShell comes back as the Bash text of the same
# command, and a git named by a path or in capitals comes back as `git` in both shells.
# validate-push.sh reads the same splits through _shellwords.py verdict instead (#680).
BT='`'; NL=$'\n'; V=${CSV_VER:-v0.0.0}
# The nine gates are named here, never read from the settings under test: a list derived from the
# Bash registrations lost a gate that moved to a PowerShell-only group, and its parity row with it
# (Codex review of plan 027). A tenth Bash gate fails until it is added here. `own` lists shell
# hooks that read their command themselves: check-graphify-usage.sh is not a git gate, splits both
# shells in tools/graphify_taom.py, and 7f checks it. check-bash-length.sh is not a git gate either:
# it measures the raw Bash command, Bash only by design (the length limit is the Bash tool's), and 7l3
# checks it.
# validate-push.sh is in `own`: it reads and judges the push in one run of _shellwords.py verdict (#680).
# block-dangerous-git.sh reads and judges in one run of _gitguard.py, which uses the same reader.
# Every other git gate reads through taom_hook_command (hook-authoring.md).
G7E_GATES=$("$HPY" - <<'PY' | tr -d '\r'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
pre = d.get('hooks', {}).get('PreToolUse', [])
names = ["block-broad-git-add.sh", "block-dangerous-git.sh", "block-no-verify.sh",
         "check-claude-files-tracked.sh", "check-commit-subject-version.sh",
         "check-doc-config-drift.sh", "check-moduledata-validation.sh"]
own = ["check-bash-length.sh", "check-graphify-usage.sh", "validate-push.sh"]
extra = sorted({h['command'].rsplit('/', 1)[-1] for g in pre
                if {'Bash', 'PowerShell'} & set(g.get('matcher', '').split('|'))
                for h in g.get('hooks', [])} - set(names) - set(own))
for n in extra:
    print(n, "unlisted", "unlisted", "-")
for n in names + ["validate-push.sh"]:
    tools = [t for g in pre if any(h['command'].endswith('/' + n) for h in g.get('hooks', []))
             for t in g.get('matcher', '').split('|')]
    print(n, tools.count('Bash'), tools.count('PowerShell'), "own" if n in own else "guard" if n == "block-dangerous-git.sh" else "posix")
PY
)
[[ -z "$G7E_GATES" ]] && bad "7e found no PreToolUse hook registered for Bash; the discovery is broken"
G7E_NAMES=""
while read -r name nb np reads; do
    [[ -z "$name" ]] && continue
    if [[ "$nb" == unlisted ]]; then
        bad "$name is a PreToolUse hook for a shell tool that 7e does not list; add it to the list above"
        continue
    fi
    G7E_NAMES+="$name "
    if [[ "$nb" == 1 && "$np" == 1 ]]; then
        ok "$name is registered once for Bash and once for PowerShell"
    else
        bad "$name is registered for Bash ${nb}x and for PowerShell ${np}x; a git gate needs one Bash|PowerShell registration"
    fi
    # hook-authoring.md: a gate reads its command through the shared reader, so both shells reach it.
    reader='taom_hook_command posix'
    [[ "$reads" == own ]] && reader='_shellwords.py" verdict'
    [[ "$reads" == guard ]] && reader='_gitguard.py" danger'
    if grep -qF "$reader" ".claude/hooks/$name"; then
        ok "$name reads its command through $reader"
    else
        bad "$name does not read its command through $reader (hook-authoring.md)"
    fi
done <<< "$G7E_GATES"

# The prefilter reads the raw payload whatever the tool: a PowerShell call without the gate's word
# starts no Python, and one holding it reaches the parse.
for name in $G7E_NAMES; do
    read -r s n <<< "$(pf_run "$name" "$(pf_payload PreToolUse 'Get-ChildItem docs | Select-Object -First 3' PowerShell)")"
    if [[ "$s" == 0 && "$n" == 0 ]]; then
        ok "$name [PowerShell] no interpreter on a non-trigger payload"
    else
        bad "$name [PowerShell] reached _pybin.sh ($s source, $n start) on Get-ChildItem docs"
    fi
    case "$name" in
        validate-push.sh)   trig='git push origin x' ;;
        block-no-verify.sh) trig='git commit --no-verify -m x' ;;
        block-dangerous-git.sh) trig='git reset --hard' ;;
        block-broad-git-add.sh) trig='git status' ;;
        *)                  trig="git commit -m @'\\nx\\n'@" ;;
    esac
    read -r s n <<< "$(pf_run "$name" "$(pf_payload PreToolUse "$trig" PowerShell)")"
    if [[ "$s" -ge 1 ]]; then
        ok "$name [PowerShell] reaches _pybin.sh on [$trig]"
    else
        bad "$name [PowerShell] never reached _pybin.sh on [$trig]"
    fi
done

g7e_verdict() {  # $1 hook, $2 tool, $3 project dir, $4 command: "rc=<n> <decision>"
    local payload out rc
    payload=$(pre_payload "$2" "$4")
    out=$(printf '%s' "$payload" | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$3" bash "$REPO/.claude/hooks/$1" 2>/dev/null)
    rc=$?
    echo "rc=$rc $(decision_of "$out")"
}
G7E_OKFILE=${CSV_MSGFILE:-}; G7E_BADFILE=${CSV_BADFILE:-}
if command -v cygpath >/dev/null 2>&1; then
    G7E_OKFILE=$(cygpath -w "$G7E_OKFILE"); G7E_BADFILE=$(cygpath -w "$G7E_BADFILE")
fi
# hook|tool|project (S sandbox, R repo)|expected "rc=<n> <decision>"|command
G7E_ROWS=(
  # block-no-verify.sh blocks with exit 2 and prints no decision
  "block-no-verify.sh|PowerShell|S|rc=2 allow|git commit --no-verify -m \"x\""
  "block-no-verify.sh|PowerShell|S|rc=2 allow|GIT commit --no-verify -m x"
  "block-no-verify.sh|PowerShell|S|rc=2 allow|& 'C:\\Program Files\\Git\\cmd\\git.exe' push --no-verify origin feature"
  "block-no-verify.sh|PowerShell|S|rc=2 allow|git commit --no-verif''y -m x"
  "block-no-verify.sh|PowerShell|S|rc=2 allow|git status; git commit ${BT}${NL}  --no-verify -m x"
  "block-no-verify.sh|PowerShell|S|rc=0 allow|npm publish --no-verify"
  "block-no-verify.sh|Bash|S|rc=2 allow|GIT commit --no-verify -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit --no-verify -m x"
  # Every spelling that skips commit-msg: git expands --no-veri, -n is the short form, and a
  # one-call hooksPath points git away from .githooks.
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit --no-veri -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -nm x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -m x -n"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -C /tmp commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|timeout 60 git commit -n -m x"
  "block-no-verify.sh|PowerShell|S|rc=2 allow|git commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -c core.hooksPath=/dev/null commit -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -c CORE.HOOKSPATH=/dev/null commit -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|(git commit --no-verify -m x)"
  "block-no-verify.sh|Bash|S|rc=2 allow|(git commit -n -m x)"
  "block-no-verify.sh|Bash|S|rc=2 allow|true;git commit --no-verify -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|cd /x&&git commit --no-verify -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|bash -c \"git commit --no-verify -m x\""
  "block-no-verify.sh|Bash|S|rc=2 allow|bash -c 'git commit -n -m x'"
  "block-no-verify.sh|Bash|S|rc=2 allow|exec git commit --no-verify -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit \"-n\" -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit '-n' -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -\"n\" -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -m x \"-n\""
  "block-no-verify.sh|Bash|S|rc=2 allow|git -P commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git --no-optional-locks commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git --namespace=x commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -C \"E:/a b\" commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -c \"user.name=a b\" commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -c \"core.hooksPath=/dev/null\" commit -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git -c 'core.hooksPath=/dev/null' commit -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git --config-env=core.hooksPath=V commit -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -m fix#12 --no-verify"
  "block-no-verify.sh|Bash|S|rc=2 allow|git commit -m fix#12 -n"
  "block-no-verify.sh|Bash|S|rc=2 allow|exec git commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|sudo -u bob git commit --no-verify -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|eval \"cd /x && git commit --no-verify -m x\""
  "block-no-verify.sh|Bash|S|rc=2 allow|pwsh -c \"git status; git commit --no-verify -m y\""
  "block-no-verify.sh|Bash|S|rc=2 allow|git --attr-source HEAD commit -n -m x"
  "block-no-verify.sh|Bash|S|rc=2 allow|( exec git commit -n -m x )"
  "block-no-verify.sh|Bash|S|rc=2 allow|bash -c \"exec git commit -n -m x\""
  "block-no-verify.sh|Bash|S|rc=2 allow|pwsh -ExecutionPolicy Bypass -Command \"git commit --no-verify -m x\""
  "block-no-verify.sh|Bash|S|rc=2 allow|cat <<'EOF' # note${NL}it's${NL}EOF${NL}git commit --no-verify -m x"
  # Look-alikes stay allowed: a dry run, another flag, a message, another command.
  "block-no-verify.sh|Bash|S|rc=0 allow|git push -n origin feature"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit --no-verbose -m x"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m \"add the -n flag\""
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m x"
  "block-no-verify.sh|Bash|S|rc=0 allow|git log -n 5 commit"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit-tree -n x"
  "block-no-verify.sh|Bash|S|rc=0 allow|git config --get core.hooksPath"
  "block-no-verify.sh|Bash|S|rc=0 allow|grep -n commit file"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m \"docs; git commit -n is refused\""
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m \"block --no-verify in the gate\""
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -F - <<EOF${NL}git commit -n is now refused${NL}EOF"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -mn"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -uno -m x"
  "block-no-verify.sh|Bash|S|rc=0 allow|git log --grep=--no-verify"
  "block-no-verify.sh|Bash|S|rc=0 allow|grep --no-verify a.txt; git status"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m x # --no-verify"
  "block-no-verify.sh|Bash|S|rc=0 allow|echo git commit --no-verify"
  "block-no-verify.sh|Bash|S|rc=0 allow|sudo git commit -m \"the -n flag\""
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -F - <<'EOF' | tail -n 3${NL}fix: it's done${NL}EOF"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -F - <<'EOF' && git log -n 1${NL}fix: it's done${NL}EOF"
  "block-no-verify.sh|Bash|S|rc=0 allow|git commit -m \"\$(echo \"it's\")\" && git log -n 1"
  # block-dangerous-git.sh judges a command that can destroy work
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|& git reset --hard HEAD~1"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|GIT clean -fd"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|& 'C:\\Program Files\\Git\\cmd\\git.exe' stash drop"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|if (\$true) { git stash clear }"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|1..1 | ForEach-Object {git checkout -- .}"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git fetch; git reset --hard origin/feature"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git fetch && git reset --hard origin/feature"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git fetch || git clean -f"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git reset ${BT}${NL}  --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git -C \"E:\\repos\\x\" reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 allow|git restore --staged a.txt"
  "block-dangerous-git.sh|PowerShell|G|rc=0 allow|Write-Output \"git reset --hard\""
  "block-dangerous-git.sh|PowerShell|G|rc=0 allow|git commit -m \"docs: say why git reset --hard is gated\""
  "block-dangerous-git.sh|Bash|G|rc=0 note|GIT reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|\"/c/Program Files/Git/cmd/git.exe\" clean -fd"
  # block-broad-git-add.sh judges a command that stages everything
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|git add -A"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|& git add --all"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|GIT add ."
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|git status; git add -u"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|git commit -am \"docs: x\""
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|if (\$true) {git add -A}"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|git add ${BT}${NL}  -A"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|& 'C:\\Program Files\\Git\\cmd\\git.exe' commit -a -m 'x'"
  "block-broad-git-add.sh|PowerShell|G|rc=0 allow|git add a.txt b.txt"
  "block-broad-git-add.sh|PowerShell|G|rc=0 allow|git commit -m \"fix: add -a flag\""
  "block-broad-git-add.sh|PowerShell|G|rc=0 allow|git commit -m @'${NL}fix: add -A handling${NL}'@"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|GIT add -A"
  # check-commit-subject-version.sh denies an unlabelled subject or an AI attribution line
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -m @'${NL}feat(hooks): $V - here-string subject${NL}${NL}Body line.${NL}'@"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit -m @'${NL}feat(hooks): here-string subject${NL}'@"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit -m @'${NL}feat(hooks): $V - x${NL}${NL}Co-Authored-By: Claude <noreply@anthropic.com>${NL}'@"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -m @\"${NL}feat(hooks): $V - expandable here-string${NL}\"@"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -m \"docs: $V - x\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -m 'docs: $V - Mike''s harbor ships'"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit -m \"docs: $V - x\" -m \"Body${BT}n${BT}nCo-Authored-By: Claude <noreply@anthropic.com>\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|GIT commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|& 'C:\\Program Files\\Git\\cmd\\git.exe' commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git add a.txt; git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git add a.txt && git commit -m \"docs: $V - x\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit ${BT}${NL}  -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|if (\$true) { git commit -m \"docs: no label\" }"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|@'${NL}docs: no label${NL}'@ | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|@'${NL}docs: $V - piped here-string${NL}'@ | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -F '$G7E_OKFILE'"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git commit -F '$G7E_BADFILE'"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit -m \"docs: $V - x\" # a trailing comment"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|Write-Output 'git commit -m \"docs: no label\"'"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit-tree HEAD^{tree} -m \"x\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|git commit --amend --no-edit"
  # Deep review of plan 027: PowerShell runs the command on the right of an assignment and after the
  # . operator; ${name} is one variable, not a script block; a word that opens with a quote ends at
  # its close; a string or variable alone is a value, so only a literal is read as piped text.
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|\$r = git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|. git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|git -C \${env:USERPROFILE}\\repo commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|'docs: no label' | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|Write-Output 'docs: no label' | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|Write-Output 'docs: $V - piped' | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|Get-Clipboard | git commit -F -"
  "check-commit-subject-version.sh|PowerShell|R|rc=0 allow|\$msg | git commit -F -"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|\$null = git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git -C \${env:USERPROFILE}\\repo reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git reset 'HEAD'--hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|GIT_TRACE=0 GIT reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|'git' reset --hard"
  "block-broad-git-add.sh|PowerShell|G|rc=0 deny|\$out = git add -A"
  # Convergence of plan 027: ParseInput reads each as an assignment that runs git.
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|\$r =git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|PowerShell|R|rc=0 deny|\$x, \$y = git commit -m \"docs: no label\""
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|\$null =git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|[int] \$x = git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|\$a.b=git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|\$a[0]=git reset --hard"
  # ECC re-review 2026-09-29: forms that destroy work or its recovery net, and one safe form
  "block-dangerous-git.sh|Bash|G|rc=0 note|git switch --discard-changes main"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git switch -f main"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git switch --force main"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|git -C \"E:\\repos\\x\" switch --discard-changes main"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git worktree remove --force ../taom-x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git worktree remove ../taom-x -f"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|GIT worktree remove --force ..\\taom-x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git reflog expire --expire=now --all"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git reflog delete HEAD@{1}"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git update-ref -d refs/heads/x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|printf 'delete refs/heads/x\\n' | git update-ref --stdin"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git update-ref refs/heads/x 0000000000000000000000000000000000000000"
  # git takes an unambiguous long-option prefix (#689 for push): --del is --delete, --forc --force
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch --del --forc x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git switch --disc main"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git worktree remove --forc ../taom-x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore --staged --work a.txt"
  # The original cases of the rewritten branch and restore arms, pinned (deep review 2026-09-29)
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch -D x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch --delete --force x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore --staged --worktree a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore -W a.txt"
  # -s takes its tree glued on: the S in -sSTABLE is part of the tree name, not --staged
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore -sSTABLE a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore --source=HEAD~1 a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git restore -sHEAD --staged a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git branch --list 'feat/*'"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch -d -f x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch -df x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch -fd x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git branch --delete -f x"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git restore -SW a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git restore -S a.txt"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git switch main"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git switch -c feat/new"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git worktree remove ../taom-x"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git worktree list"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git reflog show -5"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git update-ref refs/heads/x HEAD"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git branch -d x"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git branch -f x HEAD~1"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git commit -m \"docs: why switch -f and reflog expire are gated\""
  # #985: the command is found past wrapper words and shell grammar, and the split is quote-aware
  "block-dangerous-git.sh|Bash|G|rc=0 note|timeout 60 git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|timeout -k 5 60 git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|command git clean -fd"
  "block-dangerous-git.sh|Bash|G|rc=0 note|env git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|time git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|nice -n 5 git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|xargs git checkout --"
  "block-dangerous-git.sh|Bash|G|rc=0 note|{ git reset --hard; }"
  "block-dangerous-git.sh|Bash|G|rc=0 note|(git reset --hard)"
  "block-dangerous-git.sh|Bash|G|rc=0 note|! git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|if true; then git reset --hard; fi"
  "block-dangerous-git.sh|Bash|G|rc=0 note|for f in a; do git clean -fd; done"
  "block-dangerous-git.sh|Bash|G|rc=0 note|cd X && timeout -k 5 60 git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|X=1 timeout 60 GIT reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|git -c \"a;b\" reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|bash <<'EOF'${NL}git reset --hard${NL}EOF"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|timeout 60 git status"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|echo \"timeout 60 git reset --hard\""
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git commit -m \"time git reset --hard\""
  "block-dangerous-git.sh|Bash|G|rc=0 allow|grep -rn \"xargs git checkout\" docs/"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|command -v git"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|env -S 'git status'"
  # The confirm gates also run the quote-blind split, so nothing the old sed split caught goes unasked
  # (lesson #947); the guard then reads the call exactly, and text inside a message runs.
  "block-dangerous-git.sh|Bash|G|rc=0 allow|git commit -m \"a | git reset --hard\""
  "block-dangerous-git.sh|Bash|G|rc=0 note|bash -c \"cd x && git reset --hard\""
  "block-dangerous-git.sh|Bash|G|rc=0 note|sh -c 'git status; git clean -fd'"
  "block-dangerous-git.sh|Bash|G|rc=0 note|cat <<'EOF' > f.txt${NL}don't${NL}EOF${NL}git reset --hard"
  # Round 3: the blind cut is the old sed cut (no lone &), a closing paren is no part of the last word,
  # a short bundle holding c is -c, and a long-option prefix or a bundled value letter is still an option
  "block-dangerous-git.sh|Bash|G|rc=0 note|echo don't; git -C \"E:/R&D\" reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|(git checkout .)"
  "block-dangerous-git.sh|Bash|G|rc=0 note|bash -c -- 'git reset --hard'"
  "block-dangerous-git.sh|Bash|G|rc=0 note|timeout --k 5 60 git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|env -iC sub git reset --hard"
  "block-dangerous-git.sh|Bash|G|rc=0 note|env -S 'git reset --hard'"
  "block-dangerous-git.sh|Bash|G|rc=0 allow|env -S 'git status'"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|(git add -A)"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|(git add .)"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|bash -lc \"git add -A\""
  "check-commit-subject-version.sh|Bash|R|rc=0 deny|bash -lc \"git commit -m x\""
  "check-commit-subject-version.sh|Bash|R|rc=0 allow|xargs -0 -I{} git commit --amend -m {}"
  # cmd /c is no wrapper that the reader peels, but the guard reads what it runs. In the PowerShell tool `timeout` is
  # the Windows timeout.exe, which runs no command, so it is no wrapper there either; its blocks are.
  "block-dangerous-git.sh|Bash|G|rc=0 note|cmd /c git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|cmd /c git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|timeout 60 git reset --hard"
  "block-dangerous-git.sh|PowerShell|G|rc=0 note|Measure-Command { git reset --hard }"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|timeout 30 git add -A"
  "block-broad-git-add.sh|Bash|G|rc=0 deny|{ git add -A; }"
  "block-broad-git-add.sh|Bash|G|rc=0 allow|timeout 30 git add a.txt"
  "check-commit-subject-version.sh|Bash|R|rc=0 deny|timeout 60 git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|Bash|R|rc=0 deny|{ git commit -m \"docs: no label\"; }"
  "check-commit-subject-version.sh|Bash|R|rc=0 deny|env git commit -m \"docs: no label\""
  "check-commit-subject-version.sh|Bash|R|rc=0 allow|timeout 60 git commit -m \"docs: $V - x\""
  "check-commit-subject-version.sh|Bash|R|rc=0 allow|{ git commit -m \"docs: $V - x\"; }"
)
for entry in "${G7E_ROWS[@]}"; do
    hook="${entry%%|*}"; rest="${entry#*|}"
    tool="${rest%%|*}"; rest="${rest#*|}"
    dirkey="${rest%%|*}"; rest="${rest#*|}"
    want="${rest%%|*}"; cmd="${rest#*|}"
    dir=$SANDBOX; [[ "$dirkey" == R ]] && dir=$REPO
    # G: the shared checkout with a change. The danger guard gets no time, so its `note` (no undo point) says that it
    # recognized the call; tools/tests/test_gitguard.py holds what it saves.
    [[ "$dirkey" == G ]] && dir=$GUARD
    got=$(TAOM_GUARD_SECONDS=$([[ "$hook" == block-dangerous-git.sh ]] && echo 0) g7e_verdict "$hook" "$tool" "$dir" "$cmd")
    shown="${cmd//$'\n'/\\n}"
    if [[ "$got" == "$want" ]]; then
        ok "$hook [$tool] $got for: $shown"
    else
        bad "$hook [$tool] expected '$want', got '$got' for: $shown"
    fi
done

# A command too long for the reader: _shellwords.py bypass raises, and block-no-verify.sh judges the raw
# text, which proves the fallback is alive.
g7e_long() {  # $1 the command's head; the rest is 300,000 letters
    "$HPY" -c 'import json, sys; sys.stdout.write(json.dumps({"tool_name": "Bash", "tool_input": {"command": sys.argv[1] + "x" * 300000}}))' "$1" \
        | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$REPO/.claude/hooks/block-no-verify.sh" >/dev/null 2>&1
    echo "rc=$?"
}
[[ "$(g7e_long 'git commit --no-verify -m ')" == rc=2 ]] \
    && ok "block-no-verify judges a command too long to read on its raw text, and refuses the flag" \
    || bad "block-no-verify let a too-long command with the flag through"
[[ "$(g7e_long 'git commit -m ')" == rc=0 ]] \
    && ok "block-no-verify allows a too-long command with no flag" \
    || bad "block-no-verify refused a too-long command with no flag"
# On the raw text over-blocking is the safe direction, so anything that names --no-veri refuses. The -n test still reads
# past a quoted message, because -n is common: a later git call's -n stays allowed.
[[ "$(g7e_long 'git commit -m "add -n flag" ; git log -n 1 ; echo ')" == rc=0 ]] \
    && ok "raw text: the -n of a later git call after a stripped message is not read" \
    || bad "raw text: a stripped message left a double space that read past the separator"
[[ "$(g7e_long 'git commit -m x; git log -n 1 ; echo ')" == rc=0 ]] \
    && ok "raw text: the -n of a later git call after a glued separator is not read" \
    || bad "raw text: a word holding a separator did not end the call"
[[ "$(g7e_long 'git commit -m "the --no-verify ban" ; echo ')" == rc=2 ]] \
    && ok "raw text: a message that names --no-verify refuses, the safe direction" \
    || bad "raw text: a message that names --no-verify went through"
[[ "$(g7e_long 'bash -c "cd x && git commit --no-verify -m y" ; echo ')" == rc=2 ]] \
    && ok "raw text: the flag inside bash -c is refused" \
    || bad "raw text: the flag inside bash -c went through"
[[ "$(g7e_long 'eval "cd x; git commit --no-verify -m y" ; echo ')" == rc=2 ]] \
    && ok "raw text: the flag inside eval is refused" \
    || bad "raw text: the flag inside eval went through"
[[ "$(g7e_long 'bash -c "git -c core.hooksPath=/dev/null commit -m y" ; echo ')" == rc=2 ]] \
    && ok "raw text: core.hooksPath inside bash -c is refused" \
    || bad "raw text: core.hooksPath inside bash -c went through"
[[ "$(g7e_long '(git commit --no-verify) ; echo ')" == rc=2 ]] \
    && ok "raw text: the flag in a subshell is refused" \
    || bad "raw text: the flag in a subshell went through"
[[ "$(g7e_long 'true;git commit --no-verify ; echo ')" == rc=2 ]] \
    && ok "raw text: the flag after a glued separator is refused" \
    || bad "raw text: the flag after a glued separator went through"
[[ "$(g7e_long 'git commit "-n" -m ')" == rc=2 ]] \
    && ok "raw text: a quoted -n is refused" \
    || bad "raw text: a quoted -n went through"
[[ "$(g7e_long $'git commit -n;\necho ')" == rc=2 ]] \
    && ok "raw text: -n right before a separator is refused" \
    || bad "raw text: -n right before a separator went through"
[[ "$(g7e_long $'git commit -n&& echo ok\necho ')" == rc=2 ]] \
    && ok "raw text: -n right before && is refused" \
    || bad "raw text: -n right before && went through"
[[ "$(g7e_long 'git commit -n<input ; echo ')" == rc=2 ]] \
    && ok "raw text: -n right before an input redirection is refused" \
    || bad "raw text: -n right before an input redirection went through"
[[ "$(g7e_long 'git -C . commit -n -m ')" == rc=2 ]] \
    && ok "raw text: -n past a global option is refused" \
    || bad "raw text: -n past a global option went through"
[[ "$(g7e_long 'git commit "--no-verify" -m ')" == rc=2 ]] \
    && ok "raw text: a flag quoted as a whole word is refused" \
    || bad "raw text: a flag quoted as a whole word went through"
[[ "$(g7e_long $'git commit \\\n--no-verify -m ')" == rc=2 ]] \
    && ok "raw text: a flag on a continuation line is refused" \
    || bad "raw text: a flag on a continuation line went through"
[[ "$(g7e_long 'git -c "core.hooksPath=/dev/null" commit -m ')" == rc=2 ]] \
    && ok "raw text: a quoted core.hooksPath value is refused" \
    || bad "raw text: a quoted core.hooksPath value went through"

# The four gates that judge what is staged only need to know a commit is coming. Each reaches its
# `cd` to the project only past its two-stage commit test, so a bash -x trace shows the answer.
g7e_reaches() {  # $1 hook, $2 tool, $3 command: 1 when the gate got past its commit test
    local payload
    payload=$(pre_payload "$2" "$3")
    printf '%s' "$payload" | timeout -k 2 60 env PS4='+ ' CLAUDE_PROJECT_DIR="$SANDBOX" bash -x "$REPO/.claude/hooks/$1" >/dev/null 2>"$SANDBOX/g7e.trace"
    if grep -qE '^\+ cd ' "$SANDBOX/g7e.trace"; then echo 1; else echo 0; fi
}
G7E_REACH=(
  "PowerShell|1|GIT commit -m x"
  "PowerShell|1|& 'C:\\Program Files\\Git\\cmd\\git.exe' commit -m x"
  "PowerShell|1|git commit -m @'${NL}docs: x${NL}'@"
  "PowerShell|1|if (\$true) { git -C \"E:\\repos\\x\" commit --amend }"
  "PowerShell|0|git commit-tree HEAD -m x"
  "PowerShell|0|git log --grep commit"
  "Bash|1|GIT commit -m x"
)
for hook in check-claude-files-tracked.sh check-moduledata-validation.sh check-doc-config-drift.sh; do
    for entry in "${G7E_REACH[@]}"; do
        tool="${entry%%|*}"; rest="${entry#*|}"; want="${rest%%|*}"; cmd="${rest#*|}"
        got=$(g7e_reaches "$hook" "$tool" "$cmd")
        shown="${cmd//$'\n'/\\n}"
        if [[ "$got" == "$want" ]]; then
            ok "$hook [$tool] commit test $got for: $shown"
        else
            bad "$hook [$tool] commit test expected $want, got $got for: $shown"
        fi
    done
done
G7E_CFT="$SANDBOX/g7e-cft"
mkdir -p "$G7E_CFT/.claude/skills/demo"
git -C "$G7E_CFT" init -q 2>/dev/null
printf 'SKILL.md\n' > "$G7E_CFT/.git/info/exclude"
printf '# demo\n' > "$G7E_CFT/.claude/skills/demo/SKILL.md"
got=$(g7e_verdict check-claude-files-tracked.sh PowerShell "$G7E_CFT" "git commit -m @'${NL}docs: x${NL}'@")
if [[ "$got" == "rc=0 deny" ]]; then
    ok "check-claude-files-tracked denies a PowerShell here-string commit over a gitignored skill"
else
    bad "check-claude-files-tracked answered '$got' to a PowerShell commit over a gitignored skill; expected 'rc=0 deny'"
fi

# The reader's failure fallback (_pybin.sh taom_hook_command): a gate that cannot run _shellwords.py
# reads the raw command as Bash text and says so on stderr (deep review of plan 027).
NOREADER="$SANDBOX/noreader"
mkdir -p "$NOREADER"
cp .claude/hooks/*.sh "$NOREADER/"
for row in "gh repo delete x/y|deny" "git reset --hard|allow"; do
    out=$(pre_payload Bash "${row%%|*}" \
        | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$NOREADER/block-dangerous-git.sh" 2>/dev/null)
    [[ "$(decision_of "$out")" == "${row##*|}" ]] \
        && ok "block-dangerous-git without its guard answers ${row##*|} to: ${row%%|*}" \
        || bad "block-dangerous-git without its guard answered '$(decision_of "$out")' to: ${row%%|*} (expected ${row##*|})"
done
# #985: the `commands` mode failing leaves the sed split, which still reads a bare git after `&&`.
out=$(pre_payload Bash "cd . && git add -A" \
    | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$GUARD" bash "$NOREADER/block-broad-git-add.sh" 2>"$SANDBOX/noreader.err")
if [[ "$(decision_of "$out")" == allow ]] && grep -q '_shellwords.py' "$SANDBOX/noreader.err"; then
    ok "block-broad-git-add without _shellwords.py lets an add run, and says that the reader failed"
else
    bad "block-broad-git-add without _shellwords.py answered '$(decision_of "$out")' (expected allow plus the stderr note)"
fi
# V2 (#985 round 5): a guard that hangs is cut off inside the gate, and the plain spelling is still refused. A stand-in
# Python answers the probe and sleeps in the guard and in `commands`.
SLOWPY="$SANDBOX/slowpy.sh"
printf '#!/usr/bin/env bash\ncase "$*" in\n  *taompy*) printf taompy ;;\n  *"commands"* | *_gitguard*) sleep 30 ;;\n  *) exec "%s" "$@" ;;\nesac\n' "$HPY" > "$SLOWPY"
chmod +x "$SLOWPY"
for row in "cd x && gh repo delete x/y|deny" "cd x && git reset --hard|allow"; do
    S=$(date +%s%N)
    out=$(pre_payload Bash "${row%%|*}" \
        | timeout -k 2 40 env TAOM_PYBIN="$SLOWPY" TAOM_READER_TIMEOUT=2 CLAUDE_PROJECT_DIR="$SANDBOX" bash "$REPO/.claude/hooks/block-dangerous-git.sh" 2>/dev/null)
    MS=$(( ($(date +%s%N) - S) / 1000000 ))
    [[ "$(decision_of "$out")" == "${row##*|}" && $MS -lt 15000 ]] \
        && ok "block-dangerous-git with a hanging guard answers ${row##*|} in ${MS}ms to: ${row%%|*}" \
        || bad "block-dangerous-git with a hanging guard answered '$(decision_of "$out")' in ${MS}ms to: ${row%%|*} (expected ${row##*|})"
done
rm -rf "$MVR_DIR"; mkdir -p "$MVR_DIR"
pre_payload Bash "dotnet test TAOM.Tests" | sed 's/"PreToolUse"/"PostToolUse"/' \
    | timeout -k 2 40 env TAOM_PYBIN="$SLOWPY" TAOM_READER_TIMEOUT=1 CLAUDE_PROJECT_DIR="$MVR_DIR" bash "$REPO/.claude/hooks/mark-verification-run.sh" >/dev/null 2>&1
if [[ ! -f "$MVR_DIR/.claude/logs/.verification-ran" ]]; then
    ok "mark-verification-run marks nothing when the segment reader hangs"
else
    bad "mark-verification-run marked a command although the segment reader hung"
fi
# validate-push.sh kept no bash judge to fall back on (#680, maintainer decision): with no verdict it
# refuses a force marker in the raw payload, and allows anything else with a note. Until #680 this
# row expected rc 2, from the bash judge that has since been deleted.
for row in "git push --force origin|rc=0 deny|" "git push origin feature|rc=0 allow|NOT checked"; do
    IFS='|' read -r cmd want note <<< "$row"
    out=$( cd "$VP_TRUNK" && pre_payload Bash "$cmd" \
        | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$NOREADER/validate-push.sh" 2>"$SANDBOX/noreader.err" )
    got="rc=$? $(decision_of "$out")"
    if [[ "$got" == "$want" ]] && { [[ -z "$note" ]] || grep -q "$note" "$SANDBOX/noreader.err"; }; then
        ok "validate-push without _shellwords.py answers '$got' for: $cmd"
    else
        bad "validate-push without _shellwords.py answered '$got' for: $cmd (expected '$want'${note:+ and the stderr note})"
    fi
done
# #680 review: the coarse scan read the whole payload, and the session_id and transcript_path the
# harness sends before tool_input hold a UUID that usually matches the force marker (-4f6a here), so
# a plain push was held in this state. It reads from the "tool_input" key on; a force push is still refused.
harness_payload() {  # $1 command: a PreToolUse payload shaped as Claude Code sends it
    "$HPY" -c 'import json, sys
sid = "5f0c9a2e-7b1d-4f6a-9c3e-2d8b1a0f4e6c"
print(json.dumps({"session_id": sid, "transcript_path": "C:\\Users\\t\\.claude\\projects\\e--repos-TAOM\\" + sid + ".jsonl",
                  "cwd": "E:\\repos\\TAOM", "permission_mode": "bypassPermissions", "hook_event_name": "PreToolUse",
                  "tool_name": "Bash", "tool_input": {"command": sys.argv[1], "description": "Push the branch"},
                  "tool_use_id": "toolu_01AbCdEfGhIjKlMnOpQrStUv"}))' "$1"
}
for row in "git push origin feature|rc=0 allow|NOT checked" "git push --force origin|rc=0 deny|"; do
    IFS='|' read -r cmd want note <<< "$row"
    payload=$(harness_payload "$cmd")
    [[ ${payload%%'"tool_input"'*} =~ -[^[:space:]-]*f ]] \
        || bad "the harness-shaped payload holds no force marker before tool_input, so the row below proves nothing"
    out=$( cd "$VP_TRUNK" && printf '%s' "$payload" \
        | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$NOREADER/validate-push.sh" 2>"$SANDBOX/noreader.err" )
    got="rc=$? $(decision_of "$out")"
    if [[ "$got" == "$want" ]] && { [[ -z "$note" ]] || grep -q "$note" "$SANDBOX/noreader.err"; }; then
        ok "validate-push without _shellwords.py answers '$got' for a harness-shaped payload of: $cmd"
    else
        bad "validate-push without _shellwords.py answered '$got' for a harness-shaped payload of: $cmd (expected '$want'${note:+ and the stderr note})"
    fi
done
# #680 review of the no-verdict path. It reads from a "tool_input": key found in the first 2 KB:
# cutting at the first "tool_input" anywhere was quadratic in the key's offset (a key after 256 KB
# took 17.7 s), and with the key escaped a command ending in "tool_input cut the scan past itself. A
# mirror spelled by a prefix (--mir, --m) is a force marker. A payload the reader cannot parse gets
# this answer too, never a silent allow. With no Python at all (a _pybin.sh that finds none) the
# same answer stands; mutant H10, which exits 0 there, passed every row above. A right answer that
# misses the 4 s bar runs once more, since load alone can cross it; rc 124 at 10 s always fails.
vp_raw() {  # $1 hooks dir, $2 payload file, $3 expected "rc=<n> <decision>", $4 stderr note or "", $5 label
    local out rc got ms s
    for _ in 1 2; do
        s=$(date +%s%N)
        out=$( cd "$VP_TRUNK" && timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$1/validate-push.sh" < "$2" 2>"$SANDBOX/vpraw.err" )
        rc=$?
        ms=$(( ($(date +%s%N) - s) / 1000000 ))
        got="rc=$rc $(decision_of "$out")"
        (( rc != 124 && ms >= 4000 )) && [[ "$got" == "$3" ]] && continue
        break
    done
    if (( rc == 124 )); then
        bad "validate-push [$5] was still running at the 10 s bound (a harness kill fails open)"
    elif [[ "$got" != "$3" ]] || { [[ -n "$4" ]] && ! grep -q "$4" "$SANDBOX/vpraw.err"; }; then
        bad "validate-push [$5] answered '$got' (expected '$3'${4:+ and the stderr note: $4})"
    elif (( ms >= 4000 )); then
        bad "validate-push [$5] answered '$got' only after ${ms}ms, twice over the 4 s bar"
    else
        ok "validate-push [$5] answers '$got' in ${ms}ms"
    fi
}
VPR="$SANDBOX/vpraw"; NOPY="$SANDBOX/nopy"
mkdir -p "$VPR" "$NOPY"
cp .claude/hooks/*.sh .claude/hooks/*.py "$NOPY/"
printf '\nPYBIN=""\n' >> "$NOPY/_pybin.sh"
printf '%s' '{"tool_name":"Bash","tool'"$PF_U"'005finput":{"command":"git push --force origin bannerlord-1.5.x \"tool_input"},"hook_event_name":"PreToolUse"}' > "$VPR/esckey.json"
"$HPY" -c 'import json, sys
sys.stdout.write(json.dumps({"session_id": "s1", "transcript_path": "a" * 262144, "hook_event_name": "PreToolUse",
                             "tool_name": "Bash", "tool_input": {"command": "git push origin feature"}}))' > "$VPR/latekey.json"
pre_payload Bash "git push --mir origin" > "$VPR/mir.json"
pre_payload Bash "git push --m origin" > "$VPR/m.json"
pre_payload Bash "git push --force origin bannerlord-1.5.x" > "$VPR/force.json"
pre_payload Bash "git push origin feature" > "$VPR/plain.json"
printf '%s' '{"tool_name":"Bash","tool_input":{"command":"git push --force origin bannerlord-1.5.x"}' > "$VPR/cut-force.json"
printf '%s' '{"tool_name":"Bash","tool_input":{"command":"git push origin feature"}' > "$VPR/cut-plain.json"
vp_raw "$NOREADER" "$VPR/esckey.json" "rc=0 deny" "" "no reader, tool_input key escaped, a command ending in \"tool_input"
vp_raw "$NOREADER" "$VPR/latekey.json" "rc=0 allow" "NOT checked" "no reader, tool_input key after 256 KB"
vp_raw "$NOREADER" "$VPR/mir.json" "rc=0 deny" "" "no reader, git push --mir origin"
vp_raw "$NOREADER" "$VPR/m.json" "rc=0 deny" "" "no reader, git push --m origin"
vp_raw "$REPO/.claude/hooks" "$VPR/cut-force.json" "rc=0 deny" "" "a payload that does not parse, holding a force push"
vp_raw "$REPO/.claude/hooks" "$VPR/cut-plain.json" "rc=0 allow" "NOT checked" "a payload that does not parse, holding a plain push"
vp_raw "$NOPY" "$VPR/force.json" "rc=0 deny" "" "no Python, a force push"
vp_raw "$NOPY" "$VPR/plain.json" "rc=0 allow" "NOT checked" "no Python, a plain push"
rm -rf "$NOREADER" "$NOPY" "$VPR" "$SANDBOX/vpraw.err"

# Large payloads under both tools stay inside 80% of each gate's registration (the plan 011 review
# saw a 5 s registration crossed under load, and a killed gate fails open).
# push-big puts `push` inside the long quoted segment, which the timing rows above never did
# (convergence of plan 027: validate-push re-split such a segment with a quadratic shlex).
for kind in ps-big ps-lines bash-big push-big; do
    "$HPY" - "$kind" > "$SANDBOX/g7e-$kind.json" <<'PY'
import json, sys
big = "x" * 100000
kind = sys.argv[1]
if kind == "ps-big":
    tool, cmd = "PowerShell", "Write-Output '" + big + "'; git status --no-verify; git push origin feature; git commit -m @'\ndocs: no label\n'@"
elif kind == "ps-lines":
    tool, cmd = "PowerShell", "\n".join('git -C E:\\x\\r%d commit -m "docs: no label"' % i for i in range(100))
elif kind == "push-big":
    tool, cmd = "Bash", "git commit -m \"" + "push the thing " * 7000 + "\" && git push --force origin feature"
else:
    tool, cmd = "Bash", "echo '" + big + "'; git status --no-verify; git push origin feature; git commit -m \"docs: no label\""
sys.stdout.write(json.dumps({"tool_name": tool, "tool_input": {"command": cmd}, "hook_event_name": "PreToolUse"}))
PY
done
for name in $G7E_NAMES; do
    REG=$("$HPY" - "$name" <<'PYEOF'
import json, sys
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(next((h.get('timeout', 600) for g in d['hooks'].get('PreToolUse', []) for h in g['hooks']
            if h['command'].endswith(sys.argv[1])), 0))
PYEOF
)
    REG=${REG%$'\r'}
    for kind in ps-big ps-lines bash-big push-big; do
        S=$(date +%s%N)
        timeout -k 2 65 env CLAUDE_PROJECT_DIR="$REPO" bash ".claude/hooks/$name" < "$SANDBOX/g7e-$kind.json" >/dev/null 2>&1
        MS=$(( ($(date +%s%N) - S) / 1000000 ))
        if (( MS * 10 >= REG * 1000 * 8 )); then
            bad "$name took ${MS}ms on the $kind payload against its ${REG}s registration: the harness kills it (silently) under load"
        else
            ok "$name ${MS}ms of ${REG}s on the $kind payload"
        fi
    done
done

# ---------------------------------------------------------------------------
head2 "7f. check-graphify-usage denies raw graphify writes and allows queries, from either shell tool"
# Every graphify write goes through tools/graphify_taom.py (#677). The judge's full case table is
# tools/tests/test_graphify_taom.py; these rows prove the hook wiring end to end: prefilter, the
# judge's path relative to the hook, the nested decision, and both shell tools.
GU_CASES=(
  "Bash|deny|graphify update E:/graphify/TAOM"
  "Bash|deny|cd /x"$'\n'"graphify extract E:/repos/TAOM --code-only"
  "Bash|deny|graphify claude install"
  "Bash|deny|bash -c \"graphify update x\""
  "Bash|allow|graphify affected \"IModLogger\" --depth 2 --graph g.json"
  "Bash|allow|python tools/graphify_taom.py refresh --if-stale"
  "Bash|allow|git commit -m \"docs: graphify update drops external nodes\""
  "PowerShell|deny|& \"C:\\Users\\mikew\\.local\\bin\\graphify.exe\" update x"
  "PowerShell|deny|graphify extract E:\\repos\\TAOM --code-only 2>&1 | Select-Object -Last 5"
  "PowerShell|allow|graphify god-nodes --top 15 --graph E:\\graphify\\TAOM\\graphify-out\\graph.json"
)
for entry in "${GU_CASES[@]}"; do
    tool="${entry%%|*}"; rest="${entry#*|}"; want="${rest%%|*}"; cmd="${rest#*|}"; shown="${cmd//$'\n'/\\n}"
    payload=$("$HPY" -c 'import json,sys; print(json.dumps({"tool_name":sys.argv[1],"tool_input":{"command":sys.argv[2]},"hook_event_name":"PreToolUse"}))' "$tool" "$cmd")
    OUT=$(printf '%s' "$payload" | timeout -k 2 10 env CLAUDE_PROJECT_DIR="$SANDBOX" bash .claude/hooks/check-graphify-usage.sh 2>/dev/null)
    got=$(decision_of "$OUT")
    [[ "$got" == "$want" ]] && ok "check-graphify-usage [$tool] $got for: $shown" \
        || bad "check-graphify-usage [$tool] expected $want, got $got for: $shown"
done
GU_REG=$("$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
tools = [t for g in d.get('hooks', {}).get('PreToolUse', [])
         if any(h['command'].endswith('check-graphify-usage.sh') for h in g.get('hooks', []))
         for t in g.get('matcher', '').split('|')]
nb, np = tools.count('Bash'), tools.count('PowerShell')
print('ok' if (nb, np) == (1, 1) else f'Bash {nb}x, PowerShell {np}x')
PY
)
# Once per tool, as 7e requires of the git gates: a leftover PowerShell-only group beside the
# Bash|PowerShell one would run the gate twice on every PowerShell call.
[[ "$GU_REG" == ok ]] && ok "check-graphify-usage is registered once for Bash and once for PowerShell" \
    || bad "check-graphify-usage settings.json registration: $GU_REG, expected once each"

# ---------------------------------------------------------------------------
head2 "7g. config-protection blocks ADR and config edits whatever the path spelling"
# The ADR guard matched `*"/docs/adrs/"*`, but the Edit and Write tools pass a Windows path
# (E:\repos\TAOM\docs\adrs\x.md), so it never fired on the dev machine: ADR-012 and two ADR edits
# went through unchallenged on 2026-09-26 (#677). A case is "2" for blocked, "0" for allowed. The
# session id is unique so a leftover override flag from a real session cannot mask a case.
CP_CASES=(
  '2|E:\repos\TAOM\docs\adrs\012-graphify-code-graph-in-the-workflow.md'
  '2|E:/repos/TAOM/docs/adrs/010-knowledge-base-architecture.md'
  '2|E:/repos/TAOM/docs/./adrs/010-knowledge-base-architecture.md'
  '2|E:/repos/TAOM/docs/x/../adrs/010-knowledge-base-architecture.md'
  '0|/e/repos/TAOM/docs/adrs/README.md'
  '2|docs/adrs/011-knowledge-delivery-tiers.md'
  '2|docs\adrs\011-knowledge-delivery-tiers.md'
  '2|E:\repos\TAOM\Docs\ADRs\012-Graphify-Code-Graph-In-The-Workflow.MD'
  '2|E:\repos\TAOM\.claude\settings.json'
  '2|E:\repos\TAOM\.claude\Settings.Local.json'
  '2|E:\repos\TAOM\Directory.Build.props'
  '0|E:\repos\TAOM\docs\features\graphify-code-graph.md'
  '0|E:\repos\TAOM\docs\adrs-notes\draft.md'
  '0|E:\repos\TAOM\docs\adrs\diagram.png'
  '0|E:\repos\TAOM\docs\reviews\adrs\summary.md'
)
cp_run() {   # $1 path, $2 the payload's session_id or "", then env assignments; returns the hook's rc
    local path="$1" sid="$2" payload
    shift 2
    payload=$("$HPY" -c '
import json, sys
d = {"tool_name": "Edit", "tool_input": {"file_path": sys.argv[1]}, "hook_event_name": "PreToolUse"}
if sys.argv[2]:
    d["session_id"] = sys.argv[2]
print(json.dumps(d))' "$path" "$sid")
    printf '%s' "$payload" | timeout -k 2 10 env -u CLAUDE_CODE_SESSION_ID -u CLAUDE_SESSION_ID \
        CLAUDE_PROJECT_DIR="$SANDBOX" "$@" bash .claude/hooks/config-protection.sh >/dev/null 2>&1
}
for entry in "${CP_CASES[@]}"; do
    want="${entry%%|*}"; path="${entry#*|}"
    cp_run "$path" "taom-hooktest-$$"
    got=$?
    [[ "$got" == "$want" ]] && ok "config-protection rc=$got for: $path" \
        || bad "config-protection expected rc=$want, got $got for: $path"
done
# A new ADR is written from the template (CLAUDE.md): an absolute path to an ADR that does not exist
# yet is allowed, and the same path blocks once the file exists. A relative path counts as existing.
CP_NEWADR="$SANDBOX/cp-adrs/docs/adrs/099-new.md"
mkdir -p "$(dirname "$CP_NEWADR")"
rm -f "$CP_NEWADR"
cp_run "$CP_NEWADR" "taom-hooktest-$$"; got=$?
[[ $got -eq 0 ]] && ok "config-protection: an absolute path to a missing ADR is allowed" \
    || bad "config-protection blocked a new ADR in a sandbox path (rc=$got)"
: > "$CP_NEWADR"
cp_run "$CP_NEWADR" "taom-hooktest-$$"; got=$?
[[ $got -eq 2 ]] && ok "config-protection: the same ADR blocks once it exists" \
    || bad "config-protection let an existing sandbox ADR through (rc=$got)"
rm -rf "$SANDBOX/cp-adrs"
# The override is per session (2026-10-16). Its name carries the payload's session_id (every hook's
# input), else CLAUDE_CODE_SESSION_ID, else CLAUDE_SESSION_ID. Until then it read only CLAUDE_SESSION_ID,
# which the harness does not set, so the name was always ...-none and one file unlocked every session.
CP_SID="taom-hooktest-ovr-$$"
CP_SETTINGS='E:\repos\TAOM\.claude\settings.json'
: > "/tmp/claude-config-override-$CP_SID"
cp_run "$CP_SETTINGS" "$CP_SID"; got=$?
[[ $got -eq 0 ]] && ok "config-protection: this session's override (payload session_id) allows a settings.json edit" \
    || bad "config-protection ignored the payload session_id's override (rc=$got)"
cp_run "$CP_SETTINGS" "taom-hooktest-other-$$"; got=$?
[[ $got -eq 2 ]] && ok "config-protection: another session's override does not unlock this session" \
    || bad "config-protection let one session's override unlock another (rc=$got)"
cp_run "$CP_SETTINGS" "" CLAUDE_CODE_SESSION_ID="$CP_SID"; got=$?
[[ $got -eq 0 ]] && ok "config-protection: CLAUDE_CODE_SESSION_ID names the override when the payload has no id" \
    || bad "config-protection ignored CLAUDE_CODE_SESSION_ID (rc=$got)"
cp_run "$CP_SETTINGS" "x/../../tmp/claude-config-override-$CP_SID"; got=$?
[[ $got -eq 2 ]] && ok "config-protection: a session id cannot walk to another override file" \
    || bad "config-protection followed path characters in a session id to another file (rc=$got)"
rm -f "/tmp/claude-config-override-$CP_SID"

# ---------------------------------------------------------------------------
head2 "7p. block-trunk-edit denies an Edit or Write in a checkout on trunk, and only there"
# The hook reads the repository from the file's own folder, so a worktree on a branch passes while the
# main checkout it hangs from is on trunk. A case is "deny" or "allow".
TB_MAIN="$SANDBOX/tb-main"
TB_WT="$SANDBOX/tb-wt"
rm -rf "$TB_MAIN" "$TB_WT"
mkdir -p "$TB_MAIN"
(
    cd "$TB_MAIN" || exit 1
    git init -q -b bannerlord-1.5.x . \
        && printf 'ignored.txt\n' > .gitignore \
        && : > tracked.txt \
        && git add .gitignore tracked.txt \
        && git -c user.name=t -c user.email=t@t.invalid -c core.hooksPath=/dev/null commit -q -m init \
        && git worktree add -q -b feat/x "$TB_WT"
) >/dev/null 2>&1
tb_run() {   # $1 file path, $2 the payload's session_id or "", then env assignments; prints deny or allow
    local path="$1" sid="$2" payload out
    shift 2
    payload=$("$HPY" -c '
import json, sys
d = {"tool_name": "Write", "tool_input": {"file_path": sys.argv[1]}, "hook_event_name": "PreToolUse"}
if sys.argv[2]:
    d["session_id"] = sys.argv[2]
print(json.dumps(d))' "$path" "$sid")
    out=$(printf '%s' "$payload" | timeout -k 2 10 env -u CLAUDE_CODE_SESSION_ID -u CLAUDE_SESSION_ID \
        CLAUDE_PROJECT_DIR="$TB_MAIN" "$@" bash "$REPO/.claude/hooks/block-trunk-edit.sh" 2>/dev/null)
    [[ "$out" == *'"permissionDecision":"deny"'* && "$out" == *'"hookSpecificOutput"'* ]] && echo deny || echo allow
}
TB_SID="taom-hooktest-tb-$$"
TB_CASES=(
  "deny|$TB_MAIN/tracked.txt"
  "deny|$TB_MAIN/new-folder/new-file.cs"
  "allow|$TB_MAIN/ignored.txt"
  "allow|$TB_WT/tracked.txt"
  "allow|$SANDBOX/outside-any-repo.txt"
  "allow|tracked.txt"
)
if command -v cygpath >/dev/null 2>&1; then
    TB_CASES+=("deny|$(cygpath -w "$TB_MAIN")\\tracked.txt")
fi
for entry in "${TB_CASES[@]}"; do
    want="${entry%%|*}"; path="${entry#*|}"
    got=$(tb_run "$path" "$TB_SID")
    [[ "$got" == "$want" ]] && ok "block-trunk-edit $got for: $path" \
        || bad "block-trunk-edit expected $want, got $got for: $path"
done
# Another branch in the main checkout passes; trunk in a worktree denies (the branch is per work tree).
TB_OTHER="$SANDBOX/tb-other"
rm -rf "$TB_OTHER"
git -C "$TB_MAIN" worktree add -q --detach "$TB_OTHER" >/dev/null 2>&1
got=$(tb_run "$TB_OTHER/tracked.txt" "$TB_SID")
[[ "$got" == allow ]] && ok "block-trunk-edit: a detached HEAD allows" \
    || bad "block-trunk-edit denied a detached HEAD (got $got)"
# The override is per session, named like config-protection's.
: > "/tmp/claude-trunk-override-$TB_SID"
got=$(tb_run "$TB_MAIN/tracked.txt" "$TB_SID")
[[ "$got" == allow ]] && ok "block-trunk-edit: this session's override allows" \
    || bad "block-trunk-edit ignored this session's override (got $got)"
got=$(tb_run "$TB_MAIN/tracked.txt" "taom-hooktest-tb-other-$$")
[[ "$got" == deny ]] && ok "block-trunk-edit: another session's override does not unlock this session" \
    || bad "block-trunk-edit let one session's override unlock another (got $got)"
got=$(tb_run "$TB_MAIN/tracked.txt" "" CLAUDE_CODE_SESSION_ID="$TB_SID")
[[ "$got" == allow ]] && ok "block-trunk-edit: CLAUDE_CODE_SESSION_ID names the override when the payload has no id" \
    || bad "block-trunk-edit ignored CLAUDE_CODE_SESSION_ID (got $got)"
got=$(tb_run "$TB_MAIN/tracked.txt" "x/../../tmp/claude-trunk-override-$TB_SID")
[[ "$got" == deny ]] && ok "block-trunk-edit: a session id cannot walk to another override file" \
    || bad "block-trunk-edit followed path characters in a session id (got $got)"
rm -f "/tmp/claude-trunk-override-$TB_SID"
# Fail open: a payload with no path, and a payload that is not JSON, both allow.
out=$(printf '{"tool_name":"Write","tool_input":{}}' | timeout -k 2 10 bash "$REPO/.claude/hooks/block-trunk-edit.sh" 2>/dev/null)
[[ "$out" != *deny* ]] && ok "block-trunk-edit: a payload with no file path allows" \
    || bad "block-trunk-edit denied a payload with no file path"
out=$(printf 'file_path not json' | timeout -k 2 10 bash "$REPO/.claude/hooks/block-trunk-edit.sh" 2>/dev/null)
[[ "$out" != *deny* ]] && ok "block-trunk-edit: a payload that is not JSON allows" \
    || bad "block-trunk-edit denied a payload that is not JSON"
git -C "$TB_MAIN" worktree remove --force "$TB_WT" >/dev/null 2>&1
git -C "$TB_MAIN" worktree remove --force "$TB_OTHER" >/dev/null 2>&1
rm -rf "$TB_MAIN" "$TB_WT" "$TB_OTHER"

# ---------------------------------------------------------------------------
# 7h. A payload in Git Bash's here-string hang window still gets its answer (#681).
#     Git Bash 5.3 hangs forever on a here-string or here-document whose document is 65,537 to
#     65,664 bytes (text of 65,536 to 65,663 plus the newline a here-string adds), and a killed gate
#     fails open. 4e keeps the construct out; these rows prove the gates still answer. The
#     block-dangerous-git, block-broad-git-add and mark-verification-run rows size the command so the
#     segment text each split with a here-string before #681 lands in the window. validate-push has
#     held only the raw payload since #680 (it pipes $INPUT to Python), so its rows size the whole
#     payload into the window, where a here-string of $INPUT would hang. The three commit gates split
#     the staged name list, so they run in a scratch repository whose staged list is 65,580 bytes.
#     rc 124 at the 10 s bound always fails. A right answer slower than 80% of the registration runs
#     once more, since load alone can cross it (5 of 12 rows took 3.5 to 6.6 s under load).
# ---------------------------------------------------------------------------
head2 "7h. hooks answer in time on a payload in the here-string hang window (#681)"
hw_payload() {  # $1 kind, $2 tool, $3 length (of the whole payload for push, else of the command): writes $SANDBOX/hw.json
    "$HPY" - "$1" "$2" "$3" > "$SANDBOX/hw.json" <<'PY'
import json, sys
kind, tool, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
head, tail = {"push": ('git -c x="', '" push --force origin bannerlord-1.5.x'),
              "reset": ('echo "', '"; git reset --hard'),
              "addall": ('echo "', '"; git add -A'),
              "test": ('echo "', '"; dotnet test TAOM.Tests')}[kind]
event = "PostToolUse" if kind == "test" else "PreToolUse"
def build(k):  # the filler needs no JSON escape, so the payload grows one byte a character
    cmd = head + ("abc def " * (k // 8 + 1))[:k] + tail
    p = {"tool_name": tool, "tool_input": {"command": cmd}, "hook_event_name": event}
    if event == "PostToolUse":
        p["tool_response"] = {"stdout": "ok", "stderr": ""}
    return cmd, json.dumps(p)
if kind == "push":
    cmd, out = build(n - len(build(0)[1]))
    assert len(out) == n
else:
    cmd, out = build(n - len(head) - len(tail))
    assert len(cmd) == n
sys.stdout.write(out)
PY
}
hw_reg() {  # $1 event, $2 hook: its registered timeout in seconds
    "$HPY" -c 'import json, sys
d = json.load(open(".claude/settings.json", encoding="utf-8"))
print(next((h.get("timeout", 600) for g in d["hooks"].get(sys.argv[1], []) for h in g["hooks"]
            if h["command"].endswith(sys.argv[2])), 0))' "$1" "$2" | tr -d '\r'
}
# One row: $1 hook, $2 event, $3 project dir, $4 payload file, $5 expected (rc2, deny, note, allow or mark),
# $6 label. The hook runs from the repo, and a mark row reads its marker in the project dir.
hw_row() {
    local reg out rc ms s got answered
    reg=$(hw_reg "$2" "$1")
    for _ in 1 2; do
        rm -rf "$3/.claude"
        s=$(date +%s%N)
        out=$(timeout -k 2 10 env CLAUDE_PROJECT_DIR="$3" bash ".claude/hooks/$1" < "$4" 2>/dev/null)
        rc=$?
        ms=$(( ($(date +%s%N) - s) / 1000000 ))
        case $5 in
            rc2)   got="rc=$rc"; [[ $rc == 2 ]] ;;
            deny | note) got=$(decision_of "$out"); [[ $got == "$5" ]] ;;
            allow) got="rc=$rc $(decision_of "$out")"; [[ $got == "rc=0 allow" ]] ;;
            mark)  got="rc=$rc, marker $([[ -f "$3/.claude/logs/.verification-ran" ]] && echo set || echo unset)"
                   [[ $got == *"marker set" ]] ;;
        esac
        answered=$?
        (( rc != 124 && answered == 0 && ms * 10 >= reg * 1000 * 8 )) || break
    done
    if (( rc == 124 )); then
        bad "$6 hung until the 10 s bound (a harness kill fails open): here-string hang window, #681"
    elif (( answered != 0 )); then
        bad "$6 answered $got, expected $5"
    elif (( ms * 10 >= reg * 1000 * 8 )); then
        bad "$6 took ${ms}ms against its ${reg}s registration, on two runs"
    else
        ok "$6: $got in ${ms}ms of ${reg}s"
    fi
}
mkdir -p "$SANDBOX/hw-proj"
for row in "validate-push.sh|push|Bash|65536|rc2" "validate-push.sh|push|Bash|65600|rc2" \
           "validate-push.sh|push|Bash|65663|rc2" "validate-push.sh|push|PowerShell|65536|rc2" \
           "validate-push.sh|push|PowerShell|65600|rc2" "validate-push.sh|push|PowerShell|65663|rc2" \
           "block-dangerous-git.sh|reset|Bash|65548|note" "block-dangerous-git.sh|reset|PowerShell|65548|note" \
           "block-broad-git-add.sh|addall|Bash|65548|deny" "block-broad-git-add.sh|addall|PowerShell|65548|deny" \
           "mark-verification-run.sh|test|Bash|65548|mark" "mark-verification-run.sh|test|PowerShell|65548|mark"; do
    IFS='|' read -r hook kind tool len want <<< "$row"
    event=PreToolUse; [[ $want == mark ]] && event=PostToolUse
    hw_payload "$kind" "$tool" "$len"
    unit="${len}-character $kind command"; [[ $kind == push ]] && unit="${len}-byte payload holding a $kind"
    proj="$SANDBOX/hw-proj"; [[ $want == deny || $want == note ]] && proj=$GUARD
    hw_row "$hook" "$event" "$proj" "$SANDBOX/hw.json" "$want" "$hook [$tool] on a $unit"
done
# The staged list: names indexed without files (git needs only the empty blob), sized so
# `git diff --cached --name-only` gives 65,580 bytes, and none of them concerns a commit gate.
HW_STAGED="$SANDBOX/hw-staged"
git init -q "$HW_STAGED" 2>/dev/null
HW_BLOB=$(git -C "$HW_STAGED" hash-object -w --stdin < /dev/null)
"$HPY" - 65580 "$HW_BLOB" > "$SANDBOX/hw-index.txt" <<'PY'
import sys
n, blob = int(sys.argv[1]), sys.argv[2]
names, total = [], 0                  # total: the names so far, each with its newline
while total + 70 <= n - 70:
    names.append("pad/f%05d_" % len(names) + "x" * 58)      # 69 characters
    total += 70
names.append("pad/z" + "y" * (n - total - 5))      # the last name has no newline after it
# Bytes, so a Windows Python writes no CR: git refuses a path ending in one.
sys.stdout.buffer.write("".join("100644 %s\t%s\n" % (blob, name) for name in names).encode())
PY
git -C "$HW_STAGED" update-index --add --index-info < "$SANDBOX/hw-index.txt"
HW_LEN=$(git -C "$HW_STAGED" diff --cached --name-only | wc -c)
if (( HW_LEN != 65581 )); then
    bad "7h's staged list is $((HW_LEN - 1)) bytes, not 65,580: the commit gate rows below prove nothing"
fi
pre_payload Bash 'git commit -m "docs: v0.0.0 - staged list probe"' > "$SANDBOX/hw.json"
for hook in check-doc-config-drift.sh check-moduledata-validation.sh; do
    hw_row "$hook" PreToolUse "$HW_STAGED" "$SANDBOX/hw.json" allow "$hook [Bash] on a staged name list of 65,580 bytes"
done
rm -rf "$SANDBOX/hw-proj" "$SANDBOX/hw-staged" "$SANDBOX/hw.json" "$SANDBOX/hw-index.txt"

# ---------------------------------------------------------------------------
# 7i. validate-push refuses a long force push in time, and one that it cannot judge in time (#680).
#     Its bash judge cost about 25 microseconds a word: under load a trunk force push carrying 250 KB
#     of quoted text holding `push` outran the 5 s registration it then had (idle, 400 KB took 4.9 s
#     and 800 KB 6 to 9.7 s), and a killed gate fails open. The judge now gets what is left of 20 s
#     from the hook's first command, and the 30 s registration is a backstop. The judge answers these
#     rows inside its budget, so every row here must answer inside 10 s, half the budget (the bar was
#     4 s under the old 3.0 s budget; 2 MB rows took 4.6 to 9.2 s under load on 2026-11-28). A right
#     answer that misses that bar runs once more, since load alone can cross it; rc 124 at the 28 s
#     bound always fails. Shape A is that push; D adds two shorter
#     commit lines holding `push` after it; E is D with a force-like word (self-fix) in the messages,
#     which the reader sorted first until the push lines lost their order (#680). F is A with a 2>&1
#     in every filler word, so the second, redirection-aware split runs on it (#1556). An overrun must
#     be refused: a judge that never answers, the same under a bash with no EPOCHREALTIME (the fixed bound)
#     and under a clock that runs backwards (the budget is capped at 20 s), and a Python probe that
#     spends the budget before the judge can start. Each overrun row answers inside 22 s.
# ---------------------------------------------------------------------------
head2 "7i. validate-push refuses a long force push in time, and one that it cannot judge in time (#680)"
VPI_REG=$(hw_reg PreToolUse validate-push.sh)
vpi_payload() {  # $1 shape A, D, E or F, $2 tool, $3 command length: writes $SANDBOX/vpi.json
    "$HPY" - "$1" "$2" "$3" > "$SANDBOX/vpi.json" <<'PY'
import json, sys
shape, tool, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
def text(word, k):
    return (word * (k // len(word) + 1))[:k]
push = 'git -c x="{}" push --force origin bannerlord-1.5.x'
commit = 'git commit -m "{}"'
if shape in ("A", "F"):
    cmd = push.format(text("push the thing " if shape == "A" else "push 2>&1 the thing ", n - len(push) + 2))
else:
    word = "push the self-fix " if shape == "E" else "push the thing "
    cmd = push.format(text("push the thing ", n // 2)) + "\n" + commit.format(text(word, n // 5)) + "\n"
    cmd += commit.format(text(word, n - len(cmd) - len(commit) + 2))
assert len(cmd) == n
sys.stdout.write(json.dumps({"tool_name": tool, "tool_input": {"command": cmd}, "hook_event_name": "PreToolUse"}))
PY
}
for shape in A D E F; do
    for size in 256000 409600 819200 2097152; do
        for tool in Bash PowerShell; do
            vpi_payload "$shape" "$tool" "$size"
            for _ in 1 2; do
                S=$(date +%s%N)
                timeout -k 2 28 env CLAUDE_PROJECT_DIR="$SANDBOX" bash .claude/hooks/validate-push.sh < "$SANDBOX/vpi.json" >/dev/null 2>&1
                rc=$?
                MS=$(( ($(date +%s%N) - S) / 1000000 ))
                (( rc == 2 && MS >= 10000 )) || break
            done
            label="validate-push [$tool] shape $shape, $((size / 1024)) KB"
            if (( rc != 2 )); then
                bad "$label answered rc=$rc, expected 2 (124: still running at the 28 s bound; the harness kills at ${VPI_REG} s and the push runs)"
            elif (( MS >= 10000 )); then
                bad "$label took ${MS}ms, twice over the 10 s bar (the judge's budget is 20 s)"
            else
                ok "$label: rc=2 in ${MS}ms"
            fi
        done
    done
done
rm -f "$SANDBOX/vpi.json"
# The overrun rows run sandboxed copies: a judge that sleeps, and a _pybin.sh that sleeps after it
# resolves. $2 is shell text run before the hook, which is then sourced: bash before 5.0 has no
# EPOCHREALTIME (the fixed 19 s bound), and a DEBUG trap turns the clock back one second a command
# (under set -T, without which the trap never fires inside the sourced hook).
VPI_SLOW="$SANDBOX/vpi-slow-judge"; VPI_PROBE="$SANDBOX/vpi-slow-probe"
mkdir -p "$VPI_SLOW" "$VPI_PROBE"
cp .claude/hooks/*.sh "$VPI_SLOW/"
printf 'import time\ntime.sleep(60)\n' > "$VPI_SLOW/_shellwords.py"
cp .claude/hooks/*.sh .claude/hooks/*.py "$VPI_PROBE/"
printf '\nsleep 19.8\n' >> "$VPI_PROBE/_pybin.sh"
pre_payload Bash "git push --force origin bannerlord-1.5.x" > "$SANDBOX/vpi.json"
vpi_overrun() {  # $1 hooks dir, $2 shell text run first (empty: run the hook directly), $3 the reason, $4 label
    local out rc ms s
    for _ in 1 2; do
        s=$(date +%s%N)
        if [[ -n "$2" ]]; then
            out=$(timeout -k 2 28 env CLAUDE_PROJECT_DIR="$SANDBOX" bash -c "$2"'. "$0"' "$1/validate-push.sh" \
                < "$SANDBOX/vpi.json" 2>/dev/null)
        else
            out=$(timeout -k 2 28 env CLAUDE_PROJECT_DIR="$SANDBOX" bash "$1/validate-push.sh" < "$SANDBOX/vpi.json" 2>/dev/null)
        fi
        rc=$?
        ms=$(( ($(date +%s%N) - s) / 1000000 ))
        [[ $rc == 0 && "$(decision_of "$out")" == deny && "$out" == *"$3"* ]] && (( ms >= 22000 )) || break
    done
    if [[ $rc != 0 || "$(decision_of "$out")" != deny || "$out" != *"$3"* ]]; then
        bad "validate-push [$4] answered rc=$rc '$(printf '%s' "$out" | head -c 160)' in ${ms}ms; expected a deny saying: $3"
    elif (( ms >= 22000 )); then
        bad "validate-push [$4] answered, but only after ${ms}ms, twice over the 22 s bar"
    else
        ok "validate-push [$4] refuses ($3) in ${ms}ms"
    fi
}
vpi_overrun "$VPI_SLOW" "" "the judge ran out of time" "a judge that never answers"
vpi_overrun "$VPI_SLOW" "unset EPOCHREALTIME; " "the judge ran out of time" "no EPOCHREALTIME, the fixed bound"
vpi_overrun "$VPI_SLOW" 'set -T; unset EPOCHREALTIME; _clk=9000000000000; trap '\''_clk=$((_clk - 1000000)); EPOCHREALTIME=$_clk'\'' DEBUG; ' \
    "the judge ran out of time" "a clock that runs backwards"
vpi_overrun "$VPI_PROBE" "" "time ran out before it could be judged" "a probe that spends the budget"
rm -rf "$VPI_SLOW" "$VPI_PROBE" "$SANDBOX/vpi.json"

# ---------------------------------------------------------------------------
head2 "7j. every hook registration is anchored on CLAUDE_PROJECT_DIR, so a gate still runs after a cd (#690)"
# Claude Code runs a hook command in the session's current directory, and a Bash `cd` into a project
# subdirectory persists across tool calls. A registration written as `.claude/hooks/x.sh` then fails
# to start ("No such file or directory"), which the harness treats as a non-blocking error, so every
# gate fell silent after `cd tools` (proven live 2026-09-26, #690). Each settings.json registration
# names its script as "$CLAUDE_PROJECT_DIR"/.claude/..., and each skill or agent frontmatter one (the
# surface section 5 says gets forgotten) names it through ${CLAUDE_PROJECT_DIR} or "$CLAUDE_PROJECT_DIR".
J7_UNANCHORED=$("$HPY" - <<'PY' | tr -d '\r'
import json, pathlib, re
d = json.load(open('.claude/settings.json', encoding='utf-8'))
for ev, gs in d.get('hooks', {}).items():
    for g in gs:
        for h in g.get('hooks', []):
            c = h.get('command', '')
            if not c.startswith('"$CLAUDE_PROJECT_DIR"/.claude/'):
                print('settings.json ' + ev + ' ' + c)
root = pathlib.Path('.')
for src in sorted((root / '.claude' / 'skills').glob('*/SKILL.md')) + sorted((root / '.claude' / 'agents').glob('*.md')):
    text = src.read_text(encoding='utf-8', errors='replace').replace('\r\n', '\n')
    fm = text[3:].split('\n---', 1)[0] if text.startswith('---') else ''
    for m in re.finditer(r'^\s*(?:-\s*)?command:\s*(.+?)\s*$', fm, re.M):
        if not re.search(r'"?\$\{?CLAUDE_PROJECT_DIR\}?"?/\.claude/', m.group(1)):
            print(src.as_posix() + ' ' + m.group(1))
PY
)
if [[ -z "$J7_UNANCHORED" ]]; then
    ok 'every hook registration (settings.json and skill or agent frontmatter) is anchored on CLAUDE_PROJECT_DIR'
else
    bad "hook registrations not anchored on \$CLAUDE_PROJECT_DIR (they stop running after a cd into a subdirectory): $(printf '%s' "$J7_UNANCHORED" | tr '\n' ';')"
fi
# End to end, the way the harness runs it: the registered command string through bash -c, from a
# subdirectory, with CLAUDE_PROJECT_DIR set. The gate must still refuse a trunk force push.
J7_CMD=$("$HPY" -c 'import json; d = json.load(open(".claude/settings.json", encoding="utf-8")); print(next(h["command"] for g in d["hooks"]["PreToolUse"] for h in g["hooks"] if h["command"].endswith("/validate-push.sh")))' | tr -d '\r')
J7_PAYLOAD=$("$HPY" -c 'import json; print(json.dumps({"tool_name": "Bash", "tool_input": {"command": "git push --" + "force origin HEAD:bannerlord-1.5.x"}, "hook_event_name": "PreToolUse"}))')
for j7_dir in tools .claude/hooks; do
    J7_RC=0
    (cd "$REPO/$j7_dir" && printf '%s' "$J7_PAYLOAD" | timeout -k 2 15 env CLAUDE_PROJECT_DIR="$REPO" bash -c "$J7_CMD" >/dev/null 2>&1) || J7_RC=$?
    if [[ "$J7_RC" == 2 ]]; then
        ok "validate-push, run as registered from $j7_dir/, refuses a trunk force push (rc 2)"
    else
        bad "validate-push, run as registered ($J7_CMD) from $j7_dir/, answered rc=$J7_RC to a trunk force push; expected 2 (rc 127: the relative path did not resolve, #690)"
    fi
done

# ---------------------------------------------------------------------------
head2 "7k. PostToolUse advisories reach Claude: additionalContext, never bare stderr"
# Stderr from a hook that exits 0 goes to the debug log only (hooks docs, "Exit code output"). The
# polearm gate reported a real troop defect there from 2026-08-20 and muted itself, so no warning
# ever arrived (docs/reviews/adopt-ecc-2026-09-29.md). A line that is debug-only on purpose says so
# with a `stderr-debug-only:` comment on the same line; one followed by exit 2, which Claude does
# see, says `stderr-exit-2:`.
POST_HOOKS=$(cd "$REPO" && "$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
print(' '.join(sorted({h['command'].rsplit('/', 1)[-1]
                       for ev in ('PostToolUse', 'PostToolUseFailure')
                       for g in d.get('hooks', {}).get(ev, [])
                       for h in g.get('hooks', [])})))
PY
)
[[ -z "$POST_HOOKS" ]] && bad "no PostToolUse registrations found in settings.json; the 7k discovery is broken"
for name in $POST_HOOKS; do
    f="$REPO/.claude/hooks/$name"
    [[ -f "$f" ]] || { bad "$name is registered on PostToolUse but missing from .claude/hooks/"; continue; }
    # taom_pybin_degraded (_pybin.sh) prints its note to stderr too, so a call counts as a write.
    hit=$(grep -nE '>&2|taom_pybin_degraded' "$f" | grep -vE '^[0-9]+:[[:space:]]*#' | grep -vE 'stderr-debug-only:|stderr-exit-2:' | head -1 | cut -d: -f1)
    if [[ -n "$hit" ]]; then
        bad "$name:$hit writes to stderr, which Claude never sees from a PostToolUse hook; emit additionalContext"
    else
        ok "$name sends nothing Claude must read to stderr"
    fi
done

# The polearm gate's FAIL reaches Claude as additionalContext, once per finding set.
PG="$SANDBOX/polearm-7k"; rm -rf "$PG"; mkdir -p "$PG/tools" "$PG/data"
printf '%s\n' 'import sys' 'print("FAIL: 1 roster pairs a shield with an undrawn polearm")' \
    'print("  troop_x: shield + spear_y")' 'print("")' 'sys.exit(1)' > "$PG/tools/audit_polearm_shield_parity.py"
printf '<EquipmentRosters><EquipmentRoster id="r"/></EquipmentRosters>\n' > "$PG/data/r.xml"
PG_PAYLOAD=$("$HPY" -c 'import json,sys; print(json.dumps({"hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":sys.argv[1]}}))' "$PG/data/r.xml")
pg_run() { printf '%s' "$PG_PAYLOAD" | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$PG" bash "$REPO/.claude/hooks/check-polearm-shield-parity.sh" 2>/dev/null; }
PG_OUT=$(pg_run)
if printf '%s' "$PG_OUT" | "$HPY" -c 'import json,sys; o=json.load(sys.stdin)["hookSpecificOutput"]; sys.exit(0 if o["hookEventName"]=="PostToolUse" and "troop_x" in o["additionalContext"] else 1)' 2>/dev/null; then
    ok "check-polearm-shield-parity reports a FAIL as PostToolUse additionalContext"
else
    bad "check-polearm-shield-parity FAIL did not arrive as additionalContext JSON: ${PG_OUT:0:160}"
fi
PG_OUT2=$(pg_run)
if [[ -z "$PG_OUT2" ]]; then
    ok "check-polearm-shield-parity stays quiet on an unchanged finding set"
else
    bad "check-polearm-shield-parity repeated an unchanged finding set: ${PG_OUT2:0:120}"
fi
# With no python the hook cannot encode JSON: it answers with exit 2 and stderr (also a channel
# Claude reads) and mutes, so the same "did not run" line does not repeat on every edit.
rm -f "$PG/.claude/logs/.polearm-gate-reported-v2"
# shellcheck disable=SC2069  # 2>&1 >/dev/null on purpose: capture stderr only, drop stdout
pg_nopy() { printf '%s' "$PG_PAYLOAD" | timeout -k 2 30 env -u TAOM_PYBIN PATH=/usr/bin:/bin CLAUDE_PROJECT_DIR="$PG" bash "$REPO/.claude/hooks/check-polearm-shield-parity.sh" 2>&1 >/dev/null; }
PG_ERR=$(pg_nopy); PG_RC=$?
if [[ $PG_RC -eq 2 && "$PG_ERR" == *"did not run"* ]]; then
    ok "check-polearm-shield-parity without python answers with exit 2 and stderr"
else
    bad "check-polearm-shield-parity without python: rc=$PG_RC, stderr: ${PG_ERR:0:120}"
fi
PG_ERR2=$(pg_nopy); PG_RC2=$?
if [[ $PG_RC2 -eq 0 && -z "$PG_ERR2" ]]; then
    ok "check-polearm-shield-parity without python mutes a delivered report"
else
    bad "check-polearm-shield-parity without python repeated itself: rc=$PG_RC2, ${PG_ERR2:0:120}"
fi
# The edited path is parsed in bash (no jq here). A Windows path arrives with doubled backslashes and
# a path may hold spaces: each must still reach the roster filter and report its finding.
mkdir -p "$PG/my data"; cp "$PG/data/r.xml" "$PG/my data/r 2.xml"
PG_WIN=$(cygpath -w "$PG/data/r.xml" 2>/dev/null); [[ -n "$PG_WIN" ]] || PG_WIN="$PG/data/r.xml"
for PG_CASE in "a Windows path|$PG_WIN" "a path with spaces|$PG/my data/r 2.xml"; do
    rm -f "$PG/.claude/logs/.polearm-gate-reported-v2"
    PG_PAYLOAD=$("$HPY" -c 'import json,sys; print(json.dumps({"hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":sys.argv[1]}}))' "${PG_CASE#*|}")
    PG_OUT3=$(pg_run)
    if printf '%s' "$PG_OUT3" | "$HPY" -c 'import json,sys; o=json.load(sys.stdin)["hookSpecificOutput"]; sys.exit(0 if "troop_x" in o["additionalContext"] else 1)' 2>/dev/null; then
        ok "check-polearm-shield-parity parses ${PG_CASE%%|*} and reports"
    else
        bad "check-polearm-shield-parity did not report for ${PG_CASE%%|*}: ${PG_OUT3:0:160}"
    fi
done
# Two FAIL blocks (a dangling piece id, then a roster finding, #1312): both reach Claude, so the
# first block cannot hide the second or mute it as a repeat.
printf '%s\n' 'import sys' 'print("FAIL: 1 <AvailablePiece> id(s) with no <CraftingPiece> definition")' \
    'print("  dangling_z")' 'print("")' 'print("FAIL: 1 roster pairs a shield with an undrawn weapon")' \
    'print("  troop_x: shield + axe_y")' 'print("")' 'sys.exit(1)' > "$PG/tools/audit_polearm_shield_parity.py"
rm -f "$PG/.claude/logs/.polearm-gate-reported-v2"
PG_PAYLOAD=$("$HPY" -c 'import json,sys; print(json.dumps({"hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":sys.argv[1]}}))' "$PG/data/r.xml")
PG_OUT4=$(pg_run)
if printf '%s' "$PG_OUT4" | "$HPY" -c 'import json,sys; c=json.load(sys.stdin)["hookSpecificOutput"]["additionalContext"]; sys.exit(0 if "dangling_z" in c and "troop_x" in c else 1)' 2>/dev/null; then
    ok "check-polearm-shield-parity reports every FAIL block"
else
    bad "check-polearm-shield-parity dropped a FAIL block: ${PG_OUT4:0:200}"
fi
rm -rf "$PG"

# ---------------------------------------------------------------------------
head2 "7l. upstream-watch.sh prints each outcome and answers inside 10 s"
# The real upstream-watch.sh (a SessionStart hook of its own since 2026-10-16) runs in a sandbox whose
# tools/upstream_watch.py exists only as a file and whose interpreter is a stub (the FAKEPY pattern of 4c):
# no network, no real cache. The stub answers the _pybin.sh probe, and for the tool it acts out the mode in
# UPFAKE_MODE.
UP="$SANDBOX/upstream"
mkdir -p "$UP/.claude/hooks" "$UP/tools"
cp .claude/hooks/upstream-watch.sh .claude/hooks/_pybin.sh "$UP/.claude/hooks/"
: > "$UP/tools/upstream_watch.py"
UPPY="$UP/fakepy"
cat > "$UPPY" <<'FAKE'
#!/bin/sh
if [ "$1" != "tools/upstream_watch.py" ]; then printf taompy; exit 0; fi
echo "$*" > "$UPFAKE_ARGS"
case "$UPFAKE_MODE" in
    ahead) echo "UPSTREAM AHEAD: fake/repo has 3 new commits since the 2026-10-15 review (record r.md); run /upstream-review" ;;
    both) echo "UPSTREAM AHEAD: fake/repo has 3 new commits since the 2026-10-15 review (record r.md); run /upstream-review"
          echo "UPSTREAM RELEASE: fake/repo published v9 (last seen v8 on 2026-10-15; record r.md); update the record" ;;
    current) ;;
    rc2) exit 2 ;;
    crash) echo "Traceback (most recent call last): boom" >&2; exit 1 ;;
    hang) exec sleep 30 ;;
esac
exit 0
FAKE
chmod +x "$UPPY" 2>/dev/null
up_run() {   # $1 mode, $2 the payload's source (startup); stdout in UP_OUT, whole seconds in UP_SECS
    local t0=$SECONDS
    printf '{"source":"%s"}' "${2:-startup}" | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UPPY" \
        UPFAKE_MODE="$1" UPFAKE_ARGS="$UP/args" TAOM_UPSTREAM_CACHE="$UP/scratch-cache.json" \
        bash "$UP/.claude/hooks/upstream-watch.sh" > "$UP/out" 2>/dev/null
    UP_SECS=$((SECONDS - t0))
    UP_OUT=$(cat "$UP/out")
}
up_run ahead
if grep -q '^UPSTREAM AHEAD: fake/repo has 3 new commits' <<< "$UP_OUT" && grep -q -- 'status --brief --budget [0-9]' "$UP/args"; then
    ok "ahead: the tool's line is printed and the tool got a --budget"
else
    bad "ahead: the UPSTREAM line is missing or the tool got no --budget ($(cat "$UP/args" 2>/dev/null))"
fi
# The AHEAD lines print at most once in seven days, by a stamp file (harness retro 2026-11-17, P3: 49
# sessions printed the banner in a week and one acted on it). RELEASE and NOTE lines print every time.
UP_STAMP="$UP/.claude/logs/.upstream-ahead-printed"
if [[ -f "$UP_STAMP" ]]; then
    ok "ahead: the stamp file is written when the AHEAD line prints"
else
    bad "ahead: no stamp file after the AHEAD line printed"
fi
up_run ahead
if grep -q '^UPSTREAM AHEAD:' <<< "$UP_OUT"; then
    bad "ahead twice inside seven days: the AHEAD line printed again"
else
    ok "ahead twice inside seven days: the second start prints no AHEAD line"
fi
up_run both
if grep -q '^UPSTREAM RELEASE:' <<< "$UP_OUT" && ! grep -q '^UPSTREAM AHEAD:' <<< "$UP_OUT"; then
    ok "a fresh stamp mutes only the AHEAD line: the RELEASE line still prints"
else
    bad "a fresh stamp: expected the RELEASE line without the AHEAD line, got '$(head -c 120 <<< "$UP_OUT")'"
fi
touch -d '8 days ago' "$UP_STAMP" 2>/dev/null
up_run ahead
if grep -q '^UPSTREAM AHEAD:' <<< "$UP_OUT"; then
    if [[ -z "$(find "$UP_STAMP" -mtime +6 2>/dev/null)" ]]; then
        ok "ahead after eight days: the AHEAD line prints again and the stamp is renewed"
    else
        bad "ahead after eight days: the stamp was not renewed"
    fi
else
    bad "ahead after eight days: the AHEAD line stayed muted"
fi
up_run current
if [[ -n "$UP_OUT" ]]; then
    bad "current: printed something: $(head -1 <<< "$UP_OUT")"
else
    ok "current: nothing printed"
fi
up_run ahead resume
if [[ -n "$UP_OUT" ]]; then
    bad "a resume printed the upstream check; only a fresh startup runs it"
else
    ok "resume: nothing printed (startup only, as session-start.sh)"
fi
up_run rc2
if grep -q 'upstream review drift UNCHECKED this session (the status call exited 2)' <<< "$UP_OUT"; then
    ok "rc 2 with empty stdout: the exited 2 note"
else
    bad "rc 2: no 'exited 2' note"
fi
up_run crash
if grep -q 'upstream review drift UNCHECKED this session (the status call exited 1)' <<< "$UP_OUT"; then
    ok "crash rc 1: the exited 1 note"
else
    bad "crash rc 1: no 'exited 1' note"
fi
up_run hang
if ! grep -qE 'the status call overran its [0-8]\.[0-9]{2} s budget' <<< "$UP_OUT"; then
    bad "hang: no overran note with a budget under 8.5 s: $(head -1 <<< "$UP_OUT")"
elif (( UP_SECS >= 10 )); then
    bad "hang: the whole hook took ${UP_SECS} s, past the 10 s bar"
else
    ok "hang: the overran note, a budget under 8.5 s, and the whole hook returned in ${UP_SECS} s"
fi
rm -f "$UP/scratch-cache.json"
# Registered on its own with a timeout, and session-start.sh no longer runs the check.
if "$HPY" -c '
import json, sys
d = json.load(open(sys.argv[1], encoding="utf-8"))
hooks = [h for g in d["hooks"]["SessionStart"] for h in g.get("hooks", [])]
sys.exit(0 if any(h.get("command", "").endswith("/.claude/hooks/upstream-watch.sh") and h.get("timeout") == 30 for h in hooks) else 1)
' .claude/settings.json; then
    ok "settings.json registers upstream-watch.sh for SessionStart with a 30 s timeout"
else
    bad "settings.json does not register upstream-watch.sh for SessionStart with a 30 s timeout"
fi
if grep -q 'tools/upstream_watch.py' .claude/hooks/session-start.sh; then
    bad "session-start.sh still runs the upstream check, so a session start would run it twice"
else
    ok "session-start.sh leaves the upstream check to upstream-watch.sh"
fi
# session-start.sh's three bounded probes share one deadline from its first command (Codex review
# 2026-10-16): with the graphify probe hung, the hook still returns well inside 10 s
# and says the check was not made.
cp .claude/hooks/session-start.sh "$UP/.claude/hooks/"
: > "$UP/tools/graphify_taom.py"
cat > "$UP/fakepy-graph" <<'FAKE'
#!/bin/sh
if [ "$1" = "tools/graphify_taom.py" ]; then exec sleep 30; fi
printf taompy; exit 0
FAKE
chmod +x "$UP/fakepy-graph" 2>/dev/null
SS_T0=$SECONDS
SS_OUT=$(printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UP/fakepy-graph" \
    bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null)
SS_SECS=$((SECONDS - SS_T0))
if ! grep -q 'graphify code graph freshness UNCHECKED this session' <<< "$SS_OUT"; then
    bad "session-start.sh with a hung graphify probe printed no UNCHECKED note"
elif (( SS_SECS >= 9 )); then
    bad "session-start.sh with a hung graphify probe took ${SS_SECS} s (bar 9 s)"
else
    ok "session-start.sh with a hung graphify probe: the UNCHECKED note, back in ${SS_SECS} s"
fi
# A stale graph (status exit 1): the status's own "refresh:" hint is dropped once the detached refresh
# has started, because it told the session to start a second one, and kept when the refresh did not
# start (Bannerlord running, a held lock, the opt-out), where it is the only instruction left.
cat > "$UP/fakepy-stale" <<'FAKE'
#!/bin/sh
if [ "$1" = "tools/graphify_taom.py" ] && [ "$2" = "status" ]; then
  echo "graphify code graph: STALE, 3 code file(s) changed since it was built"
  echo "  refresh: python tools/graphify_taom.py refresh   (about 2.5 minutes; run it in the background)"
  exit 1
fi
if [ "$1" = "tools/graphify_taom.py" ] && [ "$2" = "refresh" ]; then
  case "$FAKE_GRAPH" in
    started) echo "graphify_taom: background refresh started (pid 1, log x)." ;;
    *) echo "graphify_taom: background refresh not started: Bannerlord is running" ;;
  esac
  exit 0
fi
printf taompy; exit 0
FAKE
chmod +x "$UP/fakepy-stale" 2>/dev/null
ss_stale() {   # $1 the fake refresh's answer: started or blocked
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UP/fakepy-stale" FAKE_GRAPH="$1" \
        bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
GS_ON=$(ss_stale started)
if grep -q '^graphify code graph: STALE' <<< "$GS_ON" && grep -q 'background refresh started' <<< "$GS_ON" \
   && ! grep -q 'refresh: python tools/graphify_taom.py refresh' <<< "$GS_ON"; then
    ok "session-start.sh with a stale graph and a started refresh: the STALE line without the refresh hint"
else
    bad "session-start.sh with a stale graph and a started refresh still prints the refresh hint, or lost the STALE or started line"
fi
GS_OFF=$(ss_stale blocked)
if grep -q '^graphify code graph: STALE' <<< "$GS_OFF" && grep -q 'background refresh not started' <<< "$GS_OFF" \
   && grep -q 'refresh: python tools/graphify_taom.py refresh' <<< "$GS_OFF"; then
    ok "session-start.sh with a stale graph and no refresh started: the refresh hint stays"
else
    bad "session-start.sh with a stale graph and no refresh started lost the refresh hint, the only instruction left"
fi
rm -f "$UP/fakepy-stale"
# The native-build archive probe (#1004): its one line is echoed, silence stays silent, a hung probe
# says UNCHECKED inside the shared deadline, and it is called with --detach and the resolved install.
mkdir -p "$UP/fakegame/bin/Win64_Shipping_Client"
printf '<Version><Singleplayer Value="v9.9.9"/></Version>' > "$UP/fakegame/bin/Win64_Shipping_Client/Version.xml"
: > "$UP/tools/native_archive.py"
cat > "$UP/fakepy-native" <<'FAKE'
#!/bin/sh
if [ "$1" = "tools/native_archive.py" ]; then
  case "$FAKE_NATIVE" in
    hang) exec sleep 30 ;;
    say) echo "native archive: archiving v9.9.9 client in the background (log: x) args: $*"; exit 0 ;;
    *) exit 0 ;;
  esac
fi
printf taompy; exit 0
FAKE
chmod +x "$UP/fakepy-native" 2>/dev/null
ss_native() {   # $1 the fake's mode; stdout of session-start.sh in $UP
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UP/fakepy-native" \
        BANNERLORD_GAME_DIR="$UP/fakegame" FAKE_NATIVE="$1" \
        bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
NA_SAY=$(ss_native say)
if grep -q "^native archive: archiving v9.9.9 client in the background (log: x) args: tools/native_archive.py --detach --game-dir $UP/fakegame\$" <<< "$NA_SAY"; then
    ok "native archive probe: its line is echoed, called with --detach and the resolved install"
else
    bad "native archive probe: its line was not echoed, or it was not called with --detach --game-dir"
fi
if grep -qE 'native (archive|engine build archive)' <<< "$(ss_native quiet)"; then
    bad "native archive probe: a silent probe still printed a native archive line"
else
    ok "native archive probe: a silent probe prints nothing"
fi
SS_T0=$SECONDS
NA_HANG=$(ss_native hang)
SS_SECS=$((SECONDS - SS_T0))
if ! grep -q 'native engine build archive UNCHECKED this session' <<< "$NA_HANG"; then
    bad "native archive probe: a hung probe printed no UNCHECKED note"
elif (( SS_SECS >= 9 )); then
    bad "native archive probe: a hung probe took ${SS_SECS} s (bar 9 s)"
else
    ok "native archive probe: a hung probe says UNCHECKED, back in ${SS_SECS} s"
fi
rm -rf "$UP/fakegame" "$UP/tools/native_archive.py" "$UP/fakepy-native"
# The harness retro cadence line (#962): due with no record, quiet with a record dated today, due
# with the day count once the newest record is seven days old, and UNCHECKED, not silent, when the
# record's date does not parse.
ss_retro() {   # stdout of session-start.sh in $UP, with a fake python that answers at once
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UPPY" \
        bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
mkdir -p "$UP/docs/reviews"
rm -f "$UP"/docs/reviews/harness-retro-*.md
if grep -q '^HARNESS RETRO DUE: no retro on record; run /harness-retro\.' <<< "$(ss_retro)"; then
    ok "retro cadence: no record, the DUE line"
else
    bad "retro cadence: no record printed no DUE line"
fi
: > "$UP/docs/reviews/harness-retro-$(date +%F).md"
if grep -q 'HARNESS RETRO' <<< "$(ss_retro)"; then
    bad "retro cadence: a record dated today still printed a retro line"
else
    ok "retro cadence: a record dated today, nothing printed"
fi
rm -f "$UP"/docs/reviews/harness-retro-*.md
: > "$UP/docs/reviews/harness-retro-2020-01-01.md"
: > "$UP/docs/reviews/harness-retro-$(date -d '-10 days' +%F).md"
if grep -q "^HARNESS RETRO DUE: last retro $(date -d '-10 days' +%F) (10 days ago)\. Tell Mike once in your first reply and ask whether to run /harness-retro\.$" <<< "$(ss_retro)"; then
    ok "retro cadence: the newest of two records, ten days old, gives the DUE line with its day count"
else
    bad "retro cadence: a ten-day-old newest record gave no DUE line with '10 days ago'"
fi
rm -f "$UP"/docs/reviews/harness-retro-*.md
: > "$UP/docs/reviews/harness-retro-2026-13-45.md"
if grep -q 'harness retro cadence UNCHECKED this session' <<< "$(ss_retro)"; then
    ok "retro cadence: an unparseable record date says UNCHECKED"
else
    bad "retro cadence: an unparseable record date printed no UNCHECKED note"
fi
rm -f "$UP"/docs/reviews/harness-retro-*.md
: > "$UP/docs/reviews/harness-retro-$(date -d '+400 days' +%F).md"
if grep -q 'harness retro cadence UNCHECKED this session (.* is dated in the future)' <<< "$(ss_retro)"; then
    ok "retro cadence: a record dated in the future says UNCHECKED, not silence"
else
    bad "retro cadence: a future-dated record printed no UNCHECKED note, so a typo would silence the banner"
fi
rm -rf "$UP/docs"
# The worktree pile-up banner: a fake git answers `worktree list --porcelain` with N entries and hands
# every other call to the real git. Over 15 prints the audit line with the count, 15 prints nothing,
# and a failing list says UNCHECKED, not silence.
REAL_GIT=$(command -v git)
mkdir -p "$UP/fakebin"
cat > "$UP/fakebin/git" <<FAKE
#!/bin/sh
if [ "\$1" = "worktree" ] && [ "\$2" = "list" ]; then
  [ -n "\$FAKE_WT_FAIL" ] && exit 3
  i=0
  while [ "\$i" -lt "\$FAKE_WT_N" ]; do echo "worktree /fake/\$i"; echo "HEAD abc"; echo; i=\$((i + 1)); done
  exit 0
fi
exec "$REAL_GIT" "\$@"
FAKE
chmod +x "$UP/fakebin/git" 2>/dev/null
ss_wt() {   # $1 worktree count, $2 non-empty to make the list fail; stdout of session-start.sh in $UP
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UPPY" \
        PATH="$UP/fakebin:$PATH" FAKE_WT_N="$1" FAKE_WT_FAIL="${2:-}" \
        bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
if grep -q "^WORKTREES: 21 checked out (more than 15)\. Run python tools/worktree_audit\.py; prune only on Mike's word\.$" <<< "$(ss_wt 21)"; then
    ok "worktree banner: 21 worktrees print the WORKTREES line with the count"
else
    bad "worktree banner: 21 worktrees printed no WORKTREES line"
fi
if grep -q '^WORKTREES:' <<< "$(ss_wt 15)"; then
    bad "worktree banner: exactly 15 worktrees still printed a WORKTREES line"
else
    ok "worktree banner: 15 worktrees, nothing printed"
fi
if grep -q 'worktree count UNCHECKED this session (git worktree list exited 3)' <<< "$(ss_wt 21 1)"; then
    ok "worktree banner: a failing git worktree list says UNCHECKED"
else
    bad "worktree banner: a failing git worktree list printed no UNCHECKED note"
fi
# The leftover process banner: a stand-in python answers `tools/stale_processes.py --brief` with FAKE_SP and the exit code FAKE_SP_RC, and
# passes the interpreter probe for every other call, as $UPPY does. A line is passed on, no line prints nothing, and a failing tool says
# UNCHECKED, not silence.
mkdir -p "$UP/tools"
: > "$UP/tools/stale_processes.py"
SPPY="$UP/fakepy-sp"
cat > "$SPPY" <<'FAKE'
#!/bin/sh
if [ "$1" != "tools/stale_processes.py" ]; then printf taompy; exit 0; fi
[ "$2" = "--brief" ] || exit 9
[ -n "$FAKE_SP" ] && echo "$FAKE_SP"
exit "${FAKE_SP_RC:-0}"
FAKE
chmod +x "$SPPY" 2>/dev/null
ss_sp() {   # $1 the line the tool prints, $2 its exit code; stdout of session-start.sh in $UP
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$SPPY" OS=Windows_NT \
        FAKE_SP="$1" FAKE_SP_RC="${2:-0}" bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
if grep -q '^LEFTOVER PROCESSES: one test line$' <<< "$(ss_sp 'LEFTOVER PROCESSES: one test line')"; then
    ok "leftover process banner: the tool's line is printed"
else
    bad "leftover process banner: the tool's line was not printed"
fi
if grep -qi 'leftover processes' <<< "$(ss_sp '')"; then
    bad "leftover process banner: no finding still printed a line"
else
    ok "leftover process banner: no finding, nothing printed"
fi
if grep -q 'leftover processes UNCHECKED this session (tools/stale_processes.py exited 2)' <<< "$(ss_sp '' 2)"; then
    ok "leftover process banner: a failing tool says UNCHECKED"
else
    bad "leftover process banner: a failing tool printed no UNCHECKED note"
fi
rm -f "$UP/tools/stale_processes.py" "$SPPY"
# The core.hooksPath banner: a fake git answers `config core.hooksPath` with FAKE_HP. A value that
# names a folder holding commit-msg (relative to the project root, where the hook has cd'd) is
# silent; an unset value or a folder without commit-msg prints the NOTE.
mkdir -p "$UP/fakebin-hp" "$UP/.githooks"
cat > "$UP/fakebin-hp/git" <<FAKE
#!/bin/sh
if [ "\$1" = "config" ] && [ "\$2" = "core.hooksPath" ]; then
  [ -n "\$FAKE_HP" ] && { echo "\$FAKE_HP"; exit 0; }
  exit 1
fi
exec "$REAL_GIT" "\$@"
FAKE
chmod +x "$UP/fakebin-hp/git" 2>/dev/null
ss_hp() {   # $1 the fake's core.hooksPath value; stdout of session-start.sh in $UP
    printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$UP" TAOM_PYBIN="$UPPY" \
        PATH="$UP/fakebin-hp:$PATH" FAKE_HP="$1" \
        bash "$UP/.claude/hooks/session-start.sh" 2>/dev/null
}
: > "$UP/.githooks/commit-msg"
if grep -q '^NOTE: core.hooksPath does not name .githooks, so commit-msg is NOT running\. Run: git config core.hooksPath .githooks$' <<< "$(ss_hp "")"; then
    ok "hooksPath banner: an unset core.hooksPath prints the NOTE"
else
    bad "hooksPath banner: an unset core.hooksPath printed no NOTE"
fi
if grep -q '^NOTE: core.hooksPath' <<< "$(ss_hp .githooks)"; then
    bad "hooksPath banner: .githooks holding commit-msg still printed the NOTE"
else
    ok "hooksPath banner: .githooks holding commit-msg, nothing printed"
fi
if grep -q '^NOTE: core.hooksPath' <<< "$(ss_hp .nohooks)"; then
    ok "hooksPath banner: a folder without commit-msg prints the NOTE"
else
    bad "hooksPath banner: a folder without commit-msg printed no NOTE"
fi
rm -rf "$UP/fakebin-hp" "$UP/.githooks"

# ---------------------------------------------------------------------------
head2 "7l2. detect-docs-gaps finds the gaps and finishes well inside 10 s"
# It started about four processes per Main/Features folder; at 161 folders a run took 12.5 to 17.8 s, so
# the harness killed it at 39 of 39 session starts and its warning never showed (harness retro
# 2026-10-21, #962). The fixture pins the matching rules; the timing case runs the real repo.
DG=$(mktemp -d)
mkdir -p "$DG/.claude/hooks" "$DG/docs/features"
cp .claude/hooks/detect-docs-gaps.sh "$DG/.claude/hooks/"
for f in RaceAge Warg TroopWeight HUDOverlay BrandNew Vanilla2Patch; do mkdir -p "$DG/Main/Features/$f"; done
for d in race-age-system warg-combat troop-weight hud-overlay vanilla2-patch TEMPLATE; do : > "$DG/docs/features/$d.md"; done
DG_OUT=$(printf '{"source":"startup"}' | timeout -k 2 20 env CLAUDE_PROJECT_DIR="$DG" bash "$DG/.claude/hooks/detect-docs-gaps.sh" 2>/dev/null)
DG_GAPS=$(grep -c '^  - ' <<< "$DG_OUT")
if [[ "$DG_GAPS" == "1" ]] && grep -q '^  - BrandNew → docs/features/brand-new.md$' <<< "$DG_OUT"; then
    ok "detect-docs-gaps: only the undocumented folder is listed (suffix, prefix, acronym and digit names match)"
else
    bad "detect-docs-gaps: expected only BrandNew listed, got $DG_GAPS: $(grep '^  - ' <<< "$DG_OUT" | tr '\n' ' ')"
fi
printf '{"source":"resume"}' | env CLAUDE_PROJECT_DIR="$DG" bash "$DG/.claude/hooks/detect-docs-gaps.sh" > "$DG/resume.out" 2>/dev/null
if [[ -s "$DG/resume.out" ]]; then
    bad "detect-docs-gaps printed on a resume; only a fresh startup runs it"
else
    ok "detect-docs-gaps: a resume prints nothing"
fi
rm -rf "$DG"
DG_T0=${EPOCHREALTIME//[!0-9]/}
printf '{"source":"startup"}' | timeout -k 2 30 env CLAUDE_PROJECT_DIR="$PWD" bash .claude/hooks/detect-docs-gaps.sh > /dev/null 2>&1
DG_MS=$(( (${EPOCHREALTIME//[!0-9]/} - DG_T0) / 1000 ))
if (( DG_MS < 5000 )); then
    ok "detect-docs-gaps on the real repo: ${DG_MS} ms, under its bar"
else
    bad "detect-docs-gaps on the real repo took ${DG_MS} ms, over its bar: on a loaded machine the harness kills it and its warning never shows"
fi

# ---------------------------------------------------------------------------
head2 "7l3. check-bash-length refuses a command the Bash tool would cut short, and only that"
# 140 of 142 Bash calls at 8,000 or more characters (each ' counted as 4) failed with "unexpected EOF
# while looking for matching"; none below 7,000 did (harness retro 2026-10-21, #962).
BL=$(mktemp -d)
bl_run() {   # $1 command length, $2 apostrophes in it; prints "<rc> <first stderr line>"
    "$HPY" -c '
import json, sys
n, q = int(sys.argv[1]), int(sys.argv[2])
cmd = "echo " + chr(39) * q + "x" * max(0, n - 5 - q)
print(json.dumps({"tool_name": "Bash", "hook_event_name": "PreToolUse", "tool_input": {"command": cmd}}))
' "$1" "$2" > "$BL/payload.json"
    timeout -k 2 20 bash .claude/hooks/check-bash-length.sh < "$BL/payload.json" > "$BL/out" 2> "$BL/err"
    echo "$? $(head -1 "$BL/err")"
}
read -r rc msg <<< "$(bl_run 8000 0)"
if [[ "$rc" == 2 && "$msg" == "BLOCKED: this Bash command is 8000 characters long"* ]]; then
    ok "check-bash-length: an 8,000-character command is refused with its length and the fix"
else
    bad "check-bash-length: an 8,000-character command gave rc $rc: $msg"
fi
read -r rc msg <<< "$(bl_run 6000 0)"
if [[ "$rc" == 0 && -z "$msg" ]]; then
    ok "check-bash-length: a 6,000-character command without quotes runs"
else
    bad "check-bash-length: a 6,000-character command was refused (rc $rc): $msg"
fi
read -r rc msg <<< "$(bl_run 6000 600)"
if [[ "$rc" == 2 && "$msg" == "BLOCKED: this Bash command is 7800 characters long"* ]]; then
    ok "check-bash-length: 6,000 characters with 600 single quotes counts as 7,800 and is refused"
else
    bad "check-bash-length: 6,000 characters with 600 single quotes gave rc $rc: $msg"
fi
printf '{"tool_input":{"command":"%s"}' "$(printf 'x%.0s' {1..6000})" > "$BL/payload.json"
timeout -k 2 20 bash .claude/hooks/check-bash-length.sh < "$BL/payload.json" > /dev/null 2>&1
if [[ $? == 0 ]]; then
    ok "check-bash-length: an unparseable long payload fails open"
else
    bad "check-bash-length: an unparseable long payload was refused"
fi
rm -rf "$BL"
if "$HPY" -c '
import json, sys
d = json.load(open(".claude/settings.json", encoding="utf-8"))
ok = any(g.get("matcher") == "Bash" and h["command"].endswith("/.claude/hooks/check-bash-length.sh")
         and h.get("timeout") for g in d["hooks"].get("PreToolUse", []) for h in g["hooks"])
sys.exit(0 if ok else 1)
'; then
    ok "settings.json registers check-bash-length.sh for PreToolUse on Bash with a timeout"
else
    bad "settings.json does not register check-bash-length.sh for PreToolUse on Bash with a timeout"
fi

# ---------------------------------------------------------------------------
head2 "7m. check-moduledata-validation fails open on a validator crash and says so, and still denies on findings"
# validate_moduledata.py exits 1 for ERROR findings, and Python exits 1 for an uncaught exception too,
# so a validator bug used to DENY the commit with a bare status. entry() now turns a crash into exit 3,
# and the hook allows it, with the traceback beside the tool result (PreToolUse additionalContext: an
# allow's stderr reaches no one). The stub imports the real validator and makes main() raise, so the
# whole chain is under test, not a mock of it. A sandbox repo stages one ModuleData file.
VM_REPO="$SANDBOX/vm-repo"
mkdir -p "$VM_REPO/tools" "$VM_REPO/Main/_Module/ModuleData"
git -C "$VM_REPO" init -q 2>/dev/null
printf '<Items />\n' > "$VM_REPO/Main/_Module/ModuleData/x.xml"
git -C "$VM_REPO" add Main/_Module/ModuleData/x.xml 2>/dev/null
VM_TOOLS=$(cygpath -m "$REPO/tools" 2>/dev/null || echo "$REPO/tools")
cat > "$VM_REPO/tools/validate_moduledata.py" <<STUB
import sys
sys.path.insert(0, r"$VM_TOOLS")
import validate_moduledata as vm
def boom():
    raise RuntimeError("stub validator crash")
vm.main = boom
sys.exit(vm.entry())
STUB
vm_run() {  # stdin: the payload; prints the hook's answer
    CLAUDE_PROJECT_DIR="$VM_REPO" timeout -k 2 30 bash "$REPO/.claude/hooks/check-moduledata-validation.sh" 2>/dev/null
}
VM_PAYLOAD=$(pre_payload Bash 'git commit -m "data: v0.0.0 - stub"')
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_VERDICT=$(printf '%s' "$VM_OUT" | "$HPY" -c '
import json, sys
try:
    d = json.loads(sys.stdin.read() or "{}")
except Exception:
    print("invalid"); sys.exit()
h = d.get("hookSpecificOutput", {}) if isinstance(d, dict) else {}
if h.get("permissionDecision") == "deny":
    print("deny")
elif "stub validator crash" in h.get("additionalContext", "") and "Traceback" in h.get("additionalContext", ""):
    print("allow-with-traceback")
else:
    print("allow-silent")')
case "$VM_VERDICT" in
    allow-with-traceback) ok "a validator crash (exit 3) allows the commit and carries the traceback in additionalContext" ;;
    deny)                 bad "a validator crash DENIED the commit: a hook's own fault must fail open" ;;
    *)                    bad "a validator crash was $VM_VERDICT, expected allow-with-traceback: $(printf '%s' "$VM_OUT" | head -c 200)" ;;
esac
# Control: a genuine findings exit (1) still denies.
printf 'import sys\nprint("BROKEN_ITEM_REF stub")\nsys.exit(1)\n' > "$VM_REPO/tools/validate_moduledata.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
if [[ "$(decision_of "$VM_OUT")" == deny ]]; then
    ok "a validator findings exit (1) still denies the commit"
else
    bad "a validator findings exit (1) no longer denies: $(printf '%s' "$VM_OUT" | head -c 200)"
fi
# An exit 1 with nothing to quote: the validator died while it loaded. Allow, and say so.
printf 'import sys\nsys.exit(1)\n' > "$VM_REPO/tools/validate_moduledata.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
[[ "$VM_OUT" != *permissionDecision* ]] && grep -q 'UNCHECKED' <<< "$VM_OUT" && grep -q 'additionalContext' <<< "$VM_OUT" \
    && ok "a validator exit 1 with no findings allows the commit and says UNCHECKED" \
    || bad "a validator exit 1 with no findings: $(printf '%s' "$VM_OUT" | head -c 200)"
# Exit 0 (clean) answers {}: only a findings exit 1 blocks. Exit 2 (no install, no ModuleData, a usage
# error) allows the commit but says UNCHECKED with the stderr tail, so a renamed flag cannot turn the
# gate off without a word (#623, the maintainer's decision A). A plain exit 3 with no traceback still
# says CRASHED (#623 asked for every exit code to be pinned).
printf 'import sys\nsys.exit(0)\n' > "$VM_REPO/tools/generate_career_kits.py"
printf 'import sys\nsys.exit(0)\n' > "$VM_REPO/tools/validate_moduledata.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
[[ "$VM_OUT" == '{}' ]] \
    && ok "a validator exit 0 allows the commit with {}" \
    || bad "a validator exit 0: $(printf '%s' "$VM_OUT" | head -c 200)"
vm_says() {  # $1 the hook's answer, then ASCII needles: ok when it parses, decides nothing and its note holds each
    "$HPY" -c '
import json, sys
try:
    d = json.loads(sys.argv[1] or "{}")
except Exception:
    print("invalid JSON"); sys.exit()
h = d.get("hookSpecificOutput", {}) if isinstance(d, dict) else {}
miss = [n for n in sys.argv[2:] if n not in h.get("additionalContext", "")]
print(h["permissionDecision"] if "permissionDecision" in h else ("missing %r" % miss if miss else "ok"))' "$@"
}
printf 'import sys\nsys.stderr.write("usage: unrecognized arguments: --code\\n")\nsys.exit(2)\n' > "$VM_REPO/tools/validate_moduledata.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_SAYS=$(vm_says "$VM_OUT" 'exited 2' 'UNCHECKED' 'unrecognized arguments')
[[ "$VM_SAYS" == ok ]] && ok "a validator exit 2 allows the commit and says UNCHECKED with its stderr" \
    || bad "a validator exit 2: $VM_SAYS: $(printf '%s' "$VM_OUT" | head -c 200)"
# The tail goes out as JSON: a quote, a backslash and non-ASCII must round-trip, and a byte that is not
# UTF-8 must not turn the note into a silent {} (#623 decision A review, F2).
cat > "$VM_REPO/tools/validate_moduledata.py" <<'STUB'
import sys
sys.stderr.buffer.write('C:\\a\\"q" \u00e9 \u2014 end\n'.encode("utf-8"))
sys.exit(2)
STUB
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_RT=$(printf '%s' "$VM_OUT" | "$HPY" -c '
import json, sys
try:
    h = json.loads(sys.stdin.read() or "{}").get("hookSpecificOutput", {})
except Exception:
    print("invalid JSON"); sys.exit()
print("ok" if "C:\\a\\\"q\" \u00e9 \u2014 end" in h.get("additionalContext", "") and "permissionDecision" not in h else "no")')
[[ "$VM_RT" == ok ]] && ok "a validator exit 2 note carries quotes, backslashes and non-ASCII from stderr as valid JSON" \
    || bad "a validator exit 2 with quotes in stderr: $VM_RT: $(printf '%s' "$VM_OUT" | head -c 200)"
cat > "$VM_REPO/tools/validate_moduledata.py" <<'STUB'
import sys
sys.stderr.buffer.write(b"bad \x81\x8d bytes\n")
sys.exit(2)
STUB
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_SAYS=$(vm_says "$VM_OUT" 'exited 2' 'UNCHECKED')
[[ "$VM_SAYS" == ok ]] && ok "a validator exit 2 with stderr that is not UTF-8 still says UNCHECKED" \
    || bad "a validator exit 2 with stderr that is not UTF-8: $VM_SAYS: $(printf '%s' "$VM_OUT" | head -c 200)"
# The no-install exit 2 opens a long stderr with its cause and ends in SKIPPED notices: the cause must
# reach the note, not only the tail (F3).
cat > "$VM_REPO/tools/validate_moduledata.py" <<'STUB'
import sys
sys.stderr.write("Loaded 3 schemas:\nWARNING: Bannerlord Modules folder not found: X:\\none\n")
for i in range(12):
    sys.stderr.write("WARNING: CODE_%d SKIPPED: needs the install.\n" % i)
sys.exit(2)
STUB
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_SAYS=$(vm_says "$VM_OUT" 'exited 2' 'Bannerlord Modules folder not found' 'CODE_11 SKIPPED')
[[ "$VM_SAYS" == ok ]] && ok "a validator exit 2 from a missing install names the cause above the tail" \
    || bad "a validator exit 2 from a missing install: $VM_SAYS: $(printf '%s' "$VM_OUT" | head -c 200)"
# The exit 2 branch ends the hook before the kit note below it: a kit tool that cannot judge is named
# here too (F1), and kit drift still denies, since it sets RC to 1 first.
printf 'import sys\nsys.exit(2)\n' > "$VM_REPO/tools/validate_moduledata.py"
printf 'raise RuntimeError("kit broke")\n' > "$VM_REPO/tools/generate_career_kits.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
VM_SAYS=$(vm_says "$VM_OUT" 'exited 2' 'generate_career_kits.py --verify could not judge')
[[ "$VM_SAYS" == ok ]] && ok "a validator exit 2 with a kit tool that cannot judge names both" \
    || bad "a validator exit 2 with a kit tool that cannot judge: $VM_SAYS: $(printf '%s' "$VM_OUT" | head -c 200)"
printf 'import sys\nprint("kit drift")\nsys.exit(1)\n' > "$VM_REPO/tools/generate_career_kits.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
[[ "$(decision_of "$VM_OUT")" == deny ]] \
    && ok "career kit drift still denies the commit when the validator exits 2" \
    || bad "career kit drift with a validator exit 2 no longer denies: $(printf '%s' "$VM_OUT" | head -c 200)"
printf 'import sys\nsys.exit(0)\n' > "$VM_REPO/tools/generate_career_kits.py"
printf 'import sys\nsys.stderr.write("plain crash\\n")\nsys.exit(3)\n' > "$VM_REPO/tools/validate_moduledata.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
[[ "$VM_OUT" != *permissionDecision* ]] && grep -q 'CRASHED' <<< "$VM_OUT" && grep -q 'additionalContext' <<< "$VM_OUT" \
    && ok "a validator exit 3 allows the commit and says CRASHED" \
    || bad "a validator exit 3: $(printf '%s' "$VM_OUT" | head -c 200)"
# The career kit tool: a crash is no drift, and it is not silent; real drift still denies.
printf 'import sys\nsys.exit(0)\n' > "$VM_REPO/tools/validate_moduledata.py"
for kit in 'raise RuntimeError("kit broke")' 'import sys; sys.exit(3)' 'def ('; do
    printf '%s\n' "$kit" > "$VM_REPO/tools/generate_career_kits.py"
    VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
    [[ "$VM_OUT" != *permissionDecision* ]] && grep -q 'generate_career_kits' <<< "$VM_OUT" && grep -q 'UNCHECKED' <<< "$VM_OUT" \
        && ok "a career kit tool that cannot judge ($kit) allows the commit and says UNCHECKED" \
        || bad "a career kit tool that cannot judge ($kit): $(printf '%s' "$VM_OUT" | head -c 200)"
done
printf 'import sys\nprint("kit drift")\nsys.exit(1)\n' > "$VM_REPO/tools/generate_career_kits.py"
VM_OUT=$(printf '%s' "$VM_PAYLOAD" | vm_run)
[[ "$(decision_of "$VM_OUT")" == deny ]] \
    && ok "career kit drift still denies the commit" \
    || bad "career kit drift no longer denies: $(printf '%s' "$VM_OUT" | head -c 200)"
rm -rf "$VM_REPO"

# ---------------------------------------------------------------------------
head2 "7n. session-start.sh re-surfaces recent Dead ends after a compaction, and only then (#998)"
# SessionStart is the only compact-time hook whose stdout reaches Claude. A sandbox project dir and
# HOME hold a run folder and a memory card; a file older than two days must not print.
DE_P="$SANDBOX/de-proj"
DE_H="$SANDBOX/de-home"
mkdir -p "$DE_P/plans/_audit/x" "$DE_P/plans/_audit/old" "$DE_H/.claude/projects/e--repos-de-proj/memory/features"
printf '# Run\n\n## Status\nrunning\n\n## Dead ends\n- tried the cache hook, it fails open (evidence/a.txt)\n\n## Next\ngo\n' > "$DE_P/plans/_audit/x/PROGRESS.md"
printf '# Old\n\n## Dead ends\n- ancient approach\n' > "$DE_P/plans/_audit/old/PROGRESS.md"
touch -d '5 days ago' "$DE_P/plans/_audit/old/PROGRESS.md"
printf '# Card\n\n**Dead ends:** tried a global patch, the model slot is single\n\n## Next\nx\n' > "$DE_H/.claude/projects/e--repos-de-proj/memory/features/card.md"
de_run() {  # $1 the source, $2 an agent id (a compaction inside a subagent); stdout of session-start.sh
    printf '{"source":"%s"%s}' "$1" "${2:+,\"agent_id\":\"$2\"}" | CLAUDE_PROJECT_DIR="$DE_P" HOME="$DE_H" timeout -k 2 10 \
        bash "$REPO/.claude/hooks/session-start.sh" 2>/dev/null
}
DE_T0=$SECONDS
DE_OUT=$(de_run compact)
DE_SECS=$((SECONDS - DE_T0))
if grep -q 'plans/_audit/x/PROGRESS.md: - tried the cache hook' <<< "$DE_OUT"; then
    ok "compact: a fresh run folder's Dead ends line is printed"
else
    bad "compact: a fresh PROGRESS.md Dead ends line was not printed: $(printf '%s' "$DE_OUT" | head -c 200)"
fi
if grep -q 'ancient approach' <<< "$DE_OUT"; then
    bad "compact: a Dead ends line in a 5-day-old file was printed"
else
    ok "compact: a 5-day-old file prints nothing"
fi
if grep -q 'card.md: \*\*Dead ends:\*\* tried a global patch' <<< "$DE_OUT"; then
    ok "compact: a memory card's bold Dead ends line is printed"
else
    bad "compact: the memory card's Dead ends line was not printed: $(printf '%s' "$DE_OUT" | head -c 200)"
fi
if grep -q 'go$\|running' <<< "$DE_OUT"; then
    bad "compact: lines outside the Dead ends section were printed"
else
    ok "compact: only the Dead ends section is printed"
fi
if (( DE_SECS < 2 )); then
    ok "compact: finished in ${DE_SECS} s (under 2 s)"
else
    bad "compact: took ${DE_SECS} s (limit 2 s)"
fi
# A subagent's compaction gets nothing: the cards are the main sessions', mostly of other jobs, and the
# main session holds the claims (harness retro 2026-12-02, P4). Its payload carries agent_id.
DE_OUT=$(de_run compact a1b2c3)
if [[ -z "$DE_OUT" ]]; then
    ok "compact: a subagent's compaction prints nothing"
else
    bad "compact: a subagent's compaction printed: ${DE_OUT:0:200}"
fi
# Over 10,000 characters the harness keeps the output in a file and passes a 2 KB preview, so one long
# line is cut and the whole list stops at a budget that leaves room for the claims.
"$HPY" -c 'import sys
with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
    f.write("# Long\n\n## Dead ends\n- LONGHEAD " + "x" * 600 + " LONGTAIL\n")
    f.writelines("- line %02d %s\n" % (i, "y" * 190) for i in range(60))' "$DE_H/.claude/projects/e--repos-de-proj/memory/features/long.md"
DE_OUT=$(de_run compact)
if [[ "$DE_OUT" == *LONGHEAD* && "$DE_OUT" != *LONGTAIL* ]]; then
    ok "compact: a long Dead ends line is cut"
else
    bad "compact: a 600-character Dead ends line was not cut: ${DE_OUT:0:200}"
fi
if (( ${#DE_OUT} > 1000 && ${#DE_OUT} < 6200 )); then
    ok "compact: 60 long Dead ends lines print ${#DE_OUT} characters (under 6,200)"
else
    bad "compact: 60 long Dead ends lines printed ${#DE_OUT} characters (want 1,000 to 6,200)"
fi
DE_OUT=$(de_run startup)
if grep -q 'Dead ends' <<< "$DE_OUT"; then
    bad "startup: printed Dead ends text, so the startup output changed shape"
elif grep -q '=== TAOM Session Context ===' <<< "$DE_OUT"; then
    ok "startup: the usual context block, no Dead ends text"
else
    bad "startup: printed no context block: $(printf '%s' "$DE_OUT" | head -c 200)"
fi
if [[ -z "$(de_run resume)" ]]; then
    ok "resume: nothing printed"
else
    bad "resume: printed output"
fi
rm -rf "$DE_P" "$DE_H"

# No size line for MEMORY.md at the start: it printed in every session for three retros while the index
# grew, and its own tool found nothing to delete (harness retro 2026-12-02, P5). The retro report and
# tools/context_budget_scan.sh still give the numbers.
MB_H="$SANDBOX/mb-home"
# A session in a sibling worktree loads the main checkout's memory, so both read that folder.
MB_M="$SANDBOX/mb-main"
MB_W="$SANDBOX/mb-sibling"
mkdir -p "$MB_H/.claude/projects/e--repos-mb-main/memory/features" "$MB_H/.claude/projects/e--repos-mb-main--worktrees-x/memory"
git init -q "$MB_M" \
    && git -C "$MB_M" -c user.name=t -c user.email=t@t commit -q --allow-empty -m base \
    && git -C "$MB_M" worktree add -q "$MB_W"
mb_sibling() {  # $1 the source
    printf '{"source":"%s"}' "$1" | CLAUDE_PROJECT_DIR="$MB_W" HOME="$MB_H" timeout -k 2 10 \
        bash "$REPO/.claude/hooks/session-start.sh" 2>/dev/null
}
"$HPY" -c 'import sys; open(sys.argv[1], "wb").write(b"x" * 5000 + b"\n")' "$MB_H/.claude/projects/e--repos-mb-main/memory/MEMORY.md"
grep -q 'MEMORY.md is' <<< "$(mb_sibling startup)" \
    && bad "session-start printed a MEMORY.md size line" \
    || ok "session-start prints no MEMORY.md size line"
printf '**Dead ends:** the sibling read the main card\n' > "$MB_H/.claude/projects/e--repos-mb-main/memory/features/card.md"
grep -q 'the sibling read the main card' <<< "$(mb_sibling compact)" \
    && ok "compact: a sibling worktree prints the main checkout's Dead ends" \
    || bad "compact: a sibling worktree missed the main checkout's Dead ends"
printf '**Dead ends:** a card of another project\n' > "$MB_H/.claude/projects/e--repos-mb-main--worktrees-x/memory/card.md"
mkdir -p "$MB_H/.claude/projects/e--repos-mb-main--worktrees-x/memory/features"
printf '**Dead ends:** a card of another project\n' > "$MB_H/.claude/projects/e--repos-mb-main--worktrees-x/memory/features/card.md"
grep -q 'a card of another project' <<< "$(mb_sibling compact)" \
    && bad "session-start read the memory of a project that only contains the name" \
    || ok "session-start reads only the project named for the main checkout"
rm -rf "$MB_H" "$MB_M" "$MB_W"

# The Armory drift banner prints once per drift state, not in every session (harness retro 2026-11-25,
# P3: 33 sessions printed it in a week and 3 ran the audit; /game-run now checks the drift before a
# battle). $AD_G is a game folder whose Armory holds one _geo pack newer than the catalogue of the
# project $AD_P. The stamp .claude/logs/.armory-drift-printed holds the pack the banner named.
AD_P="$SANDBOX/ad-proj"; AD_H="$SANDBOX/ad-home"; AD_G="$SANDBOX/ad-game"
AD_A="$AD_G/Modules/LOTRLOME_Armory/Assets"
AD_CAT="$AD_P/docs/reference/armory-catalogue/catalogue.tsv"
AD_STAMP="$AD_P/.claude/logs/.armory-drift-printed"
mkdir -p "$AD_P/docs/reference/armory-catalogue" "$AD_H" "$AD_G/bin/Win64_Shipping_Client" "$AD_A/a"
printf '<Version><Singleplayer Value="v1.5.7.0"/></Version>\n' > "$AD_G/bin/Win64_Shipping_Client/Version.xml"
printf 'id\tpack\n' > "$AD_CAT"; touch -d '30 days ago' "$AD_CAT"
printf 'x' > "$AD_A/a/one_geo.tpac"; touch -d '20 days ago' "$AD_A/a/one_geo.tpac"
ad_run() {  # stdout of session-start.sh at startup, in the sandbox project with the sandbox game folder
    printf '{"source":"startup"}' | CLAUDE_PROJECT_DIR="$AD_P" HOME="$AD_H" BANNERLORD_GAME_DIR="$AD_G" timeout -k 2 10 \
        bash "$REPO/.claude/hooks/session-start.sh" 2>/dev/null
}
ad_is() {  # $1 banner|quiet, $2 label, $3 the pack name a banner must hold
    local out rc
    out=$(ad_run)
    rc=$?
    # A hook that dies prints no banner either, so a quiet row must see the hook end well.
    if (( rc != 0 )); then
        bad "session-start exited $rc $2"
    elif [[ "$1" == banner ]]; then
        if grep -q 'ARMORY ART DRIFT' <<< "$out" && grep -qF "${3:-ARMORY ART DRIFT}" <<< "$out"; then
            ok "session-start prints the Armory drift banner $2"
        else
            bad "session-start printed no Armory drift banner $2${3:+ naming $3}: $(grep -i -A1 'armory' <<< "$out" | head -c 200)"
        fi
    elif grep -q 'ARMORY ART DRIFT' <<< "$out"; then
        bad "session-start printed the Armory drift banner $2"
    else
        ok "session-start holds the Armory drift banner back $2"
    fi
}
ad_is banner "for a _geo pack newer than the catalogue" "a/one_geo.tpac"
[[ "$(cat "$AD_STAMP" 2>/dev/null)" == "a/one_geo.tpac" ]] && ok "the Armory drift stamp holds the pack the banner named" \
    || bad "the Armory drift stamp holds '$(head -c 80 "$AD_STAMP" 2>/dev/null)', expected a/one_geo.tpac"
ad_is quiet "in the next session, for the same pack"
rm -f "$AD_A/a/one_geo.tpac"; printf 'x' > "$AD_A/a/two_geo.tpac"; touch -d '20 days ago' "$AD_A/a/two_geo.tpac"
ad_is banner "again for another pack" "a/two_geo.tpac"
ad_is quiet "after that, for that pack"
# The catalogue (30 days old) is older than the stamp here, so only the stamp's age can print it.
touch -d '8 days ago' "$AD_STAMP"
ad_is banner "again once the stamp is seven days old" "a/two_geo.tpac"
# A catalogue rebuilt after the stamp is a new state: the same pack, saved again later, is told again.
touch -d '10 minutes ago' "$AD_STAMP"; touch -d '5 minutes ago' "$AD_CAT"; touch -d '1 minute ago' "$AD_A/a/two_geo.tpac"
ad_is banner "again when the catalogue was rebuilt after the stamp" "a/two_geo.tpac"
touch "$AD_CAT"
ad_is quiet "when no pack is newer than the catalogue"
[[ ! -e "$AD_STAMP" ]] && ok "a session that finds no Armory drift deletes the stamp" \
    || bad "the Armory drift stamp survived a session with no drift, so the next drift would be held back"
# Never silent: without the Armory folder the session is told that the check did not run.
rm -rf "$AD_G/Modules"
grep -q 'Armory art drift UNCHECKED' <<< "$(ad_run)" && ok "session-start says the Armory drift is unchecked when the Armory folder is missing" \
    || bad "session-start printed no UNCHECKED note for a missing Armory folder"
rm -rf "$AD_P" "$AD_H" "$AD_G"

# In a linked worktree git wrote the catalogue with the time of the checkout, so "no pack is newer"
# proves nothing there: a new worktree said "no drift" while the main checkout showed it (deep review
# 2026-11-25, F1). The banner is a file-time hint, so there it says unchecked and names the exact
# check; a pack that IS newer than the catalogue file is drift in a worktree too. $AF_P is a checkout
# whose .git is a file, as in a linked worktree. No git runs.
AF_P="$SANDBOX/af-proj"; AF_H="$SANDBOX/af-home"; AF_G="$SANDBOX/af-game"
AF_A="$AF_G/Modules/LOTRLOME_Armory/Assets"
AF_CAT="$AF_P/docs/reference/armory-catalogue/catalogue.tsv"
AF_STAMP="$AF_P/.claude/logs/.armory-drift-printed"
mkdir -p "$AF_P/docs/reference/armory-catalogue" "$AF_P/.claude/logs" "$AF_H" "$AF_G/bin/Win64_Shipping_Client" "$AF_A/a"
printf '<Version><Singleplayer Value="v1.5.7.0"/></Version>\n' > "$AF_G/bin/Win64_Shipping_Client/Version.xml"
printf 'gitdir: /nowhere/.git/worktrees/af\n' > "$AF_P/.git"
printf 'id\tpack\n' > "$AF_CAT"
printf 'x' > "$AF_A/a/old_geo.tpac"; touch -d '20 days ago' "$AF_A/a/old_geo.tpac"
af_out() {  # stdout of session-start.sh at startup in the linked-worktree sandbox
    printf '{"source":"startup"}' | CLAUDE_PROJECT_DIR="$AF_P" HOME="$AF_H" BANNERLORD_GAME_DIR="$AF_G" timeout -k 2 10 \
        bash "$REPO/.claude/hooks/session-start.sh" 2>/dev/null
}
printf 'a/earlier_geo.tpac\n' > "$AF_STAMP"
AF_OUT=$(af_out)
if grep -q 'Armory art drift UNCHECKED' <<< "$AF_OUT" && grep -qF 'generate_armory_catalogue.py --check' <<< "$AF_OUT" \
        && ! grep -q 'ARMORY ART DRIFT' <<< "$AF_OUT"; then
    ok "session-start says the Armory drift is unchecked in a linked worktree where no pack is newer than the catalogue file, and names the exact check"
else
    bad "session-start in a linked worktree with no newer pack: expected an UNCHECKED note that names the --check command and no banner, got: $(grep -i -A1 'armory' <<< "$AF_OUT" | head -c 240)"
fi
[[ "$(cat "$AF_STAMP" 2>/dev/null)" == "a/earlier_geo.tpac" ]] && ok "an unchecked session leaves the Armory drift stamp alone" \
    || bad "an unchecked session in a linked worktree changed or deleted the Armory drift stamp, as if it had seen no drift"
touch -d '2 days ago' "$AF_CAT"
printf 'x' > "$AF_A/a/new_geo.tpac"; touch -d '1 day ago' "$AF_A/a/new_geo.tpac"
AF_OUT=$(af_out)
if grep -q 'ARMORY ART DRIFT' <<< "$AF_OUT" && grep -qF 'a/new_geo.tpac' <<< "$AF_OUT" && ! grep -q 'Armory art drift UNCHECKED' <<< "$AF_OUT"; then
    ok "session-start prints the Armory drift banner in a linked worktree for a pack newer than the catalogue file"
else
    bad "session-start in a linked worktree printed no banner for a pack newer than the catalogue file: $(grep -i -A1 'armory' <<< "$AF_OUT" | head -c 240)"
fi
rm -rf "$AF_P" "$AF_H" "$AF_G"

# ---------------------------------------------------------------------------
head2 "7o. the verification reminder judges the session's own edits; a file two sessions edit is noted (#1138)"
# check-verification-evidence.sh judged every dirty *.cs in the tree against one shared build marker,
# so 16 of 32 Stop blocks in one retro week named another session's C# (harness-retro-2026-11-10 P1).
# record-session-edit.sh now keeps a ledger per session id (.claude/logs/sessions/<id>.edits),
# mark-verification-run.sh touches <id>.verified, and the Stop hook judges the ledger's own C# first,
# then C# that no ledger holds.
# A payload with no session id keeps the tree-wide check. Every step runs the real hooks.
# The reminder for C# no ledger holds (branch 1b) runs only in a linked worktree, which has one owner; the
# shared main checkout skips it (harness retro 2026-11-17, P1). $LR_MAIN is that main checkout, and $LR a
# linked worktree of it, so every row below that expects 1b runs where 1b applies.
LR_MAIN="$SANDBOX/ledger-main"
LR="$SANDBOX/ledger-repo"
LL="$LR/.claude/logs/sessions"
mkdir -p "$LR_MAIN/Main" "$LR_MAIN/.claude/logs"
git -C "$LR_MAIN" init -q 2>/dev/null
printf 'class Foo {}\n' > "$LR_MAIN/Main/Foo.cs"
printf 'class Bar {}\n' > "$LR_MAIN/Main/Bar.cs"
git -C "$LR_MAIN" add Main 2>/dev/null
git -C "$LR_MAIN" -c user.name=t -c user.email=t@example.invalid commit -qm init 2>/dev/null
git -C "$LR_MAIN" branch -M bannerlord-1.5.x 2>/dev/null
git -C "$LR_MAIN" worktree add -q --detach "$LR" 2>/dev/null
mkdir -p "$LR/.claude/logs"
LR_M=$(cygpath -m "$LR" 2>/dev/null || echo "$LR")
lr_pl() {  # $1 session id, $2 file_path, $3 JSON object merged in (a null value drops the key): an Edit payload
    "$HPY" -c 'import json, sys
d = {"session_id": sys.argv[1], "hook_event_name": "PostToolUse", "tool_name": "Edit",
     "tool_input": {"file_path": sys.argv[2], "old_string": "a", "new_string": "b"}}
d.update(json.loads(sys.argv[3] or "{}"))
print(json.dumps({k: v for k, v in d.items() if v is not None}))' "$1" "$2" "${3:-}"
}
lr_rec() {  # $1 payload, $2 project dir (default $LR): the recorder's stdout; rc and stderr in the sandbox
    printf '%s' "$1" | CLAUDE_PROJECT_DIR="${2:-$LR}" timeout -k 2 10 bash "$REPO/.claude/hooks/record-session-edit.sh" 2>"$SANDBOX/lr.err"
    echo "$?" > "$SANDBOX/lr.rc"
}
lr_build() {  # $1 session id: a dotnet test through the real marker writer
    "$HPY" -c 'import json, sys; print(json.dumps({"session_id": sys.argv[1], "tool_name": "Bash", "tool_input": {"command": "dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="}, "hook_event_name": "PostToolUse"}))' "$1" \
        | CLAUDE_PROJECT_DIR="$LR" timeout -k 2 10 bash "$REPO/.claude/hooks/mark-verification-run.sh" >/dev/null 2>&1
}
lr_stop_pl() { printf '{"hook_event_name":"Stop","session_id":"%s","stop_hook_active":false}' "$1"; }
LR_NOSID='{"hook_event_name":"Stop","stop_hook_active":false}'
lr_expect() {  # $1 Stop payload, $2 block|silent, $3 label, $4 text the reason must hold, $5 ERE it must not match
    local out rc got reason
    out=$(printf '%s' "$1" | CLAUDE_PROJECT_DIR="$LR" timeout -k 2 10 bash "$REPO/.claude/hooks/check-verification-evidence.sh" 2>"$SANDBOX/lr.err")
    rc=$?
    got=$(stop_shape "$out")
    reason=$(printf '%s' "$out" | "$HPY" -c 'import json, sys
try: print(json.loads(sys.stdin.read()).get("reason", ""))
except Exception: pass' 2>/dev/null)
    if [[ "$got" != "$2" || $rc != 0 || -s "$SANDBOX/lr.err" ]]; then
        bad "check-verification-evidence: expected $2 ($3), got '$got', rc $rc, stderr: $(head -c 100 "$SANDBOX/lr.err" 2>/dev/null)"
    elif [[ -n "${4:-}" && "$reason" != *"$4"* ]]; then
        bad "check-verification-evidence ($3): the reason does not name '$4': ${reason:0:200}"
    elif [[ -n "${5:-}" && "$reason" =~ $5 ]]; then
        bad "check-verification-evidence ($3): the reason matches '$5': ${reason:0:200}"
    else
        ok "check-verification-evidence $3"
    fi
}
LR_NOW=$(date +%s)
lr_dirty() {  # $1 file under Main, $2 text: a dirty edit whose mtime is ahead of any marker
    printf '%s\n' "$2" > "$LR/Main/$1"
    touch -d "@$(( $(date +%s) + 3 ))" "$LR/Main/$1"
}
lr_dirty Bar.cs 'class Bar { int u; }'
lr_rec "$(lr_pl u "$LR_M/Main/Bar.cs")" >/dev/null
[[ -f "$LL/u.edits" ]] && ok "record-session-edit writes the session's ledger" \
    || bad "record-session-edit wrote no $LL/u.edits for session u"
lr_expect "$(lr_stop_pl t)" silent "is silent for a session that never edited the dirty C# of another session"
lr_dirty Foo.cs 'class Foo { int t; }'
lr_rec "$(lr_pl t "$LR_M/Main/Foo.cs")" >/dev/null
lr_expect "$(lr_stop_pl t)" block "reminds a session for its own dirty C#, and names only its own file" "Foo.cs" 'Bar\.cs|another session'
lr_expect "$(lr_stop_pl u)" block "reminds a second session for its own file: the first session's reminder does not mute it" "Bar.cs" 'Foo\.cs'
lr_expect "$(lr_stop_pl t)" silent "mutes a session after one reminder"
[[ -f "$LL/t.reminded" && -f "$LL/u.reminded" ]] && ok "each session keeps its own streak marker" \
    || bad "expected the streak markers t.reminded and u.reminded under $LL: $(ls -A "$LL" 2>/dev/null | tr '\n' ' ')"
[[ ! -e "$LR/.claude/logs/.verification-reminded" ]] && ok "the session path leaves the tree-wide streak marker alone" \
    || bad "the session path wrote the tree-wide .verification-reminded"
# Both files predate u's build, so the tree-wide .verification-ran it also touches is newer than
# t's Foo.cs: only t's own missing .verified keeps t's reminder alive below.
touch -d "@$((LR_NOW - 10))" "$LR/Main/Bar.cs" "$LR/Main/Foo.cs"
lr_build u
[[ -f "$LL/u.verified" ]] && ok "mark-verification-run touches the session's .verified marker" \
    || bad "mark-verification-run wrote no $LL/u.verified for session u"
lr_expect "$(lr_stop_pl u)" silent "is silent for a session once its own build ran"
[[ ! -e "$LL/u.reminded" ]] && ok "a session's streak marker clears once its build ran" \
    || bad "u.reminded survived u's build: u's next streak stays muted"
[[ -f "$LL/t.reminded" ]] && ok "another session's build leaves this session's streak open" \
    || bad "u's build cleared t.reminded, so u's build muted t"
rm -f "$LL/t.reminded"
lr_expect "$(lr_stop_pl t)" block "still reminds a session after another session's build" "Foo.cs"
touch -d "@$((LR_NOW - 10))" "$LR/Main/Foo.cs"
lr_build t
lr_expect "$(lr_stop_pl t)" silent "is silent for a session once its own build ran after its edit"
git -C "$LR" checkout -q -- Main/Foo.cs Main/Bar.cs
lr_dirty Foo.cs 'class Foo { int v; }'
git -C "$LR" checkout -q -- Main/Foo.cs
lr_expect "$(lr_stop_pl t)" silent "is silent when the session's edit was reverted"
lr_dirty Foo.cs 'class Foo { int w; }'
lr_expect "$LR_NOSID" block "keeps the tree-wide check for a payload with no session id" "another session"
[[ -f "$LR/.claude/logs/.verification-reminded" ]] && ok "the no-session fallback keeps the tree-wide streak marker" \
    || bad "the no-session fallback wrote no .verification-reminded"
git -C "$LR" checkout -q -- Main/Foo.cs
# A Windows path arrives with JSON-doubled backslashes, maybe in another case; NTFS ignores case,
# so the ledger stores / separators and every comparison folds case.
lr_dirty Bar.cs 'class Bar { int w; }'
LR_W=$(cygpath -w "$LR" 2>/dev/null || echo "$LR")
LR_WL="${LR_W,,}"
if [[ -e "${LR_M,,}/main/bar.cs" ]]; then
    lr_rec "$(lr_pl w "${LR_WL//\//\\}\\main\\bar.cs")" >/dev/null
    if [[ -f "$LL/w.edits" ]] && ! grep -q '\\' "$LL/w.edits"; then
        ok "record-session-edit stores a backslash path with / separators"
    else
        bad "record-session-edit kept a backslash or wrote nothing: $(head -c 200 "$LL/w.edits" 2>/dev/null)"
    fi
    lr_expect "$(lr_stop_pl w)" block "reminds for an edit recorded as a lower-case Windows backslash path" "bar.cs"
else
    echo "  note: this file system is case-sensitive, so the case-folded path row is SKIPPED (not passed)"
fi
# A \u escape in the path takes the Python parse (D40), never a skip.
printf '{"session_id":"x","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s/Main/\\u0042ar.cs"}}' "$LR_M" > "$SANDBOX/lr-u.json"
lr_rec "$(cat "$SANDBOX/lr-u.json")" >/dev/null
if grep -q '/Main/Bar\.cs$' "$LL/x.edits" 2>/dev/null; then
    ok "record-session-edit decodes a \\u-escaped path"
else
    bad "record-session-edit did not record the \\u-escaped path as Main/Bar.cs: $(head -c 200 "$LL/x.edits" 2>/dev/null)"
fi
lr_expect "$(lr_stop_pl x)" block "reminds for an edit whose path arrived \\u-escaped" "Bar.cs"
# An escaped backslash before a lower-case u (C:\\proj\\units) is no \u escape: with no Python the
# path is still recorded. _pybin.sh takes the settings.json TAOM_PYBIN pin before PATH, so both go.
printf '%s' "$(lr_pl nopy 'C:\proj\units\U.cs')" \
    | TAOM_PYBIN=/nonexistent PATH=/usr/bin:/bin CLAUDE_PROJECT_DIR="$LR" timeout -k 2 10 bash "$REPO/.claude/hooks/record-session-edit.sh" >/dev/null 2>&1
if grep -q $'\tC:/proj/units/U.cs$' "$LL/nopy.edits" 2>/dev/null; then
    ok "record-session-edit records a path holding \\\\u with no interpreter"
else
    bad "record-session-edit needed Python for C:\\proj\\units\\U.cs, or dropped it: $(head -c 200 "$LL/nopy.edits" 2>/dev/null)"
fi
rm -f "$LL/nopy.edits"
# A subagent's payload carries its parent's session_id plus agent_id and agent_type.
lr_rec "$(lr_pl p "$LR_M/Main/Bar.cs" '{"agent_id":"a7c1","agent_type":"implementer"}')" >/dev/null
[[ -f "$LL/p.edits" && ! -e "$LL/a7c1.edits" ]] && ok "a subagent's edit is recorded under the parent session id" \
    || bad "a subagent payload was not recorded under its session_id p: $(ls -A "$LL" 2>/dev/null | tr '\n' ' ')"
lr_expect "$(lr_stop_pl p)" block "reminds the parent session for its subagent's edit" "Bar.cs"
git -C "$LR" checkout -q -- Main/Bar.cs
# A new feature folder: git 2.55 matches no icase pathspec two or more levels inside an untracked
# folder, so the session's own edit there must still be found as its own, after a build.
lr_build n
mkdir -p "$LR/Main/New/Sub"
lr_dirty New/Sub/X.cs 'class X {}'
lr_rec "$(lr_pl n "$LR_M/Main/New/Sub/X.cs")" >/dev/null
lr_expect "$(lr_stop_pl n)" block "finds its own edit inside a new untracked folder two levels deep" "this session edited C# after its last recorded build or test ($LR_M/Main/New/Sub/X.cs)"
rm -rf "$LR/Main/New"
# Only C#, and at most three names, newest first.
lr_dirty Notes.md 'notes'
lr_rec "$(lr_pl m "$LR_M/Main/Notes.md")" >/dev/null
lr_expect "$(lr_stop_pl m)" silent "is silent for a session that edited only a non-C# file"
rm -f "$LR/Main/Notes.md"
for c in A B C D; do
    lr_dirty "Cap$c.cs" "class Cap$c {}"
    lr_rec "$(lr_pl k "$LR_M/Main/Cap$c.cs")" >/dev/null
done
lr_expect "$(lr_stop_pl k)" block "names the three newest of four edited files" \
    "($LR_M/Main/CapD.cs, $LR_M/Main/CapC.cs, $LR_M/Main/CapB.cs)" 'CapA\.cs'
rm -f "$LR"/Main/Cap?.cs
# C# changed through a shell command never reaches a ledger. Dirty C# no ledger holds reminds,
# under its own streak marker; once another session's ledger holds it, or it predates the build
# the baseline names, it does not. Before its first build a session's baseline is the last build of
# any session (.verification-ran), as before #1138.
lr_dirty Shell.cs 'class Shell {}'
lr_expect "$(lr_stop_pl s)" block "reminds for dirty C# that no ledger holds (a shell edit)" \
    "no session's ledger holds it (Main/Shell.cs)"
[[ -f "$LL/s.tree.reminded" && ! -e "$LL/s.reminded" ]] && ok "check-verification-evidence keeps that streak in <id>.tree.reminded" \
    || bad "the unrecorded-C# streak did not use s.tree.reminded alone: $(cd "$LL" 2>/dev/null && printf '%s ' s.*)"
lr_expect "$(lr_stop_pl s)" silent "mutes the unrecorded-C# reminder after one"
# A dismissed reminder about such a file must not mute the session's own next edit.
lr_dirty Foo.cs 'class Foo { int s; }'
lr_rec "$(lr_pl s "$LR_M/Main/Foo.cs")" >/dev/null
lr_expect "$(lr_stop_pl s)" block "reminds for its own edit after an unrecorded-C# reminder" "($LR_M/Main/Foo.cs)"
git -C "$LR" checkout -q -- Main/Foo.cs
rm -f "$LL/s.edits" "$LL/s.reminded"
# A claim counts in the spelling the tool used: a lower-case Windows path with backslashes, or a
# Git Bash /e/ path.
if [[ -e "${LR_M,,}/main/bar.cs" ]]; then
    lr_rec "$(lr_pl o "${LR_WL//\//\\}\\main\\shell.cs")" >/dev/null
else
    lr_rec "$(lr_pl o "$LR_M/Main/Shell.cs")" >/dev/null
fi
lr_expect "$(lr_stop_pl s)" silent "is silent for dirty C# another session's ledger holds in another case and separators"
[[ ! -e "$LL/s.tree.reminded" ]] && ok "the unrecorded-C# streak marker clears when nothing is left" \
    || bad "s.tree.reminded survived once another session's ledger held Shell.cs"
rm -f "$LL/o.edits"
if [[ "$LR_M" == ?:/* ]]; then
    LR_DRIVE=${LR_M:0:1}
    # printf, not lr_pl: Git Bash rewrites a /e/ argument to E:/ when it starts a native python.
    lr_rec "$(printf '{"session_id":"o","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s"}}' "/${LR_DRIVE,,}${LR_M:2}/Main/Shell.cs")" >/dev/null
    grep -q $'\t/[a-z]/' "$LL/o.edits" 2>/dev/null && ok "record-session-edit keeps a Git Bash /e/ path as given" \
        || bad "the /e/ claim row did not record a /e/ path: $(head -c 200 "$LL/o.edits" 2>/dev/null)"
    lr_expect "$(lr_stop_pl s)" silent "is silent for dirty C# another session's ledger holds as a Git Bash /e/ path"
    rm -f "$LL/o.edits"
else
    echo "  note: this path has no drive letter, so the Git Bash /e/ claim row is SKIPPED (not passed)"
fi
# Before its first build, a session judges such a file against the last build of any session.
touch -d "@$((LR_NOW - 10))" "$LR/Main/Shell.cs"
lr_build u
lr_expect "$(lr_stop_pl v)" silent "is silent before its first build for unrecorded C# older than another session's build"
lr_build s
lr_expect "$(lr_stop_pl s)" silent "is silent for unrecorded C# older than the session's own build"
rm -f "$LL/s.tree.reminded" "$LL/v.tree.reminded"
# A working session (its own edit, then its build) whose shell command changes C# afterwards; then
# the same file staged and changed again, which two git listings report: it is named once.
lr_dirty Foo.cs 'class Foo { int r; }'
lr_rec "$(lr_pl r "$LR_M/Main/Foo.cs")" >/dev/null
touch -d "@$((LR_NOW - 10))" "$LR/Main/Foo.cs"
lr_build r
lr_dirty Shell.cs 'class Shell { int r; }'
lr_expect "$(lr_stop_pl r)" block "reminds a working session for a shell change after its build" \
    "no session's ledger holds it (Main/Shell.cs)"
git -C "$LR" add Main/Shell.cs
lr_dirty Shell.cs 'class Shell { int r2; }'
rm -f "$LL/r.tree.reminded"
lr_expect "$(lr_stop_pl r)" block "reminds for a staged and changed file, and names it once" \
    "(Main/Shell.cs)" 'Shell\.cs, Main/Shell\.cs'
git -C "$LR" reset -q -- Main/Shell.cs
rm -f "$LR/Main/Shell.cs" "$LL/r.tree.reminded"
git -C "$LR" checkout -q -- Main/Foo.cs
# At most three names for C# no ledger holds (git lists untracked files in name order).
for c in A B C D; do lr_dirty "Un$c.cs" "class Un$c {}"; done
lr_expect "$(lr_stop_pl cap3)" block "names at most three files no ledger holds" \
    "(Main/UnA.cs, Main/UnB.cs, Main/UnC.cs)" 'UnD\.cs'
rm -f "$LR"/Main/Un?.cs "$LL/cap3.tree.reminded"
# The shared main checkout skips branch 1b: C# that a merge, a pull or another session changed there is
# never this session's, and 15 of 15 such blocks in the 2026-11-10..17 window were answered "not mine".
# The session's own Edit and Write ledger (branch 1a) still reminds there. $LR is swapped for $LR_MAIN so
# the helpers above write into and judge the main checkout.
LR_KEEP=$LR; LR=$LR_MAIN; LR_M_KEEP=$LR_M
LR_M=$(cygpath -m "$LR_MAIN" 2>/dev/null || echo "$LR_MAIN")
lr_dirty Shell.cs 'class Shell { int m; }'
lr_expect "$(lr_stop_pl mc)" silent "is silent in the shared main checkout for dirty C# no ledger holds"
[[ ! -e "$LR_MAIN/.claude/logs/sessions/mc.tree.reminded" ]] && ok "the main checkout writes no tree streak marker" \
    || bad "the main checkout wrote mc.tree.reminded although branch 1b is skipped there"
lr_dirty Foo.cs 'class Foo { int mc; }'
lr_rec "$(lr_pl mc "$LR_M/Main/Foo.cs")" "$LR_MAIN" >/dev/null
lr_expect "$(lr_stop_pl mc)" block "still reminds in the main checkout for the session's own edit (branch 1a)" "Foo.cs"
rm -f "$LR_MAIN"/.claude/logs/sessions/mc.*
git -C "$LR_MAIN" checkout -q -- Main/Foo.cs
# On a feature branch the main checkout keeps branch 1b: the trunk gate tells sessions to make one.
git -C "$LR_MAIN" checkout -q -b feat/x 2>/dev/null
lr_expect "$(lr_stop_pl mc)" block "a main checkout on a feature branch keeps branch 1b" "Shell.cs"
git -C "$LR_MAIN" checkout -q bannerlord-1.5.x 2>/dev/null
git -C "$LR_MAIN" branch -q -D feat/x 2>/dev/null
rm -f "$LR_MAIN/Main/Shell.cs" "$LR_MAIN"/.claude/logs/sessions/mc.*
LR=$LR_KEEP; LR_M=$LR_M_KEEP
# No session id or no path: silent, and nothing written.
LR_BEFORE=$(ls -A "$LL" 2>/dev/null | wc -l)
LR_OUT=$(lr_rec "$(lr_pl q "$LR_M/Main/Bar.cs" '{"session_id":null}')")
LR_OUT2=$(lr_rec '{"session_id":"q","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{}}')
if [[ -z "$LR_OUT$LR_OUT2" && "$(ls -A "$LL" 2>/dev/null | wc -l)" == "$LR_BEFORE" ]]; then
    ok "record-session-edit is silent and writes nothing without a session id or a path"
else
    bad "record-session-edit without a session id or path printed '${LR_OUT:0:80}${LR_OUT2:0:80}' or wrote a file"
fi

# The cross-session note: once per (file, other session), never for the session itself, never past
# 24 h, always valid PostToolUse additionalContext. The recorder needs no real file for this.
NP="$SANDBOX/ledger-notes"
NL="$NP/.claude/logs/sessions"
mkdir -p "$NL"
SA=aaaaaaaa-0000-4000-8000-000000000001
SB=bbbbbbbb-0000-4000-8000-000000000002
SE=eeeeeeee-0000-4000-8000-000000000005
SD=dddddddd-0000-4000-8000-000000000004
NX="C:/proj/Main/Shared.cs"
nrec() { lr_rec "$(lr_pl "$1" "$2")" "$NP"; }
note_check() {  # $1 output, $2 label, $3 text it must hold, $4 text it must not hold
    if ! printf '%s' "$1" | "$HPY" -c 'import json, sys
o = json.loads(sys.stdin.read())["hookSpecificOutput"]
sys.exit(0 if o["hookEventName"] == "PostToolUse" and isinstance(o["additionalContext"], str)
         and o["additionalContext"].startswith("record-session-edit: ") and sys.argv[1] in o["additionalContext"]
         and (not sys.argv[2] or sys.argv[2] not in o["additionalContext"]) else 1)' "$3" "${4:-}" 2>/dev/null; then
        bad "record-session-edit ($2): not a PostToolUse additionalContext holding '$3'${4:+ without '$4'}: ${1:0:240}"
    elif [[ "$(cat "$SANDBOX/lr.rc")" != 0 || -s "$SANDBOX/lr.err" ]]; then
        bad "record-session-edit ($2): rc $(cat "$SANDBOX/lr.rc"), stderr $(head -c 100 "$SANDBOX/lr.err")"
    else
        ok "record-session-edit $2"
    fi
}
note_none() {  # $1 output, $2 label
    if [[ -z "$1" && "$(cat "$SANDBOX/lr.rc")" == 0 && ! -s "$SANDBOX/lr.err" ]]; then
        ok "record-session-edit $2"
    else
        bad "record-session-edit ($2): expected silence, got rc $(cat "$SANDBOX/lr.rc"): ${1:0:200}"
    fi
}
note_none "$(nrec "$SA" "$NX")" "is silent for the first session to edit a file"
note_none "$(nrec "$SA" "$NX")" "is silent when the same session edits the file again"
note_check "$(nrec "$SB" "$NX")" "notes another session's edit within 24 h" "another session (aaaaaaaa) edited $NX at " "$SA"
note_none "$(nrec "$SB" 'c:\proj\main\SHARED.cs')" "notes a (file, other session) pair once, whatever the case and separators"
# A fresh pair, so silence from a pair already noted cannot pass for a match.
S1=11111111-0000-4000-8000-000000000011
S2=22222222-0000-4000-8000-000000000012
note_none "$(nrec "$S1" "C:/proj/Main/Case.cs")" "is silent for the first session to edit a second file"
note_check "$(nrec "$S2" 'c:\proj\main\CASE.cs')" "matches another session's edit of the same file in another case and with backslashes" "(11111111)"
# The project folder in Windows form: the .warned file must still be told apart, or the note repeats.
NPW=$(cygpath -w "$NP" 2>/dev/null || echo "$NP")
S3=33333333-0000-4000-8000-000000000013
S4=44444444-0000-4000-8000-000000000014
lr_rec "$(lr_pl "$S3" "C:/proj/Native.cs")" "$NPW" >/dev/null
note_check "$(lr_rec "$(lr_pl "$S4" "C:/proj/Native.cs")" "$NPW")" "notes another session with the project folder in Windows form" "(33333333)"
note_none "$(lr_rec "$(lr_pl "$S4" "C:/proj/Native.cs")" "$NPW")" "notes once with the project folder in Windows form"
note_check "$(nrec "$SA" "$NX")" "notes the second session to the first one" "(bbbbbbbb)"
note_none "$(nrec "$SA" "$NX")" "does not repeat the note to the first session"
NE_OUT=$(nrec "$SE" "$NX")
note_check "$NE_OUT" "names every other session in one note" "aaaaaaaa"
[[ "$NE_OUT" == *bbbbbbbb* ]] && ok "record-session-edit names the second other session in the same note"     || bad "record-session-edit left the second other session out of the note: ${NE_OUT:0:240}"
note_check "$(nrec "$SB" "$NX")" "notes a third session without repeating the first" "(eeeeeeee)" "aaaaaaaa"
printf '%s\t%s\n' "$(( $(date +%s) - 90000 ))" "C:/proj/Old.cs" > "$NL/cccccccc-old.edits"
note_none "$(nrec "$SD" "C:/proj/Old.cs")" "is silent for another session's edit older than 24 h"
printf '%s\t%s\n' "$(date +%s)" "C:/proj/Stale.cs" > "$NL/cccccccc-stale.edits"
touch -d '2 days ago' "$NL/cccccccc-stale.edits"
note_none "$(nrec "$SD" "C:/proj/Stale.cs")" "is silent for a ledger untouched for 24 h"
nrec "$SA" '/proj/we"ird.cs' >/dev/null
note_check "$(nrec "$SB" '/proj/we"ird.cs')" "keeps the note valid JSON for a path holding a quote" '/proj/we"ird.cs'
# A file under a user's .claude folder (memory, plans) sits in no checkout, so a note that says to
# read its git diff is wrong: the ledger keeps the line, and no note comes. Fresh session ids, so
# silence from a pair already noted cannot pass. A repo's own .claude folder is still noted.
S5=55555555-0000-4000-8000-000000000015
S6=66666666-0000-4000-8000-000000000016
NH='C:\Users\someone\.claude\projects\p\memory\MEMORY.md'
nrec "$S5" "$NH" >/dev/null
note_none "$(nrec "$S6" "$NH")" "is silent for a file under the user's .claude folder"
grep -qi $'\tC:/Users/someone/.claude/projects/p/memory/MEMORY.md$' "$NL/$S6.edits" 2>/dev/null \
    && ok "record-session-edit still records a file under the user's .claude folder" \
    || bad "record-session-edit did not record the .claude folder file: $(head -c 200 "$NL/$S6.edits" 2>/dev/null)"
# printf, not lr_pl: Git Bash rewrites a /c/ argument to C:/ when it starts a native python.
nh_gb() { printf '{"session_id":"%s","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s"}}' "$1" "/c/users/someone/.claude/plans/p.md"; }
lr_rec "$(nh_gb "$S5")" "$NP" >/dev/null
note_none "$(lr_rec "$(nh_gb "$S6")" "$NP")" "is silent for the user's .claude folder in Git Bash form"
NR="C:/Users/someone/repos/proj/.claude/hooks/h.sh"
nrec "$S5" "$NR" >/dev/null
note_check "$(nrec "$S6" "$NR")" "still notes a repo's own .claude folder under the home folder" "(55555555)"
# The same repo file in two worktrees of one checkout (#1248): two absolute paths, one file. The
# note names the other worktree's path and work_claims.py. A session started in the sibling keeps
# its ledger there, so that folder is read too. Paths in the -m form git itself prints.
NW_M="$SANDBOX/nw-main"
NW_W="$SANDBOX/nw-sibling"
git init -q "$NW_M" \
    && git -C "$NW_M" -c user.name=t -c user.email=t@t commit -q --allow-empty -m base \
    && git -C "$NW_M" worktree add -q "$NW_W" 2>/dev/null
mkdir -p "$NW_M/Main" "$NW_W/Main"
NW_MM=$(cygpath -m "$NW_M" 2>/dev/null || echo "$NW_M")
NW_WM=$(cygpath -m "$NW_W" 2>/dev/null || echo "$NW_W")
S7=77777777-0000-4000-8000-000000000017
S8=88888888-0000-4000-8000-000000000018
S9=99999999-0000-4000-8000-000000000019
S10=aaaa0000-0000-4000-8000-000000000020
nwrec() { lr_rec "$(lr_pl "$1" "$2")" "$3"; }  # $1 session, $2 file, $3 project dir
note_none "$(nwrec "$S7" "$NW_MM/Main/Twin.cs" "$NW_MM")" "is silent for the first session to edit a file in one worktree"
note_check "$(nwrec "$S8" "$NW_WM/Main/Twin.cs" "$NW_MM")" "notes the same repo file edited in another worktree" \
    "record-session-edit: the same repo file in another worktree: 77777777 edited $NW_MM/Main/Twin.cs at " "read git diff"
NW_OUT=$(nwrec "$S8" "$NW_WM/Main/Twin.cs" "$NW_MM")
note_none "$NW_OUT" "gives the cross-worktree note once per file and session"
note_check "$(nwrec "$S8" "$NW_WM/Main/Twin.cs" "$NW_MM" >/dev/null; nwrec "$S7" "$NW_MM/Main/Twin.cs" "$NW_MM")" \
    "gives the cross-worktree note to the first session too" "work_claims.py list"
note_none "$(nwrec "$S8" "$NW_WM/Main/Other.cs" "$NW_MM")" "is silent for another relative path in the other worktree"
nwrec "$S9" "$NW_WM/Main/Far.cs" "$NW_WM" >/dev/null
note_check "$(nwrec "$S10" "$NW_MM/Main/Far.cs" "$NW_MM")" "reads the ledger of a session started in the other worktree" \
    "99999999 edited $NW_WM/Main/Far.cs"
S11=bbbb0000-0000-4000-8000-000000000021
S12=cccc0000-0000-4000-8000-000000000022
nwrec "$S11" "$NW_MM/Main/Both.cs" "$NW_MM" >/dev/null
nwrec "$S12" "$NW_WM/Main/Both.cs" "$NW_MM" >/dev/null
NW_BOTH=$(nwrec "$S10" "$NW_MM/Main/Both.cs" "$NW_MM")
note_check "$NW_BOTH" "names a same-path session and a twin-path session in one note" \
    "another session (bbbb0000) edited $NW_MM/Main/Both.cs"
[[ "$NW_BOTH" == *"Also the same repo file in another worktree: cccc0000"* ]] \
    && ok "record-session-edit adds the twin-path session to the same note" \
    || bad "record-session-edit left the twin-path session out: ${NW_BOTH:0:300}"
rm -rf "$NW_W" "$NW_M"
# session-start's claim list (#1248): another session's live claim prints a CLAIM: line, the
# payload session's own claim prints nothing, and a missing registry prints UNCHECKED. On /clear and
# resume too. Two sleeping processes stand in for live sessions: their Windows pids read as running.
CS_R="$SANDBOX/claims-repo"
CS_REG="$SANDBOX/claims-registry"
mkdir -p "$CS_R/tools" "$CS_REG"
git init -q "$CS_R" && cp "$REPO/tools/work_claims.py" "$CS_R/tools/"
sleep 120 & CS_P1=$!
sleep 120 & CS_P2=$!
CS_W1=$(cat "/proc/$CS_P1/winpid" 2>/dev/null || echo "$CS_P1")
CS_W2=$(cat "/proc/$CS_P2/winpid" 2>/dev/null || echo "$CS_P2")
CS_STORE="$CS_R/.git/taom-work-claims"
mkdir -p "$CS_STORE"
printf '{"pid":%s,"sessionId":"sid-other","name":"taom-zz"}' "$CS_W1" > "$CS_REG/$CS_W1.json"
printf '{"pid":%s,"sessionId":"sid-self","name":"taom-me"}' "$CS_W2" > "$CS_REG/$CS_W2.json"
printf '{"key":"issue-77","session":"sid-other","pid":%s,"name":"taom-zz","worktree":"E:/x","branch":"b","since":1,"note":"the other task"}' "$CS_W1" > "$CS_STORE/issue-77.json"
printf '{"key":"issue-78","session":"sid-self","pid":%s,"name":"taom-me","worktree":"E:/y","branch":"b","since":1,"note":"my task"}' "$CS_W2" > "$CS_STORE/issue-78.json"
cs_start() {  # $1 source, $2 registry folder, $3 an agent id
    printf '{"source":"%s","session_id":"sid-self"%s}' "$1" "${3:+,\"agent_id\":\"$3\"}" | CLAUDE_PROJECT_DIR="$CS_R" TAOM_CLAIMS_REGISTRY="$2" timeout -k 2 20 \
        bash "$REPO/.claude/hooks/session-start.sh" 2>/dev/null
}
for cs_src in clear resume compact; do
    CS_OUT=$(cs_start "$cs_src" "$CS_REG")
    if [[ "$CS_OUT" == *"DECONFLICT:"* && "$CS_OUT" == *"CLAIM: #77 held by taom-zz (sid-othe)"*"the other task"* && "$CS_OUT" != *"#78"* ]]; then
        ok "session-start ($cs_src) lists another session's claim and leaves out its own"
    else
        bad "session-start ($cs_src) claim list wrong: ${CS_OUT:0:300}"
    fi
done
CS_OUT=$(cs_start compact "$CS_REG" a1b2c3)
[[ -z "$CS_OUT" ]] \
    && ok "session-start (compact) lists no claims to a subagent" \
    || bad "session-start (compact) printed to a subagent: ${CS_OUT:0:300}"
CS_OUT=$(cs_start clear "$SANDBOX/no-such-registry")
[[ "$CS_OUT" == *"work claims UNCHECKED"* && "$CS_OUT" != *"CLAIM:"* ]] \
    && ok "session-start says the claims are UNCHECKED when the tool cannot judge them" \
    || bad "session-start without a registry printed: ${CS_OUT:0:300}"
# The whole note stays under the harness limit of 10,000 characters, or only a 2 KB preview arrives: with
# 29 claims and a full Dead ends list it was 10,639 (2026-12-02). The claims come first in the budget, the
# Dead ends take what is left, and a claim list too long on its own is cut at a whole line and says so.
CS_H="$SANDBOX/claims-home"
mkdir -p "$CS_H/.claude/projects/e--repos-claims-repo/memory/features"
"$HPY" -c 'import sys
with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
    f.write("# Long\n\n## Dead ends\n")
    f.writelines("- line %02d %s\n" % (i, "y" * 190) for i in range(60))' "$CS_H/.claude/projects/e--repos-claims-repo/memory/features/long.md"
cs_many() {  # $1 how many claims of the other session; stdout of a main session's compaction
    "$HPY" -c 'import json, sys
for i in range(int(sys.argv[2])):
    with open("%s/issue-%d.json" % (sys.argv[1], 1000 + i), "w", encoding="utf-8") as f:
        json.dump({"key": "issue-%d" % (1000 + i), "session": "sid-other", "pid": int(sys.argv[3]), "name": "taom-zz",
                   "worktree": "E:/repos/taom-some-worktree", "branch": "feat/some-branch", "since": 1, "note": "n" * 60}, f)' "$CS_STORE" "$1" "$CS_W1"
    HOME="$CS_H" cs_start compact "$CS_REG"
}
CS_OUT=$(cs_many 30)
CS_N=$(grep -c '^CLAIM: #1' <<< "$CS_OUT")
if (( ${#CS_OUT} < 9900 && CS_N == 30 )) && [[ "$CS_OUT" == *"- line 05 "* ]]; then
    ok "compact: 30 claims and a full Dead ends list print ${#CS_OUT} characters, with every claim"
else
    bad "compact: 30 claims printed ${#CS_OUT} characters (want under 9,900) and $CS_N claims (want 30), or too few Dead ends lines"
fi
CS_OUT=$(cs_many 90)
CS_N=$(grep -c '^CLAIM: #1' <<< "$CS_OUT")
if (( ${#CS_OUT} < 9900 && CS_N >= 25 && CS_N < 90 )) && [[ "$CS_OUT" == *"python tools/work_claims.py list" ]] \
    && ! grep '^CLAIM: #1' <<< "$CS_OUT" | grep -qv ' UTC: n\{60\}$'; then
    ok "compact: 90 claims are cut at a whole line, at ${#CS_OUT} characters, and the note names the full list"
else
    bad "compact: 90 claims printed ${#CS_OUT} characters and $CS_N whole claims, ending: ${CS_OUT: -160}"
fi
kill "$CS_P1" "$CS_P2" 2>/dev/null
rm -rf "$CS_R" "$CS_REG" "$CS_H"
# A ledger line is file data: its epoch reaches bash arithmetic only as digits (hook-authoring.md).
printf '%s%s\t%s\n' "$(date +%s)" "$PROBE" "C:/proj/Probe.cs" > "$NL/cccccccc-probe.edits"
nrec "$SD" "C:/proj/Probe.cs" >/dev/null
if [[ -e "$AM" ]]; then
    rm -f "$AM"; bad "record-session-edit ran a ledger epoch as arithmetic"
else
    ok "record-session-edit reads a ledger epoch as digits only"
fi
# Housekeeping: a new session's first edit deletes ledgers older than 7 days; a ledger over 4,000
# lines keeps its last 2,000.
printf '1\tC:/old.cs\n' > "$NL/ffffffff-week.edits"; touch -d '8 days ago' "$NL/ffffffff-week.edits"
printf '1\tC:/old.cs\n' > "$NL/ffffffff-two.edits"; touch -d '2 days ago' "$NL/ffffffff-two.edits"
nrec gggggggg-new "C:/proj/New.cs" >/dev/null
[[ ! -e "$NL/ffffffff-week.edits" && -e "$NL/ffffffff-two.edits" ]] && ok "a new ledger deletes ledgers older than 7 days, and only those" \
    || bad "the 7-day cleanup did not delete only the 8-day-old ledger: $(ls -A "$NL" | tr '\n' ' ')"
awk 'BEGIN { for (i = 1; i <= 4000; i++) printf "%d\tC:/proj/Line%d.cs\n", 1, i }' > "$NL/$SE.edits"
nrec "$SE" "C:/proj/Last.cs" >/dev/null
NLINES=$(wc -l < "$NL/$SE.edits" | tr -d ' ')
[[ "$NLINES" == 2000 ]] && tail -1 "$NL/$SE.edits" | grep -q 'C:/proj/Last.cs$' \
    && ok "a ledger over 4,000 lines keeps its last 2,000" \
    || bad "a ledger of 4,001 lines kept $NLINES lines, last: $(tail -1 "$NL/$SE.edits")"
rm -rf "$LR" "$NP"

# ---------------------------------------------------------------------------
head2 "7q. a subagent that edited C# is stopped once until it builds (check-subagent-verification)"
# A subagent could end with edited C# and no build, and the parent's Stop reminder came once, after the
# report. A subagent's payloads carry its parent's session_id plus its own agent_id, so the recorder
# and the marker writer also keep <sid>.<aid>.aedits and <sid>.<aid>.averified, and the SubagentStop
# hook blocks once per unbuilt streak under <sid>.<aid>.areminded. The new suffixes must never match
# the *.edits globs that read another session's claims. Every step runs the real hooks against a
# sandbox repo on a feature branch.
SV="$SANDBOX/subagent-repo"
SVL="$SV/.claude/logs/sessions"
mkdir -p "$SV/Main" "$SV/.claude/logs"
git -C "$SV" init -q 2>/dev/null
printf 'class Foo {}\n' > "$SV/Main/Foo.cs"
printf 'class Bar {}\n' > "$SV/Main/Bar.cs"
git -C "$SV" add Main 2>/dev/null
git -C "$SV" -c user.name=t -c user.email=t@example.invalid commit -qm init 2>/dev/null
git -C "$SV" checkout -q -b feat/sv 2>/dev/null
SV_M=$(cygpath -m "$SV" 2>/dev/null || echo "$SV")
sv_pl() {  # $1 session id, $2 agent id (empty: a main-session call), $3 file_path: an Edit payload
    "$HPY" -c 'import json, sys
d = {"session_id": sys.argv[1], "hook_event_name": "PostToolUse", "tool_name": "Edit",
     "tool_input": {"file_path": sys.argv[3], "old_string": "a", "new_string": "b"}}
if sys.argv[2]: d.update(agent_id=sys.argv[2], agent_type="implementer")
print(json.dumps(d))' "$1" "$2" "$3"
}
sv_rec() { lr_rec "$(sv_pl "$1" "$2" "$3")" "$SV"; }  # the recorder's stdout; rc and stderr as lr_rec keeps them
sv_build() {  # $1 session id, $2 agent id: a dotnet test through the real marker writer
    "$HPY" -c 'import json, sys
d = {"session_id": sys.argv[1], "tool_name": "Bash", "hook_event_name": "PostToolUse",
     "tool_input": {"command": "dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="}}
if sys.argv[2]: d.update(agent_id=sys.argv[2], agent_type="implementer")
print(json.dumps(d))' "$1" "$2" \
        | CLAUDE_PROJECT_DIR="$SV" timeout -k 2 10 bash "$REPO/.claude/hooks/mark-verification-run.sh" >/dev/null 2>&1
}
sv_stop_pl() {  # $1 session id, $2 agent id (empty: none), $3 stop_hook_active (default false)
    "$HPY" -c 'import json, sys
d = {"hook_event_name": "SubagentStop", "session_id": sys.argv[1], "agent_type": "implementer",
     "stop_hook_active": sys.argv[3] == "true", "last_assistant_message": "x \"agent_id\":\"a1\""}
if sys.argv[2]: d["agent_id"] = sys.argv[2]
print(json.dumps(d))' "$1" "$2" "${3:-false}"
}
SV_REASON=""
sv_expect() {  # $1 SubagentStop payload, $2 block|silent, $3 label, $4 text the reason must hold, $5 ERE it must not match
    local out rc got
    out=$(printf '%s' "$1" | CLAUDE_PROJECT_DIR="$SV" timeout -k 2 10 bash "$REPO/.claude/hooks/check-subagent-verification.sh" 2>"$SANDBOX/sv.err")
    rc=$?
    got=$(stop_shape "$out")
    SV_REASON=$(printf '%s' "$out" | "$HPY" -c 'import json, sys
try: print(json.loads(sys.stdin.read()).get("reason", ""))
except Exception: pass' 2>/dev/null)
    if [[ "$got" != "$2" || $rc != 0 || -s "$SANDBOX/sv.err" ]]; then
        bad "check-subagent-verification: expected $2 ($3), got '$got', rc $rc, stderr: $(head -c 100 "$SANDBOX/sv.err" 2>/dev/null)"
    elif [[ -n "${4:-}" && "$SV_REASON" != *"$4"* ]]; then
        bad "check-subagent-verification ($3): the reason does not name '$4': ${SV_REASON:0:200}"
    elif [[ -n "${5:-}" && "$SV_REASON" =~ $5 ]]; then
        bad "check-subagent-verification ($3): the reason matches '$5': ${SV_REASON:0:200}"
    else
        ok "check-subagent-verification $3"
    fi
}
sv_dirty() {  # $1 file under Main, $2 text: a dirty edit whose mtime is ahead of any marker
    printf '%s\n' "$2" > "$SV/Main/$1"
    touch -d "@$(( $(date +%s) + 3 ))" "$SV/Main/$1"
}
SV_NOW=$(date +%s)
# The recorder: an agent's edit goes to the parent's ledger as before, and to the agent's own.
sv_dirty Foo.cs 'class Foo { int a; }'
note_none "$(sv_rec s1 a1 "$SV_M/Main/Foo.cs")" "is silent for a subagent's first edit of a file"
if [[ -f "$SVL/s1.edits" && -f "$SVL/s1.a1.aedits" && "$(tail -1 "$SVL/s1.a1.aedits")" == "$(tail -1 "$SVL/s1.edits")" ]] \
    && grep -qE $'^[0-9]+\t'"$SV_M/Main/Foo.cs\$" "$SVL/s1.a1.aedits"; then
    ok "record-session-edit writes the agent's <sid>.<aid>.aedits and still the parent's <sid>.edits, one line each"
else
    bad "record-session-edit agent ledger wrong: $(ls -A "$SVL" 2>/dev/null | tr '\n' ' '), aedits: $(head -c 200 "$SVL/s1.a1.aedits" 2>/dev/null)"
fi
# The parent then edits the same file: the agent's .aedits is no other session's claim, so no note.
note_none "$(sv_rec s1 '' "$SV_M/Main/Foo.cs")" "reads no agent ledger as another session's claim"
SV_AE=$(find "$SVL" -maxdepth 1 -name '*.aedits' | wc -l | tr -d ' ')
[[ "$SV_AE" == 1 ]] && ok "record-session-edit writes no agent ledger for a main-session edit" \
    || bad "expected one .aedits after a main-session edit, found $SV_AE: $(ls -A "$SVL" | tr '\n' ' ')"
# The SubagentStop hook needs both ids. Every payload's last_assistant_message holds an escaped
# "agent_id":"a1", which is no id: read as one, the rows for no id and for agent a2 would block.
sv_expect "$(sv_stop_pl s1 '')" silent "is silent for a payload with no agent id"
# A ledger the hook would find under an empty session id: without it this row passes with no guard.
cp "$SVL/s1.a1.aedits" "$SVL/.a1.aedits"
sv_expect "$(sv_stop_pl '' a1)" silent "is silent for a payload with no session id"
rm -f "$SVL/.a1.aedits" "$SVL/.a1.areminded"
sv_expect "$(sv_stop_pl s1 a2)" silent "is silent for an agent with no ledger"
sv_expect "$(sv_stop_pl s1 a1 true)" silent "is silent when stop_hook_active is true"
[[ ! -e "$SVL/s1.a1.areminded" && ! -e "$SVL/s1.a2.areminded" ]] && ok "check-subagent-verification writes no marker when it stays silent" \
    || bad "a silent check-subagent-verification wrote a streak marker: $(ls -A "$SVL" | tr '\n' ' ')"
sv_expect "$(sv_stop_pl s1 a1)" block "blocks an agent that edited dirty C# with no build, and names the file" "($SV_M/Main/Foo.cs)"
if [[ "$SV_REASON" == "check-subagent-verification: "* && "$SV_REASON" == *"dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true -p:ModuleId="* \
      && "$SV_REASON" == *"dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId="* \
      && "$SV_REASON" == *"If you are not claiming the work is done, say so in one line."* \
      && "$SV_REASON" == *"This fires once per unbuilt streak."* ]]; then
    ok "check-subagent-verification's reason names its hook, both commands, the decline line and the once-per-streak rule"
else
    bad "check-subagent-verification's reason is missing a required part: ${SV_REASON:0:400}"
fi
[[ -f "$SVL/s1.a1.areminded" ]] && ok "check-subagent-verification keeps its streak in <sid>.<aid>.areminded" \
    || bad "no s1.a1.areminded after the block: $(ls -A "$SVL" | tr '\n' ' ')"
sv_expect "$(sv_stop_pl s1 a1)" silent "is silent on the next stop: one block per streak"
# Another agent's build, which also marks the parent session, does not end this agent's streak.
rm -f "$SVL/s1.a1.areminded"
touch -d "@$((SV_NOW - 10))" "$SV/Main/Foo.cs"
sv_build s1 a2
[[ -f "$SVL/s1.a2.averified" && -f "$SVL/s1.verified" && ! -e "$SVL/s1.a1.averified" ]] \
    && ok "mark-verification-run touches the building agent's .averified and still the session's .verified" \
    || bad "mark-verification-run agent markers wrong: $(ls -A "$SVL" | tr '\n' ' ')"
sv_expect "$(sv_stop_pl s1 a1)" block "still blocks an agent after another agent's build" "Foo.cs"
sv_build s1 a1
sv_expect "$(sv_stop_pl s1 a1)" silent "is silent once the agent's own build ran"
[[ ! -e "$SVL/s1.a1.areminded" ]] && ok "check-subagent-verification clears its marker once the agent built" \
    || bad "s1.a1.areminded survived the agent's build: its next streak stays muted"
# The next streak blocks again; a reverted edit is silent and clears the marker.
sv_dirty Foo.cs 'class Foo { int b; }'
sv_rec s1 a1 "$SV_M/Main/Foo.cs" >/dev/null
sv_expect "$(sv_stop_pl s1 a1)" block "blocks again on the agent's next unbuilt edit" "Foo.cs"
git -C "$SV" checkout -q -- Main/Foo.cs
sv_expect "$(sv_stop_pl s1 a1)" silent "is silent once the agent's edit was reverted"
[[ ! -e "$SVL/s1.a1.areminded" ]] && ok "check-subagent-verification clears its marker when the edit was reverted" \
    || bad "s1.a1.areminded survived a reverted edit"
# A continuation (stop_hook_active true) after the agent built still clears the marker, or the next
# streak would stay muted (the plan 011 regression that 7a pins for the Stop hooks).
sv_dirty Foo.cs 'class Foo { int c; }'
sv_rec s1 a1 "$SV_M/Main/Foo.cs" >/dev/null
sv_expect "$(sv_stop_pl s1 a1)" block "blocks at the start of a streak that ends in a continuation" "Foo.cs"
touch -d "@$((SV_NOW - 10))" "$SV/Main/Foo.cs"
sv_build s1 a1
sv_expect "$(sv_stop_pl s1 a1 true)" silent "is silent in a continuation after the agent built"
[[ ! -e "$SVL/s1.a1.areminded" ]] && ok "check-subagent-verification clears its marker in a continuation" \
    || bad "s1.a1.areminded survived a continuation after the build: the next streak stays muted"
git -C "$SV" checkout -q -- Main/Foo.cs
# A new, untracked file still counts when the user's git config hides untracked files: the hook pins
# --untracked-files=normal (lesson "Pin every git option a gate's answer depends on").
sv_dirty Fresh.cs 'class Fresh {}'
sv_rec s6 a6 "$SV_M/Main/Fresh.cs" >/dev/null
export GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=status.showUntrackedFiles GIT_CONFIG_VALUE_0=no
sv_expect "$(sv_stop_pl s6 a6)" block "blocks for a new untracked file when git hides untracked files" "Fresh.cs"
unset GIT_CONFIG_COUNT GIT_CONFIG_KEY_0 GIT_CONFIG_VALUE_0
rm -f "$SV/Main/Fresh.cs"
# Only C#, and at most three names, newest first.
sv_dirty Notes.md 'notes'
sv_rec s1 a4 "$SV_M/Main/Notes.md" >/dev/null
sv_expect "$(sv_stop_pl s1 a4)" silent "is silent for an agent that edited only a non-C# file"
rm -f "$SV/Main/Notes.md"
for c in A B C D; do
    sv_dirty "Cap$c.cs" "class Cap$c {}"
    sv_rec s1 a3 "$SV_M/Main/Cap$c.cs" >/dev/null
done
sv_expect "$(sv_stop_pl s1 a3)" block "names the three newest of four edited files" \
    "($SV_M/Main/CapD.cs, $SV_M/Main/CapC.cs, $SV_M/Main/CapB.cs)" 'CapA\.cs'
rm -f "$SV"/Main/Cap?.cs
# The parent's Stop hook is unchanged: it still reminds the parent for its agent's edit, and an agent
# ledger is never read as a claim on C# that no session's ledger holds (branch 1b).
LR_KEEP=${LR:-}; LR=$SV
sv_dirty Bar.cs 'class Bar { int a; }'
sv_rec s5 a5 "$SV_M/Main/Bar.cs" >/dev/null
lr_expect "$(lr_stop_pl s5)" block "still reminds the parent session for its agent's edit" "this session edited C# after its last recorded build or test ($SV_M/Main/Bar.cs)"
git -C "$SV" checkout -q -- Main/Bar.cs
sv_dirty Shell.cs 'class Shell {}'
printf '%s\t%s\n' "$(date +%s)" "$SV_M/Main/Shell.cs" > "$SVL/zz.ag.aedits"
lr_expect "$(lr_stop_pl s6)" block "reads no agent ledger as a claim on C# no session's ledger holds" \
    "no session's ledger holds it (Main/Shell.cs)"
rm -f "$SV/Main/Shell.cs" "$SVL/zz.ag.aedits" "$SVL"/s6.*
LR=$LR_KEEP
# An agent id is kept to [A-Za-z0-9_-] and 64 characters: a path, shell or arithmetic probe in it
# names no other folder and runs nothing.
SV_EVIL="../x;${AO}touch $AM)\`touch $AM\`$PROBE"
SV_SAFE=${SV_EVIL//[!A-Za-z0-9_-]/}; SV_SAFE=${SV_SAFE:0:64}
sv_dirty Foo.cs 'class Foo { int e; }'
printf '{"session_id":"sv","agent_id":"%s","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s"}}' \
    "$SV_EVIL" "$SV_M/Main/Foo.cs" > "$SANDBOX/sv-evil-edit.json"
printf '{"session_id":"sv","agent_id":"%s","hook_event_name":"PostToolUse","tool_name":"Bash","tool_input":{"command":"dotnet build Main/TAOM.csproj"}}' \
    "$SV_EVIL" > "$SANDBOX/sv-evil-build.json"
printf '{"session_id":"sv","agent_id":"%s","hook_event_name":"SubagentStop","stop_hook_active":false}' "$SV_EVIL" > "$SANDBOX/sv-evil-stop.json"
lr_rec "$(cat "$SANDBOX/sv-evil-edit.json")" "$SV" >/dev/null
[[ -f "$SVL/sv.$SV_SAFE.aedits" ]] && ok "record-session-edit keeps an agent id to [A-Za-z0-9_-] and 64 characters" \
    || bad "record-session-edit did not write sv.$SV_SAFE.aedits for a probe agent id: $(ls -A "$SVL" | tr '\n' ' ')"
sv_expect "$(cat "$SANDBOX/sv-evil-stop.json")" block "blocks under a sanitized agent id" "Foo.cs"
touch -d "@$((SV_NOW - 10))" "$SV/Main/Foo.cs"
CLAUDE_PROJECT_DIR="$SV" timeout -k 2 10 bash "$REPO/.claude/hooks/mark-verification-run.sh" < "$SANDBOX/sv-evil-build.json" >/dev/null 2>&1
sv_expect "$(cat "$SANDBOX/sv-evil-stop.json")" silent "is silent after the build of an agent with a sanitized id"
SV_ODD=$(find "$SVL" -mindepth 1 -name '*[!A-Za-z0-9_.-]*' 2>/dev/null)
if [[ -e "$AM" ]]; then
    rm -f "$AM"; bad "a probe agent id ran as a command or as arithmetic"
elif [[ -n "$SV_ODD" || -e "$SV/.claude/logs/x" || -e "$SV/.claude/x" ]]; then
    bad "a probe agent id wrote a file outside the sanitized ledger names: $SV_ODD"
else
    ok "a probe agent id runs nothing and names no file outside the ledger folder"
fi
git -C "$SV" checkout -q -- Main/Foo.cs
# Housekeeping: a new session's first edit deletes agent files older than 7 days, and only those.
for s in aedits averified areminded; do
    printf '1\tC:/old.cs\n' > "$SVL/old.ag.$s"; touch -d '8 days ago' "$SVL/old.ag.$s"
done
printf '1\tC:/old.cs\n' > "$SVL/two.ag.aedits"; touch -d '2 days ago' "$SVL/two.ag.aedits"
sv_rec fresh-session '' "C:/proj/New.cs" >/dev/null
[[ ! -e "$SVL/old.ag.aedits" && ! -e "$SVL/old.ag.averified" && ! -e "$SVL/old.ag.areminded" && -e "$SVL/two.ag.aedits" ]] \
    && ok "a new ledger deletes agent files older than 7 days, and only those" \
    || bad "the 7-day cleanup did not delete only the 8-day-old agent files: $(ls -A "$SVL" | tr '\n' ' ')"
rm -rf "$SV"

# ---------------------------------------------------------------------------
head2 "7r. point-worktree-rules names the path rules of a file in a sibling checkout, once per rule"
# A path rule loads only for a file in the checkout the session started in. After the trunk edit gate
# sent all edits to sibling worktrees, the C# rule loaded in 2 of 200 transcripts that touched C# only
# there (docs/reviews/harness-retro-2026-11-25.md, P1). The hook reads the rules of the file's own
# checkout and tells the session, and each subagent, once which rule files to read. $WR_MAIN is a main
# checkout, $WR_WT a linked worktree of it, $WR_OTHER another repository, $WR_LOOSE no repository.
WR_HOOK="$REPO/.claude/hooks/point-worktree-rules.sh"
WR_MAIN="$SANDBOX/wr-main"; WR_WT="$SANDBOX/wr-wt"; WR_OTHER="$SANDBOX/wr-other"; WR_LOOSE="$SANDBOX/wr-loose"
WR_BROKEN="$SANDBOX/wr-broken"
mkdir -p "$WR_MAIN/.claude/rules/traps" "$WR_MAIN/Main/Mission/Sub" "$WR_MAIN/sub" "$WR_MAIN/docs" \
    "$WR_OTHER/.claude/rules" "$WR_OTHER/Main" "$WR_LOOSE/Main" "$WR_BROKEN/Main"
wr_rule() {  # $1 file under .claude/rules, then one glob per argument (none: a rule with no paths:)
    local f="$WR_MAIN/.claude/rules/$1" g
    shift
    if (( $# == 0 )); then printf '# always\n\nNo frontmatter.\n' > "$f"; return; fi
    { printf -- '---\npaths:\n'; for g in "$@"; do printf '  - "%s"\n' "$g"; done; printf -- '---\n\n# rule\n'; } > "$f"
}
wr_rule cs.md 'Main/**/*.cs' 'Client/**/*.cs'
wr_rule patterns.md 'Main/**/*.cs'
wr_rule entry.md 'CLAUDE.md' '.claude/rules/*.md'
wr_rule traps/mission.md 'Main/Mission/*.cs'
wr_rule always.md
printf 'class Foo {}\n' > "$WR_MAIN/Main/Foo.cs"
printf 'class Agent {}\n' > "$WR_MAIN/Main/Mission/Agent.cs"
printf 'class Deep {}\n' > "$WR_MAIN/Main/Mission/Sub/Deep.cs"
printf '# nested\n' > "$WR_MAIN/sub/CLAUDE.md"
printf '# none\n' > "$WR_MAIN/docs/none.md"
git -C "$WR_MAIN" init -q 2>/dev/null
git -C "$WR_MAIN" add .claude Main sub docs 2>/dev/null
git -C "$WR_MAIN" -c user.name=t -c user.email=t@example.invalid commit -qm init 2>/dev/null
git -C "$WR_MAIN" worktree add -q --detach "$WR_WT" 2>/dev/null
cp "$WR_MAIN/.claude/rules/cs.md" "$WR_OTHER/.claude/rules/cs.md"
printf 'class Foo {}\n' > "$WR_OTHER/Main/Foo.cs"
printf 'class Foo {}\n' > "$WR_LOOSE/Main/Foo.cs"
printf 'class Foo {}\n' > "$WR_BROKEN/Main/Foo.cs"
printf 'not a gitdir line\n' > "$WR_BROKEN/.git"
git -C "$WR_OTHER" init -q 2>/dev/null
wr_m() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # a path as the harness sends it on Windows
WR_MAIN_M=$(wr_m "$WR_MAIN")
WR_WT_M=$(wr_m "$WR_WT")
WR_OTHER_M=$(wr_m "$WR_OTHER")
WR_LOOSE_M=$(wr_m "$WR_LOOSE")
WR_BROKEN_M=$(wr_m "$WR_BROKEN")
WR_L="$WR_MAIN/.claude/logs/sessions"
wr_pl() {  # $1 session id ("" for none), $2 tool, $3 file_path, $4 agent id or "": a PostToolUse payload
    "$HPY" -c 'import json, sys
d = {"hook_event_name": "PostToolUse", "tool_name": sys.argv[2], "tool_input": {"file_path": sys.argv[3]}}
if sys.argv[1]: d["session_id"] = sys.argv[1]
if sys.argv[4]: d["agent_id"] = sys.argv[4]
print(json.dumps(d))' "$1" "$2" "$3" "${4:-}"
}
wr_run() {  # $1 payload, $2 project dir (default the main checkout). Sets WR_NOTE (the additionalContext,
            # empty when the hook printed nothing) and WR_FAULT (a protocol defect, else empty).
    local out rc
    out=$(printf '%s' "$1" | CLAUDE_PROJECT_DIR="${2:-$WR_MAIN_M}" timeout -k 2 10 bash "$WR_HOOK" 2>"$SANDBOX/wr.err")
    rc=$?
    WR_FAULT=""; WR_NOTE=""
    (( rc == 0 )) || WR_FAULT="rc $rc"
    [[ -s "$SANDBOX/wr.err" ]] && WR_FAULT+=" stderr: $(head -c 120 "$SANDBOX/wr.err")"
    [[ -z "$out" ]] && return 0
    WR_NOTE=$(printf '%s' "$out" | "$HPY" -c 'import json, sys
try:
    d = json.loads(sys.stdin.read())["hookSpecificOutput"]
    assert d["hookEventName"] == "PostToolUse"
    sys.stdout.write(d["additionalContext"])
except Exception as e:
    sys.stdout.write("NOT-JSON " + repr(e))' 2>/dev/null)
    [[ "$WR_NOTE" == NOT-JSON* ]] && WR_FAULT+=" not the PostToolUse additionalContext shape: ${out:0:120}"
    return 0
}
wr_is() {  # $1 label, $2 "silent" or the rule names the note must hold, $3 the rule names it must not hold
    local n
    if [[ -n "$WR_FAULT" ]]; then bad "point-worktree-rules ($1): $WR_FAULT"; return; fi
    if [[ "$2" == silent ]]; then
        if [[ -z "$WR_NOTE" ]]; then ok "point-worktree-rules is silent: $1"
        else bad "point-worktree-rules ($1): expected no note, got: ${WR_NOTE:0:200}"; fi
        return
    fi
    [[ -n "$WR_NOTE" ]] || { bad "point-worktree-rules ($1): expected a note naming $2, got none"; return; }
    for n in $2; do
        [[ "$WR_NOTE" == *"/.claude/rules/$n"* ]] || { bad "point-worktree-rules ($1): the note does not name $n: ${WR_NOTE:0:240}"; return; }
    done
    for n in ${3:-}; do
        [[ "$WR_NOTE" != *"/.claude/rules/$n"* ]] || { bad "point-worktree-rules ($1): the note names $n: ${WR_NOTE:0:240}"; return; }
    done
    ok "point-worktree-rules $1"
}
if [[ ! -f "$WR_HOOK" ]]; then
    bad "point-worktree-rules.sh is missing from .claude/hooks/"
else
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs")"
    wr_is "names the rules a worktree C# file matches" "cs.md patterns.md" "traps/mission.md always.md entry.md"
    [[ "$WR_NOTE" == *"$WR_WT_M/.claude/rules/cs.md"* ]] && ok "point-worktree-rules gives the rule file inside the file's own checkout" \
        || bad "point-worktree-rules: the note does not give $WR_WT_M/.claude/rules/cs.md: ${WR_NOTE:0:240}"
    # The retro miner finds this hook's note by its opening words (tools/harness_retro.py reach_note). The
    # hook's real note goes through the miner here, so a reworded note cannot empty the miner's column.
    wr_miner() {  # prints True or False: does the miner count $WR_NOTE as a note that named rules
        printf '%s' "$WR_NOTE" | "$HPY" -c 'import sys
sys.path.insert(0, sys.argv[1])
import harness_retro
print(harness_retro.reach_note([sys.stdin.read()]))' "$REPO/tools" 2>/dev/null
    }
    [[ "$(wr_miner)" == True ]] && ok "the retro miner counts the hook's real note as rules named" \
        || bad "tools/harness_retro.py reach_note does not recognise the hook's note: ${WR_NOTE:0:120}"
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs")"
    wr_is "the second matching access of one session" silent
    wr_run "$(wr_pl s1 Edit "$WR_WT_M/Main/Mission/Agent.cs")"
    wr_is "names only the rule not yet named, on an Edit" "traps/mission.md" "cs.md patterns.md"
    wr_run "$(wr_pl s2 Write "$WR_WT_M/Main/Mission/Sub/Deep.cs")"
    wr_is "keeps a single * inside one folder, on a Write" "cs.md patterns.md" "traps/mission.md"
    wr_run "$(wr_pl s3 Read "$WR_WT_M/sub/CLAUDE.md")"
    wr_is "matches a glob with no slash at any depth" "entry.md" "cs.md"
    wr_run "$(wr_pl s4 Read "$WR_WT_M/.claude/rules/cs.md")"
    wr_is "a Read of a rule file, which would call for the rule about rules" silent
    wr_run "$(wr_pl s4 Edit "$WR_WT_M/.claude/rules/cs.md")"
    wr_is "names the rule that covers rule files on an Edit of one" "entry.md"
    wr_run "$(wr_pl s5 Edit "$WR_WT_M/.claude/rules/traps/mission.md")"
    wr_is "a rule file one folder down, which .claude/rules/*.md does not reach" silent
    wr_run "$(wr_pl s6 Read "$WR_MAIN_M/Main/Foo.cs")"
    wr_is "a file in the session's own checkout, where the harness loads the rules" silent
    wr_run "$(wr_pl s6 Read "$WR_OTHER_M/Main/Foo.cs")"
    wr_is "a file in another repository" silent
    wr_run "$(wr_pl s6 Read "$WR_LOOSE_M/Main/Foo.cs")"
    wr_is "a file in no repository" silent
    wr_run "$(wr_pl s6 Read "$WR_WT_M/docs/none.md")"
    wr_is "a worktree file no rule matches" silent
    # A subagent has its own context: what its session was told is not in it.
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs" ag1)"
    wr_is "tells a subagent although its session was told" "cs.md patterns.md"
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs" ag1)"
    wr_is "the second matching access of one subagent" silent
    [[ -f "$WR_L/s1.rules" && -f "$WR_L/s1.ag1.arules" ]] && ok "point-worktree-rules keeps one state file for the session and one for the subagent" \
        || bad "point-worktree-rules: expected s1.rules and s1.ag1.arules under $WR_L: $(ls -A "$WR_L" 2>/dev/null | tr '\n' ' ')"
    # A session that started in the worktree gets no rule for a file in the main checkout either.
    wr_run "$(wr_pl s7 Read "$WR_MAIN_M/Main/Foo.cs")" "$WR_WT_M"
    wr_is "names the main checkout's rules for a session that started in a worktree" "cs.md patterns.md"
    [[ "$WR_NOTE" == *"$WR_MAIN_M/.claude/rules/cs.md"* ]] && ok "point-worktree-rules gives the main checkout's own rule file there" \
        || bad "point-worktree-rules: the note does not give $WR_MAIN_M/.claude/rules/cs.md: ${WR_NOTE:0:240}"
    wr_run "$(wr_pl '' Read "$WR_WT_M/Main/Foo.cs")"
    wr_is "a payload with no session id" silent
    # A Windows path arrives with JSON-doubled backslashes, maybe in another case; NTFS ignores case.
    WR_WT_W=$(cygpath -w "$WR_WT" 2>/dev/null || echo "$WR_WT")
    if [[ -e "${WR_WT_M,,}/main/foo.cs" ]]; then
        wr_run "$(wr_pl s8 Read "${WR_WT_W,,}\\main\\foo.cs")"
        wr_is "matches a lower-case Windows backslash path" "cs.md patterns.md"
    else
        echo "  note: this file system is case-sensitive, so the case-folded path row is SKIPPED (not passed)"
    fi
    # After a compaction the session has lost the rule text, so SessionStart forgets what it was told.
    printf '{"hook_event_name":"SessionStart","source":"compact","session_id":"s1"}' \
        | CLAUDE_PROJECT_DIR="$WR_MAIN_M" timeout -k 2 10 bash "$WR_HOOK" >"$SANDBOX/wr.out" 2>"$SANDBOX/wr.err"
    WR_RC=$?
    [[ $WR_RC == 0 && ! -s "$SANDBOX/wr.out" && ! -s "$SANDBOX/wr.err" && ! -e "$WR_L/s1.rules" && -f "$WR_L/s1.ag1.arules" ]] \
        && ok "point-worktree-rules forgets the session's notes at SessionStart without a word, and keeps a subagent's" \
        || bad "point-worktree-rules at SessionStart: rc $WR_RC, stdout $(head -c 80 "$SANDBOX/wr.out"), stderr $(head -c 80 "$SANDBOX/wr.err"), left: $(ls -A "$WR_L" 2>/dev/null | tr '\n' ' ')"
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs")"
    wr_is "names the rules again after a SessionStart" "cs.md patterns.md"
    # A compaction inside a subagent carries its agent_id: the subagent lost the rule text, its session did not.
    printf '{"hook_event_name":"SessionStart","source":"compact","session_id":"s1","agent_id":"ag1"}' \
        | CLAUDE_PROJECT_DIR="$WR_MAIN_M" timeout -k 2 10 bash "$WR_HOOK" >"$SANDBOX/wr.out" 2>"$SANDBOX/wr.err"
    WR_RC=$?
    [[ $WR_RC == 0 && ! -s "$SANDBOX/wr.out" && ! -s "$SANDBOX/wr.err" && ! -e "$WR_L/s1.ag1.arules" && -f "$WR_L/s1.rules" ]] \
        && ok "point-worktree-rules forgets a subagent's notes at the subagent's compaction, and keeps the session's" \
        || bad "point-worktree-rules at a subagent's compaction: rc $WR_RC, stderr $(head -c 80 "$SANDBOX/wr.err"), left: $(ls -A "$WR_L" 2>/dev/null | tr '\n' ' ')"
    wr_run "$(wr_pl s1 Read "$WR_WT_M/Main/Foo.cs" ag1)"
    wr_is "names the rules to the subagent again after its compaction" "cs.md patterns.md"
    # Only a SessionStart forgets. A tool payload that carries no file path leaves the notes in place.
    wr_run '{"hook_event_name":"PostToolUse","tool_name":"Read","session_id":"s1","tool_input":{}}'
    if [[ -z "$WR_FAULT" && -z "$WR_NOTE" && -f "$WR_L/s1.rules" ]]; then
        ok "point-worktree-rules keeps the session's notes on a tool payload with no file path"
    else
        bad "point-worktree-rules (a tool payload with no file path): fault '$WR_FAULT', note '${WR_NOTE:0:80}', left: $(ls -A "$WR_L" 2>/dev/null | tr '\n' ' ')"
    fi
    # A Write whose content spells the SessionStart key is still a Write: the key sits escaped in a string.
    WR_TRAP=$("$HPY" -c 'import json, sys
print(json.dumps({"hook_event_name": "PostToolUse", "tool_name": "Write", "session_id": "s12",
                  "tool_input": {"file_path": sys.argv[1], "content": "\"hook_event_name\":\"SessionStart\""}}))' "$WR_WT_M/Main/Foo.cs")
    wr_run "$WR_TRAP"
    wr_is "reads a Write whose content spells the SessionStart key as a Write" "cs.md patterns.md"
    # Silence would read as "no rule applies". A checkout whose .git file it cannot read gets a note.
    wr_run "$(wr_pl s9 Read "$WR_BROKEN_M/Main/Foo.cs")"
    if [[ -z "$WR_FAULT" && "$WR_NOTE" == *unchecked* && "$WR_NOTE" == *"$WR_BROKEN_M"* ]]; then
        ok "point-worktree-rules says unchecked, not absent, when it cannot read a checkout's .git file"
    else
        bad "point-worktree-rules: expected an unchecked note naming $WR_BROKEN_M, got: ${WR_FAULT}${WR_NOTE:0:200}"
    fi
    [[ "$(wr_miner)" == False ]] && ok "the retro miner does not count the hook's unchecked note as rules named" \
        || bad "tools/harness_retro.py reach_note counts the unchecked note, which names no rule: ${WR_NOTE:0:120}"
    wr_run "$(wr_pl s9 Read "$WR_BROKEN_M/Main/Foo.cs")"
    wr_is "the second access under a checkout it could not read" silent
    # Housekeeping: a new session's first note deletes state older than 7 days, and only that.
    printf 'x\n' > "$WR_L/old.rules"; touch -d '8 days ago' "$WR_L/old.rules"
    printf 'x\n' > "$WR_L/old.ag.arules"; touch -d '8 days ago' "$WR_L/old.ag.arules"
    printf 'x\n' > "$WR_L/two.rules"; touch -d '2 days ago' "$WR_L/two.rules"
    wr_run "$(wr_pl s10 Read "$WR_WT_M/Main/Foo.cs")"
    [[ ! -e "$WR_L/old.rules" && ! -e "$WR_L/old.ag.arules" && -e "$WR_L/two.rules" ]] \
        && ok "point-worktree-rules deletes state files older than 7 days, and only those" \
        || bad "point-worktree-rules: the 7-day cleanup left: $(ls -A "$WR_L" 2>/dev/null | tr '\n' ' ')"
    # Checkouts of other shapes, built from hand-written .git files (deep review 2026-11-25, Tooling F1, F5, F8).
    wr_tree() {  # $1 folder, $2 the text of its .git file: a checkout with the C# rule and one C# file
        mkdir -p "$1/.claude/rules" "$1/Main"
        cp "$WR_MAIN/.claude/rules/cs.md" "$1/.claude/rules/cs.md"
        printf 'class Foo {}\n' > "$1/Main/Foo.cs"
        printf '%s\n' "$2" > "$1/.git"
    }
    # A worktree under the project's own .claude/worktrees (EnterWorktree, isolation: "worktree") is inside
    # $CLAUDE_PROJECT_DIR and is still a checkout of its own: Main/**/*.cs does not match a path under it.
    wr_tree "$WR_MAIN/.claude/worktrees/iso" "gitdir: $WR_MAIN_M/.git/worktrees/iso"
    wr_run "$(wr_pl s13 Read "$WR_MAIN_M/.claude/worktrees/iso/Main/Foo.cs")"
    wr_is "names the rules of a worktree under the project's .claude/worktrees" "cs.md"
    [[ "$WR_NOTE" == *"$WR_MAIN_M/.claude/worktrees/iso/.claude/rules/cs.md"* ]] && ok "point-worktree-rules gives that nested worktree's own rule file" \
        || bad "point-worktree-rules: the note does not give the nested worktree's own cs.md: ${WR_NOTE:0:240}"
    printf '# notes\n' > "$WR_MAIN/.claude/worktrees/notes.md"
    wr_run "$(wr_pl s13 Read "$WR_MAIN_M/.claude/worktrees/notes.md")"
    wr_is "a file of the session's own checkout that sits in .claude/worktrees itself" silent
    # A plain folder there is no checkout: its files belong to the session's own checkout, where the
    # harness loads the rules (CLAUDE.md matches a glob with no slash at any depth).
    mkdir -p "$WR_MAIN/.claude/worktrees/plain"
    printf '# c\n' > "$WR_MAIN/.claude/worktrees/plain/CLAUDE.md"
    wr_run "$(wr_pl s13 Read "$WR_MAIN_M/.claude/worktrees/plain/CLAUDE.md")"
    wr_is "a plain folder under .claude/worktrees, which is no checkout" silent
    wr_tree "$SANDBOX/wr-rel" "gitdir: ../wr-main/.git/worktrees/rel"
    wr_run "$(wr_pl s14 Read "$(wr_m "$SANDBOX/wr-rel")/Main/Foo.cs")"
    wr_is "reads a relative gitdir from the checkout's own folder" "cs.md"
    wr_tree "$SANDBOX/wr-sub" "gitdir: ../wr-main/.git/modules/sub"
    wr_run "$(wr_pl s14 Read "$(wr_m "$SANDBOX/wr-sub")/Main/Foo.cs")"
    wr_is "a submodule, whose .git file names no worktree" silent
    wr_tree "$SANDBOX/wr-alien" "gitdir: $WR_OTHER_M/.git/worktrees/alien"
    wr_run "$(wr_pl s14 Read "$(wr_m "$SANDBOX/wr-alien")/Main/Foo.cs")"
    wr_is "a linked worktree of another repository" silent
    wr_tree "$SANDBOX/wr-lost" "gitdir: ../wr-nowhere/.git/worktrees/lost"
    wr_run "$(wr_pl s14 Read "$(wr_m "$SANDBOX/wr-lost")/Main/Foo.cs")"
    if [[ -z "$WR_FAULT" && "$WR_NOTE" == *unchecked* && "$WR_NOTE" == *"wr-lost"* && "$WR_NOTE" != *"holds no gitdir line"* ]]; then
        ok "point-worktree-rules says unchecked, with the true cause, when a relative gitdir names no folder"
    else
        bad "point-worktree-rules: expected an unchecked note for wr-lost that does not claim a missing gitdir line, got: ${WR_FAULT}${WR_NOTE:0:240}"
    fi
    if [[ "$WR_WT_M" =~ ^([A-Za-z]):/(.*)$ ]]; then
        wr_run "$(wr_pl s15 Read "/${BASH_REMATCH[1],,}/${BASH_REMATCH[2]}/Main/Foo.cs")"
        wr_is "matches a Git Bash /e/ path" "cs.md patterns.md"
    else
        echo "  note: no drive letter on this file system, so the Git Bash drive-path row is SKIPPED (not passed)"
    fi
    # The rule loader finds rules at any depth, so the hook must too.
    mkdir -p "$WR_WT/.claude/rules/a/b"
    printf -- '---\npaths:\n  - "Main/Mission/Sub/*.cs"\n---\n\n# deep\n' > "$WR_WT/.claude/rules/a/b/deep.md"
    wr_run "$(wr_pl s16 Read "$WR_WT_M/Main/Mission/Sub/Deep.cs")"
    wr_is "names a rule two folders down" "a/b/deep.md cs.md" "traps/mission.md"
    rm -rf "$SANDBOX/wr-rel" "$SANDBOX/wr-sub" "$SANDBOX/wr-alien" "$SANDBOX/wr-lost"
    # The slow path: every rule of the real repository read for one file, inside 4 s.
    cp -r "$REPO/.claude/rules/." "$WR_WT/.claude/rules/"
    WR_T0=$(date +%s%N)
    wr_run "$(wr_pl s11 Read "$WR_WT_M/Main/Features/X/Hooks/FooPatch.cs")"
    WR_MS=$(( ($(date +%s%N) - WR_T0) / 1000000 ))
    wr_is "names the repository's own C# and Harmony rules for a patch file" "csharp-architecture.md csharp-patterns.md harmony-patches.md" "xslt.md hook-authoring.md"
    (( WR_MS < 4000 )) && ok "point-worktree-rules answers over every real rule in ${WR_MS} ms, under the 4 s bar" \
        || bad "point-worktree-rules took ${WR_MS} ms over the real rules; the bar is 4 s"
fi
# The matcher knows letters, digits and / . _ - * ? only. A glob with any other character matches
# nothing, so a rule that gained one would go quiet in every worktree: fail here first.
WR_ODD=$(cd "$REPO" && "$HPY" - <<'PY'
import re
from pathlib import Path
odd = []
for r in sorted(Path('.claude/rules').rglob('*.md')):
    t = r.read_text(encoding='utf-8-sig').replace('\r\n', '\n')
    if not t.startswith('---\n'):
        continue
    for line in t[4:t.find('\n---', 4)].split('\n'):
        m = re.match(r'^\s+-\s+["\']?(.*?)["\']?\s*$', line)
        if m and not re.fullmatch(r'[A-Za-z0-9/._*?-]+', m.group(1)):
            odd.append(f'{r.name}: {m.group(1)}')
        # The hook reads the block list only: an inline `paths: [..]` would match nothing.
        m = re.match(r'^paths:\s*(\S.*)$', line)
        if m:
            odd.append(f'{r.name}: inline form `paths: {m.group(1)}`')
print('; '.join(odd))
PY
)
[[ -z "$WR_ODD" ]] && ok "every paths: glob in .claude/rules uses only characters point-worktree-rules can match" \
    || bad "point-worktree-rules cannot match these globs, so their rules would never be named in a worktree: $WR_ODD"
WR_REG=$(cd "$REPO" && "$HPY" - <<'PY'
import json
d = json.load(open('.claude/settings.json', encoding='utf-8'))
post = [g.get('matcher', '') for g in d['hooks'].get('PostToolUse', []) for h in g['hooks']
        if h['command'].endswith('/point-worktree-rules.sh')]
start = [h['command'].rsplit('/', 1)[-1] for g in d['hooks'].get('SessionStart', []) for h in g['hooks']
         if 'point-worktree-rules.sh' in h['command']]
print('+'.join(post), ';', '+'.join(start))
PY
)
[[ "$WR_REG" == 'Read|Edit|Write ; point-worktree-rules.sh' ]] \
    && ok "point-worktree-rules is registered on PostToolUse Read|Edit|Write, and on SessionStart" \
    || bad "point-worktree-rules registrations are '$WR_REG'; expected PostToolUse 'Read|Edit|Write' and SessionStart 'point-worktree-rules.sh'"
rm -rf "$WR_MAIN" "$WR_WT" "$WR_OTHER" "$WR_LOOSE" "$WR_BROKEN"

# ---------------------------------------------------------------------------
head2 "8. tools/context_budget_scan.sh runs under set -u and measures the launch load"
# Nothing else runs this script, and it reads the budget from tools/lint_docs.py: an unbound
# variable or a broken JSON handshake would otherwise surface only when someone runs the scan.
for mode in "" "--verbose"; do
    SCAN_OUT=$(timeout -k 2 60 bash -u tools/context_budget_scan.sh $mode 2>&1)
    SCAN_RC=$?
    if [[ $SCAN_RC -ne 0 ]]; then
        bad "scan.sh ${mode:-(default)} exit $SCAN_RC: $(printf '%s' "$SCAN_OUT" | tail -2 | tr '\n' ' ')"
    elif ! grep -q 'Per custom-agent spawn' <<< "$SCAN_OUT"; then
        bad "scan.sh ${mode:-(default)} printed no per-spawn line"
    elif grep -q 'NOT measured' <<< "$SCAN_OUT"; then
        bad "scan.sh ${mode:-(default)} could not read the budget: $(grep 'NOT measured' <<< "$SCAN_OUT" | head -1)"
    else
        ok "scan.sh ${mode:-(default)} ran clean under set -u"
    fi
done
# A session in a sibling worktree loads the main checkout's memory, so the scan must read that file.
SC_H="$SANDBOX/sc-home"
SC_M="$SANDBOX/scanmain"
SC_W="$SANDBOX/scansibling"
mkdir -p "$SC_H/.claude/projects/e--x-scanmain/memory"
printf 'one line\n' > "$SC_H/.claude/projects/e--x-scanmain/memory/MEMORY.md"
git init -q "$SC_M" \
    && git -C "$SC_M" -c user.name=t -c user.email=t@t commit -q --allow-empty -m base \
    && git -C "$SC_M" worktree add -q "$SC_W"
mkdir -p "$SC_W/tools"
cp tools/context_budget_scan.sh "$SC_W/tools/"
SC_OUT=$(HOME="$SC_H" timeout -k 2 60 bash "$SC_W/tools/context_budget_scan.sh" --verbose 2>&1)
grep -q 'e--x-scanmain/memory/MEMORY.md' <<< "$SC_OUT" \
    && ok "scan.sh reads the main checkout's MEMORY.md from a sibling worktree" \
    || bad "scan.sh missed the main checkout's MEMORY.md from a sibling worktree: $(printf '%s' "$SC_OUT" | grep -i memory | head -2)"
# The fallback search for a memory folder ends at the checkout's own name, so another project that holds the name is not read.
mkdir -p "$SC_H/.claude/projects/e--x-scanmain-old/memory"
printf 'another project\n' > "$SC_H/.claude/projects/e--x-scanmain-old/memory/MEMORY.md"
SC_OUT=$(HOME="$SC_H" timeout -k 2 60 bash "$SC_W/tools/context_budget_scan.sh" --verbose 2>&1)
grep -q 'e--x-scanmain-old/memory/MEMORY.md' <<< "$SC_OUT" \
    && bad "scan.sh read another project's MEMORY.md through its fallback" \
    || ok "scan.sh's fallback does not read another project that holds the checkout's name"
rm -rf "$SC_H/.claude/projects/e--x-scanmain-old"
# A card counts as linked through the archive MEMORY.md links, and a card nothing reaches is named.
SC_D="$SC_H/.claude/projects/e--x-scanmain/memory"
mkdir -p "$SC_D/features"
printf -- '- [archive](archive.md)\n' > "$SC_D/MEMORY.md"
printf -- '- [reached](features/reached.md)\n' > "$SC_D/archive.md"
printf 'x\n' > "$SC_D/features/reached.md"
printf 'x\n' > "$SC_D/features/lost.md"
SC_OUT=$(HOME="$SC_H" timeout -k 2 60 bash "$SC_W/tools/context_budget_scan.sh" 2>&1)
SC_LINE=$(grep 'does not reach' <<< "$SC_OUT")
if [[ "$SC_LINE" == *features/lost.md* && "$SC_LINE" != *features/reached.md* && "$SC_LINE" != *archive.md* ]]; then
    ok "scan.sh names the card nothing reaches and follows the archive to the rest"
else
    bad "scan.sh orphan line is wrong: $SC_LINE"
fi
# A linked folder that ends in .md must not stop the walker, or a dead link and an orphan go unreported.
mkdir -p "$SC_D/dir.md"
printf -- '- [archive](archive.md)\n- [folder](dir.md)\n- [gone](gone.md)\n' > "$SC_D/MEMORY.md"
SC_OUT=$(HOME="$SC_H" timeout -k 2 60 bash "$SC_W/tools/context_budget_scan.sh" 2>&1)
if grep -q 'links files that do not exist: gone.md' <<< "$SC_OUT" && grep -q 'does not reach.*features/lost.md' <<< "$SC_OUT"; then
    ok "scan.sh's walker survives a linked folder named like a page"
else
    bad "scan.sh's walker stopped on a linked folder: $(grep -iE 'memory' <<< "$SC_OUT" | head -3)"
fi
rm -rf "$SC_H" "$SC_M" "$SC_W"

# ---------------------------------------------------------------------------
head2 "Summary"
printf '  %d passed, %d failed\n' "$PASS" "$FAIL"
if (( FAIL > 0 )); then
    printf '\n  Failures:\n'
    printf '    - %s\n' "${FAILED_DETAIL[@]}"
    exit 1
fi
exit 0
