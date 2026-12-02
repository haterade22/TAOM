"""Build the illustrated page of the settlement scene guide from the repo doc and the rendered cards.

Usage (from the working folder, after gen_cards.py and render.py):
    python build_guide.py --doc <repo>/docs/modding/recipe-build-a-settlement-scene.md

Writes ../scene-guide.html, one file with the pictures inside it. Each line `*[Picture NN: caption]*` of the doc becomes the
card CARDS[NN]. Fails when the doc names a picture that has no card, or a card that the doc never uses.
"""
import argparse
import base64
import html
import io
import re
import sys
from pathlib import Path

from PIL import Image

SRC = Path(__file__).resolve().parent
OUT = SRC.parent
CARDS = ["header", "road", "kinds", "village", "navmesh", "castle", "breach", "gate", "town", "levels", "crash", "handover"]
REPO = "https://github.com/haterade22/TAOM/blob/bannerlord-1.5.x/"

CSS = """
:root{--bg:#14100c;--panel:#1f1913;--line:rgba(217,180,95,.28);--gold:#d9b45f;--gold2:#f0d68f;--text:#efe5cc;--dim:#b9ad92;color-scheme:dark}
*{box-sizing:border-box}
html{scroll-behavior:smooth;scroll-padding-top:24px}
body{margin:0;background:var(--bg);color:var(--text);font:400 20px/1.6 'EB Garamond','Book Antiqua',Georgia,serif}
.wrap{display:grid;grid-template-columns:250px minmax(0,820px);gap:56px;max-width:1160px;margin:0 auto;padding:40px 24px 100px}
nav{position:sticky;top:32px;align-self:start;max-height:calc(100vh - 64px);overflow:auto;font-size:17px;line-height:1.35}
nav b{display:block;font:700 15px 'Cinzel',serif;letter-spacing:2px;color:var(--gold);margin-bottom:12px}
nav a{display:block;color:var(--dim);text-decoration:none;padding:6px 0 6px 14px;border-left:1px solid var(--line)}
nav a:hover,nav a:focus-visible{color:var(--gold2);border-color:var(--gold)}
h1{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
h2,h3{font-family:'Cinzel','Book Antiqua',serif;color:var(--gold2);line-height:1.25;text-wrap:balance}
h2{font-size:33px;font-weight:700;margin:72px 0 16px;padding-bottom:10px;border-bottom:1px solid var(--line)}
h3{font-size:24px;font-weight:700;margin:40px 0 10px}
p{margin:0 0 16px}ul,ol{margin:0 0 18px;padding-left:26px}li{margin:0 0 9px}
strong{color:var(--gold2);font-weight:600}a{color:var(--gold);text-underline-offset:3px}
code{font:400 .82em Consolas,Menlo,monospace;color:#f3dfae;background:rgba(217,180,95,.09);padding:1px 5px;border-radius:3px;overflow-wrap:anywhere}
figure{margin:28px 0 34px}figure img{display:block;width:100%;height:auto}
blockquote{margin:26px 0;padding:16px 22px;background:var(--panel);border:1px solid var(--line);border-radius:6px}blockquote p{margin:0}
.t{overflow-x:auto;margin:0 0 24px}table{border-collapse:collapse;width:100%;font-size:18px;line-height:1.4}
th{font:700 15px 'Cinzel',serif;color:var(--gold);text-align:left}th,td{padding:9px 12px;border-bottom:1px solid var(--line);vertical-align:top}
td.r,th.r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}
@media(max-width:940px){.wrap{display:block;padding:20px 16px 80px}nav{position:static;max-height:none;margin-bottom:28px}body{font-size:19px}h2{font-size:27px}}
@media(prefers-reduced-motion:reduce){html{scroll-behavior:auto}}
"""


def slug(s):
    return re.sub(r"[^a-z0-9]+", "-", re.sub(r"<[^>]+>", "", s).lower()).strip("-")


