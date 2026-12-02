"""Write the graphic cards of the settlement scene guide as _src/<name>.html (render them with render.py).

The text and the numbers come from docs/modding/recipe-build-a-settlement-scene.md; change the guide first, then the card.
"""
from pathlib import Path

SRC = Path(__file__).resolve().parent
GOLD, CREAM, DIM = "#e8c15e", "#efe5cc", "#b9ad92"
ROAD, GRASS, PEN, INSIDE, RED, BLUE, STONE = "#c9a24b", "#5d7a3e", "#a86b3c", "#6c8fb8", "#d2452f", "#7fb0e0", "#8d8577"

CSS = """
#card { width: 1200px; }
.row { display: grid; gap: 22px; align-items: center; padding: 18px 22px; margin-bottom: 16px; }
.row.l { grid-template-columns: 470px 1fr; } .row.r { grid-template-columns: 1fr 470px; }
svg.p { display: block; background: radial-gradient(ellipse at center, #3a3324 0%, #201b14 75%); border: 1px solid rgba(217,180,95,.35); border-radius: 4px; }
.n { font-family: 'Cinzel', serif; color: var(--gold); font-size: 18px; letter-spacing: 3px; }
.row h3 { font-size: 30px; } .row p { font-size: 24px; } .small { color: var(--cream-dim); font-style: italic; font-size: 21px !important; }
.legend { display: flex; flex-wrap: wrap; justify-content: center; gap: 8px 30px; font-size: 22px; color: var(--cream-dim); margin: 0 0 20px; }
.legend i { display: inline-block; width: 15px; height: 15px; border-radius: 3px; margin-right: 8px; vertical-align: -1px; }
.big { font-family: 'Cinzel', serif; font-size: 46px; color: var(--gold2); font-weight: 900; line-height: 1; }
.g2 { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; } .g3 { display: grid; grid-template-columns: repeat(3, 1fr); gap: 16px; }
.mono { font-family: Consolas, monospace; font-size: 20px; color: var(--gold2); }
table.t { width: 100%; border-collapse: collapse; font-size: 24px; } table.t th { font-family: 'Cinzel', serif; color: var(--gold); font-size: 21px; text-align: left; padding: 8px 12px; border-bottom: 1px solid var(--gold-dim); }
table.t td { padding: 8px 12px; border-bottom: 1px solid rgba(217,180,95,.16); vertical-align: top; } table.t td.num, table.t th.num { text-align: center; font-family: 'Cinzel', serif; }
"""


def card(name, kicker, title, sub, body, note="", legend=()):
    leg = "".join(f'<span><i style="background:{c}"></i>{t}</span>' for c, t in legend)
    html = (f'<!doctype html>\n<html><head><meta charset="utf-8"><meta name="width" content="1200">\n'
            f'<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head>\n<body><div id="card">\n'
            f'<div class="kicker">{kicker}</div><h1>{title}</h1><div class="sub">{sub}</div><div class="rule"></div>\n'
            + (f'<div class="legend">{leg}</div>\n' if leg else "") + body
            + (f'\n<div class="note">{note}</div>' if note else "") + "\n</div></body></html>\n")
    (SRC / f"{name}.html").write_text(html, encoding="utf-8", newline="\n")


def svg(w, h, body, cls="p"):
    return (f'<svg class="{cls}" width="{w}" height="{h}" viewBox="0 0 {w} {h}"><defs>'
            + "".join(f'<marker id="a{i}" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="5" markerHeight="5" orient="auto-start-reverse">'
                      f'<path d="M0,0 L10,5 L0,10 z" fill="{c}"/></marker>' for i, c in enumerate((GOLD, RED, BLUE)))
            + f"</defs>{body}</svg>")


def rect(x, y, w, h, fill, stroke="#000", sw=1, rx=2, rot=None, op=1, dash=""):
    t = f' transform="rotate({rot} {x + w / 2} {y + h / 2})"' if rot else ""
    d = f' stroke-dasharray="{dash}"' if dash else ""
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{op}"{t}{d}/>'


def dot(x, y, c, r=6, stroke="#000"):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{c}" stroke="{stroke}" stroke-width="1"/>'


def text(x, y, s, size=19, fill=CREAM, anchor="middle", style="italic", weight="400", font="EB Garamond"):
    return (f'<text x="{x}" y="{y}" fill="{fill}" font-family="{font}" font-size="{size}" text-anchor="{anchor}" font-style="{style}" '
            f'font-weight="{weight}">{s}</text>')


def line(pts, c, w=3, dash="", marker=None, fill="none", op=1):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    m = f' marker-end="url(#a{marker})"' if marker is not None else ""
    return f'<polyline points="{" ".join(f"{x},{y}" for x, y in pts)}" fill="{fill}" stroke="{c}" stroke-width="{w}" opacity="{op}"{d}{m} stroke-linejoin="round" stroke-linecap="round"/>'


