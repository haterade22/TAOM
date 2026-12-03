#!/usr/bin/env bash
# block-dangerous-git.sh
# PreToolUse (Bash and PowerShell) hook: before a git command that can PERMANENTLY DISCARD
# uncommitted or unpushed work, _gitguard.py saves an undo point and lets it run, or denies with the
# reason (docs/features/git-guard.md). It never asks: until 2026-12-03 it did, which stood an
# unattended session still for hours, and every prompt was approved unread. This file finds the
# calls; everything else is allowed with `{}`.
#
# Guarded (work-destroying ops TAOM did not previously cover):
#   git reset --hard        discards uncommitted working-tree + index changes
#   git clean -f[d]         deletes untracked files
#   git branch -D           force-deletes a branch (may orphan commits); also -d -f, -df, --delete -f
#   git checkout -- / . / ./ / dir/. / -f   discards working-tree changes
#   git switch --discard-changes / -f / --force   the same, spelled with switch
#   git restore <path>      discards working-tree changes (--staged / -S alone is SAFE → allowed)
#   git stash drop|clear    discards stashed work
#   git worktree remove --force / -f   deletes a worktree with its uncommitted and untracked files
#   git reflog expire|delete, git update-ref -d / --stdin / <all-zero id>, git prune,
#   git gc --prune=<date>, git repack -a|-A with -d   remove the recovery net every other op
#                           relies on, the undo points among it
# Long options match by git's unambiguous-prefix rule (long_is): --del, --forc, --disc, --work.
#
# Left ungated: checkout -B, switch -C and branch -f move an existing branch, which the reflog
# can undo. Known gaps (recorded follow-ups): git global options the stripper below does not know
# (-P, --no-optional-locks) hide the subcommand. Since #985 a quoted `;` no longer splits a segment,
# and wrapper words and shell grammar in front of git (timeout, env, command, time, nice, nohup,
# xargs, stdbuf, { ! if then do ...) are read past. Still out: sudo, exec, eval, watch, $(...), case
# arms and cmd /c. The sed split is only the fallback when Python is unavailable. The 2026-09-29
# additions follow ECC's gateguard list (docs/reviews/adopt-ecc-2026-09-29.md).
#
# Deliberately does NOT touch `git push` — owned by validate-push.sh.
#
# Detection is SEGMENT-ANCHORED, not substring-anywhere: the command is split on
# shell separators (| ; && ||) and each segment is checked only if it is an
# actual `git <subcommand>` invocation (after stripping env-var prefixes, wrappers and git
# global flags like -C / -c / --no-pager). This avoids false-positives on
# commands that merely MENTION a destructive phrase as data — e.g.
# `echo "git reset --hard"`, `git log | grep "git reset --hard"`,
# `git commit -m "git reset --hard"` all ALLOW. (Found by review 2026-05-29.)
#
# Calibrated to TAOM: save-and-allow; detection fails open (any parse error → allow), a guarded call that
# cannot be saved is denied.
# Concept (recalibrated) from mattpocock/skills git-guardrails, whose version
# hard-blocked ALL pushes with no override — wrong for TAOM.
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
taom_pybin_degraded "block-dangerous-git" "destructive git commands" jq && { echo '{}'; exit 0; }

# The command as POSIX-shell text (plan 027): _pybin.sh taom_hook_command hands a PowerShell
# command back as the Bash text of the same command and names git `git` wherever it is the
# command (`GIT`, `git.exe`, a path). Without Python it reads the raw command with jq, as Bash text.
COMMAND=$(taom_hook_command posix block-dangerous-git)

# Fail-open: nothing to inspect → allow.
[[ -z "${COMMAND:-}" ]] && { echo '{}'; exit 0; }

REASON="" JUDGE=""

