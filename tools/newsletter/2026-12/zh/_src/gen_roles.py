"""Build roles_1.html (foot and bow) and roles_2.html (mounted, beasts, leaders, weights).

Text is hand-written from troop_roles.json rows read on 2026-12-01 (origin trunk).
"""
from pathlib import Path

SRC = Path(__file__).resolve().parent

CSS = """
#card { width: 1200px; }
.group { font-family: 'Cinzel', 'Noto Serif SC', serif; color: var(--gold); font-size: 26px; letter-spacing: 3px; text-transform: uppercase;
         margin: 28px 0 14px; display: flex; align-items: center; gap: 16px; }
.group::after { content: ""; flex: 1; height: 1px; background: linear-gradient(90deg, var(--gold-dim), transparent); }
.cards { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.r { display: grid; grid-template-columns: 74px 1fr; column-gap: 16px; padding: 16px 18px; align-content: start; }
.code { grid-row: 1 / span 3; width: 74px; height: 74px; border-radius: 6px; display: flex; align-items: center; justify-content: center;
        font-family: 'Cinzel', 'Noto Serif SC', serif; font-weight: 900; font-size: 26px; color: #1a140d;
        background: linear-gradient(180deg, #f0d68f, #b08a3e); box-shadow: inset 0 0 0 2px rgba(0,0,0,.35), 0 3px 8px rgba(0,0,0,.5); }
.code.small { font-size: 21px; }
.r h3 { font-size: 27px; margin: 2px 0 2px; }
.r .who { font-style: italic; color: var(--cream-dim); font-size: 21px; margin-bottom: 4px; }
.r ul { margin: 2px 0 0; padding-left: 20px; font-size: 23px; line-height: 1.3; }
.wide { grid-column: 1 / span 2; }
.w { display: grid; grid-template-columns: repeat(4, 1fr); gap: 12px; }
.w .box { padding: 14px 14px; }
.w h3 { font-size: 23px; }
.w p { font-size: 21px; }
.cardstrip { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 12px; margin-top: 6px; }
.tierchip { display: flex; align-items: center; gap: 12px; font-size: 22px; }
.r h3 .en { font-size: 16px; color: var(--cream-dim); font-weight: 500; margin-left: 6px; }
.tierchip .code { width: 54px; height: 54px; font-size: 20px; grid-row: auto; color: #111; }
"""


def role(code, name, who, lines, small=False):
    lis = "".join(f"<li>{l}</li>" for l in lines)
    cls = "code small" if small else "code"
    return (f'<div class="box r"><div class="{cls}">{code}</div><h3>{name}</h3>'
            f'<div class="who">{who}</div><ul>{lis}</ul></div>')


def n(zh, en):
    return f'{zh}<span class="en">（{en}）</span>'


PAGE1 = [
    ("步行作战", [
        role("MI", n("近战步兵", "Melee Infantry"), "单手武器加盾牌",
             ["手持盾牌时，有 15% 几率挡开箭矢"]),
        role("SI", n("冲击步兵", "Shock Infantry"), "双手武器，或不持盾",
             ["奔跑中命中时伤害 +25%，并有 15% 几率放倒对手",
              "<b>破盾：</b>对挡住自己的盾牌伤害 +40%"]),
        role("SP", n("长矛兵", "Spearmen"), "主手持矛",
             ["对骑手、坐骑和巨兽的伤害 +30%",
              "架矛站定：对冲锋的骑手伤害 +40%，有 35% 几率使战马人立",
              "用矛尖突刺能将对手击退"]),
        role("PK", n("长枪兵", "Pikemen"), "长枪，人工指定",
             ["拥有长矛兵的一切，但架好的长枪伤害 +50%，使战马人立的几率为 45%"]),
        role("SB", n("持盾兵", "Shieldbearers"), "大盾，人工指定",
             ["有 40% 几率挡开箭矢", "被击倒的难度提高 30%",
              "对骑手、坐骑和巨兽的伤害 +30%"]),
        role("G", n("卫兵", "Guards"), "持盾的精锐步兵卫队",
             ["有 50% 几率挡开箭矢",
              "稳定 8 米内每位友军的心神（每秒恢复士气，最高 70）",
              "难以被击倒、击退或吓退"]),
        role("B", n("狂战士", "Berserkers"), "所有名为狂战士的兵种",
             ["奔跑中伤害 +40%，有 30% 几率放倒对手",
              "无视敌人四分之一的盔甲",
              "耐力更多，难以被打得踉跄或吓退，并具备破盾"]),
        role("SK", n("散兵", "Skirmishers"), "投掷武器",
             ["耐力多 10%，恢复也快 10%"]),
    ]),
    ("弓与弩", [
        role("AR", n("弓箭手", "Archers"), "弓", ["<b>快手：</b>装填快 8%", "箭矢穿透 5% 的盔甲"]),
        role("LB", n("长弓手", "Longbowmen"), "长弓，人工指定", ["装填快 8%，穿透 5% 的盔甲",
                                                         "专属的射程优势尚待推出"]),
        role("HYA", n("混合弓手", "Hybrid Archers"), "兼能近战的弓箭手，例如伊希利恩游侠", ["装填快 8%，穿透 5% 的盔甲"], small=True),
        role("XB", n("弩手", "Crossbowmen"), "弩", ["弩矢穿透 10% 的盔甲"]),
    ]),
]

