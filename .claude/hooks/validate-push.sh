#!/bin/bash
# PreToolUse hook (Bash and PowerShell): hard-blocks a force push to a protected branch
# (AGENTS.md "Git and commits"). It is the only force-push guard: GitHub protects no branch (D29).

# The deadline starts at the first command (#680). A killed gate fails open, so the judge gets what
# is left of 20 s and an overrun is denied; the 30 s registration is only a backstop. The budget was
# 3.0 s until an ordinary push under load ran out of it and prompted the maintainer, who prefers a
# longer wait to a prompt (2026-11-28); 20 s stays inside the 24 s bar of test 4b. The digits of
# EPOCHREALTIME (bash 5.0 or later) are microseconds; it is empty in an older bash.
T0=${EPOCHREALTIME//[!0-9]/}
INPUT=$(cat)

# Prefilter: a push is only judged at a `push` token, and Claude Code never escapes an
# ASCII letter, so a raw payload without the text `push` cannot concern this gate. Exiting
# here skips the _pybin.sh probe and the parse on every Bash call without the word, other git
# calls included. Match the raw text, never a token regex: a newline before a command
# arrives as \n. tools/test_hooks.sh 4c checks it.
# Never skip on an escape: JSON writes a letter either literally or as a \u escape,
# so a payload holding any \u takes the full parse, and the raw test is safe
# whatever writes the payload.
[[ "$INPUT" == *push* || "$INPUT" == *'\u'* ]] || exit 0

# Resolve a safe Python interpreter. Never a Microsoft Store alias: those hang forever.
# This MUST stay above the first "$PYBIN" use below. It was previously sourced at the
# bottom of the flag-parsing block, so PYBIN was empty when the reader ran, the command came
# back empty, and the force-push block was unreachable. Verified dead 2026-08-31: a
# `git push --force origin bannerlord-1.4.5` payload returned rc=0 with no output.
source "$(dirname "${BASH_SOURCE[0]}")/_pybin.sh"

# Protected branches: master and main (unused here, kept) and exactly the two live trunks.
# bannerlord-1.4.5 was missing until 2026-08-20, and when the release tags moved to
# bannerlord-1.5.x (v2.0.29 and v2.0.30 are on it) the list did not follow, so a force push
# to it passed unchallenged until plan 011. Named, not a bannerlord-* pattern (maintainer
# decision D30): a port branch such as bannerlord-1.5.0-port stays force-pushable. The trunks come
# first, so a pattern refspec such as refs/heads/* is reported by the branch it would hit. This
# array is the only list: the judge takes it as its arguments. An unforced delete of a trunk is not
# refused.
PROTECTED=(bannerlord-1.5.x bannerlord-1.4.5 main master)

# A deny, under hookSpecificOutput (a top-level decision is ignored, harness-facts.md), for a push this
# hook could not judge. Until 2026-12-03 it asked the user, which held an unattended session
# (docs/features/git-guard.md). $1 says why; it holds no quote or backslash, so it needs no JSON escaping.
unjudged() {
  printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"validate-push could not judge this push: %s. It did not run. Run the push again by itself in a short command, git push <remote> <branch>, never forced to a protected branch (%s)."}}\n' \
    "$1" "${PROTECTED[*]}"
  exit 0
}

# No verdict: no safe Python, a payload the reader could not parse (it prints unread), or a judge
# that failed or printed something else. Nothing can read the command then, so the raw payload
# decides (maintainer decision, #680; the bash judge that ran here was deleted). A force marker
# is refused: a short option holding f (-f, -vfu, and --force through its second dash), --m (--mirror and
# each prefix of it git accepts; it also refuses --message and the like, the safe side), a + (a
# +refspec), or a JSON \u escape, which could spell any of them. Anything else is allowed with a
# note. The scan is linear, about 85 ms a MB here with dash runs included, so it needs no size cap.
# It reads the payload from its "tool_input": key on, looked for in the first 2 KB only: the session
# id and transcript path before that key hold a UUID that usually matches, and a scan of the whole
# payload refused most pushes (#680 review), which saw Claude Code 2.1.241 put the key at offset
# 444 to 449. Past 2 KB, or with the key escaped, the whole payload is read, which only refuses more. A
# search of the whole payload for the key was quadratic in its offset (17.7 s for one after 256 KB).
FORCE_MARK='-[^[:space:]-]*f|--m|\+|\\u'
coarse() {
  local lead=${INPUT:0:2048} text=$INPUT pre
  if [[ $lead == *'"tool_input":'* ]]; then
    pre=${lead%%'"tool_input":'*}
    text=${INPUT:${#pre}}
  fi
  [[ $text =~ $FORCE_MARK ]] && unjudged "$1, and its text holds a force marker"
  [[ -n $PYBIN ]] && echo "validate-push: $1, so a push whose raw text holds no force marker is NOT checked. Gate failed OPEN." >&2
  exit 0
}

# Fail open, but never fail silent: for a gate, no output reads as "nothing to report". The shared
# helper names what goes unchecked (tools/test_hooks.sh 5b verifies every blocking gate carries it),
# and the coarse answer covers the rest.
taom_pybin_degraded "validate-push" "a push whose raw text holds no force marker" && coarse "no safe python"

# One Python run reads the payload and judges it (_shellwords.py verdict): push_candidates splits
# the command every way this gate reads it, and _pushjudge.py judges each line holding `push` until
# one refuses. The bash judge that ran here cost about 25 microseconds a word, so under load 250 KB
# of quoted text holding `push` outran the 5 s registration it then had, and the push ran unjudged
# (#680). The payload goes in through a pipe, never a here-string (#681: that hangs in bash itself,
# beyond any timeout). EPOCHREALTIME is the wall clock, which can be set back, so the budget is
# capped at 20 s as well.
LEFT=19000000
if [[ -n $T0 ]]; then
  LEFT=$(( 20000000 - ${EPOCHREALTIME//[!0-9]/} + T0 ))
  (( LEFT > 20000000 )) && LEFT=20000000
  (( LEFT < 300000 )) && unjudged "time ran out before it could be judged"
fi
printf -v BUDGET '%d.%06d' $(( LEFT / 1000000 )) $(( LEFT % 1000000 ))
VERDICT=$(printf '%s' "$INPUT" | timeout -k 0.3 "$BUDGET" "$PYBIN" "$TAOM_HOOKS_DIR/_shellwords.py" verdict "${PROTECTED[@]}" 2>/dev/null)
RC=$?
(( RC == 124 || RC == 137 )) && unjudged "the judge ran out of time"

TARGET=${VERDICT#*$'\t'}
case "$RC:$VERDICT" in
  0:block$'\t'?*)
    echo "BLOCKED: force push to '$TARGET' is not allowed. Do not retry with --no-verify or as a plain push; explain the block and ask the user whether to push to a non-protected branch." >&2
    exit 2 ;;
  0:warn$'\t'?*) exit 0 ;;
  0:allow)
    exit 0 ;;
esac
coarse "the judge gave no verdict (exit $RC)"