def num(x, y, n, r=15):
    return (f'<circle cx="{x}" cy="{y}" r="{r}" fill="#17130f" stroke="{GOLD}" stroke-width="2"/>'
            + text(x, y + 6, str(n), 17, GOLD, style="normal", weight="700", font="Cinzel"))


def house(x, y, w=44, h=32, rot=0):
    return (f'<g transform="rotate({rot} {x + w / 2} {y + h / 2})">' + rect(x, y, w, h, "#4b3a2a", "#1a130d")
            + f'<line x1="{x}" y1="{y + h / 2}" x2="{x + w}" y2="{y + h / 2}" stroke="#7a6045" stroke-width="2"/></g>')


def header():
    posts = [(150, 120), (330, 60), (600, 46), (880, 66), (1040, 150), (1060, 330), (900, 440), (600, 470), (300, 440), (130, 320)]
    b = line(posts + posts[:1], RED, 2, "8 8")
    b += line([(60, 420), (260, 330), (430, 262), (600, 260)], ROAD, 26, op=.75) + line([(600, 260), (690, 262)], ROAD, 18, op=.55)
    b += rect(430, 130, 340, 220, "rgba(108,143,184,.18)", STONE, 12, 8)
    for x, y in ((424, 124), (750, 124), (424, 330), (750, 330)):
        b += rect(x, y, 28, 28, "#6f685c", "#2a251d", 2, 4)
    b += rect(424, 232, 22, 60, "#17130f", GOLD, 2) + rect(454, 238, 12, 48, "#4b3a2a", GOLD, 1)
    for x, y, r in ((510, 165, 0), (580, 160, 0), (660, 170, 8), (520, 292, 0), (600, 300, -6), (680, 290, 0), (700, 215, 90)):
        b += house(x, y, rot=r)
    for x, y, r in ((200, 180, 14), (270, 150, -8), (210, 250, 0), (900, 260, 8), (960, 200, -10), (880, 160, 0)):
        b += house(x, y, rot=r)
    for x, y in posts:
        b += dot(x, y, RED, 5)
    b += text(590, 226, "courtyard", 22, CREAM) + text(250, 396, "the road in", 20, CREAM) + text(600, 506, "everything that moves stays inside the border", 20, DIM)
    body = (svg(1100, 530, b) + '<div class="g3" style="margin-top:18px">'
            '<div class="box" style="text-align:center"><div class="big">86</div><p>vanilla villages read, part by part</p></div>'
            '<div class="box" style="text-align:center"><div class="big">22</div><p>vanilla castles</p></div>'
            '<div class="box" style="text-align:center"><div class="big">53</div><p>vanilla towns</p></div></div>')
    body = "<style>h1{font-size:54px}</style>" + body
    card("header", "The Age of Men · Scene workshop", "How to Build a Settlement Scene", "Village, castle and town, from an empty terrain to the gate", body,
         "Counts from our scene census, game v1.5.7. The rules marked TaleWorlds come from their own Modding Kit pages.")


def road():
    steps = [("Read the map row", "Kind, culture, scene names. The row decides, not the folder name."),
             ("Open a good example", "A complete scene of the same kind, beside yours."),
             ("Make the terrain", "Test the slopes before the first house."),
             ("Set the levels", "Castle and town: wall levels, siege, civilian."),
             ("Block it out", "Plain pieces at human size. Walk it. Change it now."),
             ("Place the logic", "Spawn points, doors, gates, engines, borders."),
             ("Dress the scene", "Houses, props and flora go round the logic."),
             ("Paint the navmesh", "Then give the faces their ids. Save often: no undo."),
             ("Light and sound", "Reflection probe, ambient sound, baked light."),
             ("Check, play, hand over", "Our tools first, then every mode in the game.")]
    cells = "".join(f'<div class="box" style="display:grid;grid-template-columns:64px 1fr;gap:14px;align-items:center"><div class="big" style="text-align:center">{i}</div>'
                    f'<div><h3>{t}</h3><p>{d}</p></div></div>' for i, (t, d) in enumerate(steps, 1))
    card("road", "From nothing to the game", "The Road in Ten Steps", "The order saves you from building things twice.",
         f'<div class="g2" style="grid-auto-flow:column;grid-template-rows:repeat(5,auto)">{cells}</div>',
         "Logic before dressing: a spawn point needs free ground. Navmesh after the props: it goes round them.")


