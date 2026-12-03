"""Build kingdoms_1.html and kingdoms_2.html from troop_roles.json (origin trunk copy).

Every chip comes from the culture's `specialties` map, so no tier is typed by hand.
"""
import json
import sys
from pathlib import Path

SRC = Path(__file__).resolve().parent
DATA = Path(sys.argv[1])
d = json.loads(DATA.read_text(encoding="utf-8"))
cultures = d["cultures"]

ROLE = {
    "line": "Melee Infantry", "shock": "Shock Infantry", "spear": "Spearmen", "pike": "Pikemen",
    "shieldbearer": "Shieldbearers", "guard": "Guards", "berserker": "Berserkers",
    "skirmisher": "Skirmishers", "bowman": "Archers", "longbowman": "Longbowmen",
    "hybrid_archer": "Hybrid Archers", "crossbowman": "Crossbowmen", "shock_cavalry": "Lancers",
    "melee_cavalry": "Cuirassiers", "cataphract": "Cataphracts", "outrider": "Outriders",
    "horse_archer": "Horse Archers", "mounted_skirmisher": "Mounted Skirmishers",
    "beast": "Beasts", "beast_rider": "Beast Riders", "charioteer": "Chariots",
    "light": "All light troops", "medium": "All medium troops", "heavy": "All heavy troops",
    "assassin": "Assassins",
}
ORDER = list(ROLE)

PAGES = [
    ("kingdoms_1", "Elves, Dwarves and the Men of the West", [
        ("The Elves", [("rivendell", "Imladris", "Rivendell"), ("lothlorien", "Lothlórien", ""),
                       ("mirkwood", "Lasgalen", "Mirkwood"), ("lindon", "Lindon", "")]),
        ("The Dwarves", [("erebor", "Erebor", ""), ("eredluin", "Ered Luin", "the Blue Mountains")]),
        ("Men of the West and North", [("gondor", "Gondor", ""), ("vlandia", "Rohan", ""),
                                       ("sturgia", "Dale", ""), ("arthedain", "Arthedain", ""),
                                       ("cardolan", "Cardolan", ""), ("anduinvale", "Anduin Vale", ""),
                                       ("angaladh", "Angáladh", ""), ("dorwinion", "Dorwinion", "")]),
    ]),
    ("kingdoms_2", "The East, the South and the Shadow", [
        ("Men of the East and South", [("khuzait", "Rhûn", ""), ("aserai", "Harad", ""),
                                       ("shaghana", "Shaghâna", ""), ("umbar", "Umbar", ""),
                                       ("empire", "Dunland", "")]),
        ("Servants of the Shadow", [("mordor", "Mordor", ""), ("isengard", "Isengard", ""),
                                    ("dolguldur", "Dol Guldur", ""), ("gundabad", "Gundabad", ""),
                                    ("goblin", "Goblins", "")]),
    ]),
]

TIERS = [("unique", "Unique", "×1.75"), ("legendary", "Legendary", "×1.5"), ("rare", "Rare", "×1.3"), ("uncommon", "Uncommon", "×1.15")]
TIER_KEYS = {key for key, _, _ in TIERS}

CSS = """
#card { width: 1200px; }
.legend { display: flex; justify-content: center; gap: 26px; margin: -6px 0 26px; font-size: 22px; color: var(--cream-dim); }
.legend span { display: inline-flex; align-items: center; gap: 8px; }
.dot { width: 16px; height: 16px; border-radius: 50%; display: inline-block; }
.group { font-family: 'Cinzel', serif; color: var(--gold); font-size: 26px; letter-spacing: 3px; text-transform: uppercase;
         margin: 30px 0 14px; display: flex; align-items: center; gap: 16px; }
.group::after { content: ""; flex: 1; height: 1px; background: linear-gradient(90deg, var(--gold-dim), transparent); }
.cards { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.k { padding: 16px 18px 14px; }
.k h3 { font-size: 30px; margin: 0; }
.k .alt { font-style: italic; color: var(--cream-dim); font-size: 21px; margin-left: 8px; font-family: 'EB Garamond', serif; letter-spacing: 0; }
.row { display: flex; align-items: flex-start; gap: 10px; margin-top: 9px; }
.row .t { flex: none; width: 112px; font-family: 'Cinzel', serif; font-size: 15px; letter-spacing: 1px; padding-top: 6px; text-transform: uppercase; }
.chips { display: flex; flex-wrap: wrap; gap: 6px; }
.chip { font-size: 21px; line-height: 1; padding: 6px 10px 7px; border-radius: 4px; border: 1px solid; background: rgba(0,0,0,.35); }
.unique { color: #ff8a80; border-color: #a63228; }
.legendary { color: #ffb25c; border-color: #b8641d; }
.rare { color: #d3b0ff; border-color: #7f56b8; }
.uncommon { color: #9fe39b; border-color: #3f8a3c; }
.unique.dot { background: #e5483b; } .legendary.dot { background: #ff8000; } .rare.dot { background: #c28bff; } .uncommon.dot { background: #6fd66a; }
.none { color: var(--cream-dim); font-style: italic; font-size: 21px; padding-top: 4px; }
"""


def card(cid, name, alt):
    spec = cultures[cid]["specialties"]
    unknown = [f"{r}={t}" for r, t in spec.items() if not r.startswith("_") and t not in TIER_KEYS]
    if unknown:
        sys.exit(f"unknown tier in {cid}.specialties: {', '.join(unknown)}")
    rows = []
    for key, label, _ in TIERS:
        roles = [ROLE[r] for r in ORDER if spec.get(r) == key]
        if roles:
            chips = "".join(f'<span class="chip {key}">{r}</span>' for r in roles)
            rows.append(f'<div class="row"><div class="t {key}" style="border:0;background:none">{label}</div><div class="chips">{chips}</div></div>')
    alt_html = f'<span class="alt">{alt}</span>' if alt else ""
    return f'<div class="box k"><h3>{name}{alt_html}</h3>{"".join(rows)}</div>'


for stem, title, groups in PAGES:
    body = []
    for gname, members in groups:
        body.append(f'<div class="group">{gname}</div><div class="cards">')
        body += [card(*m) for m in members]
        body.append("</div>")
    foot = ""
    if stem == "kingdoms_2":
        foot = ('<div class="note">Khand fields the troops of Rhûn, and Âbanissa those of Harad. The Misty Mountain Orcs, '
                'the Goblins of Blue Craig, Rhudaur and South Rhovanion name no specialty yet. '
                'Bandit peoples share their parent kingdom\'s specialties and bonuses.</div>')
    html = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="width" content="1200">
<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head><body><div id="card">
<div class="kicker">Kingdom specialties · part {stem[-1]} of 2</div>
<h1>{title}</h1>
<div class="sub">Every kingdom is known for its own soldiers. A specialty makes that role's bonuses stronger.</div>
<div class="rule"></div>
<div class="legend"><span><i class="dot unique"></i>Unique: bonuses ×1.75</span><span><i class="dot legendary"></i>Legendary: ×1.5</span><span><i class="dot rare"></i>Rare: ×1.3</span><span><i class="dot uncommon"></i>Uncommon: ×1.15</span></div>
{''.join(body)}
{foot}
<div class="foot">Tier colours · all values are starting values</div>
</div></body></html>"""
    (SRC / f"{stem}.html").write_text(html, encoding="utf-8")
    print("wrote", stem)
