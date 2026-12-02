# Discord player posts

How TAOM writes a Discord post for the community: a release post for a build, or a progress post
between builds. Most readers play the mod and do not code. The skill `/discord-post` runs the
procedure, and `python tools/check_discord_post.py <file>` gates the parts a machine can check. The
testers' checklist and a post for modders are other documents with other readers.

## The reader

The reader loves Middle-earth, plays the campaign, and reads the first screen of a post, often on a
phone. They want three answers, in this order:

1. What can I do now that I could not do before?
2. Is it in the build I have, or does it come later?
3. Does my save still work?

A line that answers none of the three does not belong in the post.

## Two kinds of post

| Kind | When | File |
|---|---|---|
| Release post | A build that players can download | `docs/releases/vX.Y.Z-discord.md` |
| Progress post | Work since the last post, released or not | `docs/releases/YYYY-MM-DD-progress-discord.md` |

Neither is the full record. `CHANGELOG.md` is, and the post never tries to list everything.

## The frame

The order is fixed, so a reader learns where to look.

1. **Title.** `# <emoji> TAOM <what>: <version or dates>`.
2. **Lead.** One or two sentences. In a progress post it says which part is playable today.
3. **`**The short version**`.** This exact line, then 3 to 6 lines with one emoji and one thing the
   player will do or see, the biggest first. A reader who stops here has the news. In a progress
   post each line starts with "Out now:" or "Next build:", so that reader also knows what is
   playable today.
4. **`## Out now in vX.Y.Z`.** One italic line under it: the game version and what happens to
   saves. Then groups of features. A group is a bold label, where to find the feature in
   parentheses, and two to four bullets. Small items go in one "Also" group, which may be longer.
5. **Fixed.** At most five fixes, each written as what the player saw. Then one line: "And many
   smaller fixes."
6. **`## Built, coming in the next build`** (progress post only). One italic line under it says the
   work is still in testing and can change. Then groups as in part 4.
   **Spotlight.** The one or two biggest features of the post get a deeper block, under
   `### <emoji> Spotlight: <name>`: one italic line (where it is, on or off at first), two or three
   sentences on what changes for the player, then how it works in short labelled lists, and a last
   "Try this" line that names one thing to do in the next battle or campaign. A spotlight explains
   the rules a player can use, in the player's words. It is what makes a reader want to try the
   feature (Mike, 2026-11-30), so the biggest feature never gets only three bullets.
7. **In the art workshop** (optional). Art that is not in the game yet, in one or two lines.
8. **Before you install** (release post only). One line names the modules to install together and
   the version they all read. After it, only the lines that changed for this build: a clean folder,
   a setting that was reset, a module that is no longer needed. When the build needs a new
   campaign, the lead says so too.
9. **Thank you.** People by the handle the commits or the maintainer give.
10. **Your turn.** One question to the community, and where a bug report goes. The post ends here.

## Writing rules

1. **Say what the player does or sees**, not what the code did.

   | Earlier post | Player post |
   |---|---|
   | "Elephant and mûmak crews stop at the engine's 2,040-agent limit, which crashed Custom Battle." | "Custom Battles with many mûmakil no longer crash." |
   | "Hard sends a quarter more attackers in every wave (138 in wave 1 instead of 110)" | "Hard sends a quarter more enemies in every wave." |
   | "A Gondor escort of 70 men costs about 488 gold a day instead of 732." | "Caravan guards cost about a third less." |
   | "MCM switch: Wave Fights at the Training Grounds (on)." | "You can switch it off in Mod Options." |
   | "castle_K4 belongs to Khand" | (left out) |

2. **Say where to find it, and who gets it**: "(from the main menu)", "(Q in battle)", "(in Mod
   Options)". Give no settings path longer than that. When the source limits a feature to a side,
   a people or a mode, the bullet says so: "Free Peoples players defend, evil players attack".
3. **One number in a bullet, at most**, and a share before a pair of values: "a quarter more", "about
   twice as many". Keep a number the player will meet in the game, such as a price or a level.