def kinds():
    rows = [("Player spawn", 1, 1, 1), ("Spawn outside the gate", "", 1, 1), ("Conversation points", 4, 1, 9), ("Notable sets", 6, "", 10),
            ("Camps or alleys", 3, "", 3), ("Workshop areas", "", "", 3), ("Places for people", 190, 35, 460), ("Doors to other scenes", "", 4, 9),
            ("Battle sets", 1, 1, 2), ("Gates, outer and inner", "", "3 + 3", "3 + 3"), ("Walls that break", "", 6, 6),
            ("Towers, ladders, rams", "", "6, 12, 3", "6, 12, 3"), ("Deployment points (11 for one wall level)", "", 19, 19)]
    body = ('<div class="g3" style="margin-bottom:18px">'
            '<div class="box"><h3>Village</h3><p>Street life by day. A field battle in a raid. No levels.</p></div>'
            '<div class="box"><h3>Castle</h3><p>A siege machine with three lanes, and a small courtyard in peace.</p></div>'
            '<div class="box"><h3>Town</h3><p>The whole castle, and a living town inside: shops, workshops, alleys.</p></div></div>'
            '<div class="box"><table class="t"><tr><th>A typical vanilla scene holds</th><th class="num">Village</th><th class="num">Castle</th><th class="num">Town</th></tr>'
            + "".join("<tr><td>" + r[0] + "</td>" + "".join(f'<td class="num">{v if v != "" else "<span style=color:#6b6250>none</span>"}</td>' for v in r[1:]) + "</tr>" for r in rows)
            + "</table></div>")
    card("kinds", "Part I", "Three Kinds of Scene", "The row in settlements.xml says which one you are building.", body,
         "Median counts. Castle and town numbers cover three wall levels: one level needs a third of the gates, walls and engines.<br>Helm's Deep is named a castle and is a town in our campaign.")