PAGE2 = [
    ("骑乘作战", [
        role("L", n("枪骑兵", "Lancers"), "马上的长枪或长柄武器", ["疾驰中命中时伤害 +30%"]),
        role("CU", n("胸甲骑兵", "Cuirassiers"), "其余所有近战骑兵", ["近战伤害 +10%", "被击落马的难度提高 30%"]),
        role("CT", n("具装骑兵", "Cataphracts"), "重型枪骑兵，人工指定", ["拥有枪骑兵的冲锋，且被击落马的难度提高 30%"]),
        role("HA", n("骑射手", "Horse Archers"), "马上的弓", ["装填快 10%", "耐力多 15%，恢复也更快"]),
        role("OR", n("斥骑", "Outriders"), "轻型斥候，人工指定", ["耐力多 10%，恢复也快 10%"]),
        role("MS", n("骑乘散兵", "Mounted Skirmishers"), "轻型劫掠者，人工指定", ["耐力多 10%，恢复也快 10%"]),
    ]),
    ("巨兽与战争机械", [
        role("BE", n("巨兽", "Beasts"), "食人妖与其他独自作战的生物",
             ["被击退或吓退的几率减半", "无法被击倒（超重型与巨型）"]),
        role("BR", n("兽骑", "Beast Riders"), "座狼、蜘蛛、战羊、麋鹿、猛犸",
             ["高速命中时伤害 +30%", "被吓退的几率减半",
              "战争猛犸或战象奔跑时，践踏威力最多再高 30%"]),
        role("CH", n("战车", "Chariots"), "鲁恩与孤山的九种战车兵种",
             ["拉车的牲畜会冲撞所遇之物：冲锋伤害翻倍",
              "车手的武器在高速时命中伤害 +30%",
              "牲畜受到的投射武器伤害为三倍"]),
        role("A", n("刺客标记", "Assassin mark"), "84 个具名兵种。在兵种页上为橙色；在兵种树中为品级颜色",
             ["近战伤害 +15%，护甲穿透 +15%",
              "若使用远程：远程伤害 +15%，装填快 10%"]),
    ]),
    ("统领", [
        role("CO", n("统帅", "Commander"), "双方的主将",
             ["12 米内每位友军每秒恢复 2 点士气，最高 80"]),
        role("CP", n("队长", "Captain"), "战场上其余每位英雄",
             ["8 米内每位友军每秒恢复 1 点士气，最高 70"]),
    ]),
]

WEIGHTS = """
<div class="group">负重等级：所穿盔甲的轻重</div>
<div class="w">
 <div class="box"><h3>轻型</h3><p>耐力多 15%，恢复快 25%。</p></div>
 <div class="box"><h3>中型</h3><p>被击倒的难度提高 10%，被打得踉跄的难度提高 8%。</p></div>
 <div class="box"><h3>重型</h3><p>被击倒的难度提高 20%，踉跄的难度提高 15%，有 10% 几率挡开箭矢。耐力较少。</p></div>
 <div class="box"><h3>超重型</h3><p>食人妖与大型巨兽。完全无法被击倒。</p></div>
</div>
"""


def page(stem, part, title, sub, groups, extra=""):
    body = []
    for gname, cards in groups:
        body.append(f'<div class="group">{gname}</div><div class="cards">{"".join(cards)}</div>')
    html = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="width" content="1200">
<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head><body><div id="card">
<div class="kicker">兵种定位 · 第 {part} 部分，共 2 部分</div>
<h1>{title}</h1>
<div class="sub">{sub}</div>
<div class="rule"></div>
{''.join(body)}
{extra}
<div class="note">所有数值均为起始值。我们会随着你的游玩继续调整。<br>王国的特长兵种会将这些加成乘以 1.15、1.3 或 1.5。</div>
</div></body></html>"""
    (SRC / f"{stem}.html").write_text(html, encoding="utf-8")
    print("wrote", stem)


page("roles_1", 1, "每名士兵的用处",
     "现在每个兵种都有定位。字母是你在兵种树中其卡片上看到的代码。", PAGE1)
page("roles_2", 2, "骑手、巨兽与统领",
     "定位取决于兵种携带的装备。少数精英定位由我们亲手指定。", PAGE2, WEIGHTS)
