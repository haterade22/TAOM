#!/usr/bin/env bash
# block-broad-git-add.sh
# PreToolUse (Bash and PowerShell) hook: before a git command that stages EVERYTHING in the working
# tree, rather than the paths you actually touched, _gitguard.py judges the repository it runs in.
# In a shared checkout with changes it denies and names them; in a private worktree it lets the
# command run and lists the paths beside the result (docs/features/git-guard.md). It never asks
# a person, which it did until 2026-12-03. Everything else is allowed with `{}`.
#
# Guarded (every form that stages paths the caller did not name):
#   git add -A / --all / .      stages every change in the tree, including other sessions'
#   git add -u / --update       stages every tracked modification — same hazard
#   git commit -a / -am         stages every tracked modification, then commits it
#
# WHY THIS EXISTS. TAOM is routinely worked by more than one session at once, so the
# working tree regularly holds edits their author has not finished. CLAUDE.md has said
# "Stage explicitly (git add <paths>), never git add -A" since 2026-08-07, and the rule
# has been broken three times anyway:
#   2026-08-07  a rebase auto-stash was left unrestored; a session committed over the top
#               and another session's source silently reverted to HEAD.
#   2026-08-08  a CHANGELOG entry was appended into a file carrying live conflict markers
#               and swept into one commit with a second session's work.
#   2026-08-09  two #434 CHANGELOG entries were swept into an unrelated enlistment commit
#               (6d96f81d), which was then pushed. The prose half of a change landed under
#               a subject that does not describe it, and the code half did not land at all.
# Prose did not stop it because nothing enforced the prose. This does.
#
# Deliberately NOT guarded: `git add <explicit paths>` (the correct form, however many
# paths), `git add -p` (interactive, you see each hunk), `git commit` without -a.
#
# Detection is SEGMENT-ANCHORED, not substring-anywhere: the command is split on shell
# separators (| ; && ||) and each segment is checked only if it is an actual
# `git <subcommand>` invocation (after stripping env-var prefixes and git global flags).
# So `git commit -m "use git add -A"` and `echo "git add -A"` both ALLOW.
# Mirrors block-dangerous-git.sh's parser verbatim — same category, same conventions.
#
# Calibrated to TAOM: fail-open (any parse error → allow).
#
# Returns: {} to allow, {"hookSpecificOutput":{...,"additionalContext":"..."}} to allow with a note beside the
# result, {"hookSpecificOutput":{...,"permissionDecision":"deny",...}} to refuse.

set -uo pipefail