def village():
    b = rect(0, 0, 1080, 620, "#2b2c1c", "none", 0, 0)
    posts = [(60, 80), (330, 34), (640, 30), (930, 60), (1030, 260), (1010, 500), (740, 590), (380, 590), (80, 540), (36, 300)]
    b += line(posts + posts[:1], RED, 2, "8 8")
    b += line([(60, 470), (240, 420), (400, 350), (540, 310), (700, 300), (1000, 230)], ROAD, 24, op=.8) + line([(540, 310), (560, 180), (600, 60)], ROAD, 18, op=.8)
    b += line([(540, 310), (520, 430), (560, 560)], ROAD, 16, op=.7)
    for x, y, r in ((430, 240, -14), (470, 170, 6), (620, 190, 0), (640, 340, 8), (590, 390, 0), (430, 400, 12), (720, 230, 0), (350, 290, 18), (450, 460, 0), (760, 330, 4)):
        b += house(x, y, rot=r)
    for i, (x, y, r) in enumerate(((180, 190, 62), (880, 420, 58), (250, 500, 48))):
        b += f'<circle cx="{x}" cy="{y}" r="{r}" fill="rgba(210,69,47,.13)" stroke="{RED}" stroke-width="2" stroke-dasharray="5 5"/>'
        for k in range(5):
            b += dot(x - 26 + (k % 3) * 26, y - 12 + (k // 3) * 26, RED, 5)
        b += num(x, y - r + 2, 4)
    b += rect(680, 440, 90, 66, "rgba(168,107,60,.3)", PEN, 7, 4) + dot(706, 466, CREAM, 5) + dot(734, 480, CREAM, 5) + dot(748, 460, CREAM, 5) + num(725, 438, 7)
    for x, y in ((512, 284), (566, 282), (590, 336), (500, 340), (640, 290), (560, 250)):
        b += dot(x, y, GOLD, 8)
    b += num(540, 244, 3) + dot(110, 452, "#fff", 9) + num(110, 420, 1)
    for x, y in ((400, 130), (820, 170), (330, 480), (610, 520)):
        b += f'<path d="M{x},{y - 10} L{x + 10},{y} L{x},{y + 10} L{x - 10},{y} z" fill="{BLUE}" stroke="#000"/>'
    b += num(820, 144, 5)
    b += line([(150, 98), (250, 92)], BLUE, 8) + line([(640, 566), (740, 560)], BLUE, 8) + num(200, 66, 6) + num(700, 538, 6)
    for x, y in posts:
        b += dot(x, y, RED, 6)
    b += num(1030, 226, 8) + num(330, 372, 2)
    keys = [("1", "sp_player", "Sees the village, with an open road to it"), ("2", "sp_npc places", "About 40, on the roads (TaleWorlds)"),
            ("3", "sp_notables_parent", "Six, where an elder would stand"), ("4", "common_area_1 to 3", "Three camps, outside the houses, about 15 places each"),
            ("5", "sp_player_conversation", "Four or more, with a view. Never scale"), ("6", "sp_battle_set", "The two armies, out of each other's sight"),
            ("7", "Animals", "Pens, with a ring of id 3 on the navmesh"), ("8", "border_soft", "Eight posts or more. All spawns stay inside")]
    body = svg(1100, 630, f'<g transform="translate(10,5)">{b}</g>') + '<div class="g2" style="margin-top:18px">' + "".join(
        f'<div class="box" style="display:grid;grid-template-columns:44px 1fr;gap:10px;padding:12px 16px"><div class="big" style="font-size:36px">{n}</div><div><span class="mono">{t}</span><p>{d}</p></div></div>'
        for n, t, d in keys) + "</div>"
    card("village", "Part III", "A Village from Above", "Two lives in one place: people by day, soldiers in a raid.", body,
         "Give every yard two ways out. Keep the player off ground that soldiers cannot reach.")


def navmesh():
    def grid(x0, y0, rows, size=52):
        out = ""
        col = {"2": ROAD, "1": GRASS, "3": PEN, "0": "#6a6250", "i": INSIDE, "#": "#2a251d"}
        lab = {"i": "1"}
        for r, row in enumerate(rows):
            for c, ch in enumerate(row):
                if ch == " ":
                    continue
                out += rect(x0 + c * size, y0 + r * size, size - 3, size - 3, col[ch], "#17130f", 1, 3, op=.92)
                if ch != "#":
                    out += text(x0 + c * size + size / 2 - 1, y0 + r * size + size / 2 + 7, lab.get(ch, ch), 21, "#17130f", style="normal", weight="700", font="Cinzel")
        return out
    v = grid(22, 18, ["11111111", "12211331", "22222331"[:5] + "323"[:3], "12211333", "11221111", "11122222"])
    v = grid(22, 18, ["11113333", "11213223", "22223223", "11213333", "11221111", "11122222"])
    c = grid(22, 18, ["00000000", "0000000 "[:7] + "0", "########", "iiiiiiii", "iiiiiiii", "iiiiiiii"])
    c = (grid(22, 18, ["00000000", "00000000"]) + grid(22, 122, ["###", "", ""][:1]) + grid(22 + 5 * 52, 122, ["###"])
         + rect(22 + 3 * 52, 122, 101, 49, "#8a6f36", "#17130f", 1, 3) + text(22 + 4 * 52 - 2, 154, "521", 21, "#17130f", style="normal", weight="700", font="Cinzel")
         + grid(22, 174, ["iiiiiiii", "iiiiiiii", "iiiiiiii"]))
    body = (f'<div class="box row l">{svg(470, 345, v)}<div><div class="n">In peace: a village, a town, a castle</div><h3>2, 1 and 3</h3>'
            f'<p><b>2</b> is for people: roads, squares, every spawn point, all connected.</p><p><b>1</b> is closed in peace and open in a battle.</p>'
            f'<p><b>3</b> is the fence round the animals. Inside the pen, use 2.</p><p class="small">The Navigation_Mesh_Deactivator does it: DisableFaceWithId 1, DisableFaceWithIdForAnimals 3.</p></div></div>'
            f'<div class="box row l">{svg(470, 345, c)}<div><div class="n">In a siege: a town, a castle</div><h3>Read the last digit</h3>'
            f'<p>An id that <b>ends in 1</b> is <b>inside the walls</b>: courtyard, wall walks, inner gate.</p><p>Every other id is <b>outside</b>.</p>'
            f'<p>The siege AI counts with it: who has broken in, who may man the wall, who may climb a tower.</p><p class="small">So a special face inside gets 251 or 521. Ladder faces are the exception: 202, 203, 302, 303, never a 1 at the end.</p></div></div>'
            '<div class="box" style="display:grid;grid-template-columns:190px 1fr;gap:22px;align-items:center;margin-bottom:16px"><div style="text-align:center"><div class="big">2 to 6</div><p>floors in one file</p></div>'
            '<div><h3>A castle or a town needs both</h3><p>Faces have levels, like objects. The same street has one face with <b>id 2</b> for civilian and one with <b>id 1</b> for siege. A vanilla castle stacks six navmeshes: three wall levels, in peace and in siege.</p></div></div>'
            '<div class="g3"><div class="box"><h3>1.5 m</h3><p>No face farther above or below the ground</p></div><div class="box"><h3>One piece</h3><p>Nobody crosses between two islands</p></div>'
            '<div class="box"><h3>Full width</h3><p>On every stair. The AI uses only what is painted</p></div></div>')
    card("navmesh", "Part IV", "The Numbers on the Floor", "The navmesh is the floor of the AI. Each face carries an id, and the game reads it.", body,
         "The navmesh has no undo in the Kit (TaleWorlds). Save before every long session.",
         ((ROAD, "people walk"), (GRASS, "closed in peace"), (PEN, "animal fence"), (INSIDE, "inside the walls"), ("#6a6250", "the field")))


def castle():
    b = rect(0, 0, 1080, 640, "#262319", "none", 0, 0) + rect(0, 0, 1080, 186, "rgba(108,143,184,.16)", "none", 0, 0)
    b += text(540, 60, "courtyard: every face ends in 1", 22, CREAM)
    b += rect(40, 186, 1000, 30, STONE, "#2a251d", 2)
    for x in (30, 320, 690, 1010):
        b += rect(x, 176, 42, 50, "#6f685c", "#2a251d", 2, 4)
    b += rect(140, 186, 120, 30, "#b5522f", "#2a251d", 2) + rect(820, 186, 120, 30, "#b5522f", "#2a251d", 2)
    b += rect(496, 182, 88, 12, "#4b3a2a", GOLD, 2) + rect(496, 214, 88, 14, "#2a1d12", GOLD, 2) + num(612, 170, 2)
    b += text(224, 160, "left wall", 20, CREAM) + text(862, 160, "right wall", 20, CREAM)
    for x0 in (90, 770):
        for lx in (x0 + 14, x0 + 196):
            b += rect(lx, 218, 12, 62, "#8a6f36", "#17130f") + "".join(f'<line x1="{lx}" y1="{y}" x2="{lx + 12}" y2="{y}" stroke="#17130f" stroke-width="2"/>' for y in range(228, 278, 10))
        b += rect(x0 + 88, 224, 44, 50, "#5c4529", GOLD, 2) + line([(x0 + 110, 520), (x0 + 110 + (40 if x0 < 400 else -40), 420), (x0 + 110, 290)], GOLD, 3, "9 7", 0)
        b += rect(x0 + 92, 520, 36, 36, "rgba(217,180,95,.12)", GOLD, 2, 18)
        b += rect(x0 + 74, 178, 72, 11, "#ff8a70", "#17130f", 1)
    b += num(104, 300, 4) + num(200, 372, 3) + num(880, 372, 3) + num(976, 300, 4) + num(152, 153, 5) + num(934, 153, 5)
    b += rect(520, 300, 40, 66, "#5c4529", GOLD, 2) + line([(540, 530), (560, 440), (540, 376)], GOLD, 3, "9 7", 0) + line([(540, 300), (540, 236)], GOLD, 3, "", 0) + num(586, 332, 1)
    b += rect(522, 534, 36, 36, "rgba(217,180,95,.12)", GOLD, 2, 18)
    for x in (330, 400, 680, 750):
        b += rect(x - 18, 478, 36, 36, "rgba(217,180,95,.12)", GOLD, 2, 18) + dot(x, 496, GOLD, 5)
    for x in (110, 290, 420, 660, 800, 970):
        b += dot(x, 201, BLUE, 6)
    for i in range(24):
        b += dot(300 + i % 12 * 42, 600 + i // 12 * 18, RED, 5)
    for x, y in ((60, 110), (300, 130), (520, 130), (780, 130), (1020, 110)):
        b += dot(x, y, BLUE, 5)
    b += num(400, 452, 6) + text(540, 462, "", 1)
    b += text(205, 630, "LEFT LANE", 20, GOLD, style="normal", font="Cinzel") + text(875, 630, "RIGHT LANE", 20, GOLD, style="normal", font="Cinzel")
    keys = [("1", "Ram", "The gate's SideTag, GateTag outer_gate, its own path. Without a ram the siege crashes"),
            ("2", "Two gates", "The ram breaks the outer one. Soldiers break the inner one"),
            ("3", "Siege tower", "One in each side lane, with its path, its wall tag and its barrier tag"),
            ("4", "Ladders", "Two in each side lane. Each has its own navmesh id, and it must not end in 1"),
            ("5", "Walls that break", "One left, one right. WallSegment on the top, on solid_child and on broken_child"),
            ("6", "Deployment points", "4 for each side, 1 for each tower, 1 for the ram. Each needs a machine")]
    body = svg(1100, 650, f'<g transform="translate(10,5)">{b}</g>') + '<div class="g2" style="margin-top:18px">' + "".join(
        f'<div class="box" style="display:grid;grid-template-columns:44px 1fr;gap:10px;padding:12px 16px"><div class="big" style="font-size:36px">{n}</div><div><h3>{t}</h3><p>{d}</p></div></div>'
        for n, t, d in keys) + "</div>"
    body += ('<div class="box" style="margin-top:16px"><h3 style="color:#ffb39a">The barrier trick (pink, on the wall)</h3><p>Where a tower or a ladder lands, a barrier keeps men from falling. '
             'Give each barrier <b>its own tag</b>, and write that tag in <span class="mono">BarrierTagToRemove</span> of <b>its</b> tower. '
             "At Helm's Deep the tower asked for <b>bl</b> and the barrier was called <b>tl</b>. It could not open.</p></div>")
    card("castle", "Part V", "A Siege from Above", "Three lanes. The gate belongs in the middle one (TaleWorlds).", body,
         "The parts shown are for one wall level. Left and right are as the attacker sees them.", ((RED, "attackers"), ("#ff8a70", "landing barriers"), (BLUE, "defenders"), (GOLD, "engines and their paths"), ("#b5522f", "walls that break")))


def breach():
    def wall(broken):
        b = rect(0, 0, 500, 330, "#26231a", "none", 0, 0) + line([(10, 262), (490, 262)], "#4b4433", 4)
        if broken:
            b += f'<path d="M190,262 L210,214 L236,186 L262,180 L290,206 L314,262 z" fill="#6f685c" stroke="#2a251d" stroke-width="2"/>'
            for x, y in ((206, 240), (232, 214), (258, 200), (282, 226), (296, 248)):
                b += rect(x, y, 16, 12, "#8d8577", "#2a251d", 1, 2, rot=20)
            b += line([(20, 254), (180, 254)], ROAD, 9) + line([(184, 252), (214, 206), (248, 176), (290, 200), (320, 252)], "#79b35a", 9) + line([(324, 254), (480, 254)], INSIDE, 9)
            b += line([(190, 284), (314, 284)], RED, 6, "8 7") + text(252, 312, "buried ground: off", 19, "#ffb39a") + text(252, 150, "over the rubble: on", 20, "#c4e29f")
        else:
            b += rect(200, 90, 104, 172, STONE, "#2a251d", 2) + "".join(rect(200 + i * 36, 72, 24, 20, STONE, "#2a251d", 2) for i in range(3))
            b += line([(20, 254), (194, 254)], ROAD, 9) + line([(310, 254), (480, 254)], INSIDE, 9) + line([(206, 66), (298, 66)], INSIDE, 9)
            b += line([(184, 252), (214, 206), (248, 176), (290, 200), (320, 252)], RED, 5, "8 7") + text(252, 44, "wall top: on", 20, "#bcd3ef") + text(252, 300, "path over the rubble: off", 20, "#ffb39a")
        return svg(500, 330, b + text(84, 234, "field", 20, CREAM) + text(410, 234, "courtyard", 20, CREAM))
    body = (f'<div class="g2"><div class="box"><h3>The wall stands</h3>{wall(False)}</div><div class="box"><h3>The wall is broken</h3>{wall(True)}</div></div>'
            '<div class="g2" style="margin-top:16px"><div class="box"><div class="n">The simple way</div><h3>One id for the strip</h3><p>Write the same id in every ground and debris field. It is off while the wall stands, and on when it breaks. '
            'Most of our scenes do this.</p></div><div class="box"><div class="n">The full way, as in vanilla</div><h3>An id for each piece</h3><p>Ground, buried ground, rubble and wall top apart. Fewer men get stuck at the edge. '
            'Rubble and wall top end in 1.</p></div></div>'
            '<div class="box" style="margin-top:16px;display:grid;grid-template-columns:230px 1fr;gap:22px;align-items:center"><div style="text-align:center"><div class="big" style="color:#ffb39a">74 m</div><p>through solid stone</p></div>'
            "<div><h3 style=\"color:#ffb39a\">Our own mistake</h3><p>We set these ids to -1 for a few hours. The strip stayed on, and the navmesh had a path from the field into Helm's Deep, straight through the wall. "
            'Now we test it: <b>gates shut, ladders down, no path in.</b></p></div></div>')
    card("breach", "Part VI", "One Wall, Two Floors", "The navmesh holds both. The ids say which one is open.", body, "",
         ((ROAD, "ground outside"), (INSIDE, "ground inside and wall top"), ("#79b35a", "path over the rubble"), (RED, "switched off")))


def gate():
    b = rect(0, 0, 1080, 330, "#26231a", "none", 0, 0) + rect(250, 40, 560, 60, STONE, "#2a251d", 2) + rect(250, 230, 560, 60, STONE, "#2a251d", 2)
    b += rect(0, 100, 296, 130, ROAD, "none", 0, 0, op=.35) + rect(296, 100, 420, 130, "#6a6250", "none", 0, 0, op=.4) + rect(716, 100, 364, 130, INSIDE, "none", 0, 0, op=.35)
    b += rect(288, 102, 16, 126, "#2a1d12", GOLD, 3) + rect(708, 102, 16, 126, "#4b3a2a", GOLD, 3)
    b += rect(150, 146, 110, 38, "#5c4529", GOLD, 2) + line([(262, 165), (284, 165)], GOLD, 4, "", 0)
    for i in range(10):
        b += dot(600 + (i % 4) * 26, 130 + (i // 4) * 32, RED, 7)
    for i in range(8):
        b += dot(800 + (i % 2) * 26, 118 + (i // 2) * 30, BLUE, 7)
    b += line([(306, 206), (704, 206)], GOLD, 2, "", 0) + line([(704, 206), (306, 206)], GOLD, 2, "", 0)
    b += rect(430, 190, 150, 32, "#17130f", GOLD, 1, 4) + text(505, 213, "7 m or more", 22, GOLD, style="normal", weight="700")
    b += text(296, 28, "outer gate", 22, CREAM) + text(716, 28, "inner gate", 22, CREAM) + text(900, 260, "middle_position: here", 20, "#bcd3ef") + text(110, 260, "the ram", 20, CREAM)
    body = (svg(1100, 340, f'<g transform="translate(10,5)">{b}</g>')
            + '<div class="box" style="margin-top:18px"><table class="t"><tr><th></th><th>Outer gate</th><th>Inner gate</th></tr>'
            '<tr><td>Who breaks it</td><td>The ram</td><td><b>Soldiers, with their own weapons</b></td></tr>'
            '<tr><td>Tag</td><td class="mono">outer_gate</td><td class="mono">inner_gate</td></tr>'
            '<tr><td>Hit points (TaleWorlds)</td><td>12,000 · 15,000 · 18,000 by wall level</td><td>1,000</td></tr>'
            '<tr><td>Navmesh id, and the id off when open</td><td>502 and 512</td><td>521 and 531</td></tr></table></div>'
            '<div class="g3" style="margin-top:16px"><div class="box"><h3>Real faces</h3><p>An id on no face looks like a shut gate and stops nobody</p></div>'
            '<div class="box"><h3>No hidden gates</h3><p>The AI takes the first one it finds, hidden or not</p></div>'
            "<div class=\"box\"><h3>Room to swing</h3><p>Helm's Deep has 1.7 m and needs help from our code</p></div></div>")
    card("gate", "Part VII", "The Gatehouse", "The middle lane opens only when both gates are down.", body,
         "Measured in 73 vanilla scenes: 6.8 m or more, typically 9 m. Below 5 m, the scene goes on our gate list.")


def town():
    adds = [("Doors", "Tavern, arena, hall, prison and three houses. From a room with no door, the player walks out at the corner of the map."),
            ("Six traders", "Goods, armour, weapons, smith, horses, barber. One of each at least."),
            ("Three workshops", "workshop_1 to workshop_3, each with a notable set and a sign. A wrong number crashes the scene."),
            ("Three alleys", "common_area_1 to 3. Here stand the gangs."),
            ("Ten notable sets", "Seven in the middle of the town, one at each workshop."),
            ("The place at the gate", "sp_outside_near_town_main_gate. Fights start there, and crash without it."),
            ("A second battle set", "For alley fights, visible in peace, with the sides close together."),
            ("People", "About 460 places in a vanilla town. Mix work and talk.")]
    body = ('<div class="box" style="text-align:center;margin-bottom:16px"><p style="font-size:30px">A <b>castle</b>, complete, with its whole siege<span style="color:#d9b45f;font-size:40px;padding:0 18px;vertical-align:-4px">+</span>these eight things</p></div>'
            '<div class="g2">' + "".join(f'<div class="box"><h3>{t}</h3><p>{d}</p></div>' for t, d in adds) + "</div>"
            '<div class="box" style="margin-top:16px"><h3 style="color:#ffb39a">Two front doors</h3><div class="g2"><p><span class="mono">sp_player_outside</span><br>The first walk by day. Put it well outside the gate, for the view.</p>'
            '<p><span class="mono">sp_player</span><br>Every walk by night, and every later walk of a visit. Without it the player starts at the corner of the map.</p></div></div>')
    card("town", "Part VIII", "What a Town Adds", "Build the castle first. Then fill it with life.", body,
         "Western Moria and the Mordor town had no sp_player until 2 December 2026.")


def levels():
    def cell(on):
        return f'<td class="num" style="color:{"#c4e29f" if on else "#6b6250"};font-size:26px">{"shows" if on else "hidden"}</td>'
    rows = [("A market stall", "level_1, level_2, level_3, civilian", (1, 1, 0, 0)), ("A siege tower", "level_1, level_2, level_3, siege", (0, 0, 1, 1)),
            ("The big stone wall", "level_3, siege, civilian", (0, 1, 0, 1)), ("The cliff", "no level", (1, 1, 1, 1)), ("A lost barrier", "siege", (0, 0, 0, 0))]
    trs = ""
    for n, lv, st in rows:
        trs += f'<tr><td><b>{n}</b><br><span class="mono">{lv}</span></td>' + "".join(
            cell(s) for s in st) + "</tr>"
    body = ('<div class="box"><table class="t"><tr><th>Object, and its levels</th><th class="num">Walk<br>wall 1</th><th class="num">Walk<br>wall 3</th><th class="num">Siege<br>wall 1</th><th class="num">Siege<br>wall 3</th></tr>'
            + trs + "</table></div>"
            '<div class="g3" style="margin-top:16px"><div class="box"><h3>All must be ticked</h3><p>An object shows when every level of the mission is ticked on it</p></div>'
            '<div class="box"><h3>Navmesh too</h3><p>Its faces have levels. When the wall moves, they must move</p></div>'
            "<div class=\"box\"><h3>Skip the upgrades</h3><p>Helm's Deep is one fortress at every level. Tick all three and build once</p></div></div>")
    card("levels", "Part IX", "One Scene, Six Faces", "Three wall levels, in peace and in siege. The same file every time.", body,
         "Test it: “Start mission as” (Alt and 5) asks for the levels. The rule is TaleWorlds' own. Always tick the wall levels with siege or civilian.")


def crash():
    rows = [("A set missing in every sp_notables_parent", "village, town", "the scene opens"), ("A camp or alley number too high for the map row", "village, town", "people appear"),
            ("A workshop number the town does not have", "town", "people appear"), ("sp_horse with no horse id as its second tag", "all", "animals appear"),
            ("No sp_outside_near_town_main_gate", "town", "a fight starts at the gate"), ("No tavern door, arena door or workshop", "town", "you sneak in"),
            ("No battering ram", "castle, town", "the siege starts"), ("Any number but two walls that break", "castle, town", "the siege starts"), ("A deployment point with no machine", "castle, town", "the siege starts"),
            ("A tower or ram that names no wall or gate", "castle, town", "the siege starts"),
            ("A solid or broken wall with no WallSegment", "castle, town", "the siege starts"), ("No outer gate", "castle, town", "attackers appear"), ("No inner gate", "castle, town", "the outer gate opens or breaks"),
            ("No FightAreaMarker in the hall", "castle, town", "the fight for the keep starts")]
    body = ('<div class="box"><table class="t"><tr><th>Missing or wrong</th><th>Scene</th><th>It crashes when</th></tr>'
            + "".join(f"<tr><td><b>{a}</b></td><td>{b}</td><td>{c}</td></tr>" for a, b, c in rows) + "</table></div>"
            '<div class="box" style="margin-top:16px"><h3 style="color:#ffb39a">And what fails without a word</h3><p>A spawn point off the navmesh · a wrong barrier tag · a gate id on no face · a wall top whose id does not end in 1 · no sp_player</p></div>'
            '<div class="box" style="margin-top:16px"><h3>With our mod loaded</h3><p>Often the game stays open and shows one line: “The mission goes on, with that step cut short”. Treat it as a crash.</p></div>')
    card("crash", "Read in the game's code", "What Crashes the Game", "Fourteen parts that the code uses without a check.", body, "Game v1.5.7. File and line for each row are in the guide.")


def handover():
    tools = [("scene_census.py --compare", "What every vanilla scene has and yours lacks"), ("check_siege_wall_scripts.py", "Walls that crash a siege"),
             ("check_siege_scene_contract.py", "Wrong barrier tags, gates too close"), ("audit_scene_navmesh.py", "Islands, and ids on no face"),
             ("scene_map.py", "A map of your scene with its navmesh"), ("check_terrain_layers.py", "Terrain that opens the shader error box"),
             ("audit_siege_props.py", "Stones and arrows nobody can use"), ("audit_scene_names.py", "Map rows that name a missing scene")]
    plays = ["Walk by day, from outside the gate", "Walk again in the same visit, and by night", "Every door, trader, notable, camp and alley", "Village: a raid, from both sides",
             "Siege with two towers and a ram", "Siege with ladders only, then with a broken wall", "Defend once", "Wall levels 1, 2 and 3 if the walls change"]
    body = ('<div class="g2" style="align-items:start"><div class="box"><div class="n">First</div><h3>Run the tools</h3>' + "".join(f'<p style="margin:10px 0"><span class="mono">{a}</span><br>{b}</p>' for a, b in tools) + "</div>"
            '<div class="box"><div class="n">Then</div><h3>Play it</h3>' + "".join(f'<p style="margin:12px 0"><span style="display:inline-block;width:20px;height:20px;border:2px solid #d9b45f;border-radius:3px;margin-right:12px;vertical-align:-3px"></span>{p}</p>' for p in plays)
            + '<p class="small" style="margin-top:18px">In the siege, follow one man from the field to the courtyard. He stops at the fault.</p></div></div>'
            '<div class="box" style="margin-top:16px"><h3>Then keep it safe</h3><p>Copy the scene folder and its <span class="mono">SceneEditData</span> to a place <b>outside the game</b>. '
            "Our map module is not in git, and a reinstall removes your work. Write down your levels, your ids and what you did not test.</p></div>")
    card("handover", "The last hour", "Before You Hand It Over", "The tools find what eyes miss. The game finds what tools miss.", body)


if __name__ == "__main__":
    for make in (header, road, kinds, village, navmesh, castle, breach, gate, town, levels, crash, handover):
        make()
        print(make.__name__)