# long_is WORD --option: WORD names --option the way git reads it. git takes any unambiguous prefix
# of a long option (--del is --delete, --forc is --force; validate-push learned this in #689), and
# `--opt=value` carries its value in the same word. Four characters minimum: shorter prefixes are
# ambiguous for every option gated here. A prefix git would reject as ambiguous only costs a prompt.
long_is() {
  local w=${1%%=*}
  [[ ${#w} -ge 4 && "$2" == "$w"* ]]
}

# A destructive verb is only matched when it is the actual command of a segment, never as text
# inside a quoted arg or a pipe target.
# Segments, each from its command word on (#985): taom_hook_segments (_pybin.sh) reads the quote-aware
# split past VAR=value, shell grammar and wrappers such as timeout, env and xargs, so `timeout 60 git
# reset --hard` and `{ git reset --hard; }` are judged as the bare form, and adds the quote-blind
# pieces, so nothing the old sed split caught goes unasked. Without Python it falls back to that sed split.
SEGMENTS=$(taom_hook_segments block-dangerous-git)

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
  # _gitguard.py knows more spellings than the patterns below (an abbreviated --hard, a checkout of a path without --,
  # git rm -f, a quoted global option), so each of these verbs reaches it. The patterns decide only when it cannot answer.
  [[ "$seg" =~ [[:space:]](reset|clean|branch|switch|checkout|restore|rm|worktree|stash|update-ref|reflog|prune|gc|repack)([[:space:]]|$) ]] && JUDGE=1
  rest="${seg#git}"; rest="${rest#"${rest%%[![:space:]]*}"}"
  # strip git global flags that precede the subcommand
  while [[ "$rest" =~ ^(-c[[:space:]]+[^[:space:]]+|-C[[:space:]]+[^[:space:]]+|--git-dir[=[:space:]][^[:space:]]+|--work-tree[=[:space:]][^[:space:]]+|--no-pager|-p|--paginate|--bare|--no-replace-objects|--literal-pathspecs)[[:space:]]+(.*)$ ]]; do
    rest="${BASH_REMATCH[2]}"; rest="${rest#"${rest%%[![:space:]]*}"}"
  done

  # `rest` now begins with the git subcommand + its args. Match destructive forms.
  if [[ "$rest" =~ ^reset([[:space:]].*)?[[:space:]]--hard ]]; then
    REASON="git reset --hard discards all uncommitted working-tree and index changes"
  elif [[ "$rest" =~ ^clean([[:space:]].*)?[[:space:]](-[a-zA-Z]*f|--force) ]]; then
    REASON="git clean -f deletes untracked files permanently"
  elif [[ "$rest" =~ ^branch([[:space:]]|$) ]]; then
    # -D, or delete plus force in any spelling: -d -f, -df, -fd, --delete --force, --del --forc.
    del=0; frc=0
    set -f; WORDS=($rest); set +f
    for w in "${WORDS[@]:1}"; do
      if [[ "$w" == --* ]]; then
        long_is "$w" --delete && del=1
        long_is "$w" --force && frc=1
      elif [[ "$w" == -* ]]; then
        [[ "$w" == *D* ]] && { del=1; frc=1; }
        [[ "$w" == *d* ]] && del=1
        [[ "$w" == *f* ]] && frc=1
      fi
    done
    (( del && frc )) && REASON="git branch -D force-deletes a branch and may orphan unmerged commits"
  elif [[ "$rest" =~ ^switch([[:space:]]|$) ]]; then
    # --discard-changes, --force and -f throw away working-tree changes, like checkout -f.
    set -f; WORDS=($rest); set +f
    for w in "${WORDS[@]:1}"; do
      if [[ "$w" == --* ]]; then
        { long_is "$w" --discard-changes || long_is "$w" --force; } \
          && REASON="git switch --discard-changes/-f discards working-tree changes"
      elif [[ "$w" == -* && "$w" == *f* ]]; then
        REASON="git switch --discard-changes/-f discards working-tree changes"
      fi
    done
  elif [[ "$rest" =~ ^worktree[[:space:]]+remove([[:space:]]|$) ]]; then
    # Without --force git refuses a dirty worktree itself; with it, uncommitted and untracked work goes.
    set -f; WORDS=($rest); set +f
    for w in "${WORDS[@]:2}"; do
      if { [[ "$w" == --* ]] && long_is "$w" --force; } || [[ "$w" != --* && "$w" == -* && "$w" == *f* ]]; then
        REASON="git worktree remove --force deletes the worktree with its uncommitted and untracked files"
      fi
    done
  elif [[ "$rest" =~ ^reflog[[:space:]]+(expire|delete)([[:space:]]|$) ]]; then
    REASON="git reflog expire/delete removes the history that makes every other lost commit recoverable"
  elif [[ "$rest" =~ ^update-ref([[:space:]].*)?[[:space:]](-d|--stdin)([[:space:]]|$) ]] \
       || [[ "$rest" =~ ^update-ref[[:space:]].*[[:space:]]0{40}(0{24})?([[:space:]]|$) ]]; then
    # -d, a `delete <ref>` line on --stdin, or the all-zero id as the new value all delete a ref.
    # (update-ref has no --delete.)
    REASON="git update-ref deletes a ref directly and may orphan its commits"
  elif [[ "$rest" =~ ^prune([[:space:]]|$) || "$rest" =~ ^gc[[:space:]](.*[[:space:]])?--prune= \
       || "$rest" =~ ^repack[[:space:]](.*[[:space:]])?-[a-zA-Z]*[aA] ]]; then
    REASON="git prune, gc --prune= and repack -ad delete the unreachable commits that undo points are"
  elif [[ "$rest" =~ ^stash[[:space:]]+(drop|clear) ]]; then
    REASON="git stash drop/clear permanently discards stashed work"
  elif [[ "$rest" =~ ^checkout([[:space:]]|$) ]]; then
    after="${rest#checkout}"
    if [[ "$after" =~ (^|[[:space:]])(--([[:space:]]|$)|--force|-f([[:space:]]|$)|\.(/)?([[:space:]]|$)) ]] || [[ "$after" =~ /\.([[:space:]]|$) ]]; then
      REASON="git checkout discards working-tree changes for the named paths"
    fi
  elif [[ "$rest" =~ ^restore([[:space:]]|$) ]]; then
    # restore --staged (or -S) WITHOUT --worktree (or -W) only unstages (safe) → allow; else
    # discards worktree. Short flags bundle: -SW is both. -s takes the rest of its word as the
    # source tree, so the S in -sSTABLE is part of a tree name, never --staged.
    staged=0; wt=0
    set -f; WORDS=($rest); set +f
    for w in "${WORDS[@]:1}"; do
      if [[ "$w" == --* ]]; then
        long_is "$w" --staged && staged=1
        long_is "$w" --worktree && wt=1
      elif [[ "$w" == -* ]]; then
        flags=${w#-}; flags=${flags%%s*}
        [[ "$flags" == *S* ]] && staged=1
        [[ "$flags" == *W* ]] && wt=1
      fi
    done
    if (( staged && ! wt )); then
      :
    else
      REASON="git restore discards working-tree changes for the named paths"
    fi
  fi
done

# No guarded verb → allow.
[[ -z "$REASON$JUDGE" ]] && { echo '{}'; exit 0; }

# What is left of 26 s of the 30 s registration. EPOCHREALTIME is the wall clock, which can be set back, so it is capped.
# A bash without it gets a fixed 5 s, which stays inside the registration after a reader that overran.
LEFT=5
[[ -n "$T0" ]] && LEFT=$(( (26000000 - ${EPOCHREALTIME//[!0-9]/} + T0) / 1000000 ))
(( LEFT > 26 )) && LEFT=26
# TAOM_GUARD_SECONDS=0 gives the guard no time, so it denies every call it recognizes (tools/test_hooks.sh 7e).
SECS=$((LEFT - 1)); [[ "${TAOM_GUARD_SECONDS:-}" == 0 ]] && SECS=0
if [[ -n "${PYBIN:-}" ]] && (( LEFT >= 2 )); then
  OUT=$(printf '%s' "$INPUT" | timeout -k 1 "$LEFT" "$PYBIN" "$TAOM_HOOKS_DIR/_gitguard.py" danger "$SECS" 2>/dev/null)
  [[ "$OUT" == '{'* ]] && { printf '%s\n' "$OUT"; exit 0; }
fi

# No Python, a crash or no time left: nothing was saved, so a call that the patterns know does not run. REASON is this file's own fixed text.
[[ -z "$REASON" ]] && { echo '{}'; exit 0; }
printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"[git guard] This command did not run: %s, and no undo point could be made (no Python, a crash or no time left). Commit the work first, then run the git call by itself."}}\n' "$REASON"
exit 0
