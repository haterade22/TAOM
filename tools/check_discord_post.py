#!/usr/bin/env python
"""Discord player post gate: check a post for players who do not code before it is handed over.

Usage: python tools/check_discord_post.py FILE... [--limit 4000] [--max-messages 3]

The rules and their reasons are in docs/reference/discord-post-style.md. A post file holds one or
more messages, split by separator lines such as `======== MESSAGE 2 of 2 ========`. Text before a
`MESSAGE 1` separator is a note for the poster. The post ends at `======== END ========`, at
`## Sources (not for Discord)` or at the generated backlinks block; nothing after that is checked.

Prints each message's length, then one `file:line: rule: text` line per finding. Exit 0 when every
file is clean, 1 on a finding, 2 when a file cannot be read. Rules:

- empty: the file holds no message text.
- length: a message is over the limit, counted in UTF-16 units (an emoji counts 2), which is never
  lower than the count Discord shows.
- message-count: more messages than --max-messages.
- short-version: message 1 needs a `**The short version**` line before its first `## ` heading,
  followed by 3 to 6 lines; a blank line or a heading ends the block.
- short-version-part: the post has a heading that names the "next build", and a short-version
  line holds neither "Out now" nor "Next build".
- closing-ask: the last paragraph of the post holds no question (links and spoilers do not count).
- issue-number: `#` and three or more digits, "issue" or "PR" and a number, or an issue or pull
  request link.
- dev-word: a developer word in its developer sense (DEV_WORDS below).
- raw-id: a snake_case id that starts in lower case, such as `castle_K4`, or a commit hash. Module
  folder names such as `TAOM_Map` pass.
- tester-text: a "not tested", "nobody has played" or "check owed" line, which belongs in the
  testers' note.

Discord's own markup (`:emoji_name:`, `<#channel>`, `<@user>`, `<:emoji:id>`) is taken out of a
line before the issue-number and raw-id rules read it.
- em-dash, en-dash, local-path, placeholder: through check_public_text.check_text.

Pure stdlib.
"""
from __future__ import annotations

import argparse
import re
import sys
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from check_public_text import check_text  # noqa: E402

DEFAULT_LIMIT = 4000
DEFAULT_MAX_MESSAGES = 3
SHORT_VERSION = "**The short version**"

SEPARATOR_RE = re.compile(r"^=+ MESSAGE\b(?: (\d+))?.*=+\s*$")
END_RE = re.compile(r"^(?:=+ END =+\s*$|## Sources \(not for Discord\)|<!-- backlinks-start)")
COMING_RE = re.compile(r"^#{1,3} .*\bnext build\b", re.IGNORECASE)
HEADING_RE = re.compile(r"^#{1,6} ")
NOT_PROSE_RE = re.compile(r"https?://\S+|\|\|.*?\|\|")
PART_MARK_RE = re.compile(r"\b(?:out now|next build)\b", re.IGNORECASE)
PARAGRAPH_RE = re.compile(r"\n[ \t]*\n")
DISCORD_MARKUP_RE = re.compile(r":[a-z0-9_+-]+:|<[@#:&!a-zA-Z0-9_]*\d+>")
ISSUE_RE = re.compile(r"#\d{3,}|\bissues? #?\d+|/(?:issues|pull)/\d+|\bPR ?#?\d+", re.IGNORECASE)
RAW_ID_RE = re.compile(
    r"\b[a-z][a-z0-9]*_[A-Za-z0-9_]+\b"
    r"|\b(?=[0-9a-f]*[0-9])(?=[0-9a-f]*[a-f])[0-9a-f]{7,40}\b"
)
TESTER_RE = re.compile(
    r"\b(?:nobody|no one|no person) has (?:yet )?(?:played|tested|checked|tried|loaded|run)\b"
    r"|(?:\bnot|n't) (?:yet )?(?:been )?(?:tested|verified)\b"
    r"|(?:\bnot|n't) (?:yet )?(?:been )?(?:checked|played|tried|run) (?:this|it|these|them|on|in|with)\b"
    r"|\b(?:untested|unverified)\b|\bcheck (?:is )?owed\b|\bowed check\b|\bplay ?test",
    re.IGNORECASE,
)
DEV_WORDS = re.compile(
    r"\b(?:PRs?|Harmony patch\w*)\b"
    r"|(?i:\b(?:MCM|CTD|XML|DLLs?|vanilla|pull requests?|changesets?|shaders?|navmesh|prefabs?"
    r"|repos?|repository|refactor\w*"
    r"|(?:daily|hourly|weekly|campaign|mission) ticks?|(?:per|each|every) tick"
    r"|null (?:culture|reference|value|pointer|clan|party|hero)"
    r"|\d[\d,]{2,}[- ](?:agents?|commits?)|agents? (?:limit|cap|count)|commit (?:hash|body|message|log)"
    r")\b)"
)


@dataclass
class Message:
    lines: list[tuple[int, str]]

    @property
    def text(self) -> str:
        return "\n".join(raw for _, raw in self.lines).strip()

    @property
    def first_line(self) -> int:
        return next((number for number, raw in self.lines if raw.strip()), 0)