4. **Mark an optional feature** in the same words each time: "(optional, off at first)".
5. **Use the player's words.**

   | Do not write | Write |
   |---|---|
   | MCM | Mod Options |
   | vanilla | the base game |
   | agent | soldier, rider, creature |
   | CTD | crash |
   | daily tick, tick | each day, or leave it out |
   | an issue number, a commit count, an id such as `castle_K4` | nothing |

   A developer word with no row here has no player word: describe what the player sees, or leave
   the line out. A module folder the player installs, such as `TAOM_Map`, keeps its name.

6. **Leave out** tools, tests, docs, refactors, reviews and anything a player cannot notice in the
   game. A fix you cannot describe as something the player saw goes under "many smaller fixes".
7. **Released and unreleased work never share a section.** A tag is not a build in players' hands:
   the maintainer says which build is public. His word of 2026-12-01: the public build is v2.0.42,
   and v2.0.43 and later builds go to supporters only, so "out now" for everyone names only what
   v2.0.42 holds. For a build his word does not cover, ask him before the post is written. Before an
   item goes under "coming", check that the newest release note
   does not hold it already. A line about saves repeats only what the newest note says.
8. **Untested work gets one line**, at the top of the "coming" part. A request to test something
   goes in the testers' checklist, not in a feature bullet.
9. **Voice.** Write as a person who is glad to show the work: warm, direct, short sentences, Tolkien's
   names with their accents. A dry joke from the world is welcome ("No more orcs drinking in a Free
   Peoples tavern"). The STE rule for docs does not apply here. [Writing tells](writing-tells.md) do,
   and so does the ban on em and en dashes. Use no praise word the reader cannot check ("massive",
   "game-changing").
10. **Credit people, never guess a source.** Thank contributors by handle. Name an outside source of
    art or code only when the maintainer asks for it.
11. **Pictures.** With the hand-over, propose one picture or short clip for each line of the short
    version. The maintainer attaches them; the file holds text only.

## Length

A message holds 4,000 characters (the server posts with Nitro; Mike, 2026-11-30). A post is three
messages at most, and the first one must make sense alone. Spend the room on a spotlight, not on
more items. For an account without Nitro, run the
gate with `--limit 2000`.

## File shape

```text
# Paste-ready Discord post: <what>

<notes for the person who posts>

======== MESSAGE 1 of 2 ========
<message>
======== MESSAGE 2 of 2 ========
<message>
======== END ========

## Sources (not for Discord)
Window: <start> to <end commit or tag> (<date>).
<the tags, logs and notes read; every claim that is not verified; pictures proposed>
```

The gate reads only the messages. The Sources section is where issue numbers, commit counts and
"not tested in game" facts go. Its `Window:` line gives the next post its start.

## The gate

`python tools/check_discord_post.py <file>` prints each message's length and exits 1 on a finding.
Its docstring lists the rules: an empty file, length, message count, the short version block and
its "Out now" and "Next build" marks, the closing question, issue numbers, developer words, raw
ids, tester text, dashes, local paths and placeholders.

It cannot check these, and they stay with the writer (`/discord-post` Step 5): that each line is
true, that each item is in the right part, that a bullet says who gets the feature and where, and
that the voice is right.

## Why this standard exists

On 2026-11-30 all 27 posts then in `docs/releases/` were measured:

- 13 were over 4,000 characters; the longest had 7,714 words and 188 bullets.
- None had a highlights block, a picture or a link.
- Every note from v2.0.37 on opened with five to eight lines of install warnings.
- "MCM" appeared 33 times and "vanilla" 21 times, and three posts held 136 issue numbers.
- Five posts put "nobody has played this yet" lines inside their feature lists.

Each post was a short changelog: it told the player what changed in the code. The posts before
[2026-11-30-progress-discord.md](../releases/2026-11-30-progress-discord.md) predate this standard,
so take the shape from that file and not from them. The older
[v2.0.15 note](../releases/v2.0.15-discord.md) is still a good model for voice.
