---
name: discord-post
description: Use when asked for a Discord post, community update, progress report or player changelog, and for the release note in /release. Writes for non-coding players, then gates it.
argument-hint: "[release vX.Y.Z | progress since <tag or date>]"
---

# Discord player post

Write a post for TAOM's Discord community from the release notes and the commit log. The readers
play the mod and do not code. The standard is
[discord-post-style.md](../../../docs/reference/discord-post-style.md): read it before Step 3, each
time. Posting is the maintainer's: this skill ends with text he copies.

## Request: `$ARGUMENTS`

A **release post** (`release vX.Y.Z`, or a call from `/release` Phase 5) covers one build. A
**progress post** covers the work since the last post, released or not.

## Step 1: fix the window and the public build

**Who has which build.** A tag is not a build in players' hands. The public build is v2.0.42, and
v2.0.43 and later builds go to supporters only (Mike, 2026-12-01), until he says otherwise. A post
marks "out now" for everyone only what the public build holds, and names the rest as the
supporters' build. Ask him before Step 3 when a post rests on a build this paragraph does not cover.

**Release post.** The post's build is vX.Y.Z. The window is the previous tag to `HEAD`. The tag
itself does not exist yet when `/release` calls this skill, so never read "the newest tag" as this
release. The post has no "coming" part.

**Progress post.**

1. The window starts at the tag or date the request names. Otherwise it starts at the end named in
   the `Window:` line of the newest post's Sources section. Find that post by the date or version
   in the file names of `docs/releases/*-discord.md`, not by file time.
2. List the tags with their dates, and keep the ones inside the window:
   `git for-each-ref --sort=-creatordate --format='%(creatordate:short) %(refname:short)' 'refs/tags/v*'`.
3. For each tag in the window, note whether it is public or for supporters only ("Who has which
   build" above).

Done when you can state the window's two ends, the public build, and the supporters' build.

## Step 2: collect what changed

- **Release post:** the only source is the new `CHANGELOG.md` section, read as `/release` Phase 5
  describes.
- **Progress post, released part:** the `docs/releases/vX.Y.Z-discord.md` note of each tag in the
  window. Check each item you carry forward against the newest note: an item that shipped is never
  "coming".
- **Progress post, unreleased part:**
  `git log --no-merges --reverse --pretty='%h %an | %s' <start>..HEAD`, where `<start>` is the
  newest tag or the window start from Step 1, whichever is later. A "coming" item of the last post
  is repeated only when it shipped or changed since. Drop the `docs`,
  `chore` and `test` subjects and the scopes that are tooling (harness, hooks, tools, review,
  knowledge). Read the body of every commit that is left (`git show -s --format=%b <sha>`), because
  the subject does not say what the player gets, who gets it, or where.
- In a body, "No change for players yet" removes the item. "Not tested in game" keeps the item and
  goes into the Sources section.
- Art that is not in git comes only from what the maintainer says or a state file you read this turn.

Done when every item you plan to write has a note, a CHANGELOG entry or a commit body you read this
turn.

## Step 3: choose

1. Rank the items by what a player will notice first in the game.
2. The top 3 to 6 are the short version.
3. The one or two biggest get a spotlight (style doc, frame part 6). For each, read its
   `docs/features/<name>.md` this turn: the rules, the current values, and the settings table with
   its defaults. A spotlight explains rules the player can use; a value the doc calls untuned is
   written without its number.
4. Keep at most five fixes, the ones a player met as a crash, a freeze or a lost item.
5. Cut every item that fails the three reader questions in the style doc. A cut item needs no mention.

Done when each kept item has a group and, in a progress post, a part (out now, or coming).

## Step 4: write

Write `docs/releases/vX.Y.Z-discord.md` (release) or `docs/releases/YYYY-MM-DD-progress-discord.md`
(progress) in the frame and file shape of the style doc. Called from `/release`, write it in the
release checkout; `/release` Phase 6 commits it.

- A release post keeps the ⚠️ line `/release` Phase 5 requires for a setting that existing players
  must reset by hand. It goes in "Before you install".
- A fact `/release` wants on record that a player cannot use (a file hash, a missing tester list)
  goes in the Sources section, not in a message.
- The Sources section opens with the `Window:` line. It names the tags, logs and notes you read,
  each claim that is UNVERIFIED, and one proposed picture for each short-version line.

Then add the file's row under "Player-facing copy (Discord)" in `docs/INDEX.md`. Called from
`/release`, skip the row: Phase 5 adds it with the testers' link.

Done when the file exists and, for a progress post, its row is in `docs/INDEX.md` and
`python tools/check_doc_graph_ratchet.py` exits 0.

## Step 5: gate

1. `python tools/check_discord_post.py <file>` must exit 0. Fix the text, not the gate: rewrite a
   flagged line as what the player sees, or leave it out.
2. The gate cannot see three things. Check each by hand, line by line:
   - **Part:** every "out now" item is in the public build, and no "coming" item shipped already.
   - **Who and where:** a bullet says who gets the feature when the source limits it (a side, a
     people, a mode), and where to find it.
   - **Source:** a number, a name, a key or a claim about saves that you did not read this turn
     comes out, or goes to the Sources section as UNVERIFIED.
3. Read the post once as the player: after the short version alone, do you know the news and which
   of it you can play today? Rewrite any bullet that needs a second read.
4. A post gets a second reader before the hand-over: the writer misses limits the source states (a
   mode, a side, a default, work that shipped already). When the maintainer opted into workflows,
   run one checker for each message against the Step 2 sources and the shipped data, with each
   finding verified. Otherwise say in the hand-over that no independent fact check ran.

Done when the gate exits 0 and every bullet traces to a Step 2 source.

## Step 6: hand over

In the chat reply:

1. One line naming the audience.
2. Each message in its own fenced `markdown` block, so the maintainer can copy it directly.
3. The gate's length lines.
4. What he must confirm before he posts: the public build assumed in Step 1, each UNVERIFIED claim,
   and the pictures proposed.

Posting to Discord is the maintainer's action, never this skill's.
