#!/usr/bin/env bash
# block-dangerous-git.sh
# PreToolUse (Bash and PowerShell) hook with one refusal: a command that deletes the GitHub repository
# (gh repo delete, or a DELETE on repos/<owner>/<name>). The maintainer's rule of 2026-12-03: sessions
# delete work all the time in a cleanup, so every other git command runs, and nothing asks a person.
# Until that day this hook asked, which stood four sessions still for a whole night
# (docs/features/git-guard.md).
#
# Before a git call that discards work, _gitguard.py saves an undo point and says so beside the
# result. That is a net, not a gate: when it cannot save, the command runs all the same.
#
# Returns: {} to allow, {"hookSpecificOutput":{...,"additionalContext":"..."}} to allow with a note,
# {"hookSpecificOutput":{...,"permissionDecision":"deny",...}} for the one refusal.

set -uo pipefail

INPUT=$(cat)

# Prefilter on the raw payload, so that most calls start no Python: Claude Code never escapes an ASCII
# letter, and a payload with any \u escape takes the full parse (tools/test_hooks.sh 4c, 4d). Two things
# concern this hook: a GitHub client with a delete, and git with a verb that can discard work.
# Start-Process names the words one by one, so `repo` and `delete` need not stand together.
CLIENT='([Gg][Hh]|[Cc][Uu][Rr][Ll]|[Ii][Nn][Vv][Oo][Kk][Ee]-|[Ii][Rr][Mm]|[Ii][Ww][Rr]).*[Dd][Ee][Ll][Ee][Tt][Ee]|[Dd][Ee][Ll][Ee][Tt][Ee].*[Rr][Ee][Pp][Oo][Ss]/'
VERB='(reset|clean|branch|switch|checkout|restore|rm|worktree|stash|update-ref|reflog|prune|gc|repack)'
[[ "$INPUT" == *'\u'* || "$INPUT" =~ $CLIENT || ( "$INPUT" == *[Gg][Ii][Tt]* && "$INPUT" =~ $VERB ) ]] || { echo '{}'; exit 0; }

# Resolve a safe Python (never a Microsoft Store alias: those hang forever).
source "$(dirname "${BASH_SOURCE[0]}")/_pybin.sh"

# Without an answer of the guard (no Python, a crash, no time left) only the plain spelling is refused.
unread() {
  if [[ "$INPUT" =~ [Gg][Hh](\.exe)?[[:space:]]+repo[[:space:]]+delete ]]; then
    echo '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"[git guard] This command did not run: it names the deletion of a GitHub repository, which only the maintainer does, by hand."}}'
  else
    echo '{}'
  fi
  exit 0
}
taom_pybin_degraded "block-dangerous-git" "the deletion of the GitHub repository in any other spelling than gh repo delete" && unread

# 15 s of the 30 s registration. TAOM_READER_TIMEOUT shortens it and TAOM_GUARD_SECONDS=0 gives the guard no time, both for
# tools/test_hooks.sh.
LIMIT=${TAOM_READER_TIMEOUT:-15}
OUT=$(printf '%s' "$INPUT" | timeout -k 1 "$LIMIT" "$PYBIN" "$TAOM_HOOKS_DIR/_gitguard.py" danger "${TAOM_GUARD_SECONDS:-$((LIMIT - 1))}" 2>/dev/null)
[[ "$OUT" == '{'* ]] || unread
printf '%s\n' "$OUT"
exit 0
