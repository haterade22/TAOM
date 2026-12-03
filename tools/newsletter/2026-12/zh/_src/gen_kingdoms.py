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
    "line": "近战步兵", "shock": "冲击步兵", "spear": "长矛兵", "pike": "长枪兵",
    "shieldbearer": "持盾兵", "guard": "卫兵", "berserker": "狂战士",
    "skirmisher": "散兵", "bowman": "弓箭手", "longbowman": "长弓手",
    "hybrid_archer": "混合弓手", "crossbowman": "弩手", "shock_cavalry": "枪骑兵",
    "melee_cavalry": "胸甲骑兵", "cataphract": "具装骑兵", "outrider": "斥骑",
    "horse_archer": "骑射手", "mounted_skirmisher": "骑乘散兵",
    "beast": "巨兽", "beast_rider": "兽骑", "charioteer": "战车",
    "light": "全部轻型部队", "medium": "全部中型部队", "heavy": "全部重型部队",
    "assassin": "刺客标记",
}
ORDER = list(ROLE)

PAGES = [
    ("kingdoms_1", "精灵、矮人与西方人类", [
        ("精灵", [("rivendell", "幽谷", ""), ("lothlorien", "洛丝罗瑞恩", ""),
                       ("mirkwood", "拉斯嘉兰", "黑森林"), ("lindon", "林顿", "")]),
        ("矮人", [("erebor", "孤山", ""), ("eredluin", "埃瑞德路因", "蓝山")]),
        ("西方与北方的人类", [("gondor", "刚铎", ""), ("vlandia", "洛汗", ""),
                                       ("sturgia", "河谷邦", ""), ("arthedain", "阿塞丹", ""),
                                       ("cardolan", "卡多蓝", ""), ("anduinvale", "安都因河谷", ""),
                                       ("angaladh", "安加拉兹", ""), ("dorwinion", "多温尼安", "")]),
    ]),
    ("kingdoms_2", "东方、南方与暗影", [
        ("东方与南方的人类", [("khuzait", "鲁恩", ""), ("aserai", "哈拉德", ""),
                                       ("shaghana", "沙加纳", ""), ("umbar", "乌姆巴尔", ""),
                                       ("empire", "黑蛮地", "")]),
        ("暗影的仆从", [("mordor", "魔多", ""), ("isengard", "艾森加德", ""),
                                    ("dolguldur", "多古尔都", ""), ("gundabad", "贡达巴德", ""),
                                    ("goblin", "半兽人", "")]),
    ]),
]

TIERS = [("unique", "独特", "×1.75"), ("legendary", "传奇", "×1.5"), ("rare", "稀有", "×1.3"), ("uncommon", "优秀", "×1.15")]
TIER_KEYS = {key for key, _, _ in TIERS}

CSS = """
#card { width: 1200px; }
.legend { display: flex; justify-content: center; gap: 26px; margin: -6px 0 26px; font-size: 22px; color: var(--cream-dim); }
.legend span { display: inline-flex; align-items: center; gap: 8px; }
.dot { width: 16px; height: 16px; border-radius: 50%; display: inline-block; }
.group { font-family: 'Cinzel', 'Noto Serif SC', serif; color: var(--gold); font-size: 26px; letter-spacing: 3px; text-transform: uppercase;
         margin: 30px 0 14px; display: flex; align-items: center; gap: 16px; }
.group::after { content: ""; flex: 1; height: 1px; background: linear-gradient(90deg, var(--gold-dim), transparent); }
.cards { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.k { padding: 16px 18px 14px; }
.k h3 { font-size: 30px; margin: 0; }
.k .alt { font-style: italic; color: var(--cream-dim); font-size: 21px; margin-left: 8px; font-family: 'EB Garamond', 'Noto Serif SC', serif; letter-spacing: 0; }
.row { display: flex; align-items: flex-start; gap: 10px; margin-top: 9px; }
.row .t { flex: none; width: 112px; font-family: 'Cinzel', 'Noto Serif SC', serif; font-size: 18px; letter-spacing: 1px; padding-top: 4px; text-transform: uppercase; }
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
        foot = ('<div class="note">可汗德使用鲁恩的兵种，阿巴尼萨使用哈拉德的兵种。迷雾山脉奥克、'
                '蓝岩半兽人、鲁道尔与南罗瓦尼安尚未指定特长兵种。'
                '盗匪民族与其所属王国共享特长兵种和加成。</div>')
    html = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="width" content="1200">
<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head><body><div id="card">
<div class="kicker">王国特长兵种 · 第 {stem[-1]} 部分，共 2 部分</div>
<h1>{title}</h1>
<div class="sub">每个王国都以自己的士兵闻名。特长兵种会让该定位的加成更强。</div>
<div class="rule"></div>
<div class="legend"><span><i class="dot unique"></i>独特：加成 ×1.75</span><span><i class="dot legendary"></i>传奇：×1.5</span><span><i class="dot rare"></i>稀有：×1.3</span><span><i class="dot uncommon"></i>优秀：×1.15</span></div>
{''.join(body)}
{foot}
<div class="foot">品级颜色 · 所有数值均为起始值</div>
</div></body></html>"""
    (SRC / f"{stem}.html").write_text(html, encoding="utf-8")
    print("wrote", stem)