# The deadline starts at the first command: a killed gate fails open (#680), so _gitguard.py gets what the two readers left.
T0=${EPOCHREALTIME//[!0-9]/}

INPUT=$(cat)

# Prefilter: every decision below needs the text `git` in the command, and Claude Code never
# escapes an ASCII letter, so a raw payload without it cannot concern this gate. Exiting
# here skips the _pybin.sh probe and both reader runs, posix and commands (three Python starts),
# on most Bash calls.
# Match the raw text, never a token regex: a newline before `git` arrives as \n.
# tools/test_hooks.sh 4c checks both directions.
# Never skip on an escape: JSON writes a letter either literally or as a \u escape,
# so a payload holding any \u takes the full parse, and the raw test is safe
# whatever writes the payload.
# git in any case (plan 027): the reader reads GIT as git, so the raw test must let it through.
[[ "$INPUT" == *[Gg][Ii][Tt]* || "$INPUT" == *'\u'* ]] || { echo '{}'; exit 0; }

# Resolve a safe Python (never a Microsoft Store alias — those hang forever).
source "$(dirname "${BASH_SOURCE[0]}")/_pybin.sh"

# Fail open, but never fail silent: for a gate, no output reads as "nothing to report".
taom_pybin_degraded "block-broad-git-add" "blanket git add / commit -a" jq && { echo '{}'; exit 0; }

# The command as POSIX-shell text (plan 027): _pybin.sh taom_hook_command hands a PowerShell
# command back as the Bash text of the same command and names git `git` wherever it is the
# command (`GIT`, `git.exe`, a path). Without Python it reads the raw command with jq, as Bash text.
COMMAND=$(taom_hook_command posix block-broad-git-add)

# Fail-open: nothing to inspect → allow.
[[ -z "${COMMAND:-}" ]] && { echo '{}'; exit 0; }

REASON=""

# A flag is only matched when it belongs to the segment's own git invocation, never as text inside
# a quoted arg or a pipe target.
# Segments, each from its command word on (#985): taom_hook_segments (_pybin.sh) reads the quote-aware
# split past VAR=value, shell grammar and wrappers such as timeout, env and xargs, so `timeout 60 git
# reset --hard` and `{ git reset --hard; }` are judged as the bare form, and adds the quote-blind
# pieces, so nothing the old sed split caught goes unasked. Without Python it falls back to that sed split.
SEGMENTS=$(taom_hook_segments block-broad-git-add)

# Split into an array under set -f, never a here-string: Git Bash 5.3 hangs forever on one of
# 65,536 to 65,663 bytes of text, and a killed gate fails open (#681). An empty segment is dropped,
# which is harmless: it is no git invocation.
set -f; IFS=$'\n'; SEG_LIST=($SEGMENTS); IFS=$' \t\n'; set +f
for seg in "${SEG_LIST[@]}"; do
  [[ -n "$REASON" ]] && break
  seg="${seg#"${seg%%[![:space:]]*}"}"                       # ltrim
  # strip leading env-var assignments: VAR=value ...
  while [[ "$seg" =~ ^[A-Za-z_][A-Za-z0-9_]*=[^[:space:]]*[[:space:]]+(.*)$ ]]; do
    seg="${BASH_REMATCH[1]}"; seg="${seg#"${seg%%[![:space:]]*}"}"
  done
  # only inspect actual git invocations
  [[ "$seg" =~ ^git([[:space:]]|$) ]] || continue
  rest="${seg#git}"; rest="${rest#"${rest%%[![:space:]]*}"}"
  # strip git global flags that precede the subcommand
  while [[ "$rest" =~ ^(-c[[:space:]]+[^[:space:]]+|-C[[:space:]]+[^[:space:]]+|--git-dir[=[:space:]][^[:space:]]+|--work-tree[=[:space:]][^[:space:]]+|--no-pager|-p|--paginate|--bare|--no-replace-objects|--literal-pathspecs)[[:space:]]+(.*)$ ]]; do
    rest="${BASH_REMATCH[2]}"; rest="${rest#"${rest%%[![:space:]]*}"}"
  done

  # `git commit-tree` / `commit-graph` are different commands — never match them.
  [[ "$rest" =~ ^commit- ]] && continue

  # Strip quoted spans before looking at flags, so a MESSAGE that contains a flag is
  # never read as one: `git commit -m "fix: add -a flag"` must not trip the -a branch.
  # Segment-splitting alone does not cover this — the quote is inside the segment.
  # Without a fork (plan 027): the sed this replaces ran once per git segment, and 100 git
  # segments took over 5 s on a loaded machine, past the 5 s registration (a killed gate allows).
  # Same result as sed -E "s/\"[^\"]*\"//g; s/'[^']*'//g": double-quoted spans, then single.
  # The loop is quadratic in one segment's length (a 100 KB commit message took 2.5 s), so a long
  # segment takes the one sed instead, which is linear (deep review of plan 027).
  if (( ${#rest} > 4096 )); then
    rest=$(printf '%s' "$rest" | sed -E "s/\"[^\"]*\"//g; s/'[^']*'//g")
  else
    for q in '"' "'"; do
      kept=""
      while [[ "$rest" == *"$q"*"$q"* ]]; do
        kept+=${rest%%"$q"*}
        rest=${rest#*"$q"}
        rest=${rest#*"$q"}
      done
      rest=$kept$rest
    done
  fi

  if [[ "$rest" =~ ^add([[:space:]]|$) ]]; then
    after="${rest#add}"
    # -A / --all / -u / --update anywhere in the args, or a bare `.` / `./` pathspec.
    if [[ "$after" =~ (^|[[:space:]])(-[a-zA-Z]*A[a-zA-Z]*|--all)([[:space:]]|$) ]]; then
      REASON="git add -A stages every change in the tree, not the paths you touched"
    elif [[ "$after" =~ (^|[[:space:]])(-[a-zA-Z]*u[a-zA-Z]*|--update)([[:space:]]|$) ]]; then
      REASON="git add -u stages every tracked modification, not the paths you touched"
    elif [[ "$after" =~ (^|[[:space:]])\.(/)?([[:space:]]|$) ]]; then
      REASON="git add . stages every change under the current directory"
    fi
  elif [[ "$rest" =~ ^commit([[:space:]]|$) ]]; then
    after="${rest#commit}"
    # -a / --all, including bundled short flags like -am. Exclude --amend, which is a
    # different thing entirely.
    if [[ "$after" =~ (^|[[:space:]])--all([[:space:]]|$) ]]; then
      REASON="git commit --all stages every tracked modification before committing"
    elif [[ "$after" =~ (^|[[:space:]])-[a-zA-Z]*a[a-zA-Z]*([[:space:]]|$) ]]; then
      REASON="git commit -a stages every tracked modification before committing"
    fi
  fi
done

# Not a broad-staging form → allow.
[[ -z "$REASON" ]] && { echo '{}'; exit 0; }

# What is left of 26 s of the 30 s registration. EPOCHREALTIME is the wall clock, which can be set back, so it is capped.
# A bash without it gets a fixed 5 s, which stays inside the registration after a reader that overran.
LEFT=5
[[ -n "$T0" ]] && LEFT=$(( (26000000 - ${EPOCHREALTIME//[!0-9]/} + T0) / 1000000 ))
(( LEFT > 26 )) && LEFT=26
if [[ -n "${PYBIN:-}" ]] && (( LEFT >= 2 )); then
  OUT=$(printf '%s' "$INPUT" | timeout -k 1 "$LEFT" "$PYBIN" "$TAOM_HOOKS_DIR/_gitguard.py" add "$((LEFT - 1))" 2>/dev/null)
  [[ "$OUT" == '{'* ]] && { printf '%s\n' "$OUT"; exit 0; }
fi
echo '{}'
exit 0
