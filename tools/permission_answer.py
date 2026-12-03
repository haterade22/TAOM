#!/usr/bin/env python3
"""The answer to a permission prompt that Claude Code itself would show in bypass mode, so that no session waits for a person.

A PermissionRequest hook for ~/.claude/settings.json, matcher `Bash|PowerShell|Monitor`, so it serves every repository of this
machine (docs/features/git-guard.md, "Claude Code's own prompts"). It answers only in bypassPermissions mode:

- "allow" for a command that Claude Code could not check. The maintainer runs sessions all night and approves these unread.
- "deny", with what to do instead, for a command that deletes something. Claude Code asks about a deletion in this mode only
  when it hits a drive, the home folder, a folder at the top of a drive, or a path it cannot read. A hook can approve even
  `rm -rf /` (tested 2026-12-03 with 2.1.334), and nothing brings a drive back.

In every other mode, and on any fault of its own, it prints nothing and the prompt shows as before.
"""
import json
import re
import sys

DELETES = re.compile(
    r"(?i)(?<![\w.-])(?:(?:rm|rmdir|rd|ri|del|erase|unlink|shred|remove-item|clear-content|format-volume|clear-disk|diskpart|mkfs(?:\.\w+)?)(?:\.exe)?(?![\w-])"
    r"|format(?:\.com)?\s+[a-z]:|dd\s[^\n]*\bof=|find\s[^\n]*\s-(?:delete|exec)|robocopy\s[^\n]*/(?:mir|purge|move?)\b|rsync\s[^\n]*--delete)"
    r"|\bDelete\(|\brmtree\(|\brmSync\(|\brimraf\b")
REASON = ("This command did not run. Claude Code could not clear it as a safe deletion, and nobody is there to approve it. Do not repeat it. Delete by a "
          "literal path at least two folders below the drive, in a command of its own, without a variable or a wildcard in the first folders. If that is "
          "not possible, leave it, name it in your report and go on. If it is your working folder, leave that folder first with a cd in a command of its own. "
          "If the command deletes nothing, write it more simply.")


def answer(request):
    """The decision for a PermissionRequest payload, or None to show the prompt."""
    if request.get("permission_mode") != "bypassPermissions" or request.get("tool_name") not in ("Bash", "PowerShell", "Monitor"):
        return None
    command = (request.get("tool_input") or {}).get("command")
    if not isinstance(command, str) or not command.strip():
        return None
    return {"behavior": "deny", "message": REASON} if DELETES.search(command) else {"behavior": "allow"}


def main():
    try:
        decision = answer(json.loads(sys.stdin.buffer.read().decode("utf-8", "replace")))
    except Exception:
        return 0
    if decision:
        print(json.dumps({"hookSpecificOutput": {"hookEventName": "PermissionRequest", "decision": decision}}))
    return 0


if __name__ == "__main__":
    sys.exit(main())