def inline(s, doc):
    codes = []
    s = re.sub(r"`([^`]+)`", lambda m: codes.append(m.group(1)) or f"\0{len(codes) - 1}\0", s)
    s = html.escape(s, quote=False)

    def link(m):
        text, url = m.groups()
        if not url.startswith(("http", "#")):
            path, _, frag = url.partition("#")
            target = (doc.parent / path).resolve()
            root = next(p for p in doc.parents if (p / "AGENTS.md").exists())
            url = REPO + target.relative_to(root).as_posix() + (f"#{frag}" if frag else "")
        return f'<a href="{html.escape(url)}">{text}</a>'
    s = re.sub(r"\[([^\]]+)\]\(([^)]+)\)", link, s)
    s = re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", s)
    s = re.sub(r"(?<!\*)\*([^*]+)\*(?!\*)", r"<em>\1</em>", s)
    return re.sub(r"\0(\d+)\0", lambda m: f"<code>{html.escape(codes[int(m.group(1))], quote=False)}</code>", s)


def picture(number, caption, used):
    if number >= len(CARDS):
        sys.exit(f"the doc names picture {number}, there are {len(CARDS)} cards")
    used.add(number)
    buf = io.BytesIO()
    im = Image.open(OUT / "images" / f"{CARDS[number]}.png").convert("RGB")
    im.save(buf, "JPEG", quality=90, optimize=True)
    data = base64.b64encode(buf.getvalue()).decode()
    lazy = "" if number == 0 else ' loading="lazy"'
    return f'<figure><img src="data:image/jpeg;base64,{data}" alt="{html.escape(caption)}" width="{im.width}" height="{im.height}"{lazy}></figure>'


def build(doc):
    text = doc.read_text(encoding="utf-8").split("<!-- backlinks-start")[0]
    out, toc, used = [], [], set()
    for block in re.split(r"\n\s*\n", text.strip()):
        lines = block.strip("\n").split("\n")
        m = re.fullmatch(r"\*\[Picture (\d+): (.+)\]\*", block.strip())
        if m:
            out.append(picture(int(m.group(1)), m.group(2), used))
            continue
        while lines and re.match(r"#{1,3} ", lines[0]):
            level, title = lines[0].split(" ", 1)
            body, ident = inline(title, doc), slug(title)
            if level == "##":
                toc.append((ident, body))
            out.append(f'<h{len(level)} id="{ident}">{body}</h{len(level)}>')
            lines = lines[1:]
        if not lines or lines == ["---"]:
            continue
        if lines[0].startswith("|"):
            cells = [[inline(c.strip(), doc) for c in re.split(r"(?<!\\)\|", ln.strip().strip("|"))] for ln in lines if not re.fullmatch(r"\|[-:| ]+\|", ln.strip())]
            right = [c.strip().endswith(":") for c in lines[1].strip().strip("|").split("|")]
            row = lambda cs, t: "<tr>" + "".join(f'<{t}{" class=r" if right[i] else ""}>{c}</{t}>' for i, c in enumerate(cs)) + "</tr>"  # noqa: E731
            out.append('<div class="t"><table>' + row(cells[0], "th") + "".join(row(c, "td") for c in cells[1:]) + "</table></div>")
        elif lines[0].startswith("> "):
            out.append("<blockquote><p>" + inline(" ".join(ln.lstrip("> ") for ln in lines), doc) + "</p></blockquote>")
        elif re.match(r"(- |\d+\. )", lines[0]):
            tag = "ul" if lines[0].startswith("- ") else "ol"
            items = []
            for ln in lines:
                if re.match(r"(- |\d+\. )", ln):
                    items.append(re.sub(r"^(- |\d+\. )", "", ln))
                else:
                    items[-1] += " " + ln.strip()
            out.append(f"<{tag}>" + "".join(f"<li>{inline(i, doc)}</li>" for i in items) + f"</{tag}>")
        else:
            out.append("<p>" + inline(" ".join(lines), doc) + "</p>")
    if used != set(range(len(CARDS))):
        sys.exit(f"cards the doc never uses: {[CARDS[i] for i in set(range(len(CARDS))) - used]}")
    nav = "<nav aria-label=\"Contents\"><b>Contents</b>" + "".join(f'<a href="#{i}">{t}</a>' for i, t in toc) + "</nav>"
    return ('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
            '<title>Scene Building Guide</title><link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Cinzel:wght@500;700;900&family=EB+Garamond:ital,wght@0,400;0,600;1,400&display=swap">'
            f"<style>{CSS}</style></head><body><div class=\"wrap\">{nav}<main>{''.join(out)}</main></div></body></html>")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--doc", type=Path, required=True)
    page = build(ap.parse_args().doc.resolve())
    (OUT / "scene-guide.html").write_text(page, encoding="utf-8", newline="\n")
    print(OUT / "scene-guide.html", f"{len(page) / 1e6:.1f} MB")