def discord_length(text: str) -> int:
    return len(text.encode("utf-16-le")) // 2


def split_messages(text: str) -> list[Message]:
    """The post's messages in order, each with its file line numbers; empty messages are dropped."""
    groups: list[list[tuple[int, str]]] = [[]]
    for number, raw in enumerate(text.splitlines(), 1):
        if END_RE.match(raw):
            break
        separator = SEPARATOR_RE.match(raw)
        if not separator:
            groups[-1].append((number, raw))
        elif separator.group(1) == "1" and len(groups) == 1:
            groups = [[]]
        else:
            groups.append([])
    return [message for message in map(Message, groups) if message.text]


def _short_version_problem(first: Message) -> str | None:
    rows = [raw.strip() for _, raw in first.lines]
    heading = next((i for i, raw in enumerate(rows) if raw.startswith("## ")), len(rows))
    if SHORT_VERSION not in rows[:heading]:
        return f"message 1 needs a {SHORT_VERSION} line before its first ## heading"
    count = len(_short_version_rows(first))
    if not 3 <= count <= 6:
        return f"the short version has {count} lines; it takes 3 to 6"
    return None


def _short_version_rows(first: Message) -> list[tuple[int, str]]:
    """The lines after the marker, up to the first blank line or heading."""
    rows: list[tuple[int, str]] = []
    seen = False
    for number, raw in first.lines:
        stripped = raw.strip()
        if not seen:
            seen = stripped == SHORT_VERSION
        elif not stripped or HEADING_RE.match(stripped):
            break
        else:
            rows.append((number, stripped))
    return rows


def check_post(text: str, limit: int = DEFAULT_LIMIT, max_messages: int = DEFAULT_MAX_MESSAGES) -> list[tuple[int, int, str, str]]:
    """Every finding as (message number, file line, rule, text), in message and line order."""
    messages = split_messages(text)
    if not messages:
        return [(0, 1, "empty", "the file holds no message text")]
    findings: list[tuple[int, int, str, str]] = []
    if len(messages) > max_messages:
        extra = messages[max_messages]
        findings.append((max_messages + 1, extra.first_line, "message-count",
                         f"{len(messages)} messages; the post takes at most {max_messages}"))
    problem = _short_version_problem(messages[0])
    if problem:
        findings.append((1, messages[0].first_line, "short-version", problem))
    elif any(COMING_RE.match(raw.strip()) for message in messages for _, raw in message.lines):
        for number, raw in _short_version_rows(messages[0]):
            if not PART_MARK_RE.search(raw):
                findings.append((1, number, "short-version-part", raw))
    last_paragraph = NOT_PROSE_RE.sub(" ", PARAGRAPH_RE.split(messages[-1].text)[-1])
    if "?" not in last_paragraph:
        last_line = next(number for number, raw in reversed(messages[-1].lines) if raw.strip())
        findings.append((len(messages), last_line, "closing-ask",
                         "the last paragraph asks the reader nothing"))

    owner = {number: index for index, message in enumerate(messages, 1) for number, _ in message.lines}
    line_count = len(text.splitlines())
    post_only = "\n".join(raw if number in owner else ""
                          for number, raw in enumerate(text.splitlines(), 1)) if line_count else ""
    for number, rule, raw in check_text(post_only):
        findings.append((owner.get(number, 0), number, rule, raw))

    for index, message in enumerate(messages, 1):
        length = discord_length(message.text)
        if length > limit:
            findings.append((index, message.first_line, "length", f"{length} of {limit} characters"))
        for number, raw in message.lines:
            plain = DISCORD_MARKUP_RE.sub(" ", raw)
            for rule, pattern, line in (("issue-number", ISSUE_RE, plain), ("dev-word", DEV_WORDS, raw),
                                        ("raw-id", RAW_ID_RE, plain), ("tester-text", TESTER_RE, raw)):
                if pattern.search(line):
                    findings.append((index, number, rule, raw.strip()))
    return sorted(findings, key=lambda finding: (finding[0], finding[1]))


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("files", nargs="+", type=Path)
    parser.add_argument("--limit", type=int, default=DEFAULT_LIMIT,
                        help="characters per message (4000 with Nitro, 2000 without)")
    parser.add_argument("--max-messages", type=int, default=DEFAULT_MAX_MESSAGES)
    args = parser.parse_args(argv)
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8", errors="backslashreplace")

    status = 0
    for path in args.files:
        try:
            text = path.read_text(encoding="utf-8-sig")
        except (OSError, UnicodeDecodeError) as error:
            print(f"{path}: cannot read: {error}", file=sys.stderr)
            return 2
        messages = split_messages(text)
        for index, message in enumerate(messages, 1):
            print(f"{path}: message {index} of {len(messages)}: "
                  f"{discord_length(message.text)} of {args.limit} characters")
        for _, number, rule, raw in check_post(text, args.limit, args.max_messages):
            status = 1
            print(f"{path}:{number}: {rule}: {raw}")
    return status


if __name__ == "__main__":
    sys.exit(main())
