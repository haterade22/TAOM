# Supporters' newsletter kit (Patreon and Afdian)

This kit builds the long supporters' newsletter: the text and its graphic cards, in English for
Patreon and in Simplified Chinese for Afdian (afdian.com/a/ageofmen). Each edition is a folder
here. The text of each edition, as written for posting, is in `docs/releases/`:

| Edition | Covers | Record |
|---|---|---|
| [2026-12](2026-12/) | v2.0.42 and v2.0.43, the 11 December development build | [English](../../docs/releases/2026-12-01-patreon-newsletter.md), [Chinese](../../docs/releases/2026-12-01-afdian-newsletter-zh.md) |

## What an edition holds

- `_src/*.html`: one card for each graphic, 1200 px wide. `_src/_base.css` sets the look (Cinzel
  and EB Garamond; the Chinese copy adds Noto Serif SC and sets no italics). The page colour is
  magenta, and `render.py` crops the picture to the pixels that are not magenta.
- `_src/render.py [name ...]`: renders each card with headless Chrome to `images/<name>.png`.
- `_src/gen_kingdoms.py <troop_roles.json>`: writes `kingdoms_1.html` and `kingdoms_2.html` from the
  troop role data. Give it the file from the build the newsletter describes (origin trunk for a
  development build).
- `_src/gen_roles.py`: writes the two role cards. Its text is written by hand from the role data.
- `_src/gen_galleries.py`: crops the art and the game screenshots into `_src/assets/g_*.jpg` and
  writes the `gal_*.html` cards. The crop boxes and the source paths are in its `CROPS` table.
- `_src/gen_newsletter.py`: the English text, as blocks (`h2`, `h3`, `p`, `ul`, `short`, `img`,
  `quote`, `note`). It writes `newsletter_PASTE.html` (the page to copy from), `newsletter_PREVIEW.html`,
  `newsletter.md` and `upload/NN_<card>.png`, numbered in the order the text uses them. It fails on
  an em or en dash in the text.
- `zh/`: the same for Chinese. `zh/gen_newsletter_zh.py` also writes `afdian_body.html` (headings as
  `h1` and `h2`, a `{{IMG:NN}}` line at each picture), `upload_jpg/` (JPEG copies under Afdian's
  10 MB limit) and `cover_2x1.jpg`. `zh/GLOSSARY.md` holds the terms the edition used.

Not in git: the art crops, `logo.png`, `white_tree.png` and the feature art in `_src/assets/`, and
everything a run writes (`.gitignore`). The fixed art is in the last working folder under
`E:\TAOM_Patreon\`.

## Making the next edition

1. Copy the newest edition folder to `E:\TAOM_Patreon\<YYYY-MM>-newsletter\`. Copy `_src/assets/`
   from the last working folder. A run writes about 100 MB for each language, so never run an edition in the repo.
2. Find the window. It starts at the `Window:` line in the last edition's record and ends today.
   Collect and choose the items with Steps 1 to 3 of the `discord-post` skill: the release notes,
   then the body of every commit, then the feature doc of each item you explain in depth.
3. Write `SOURCES.md` in the working folder as you go: the window, each source you read, and each
   claim that is UNVERIFIED. A claim with no source comes out of the text.
4. Change the cards and the text blocks. Mark each item "Public" (in the public build) or
   "Supporters' build" (a newer tag or the development build). The newest tag is not the public
   build: on 2026-12-01 the public build was v2.0.42 and v2.0.43 was for supporters only. Ask the
   maintainer whether that changed before you write the first card. Find the build that holds an
   item with `git tag --contains <sha>`.
5. Run `python _src/gen_kingdoms.py <troop_roles.json>`, `python _src/gen_roles.py` and
   `python _src/gen_galleries.py`, then `python _src/render.py` and `python _src/gen_newsletter.py`.
6. Run the player-post gate on a framed copy of `newsletter.md`: put
   `======== MESSAGE 1 of 1 ========` above the text and `======== END ========` below it, then
   run `python tools/check_discord_post.py <copy> --limit 100000`. It must exit 0. Fix the text,
   never the gate.
7. Have a second reader check every claim and every graphic against the sources, then fix what
   it finds.
8. Patreon: open `newsletter_PASTE.html` and follow the four steps at its top. The main media
   picture is `upload/00_header_MAIN_MEDIA.png`.

## The Chinese edition

1. Translate with the Chinese team's own terms. Read `tools/translation_reference/cns.json`, the
   CNs language files and [rca-cn-style-2026-11-16.md](../../docs/reviews/rca-cn-style-2026-11-16.md)
   (review #1421: the team's term wins). Start from the last edition's `zh/GLOSSARY.md`.
2. If the game shows a feature in English (no Chinese row yet), write the Chinese name with the
   English in brackets the first time, for example 大型战斗（Large Battles）.
3. Orcs are 奥克 and goblins are 半兽人. The mod is 魔戒人类纪元. Credits keep the people's handles.
4. Have a second reader check the translation against the glossary and the English text.
5. Translate the cards in `zh/_src/`, then run the same steps as the English edition from
   `zh/_src/`, and run `python zh/gen_newsletter_zh.py`.

## Posting on Afdian

The maintainer publishes. A session prepares the post up to the Publish button.

1. In the Afdian dashboard, open New Post, then Article (`afdian.com/edit/article`).
2. Run the steps in [afdian_post.js](afdian_post.js) in order, one at a time, with the browser
   tool. Check each result before the next step.
3. In step 5, the text count and hash must equal those of `afdian_body.html`. Get them with
   `python -c "import re,html,hashlib; s=re.sub(r'\{\{IMG:\d+\}\}','',open('afdian_body.html',encoding='utf-8').read()); t=re.sub(r'\s+','',html.unescape(re.sub(r'<[^>]+>','',s))); print(len(t), hashlib.sha256(t.encode()).hexdigest()[:16])"`.
4. Set the plan to Public. The default is Sponsor-only.
5. Scroll the whole article by eye. Then leave the tab for the maintainer.

## Traps

- **The chariot art folder:** its name holds an outside author's name. No tracked text, caption or
  picture names that author. `gen_galleries.py` finds the folder by pattern (`chariot_*` with
  `out\rhun2`), so its name never enters a script.
- **Erebor's gate:** show our own model only, never concept art (maintainer, 2026-12-01). The
  renders are in `kingdom_kits\erebor_gate\package\preview\`.
- **Credits:** "Luiz" in commit bodies and REDACTEDSTUFF are the same person. Use the handle.
- **The repo is public.** `SOURCES.md` goes into the `docs/releases/` record as it is. Write in it
  only what may be public: a plan the maintainer tells you in chat stays out unless he says it may
  go in.
- **The browser's page translator** (Edge) can rewrite the Afdian editor into English. Afdian step 1
  stops it. Check for `_msthash` attributes before you hand over.
- **The Afdian cover:** the file input looks filled, but the cover stays empty. Use step 6.
