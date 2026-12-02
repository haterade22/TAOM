"""Build roles_1.html (foot and bow) and roles_2.html (mounted, beasts, leaders, weights).

Text is hand-written from troop_roles.json rows read on 2026-12-01 (origin trunk).
"""
from pathlib import Path

SRC = Path(__file__).resolve().parent

CSS = """
#card { width: 1200px; }
.group { font-family: 'Cinzel', serif; color: var(--gold); font-size: 26px; letter-spacing: 3px; text-transform: uppercase;
         margin: 28px 0 14px; display: flex; align-items: center; gap: 16px; }
.group::after { content: ""; flex: 1; height: 1px; background: linear-gradient(90deg, var(--gold-dim), transparent); }
.cards { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.r { display: grid; grid-template-columns: 74px 1fr; column-gap: 16px; padding: 16px 18px; align-content: start; }
.code { grid-row: 1 / span 3; width: 74px; height: 74px; border-radius: 6px; display: flex; align-items: center; justify-content: center;
        font-family: 'Cinzel', serif; font-weight: 900; font-size: 26px; color: #1a140d;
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
.tierchip .code { width: 54px; height: 54px; font-size: 20px; grid-row: auto; color: #111; }
"""


def role(code, name, who, lines, small=False):
    lis = "".join(f"<li>{l}</li>" for l in lines)
    cls = "code small" if small else "code"
    return (f'<div class="box r"><div class="{cls}">{code}</div><h3>{name}</h3>'
            f'<div class="who">{who}</div><ul>{lis}</ul></div>')


PAGE1 = [
    ("On foot", [
        role("MI", "Melee Infantry", "One-handed weapon and a shield",
             ["15% chance to turn an arrow while the shield is in hand"]),
        role("SI", "Shock Infantry", "Two-handed weapon, or no shield",
             ["+25% damage when they hit at a run, with a 15% chance to floor the man",
              "<b>Shield breaker:</b> +40% damage to a shield that blocks them"]),
        role("SP", "Spearmen", "A spear in the main hand",
             ["+30% damage to riders, mounts and beasts",
              "Spear set and standing: +40% against a charging rider, 35% chance the horse rears",
              "A thrust with the tip pushes a man back"]),
        role("PK", "Pikemen", "Long pikes, hand picked",
             ["Everything a spearman has, but the set pike hits +50% and rears a horse 45% of the time"]),
        role("SB", "Shieldbearers", "Big shields, hand picked",
             ["40% chance to turn an arrow", "30% harder to knock down",
              "+30% damage to riders, mounts and beasts"]),
        role("G", "Guards", "Elite foot guards with shields",
             ["50% chance to turn an arrow",
              "Steady the nerve of every friend within 8 m (morale back each second, up to 70)",
              "Hard to knock down, push back or frighten"]),
        role("B", "Berserkers", "Every troop named a berserker",
             ["+40% damage at a run and a 30% chance to floor the man",
              "Cut through a quarter of the enemy's armour",
              "More stamina, hard to stagger or frighten, and a shield breaker"]),
        role("SK", "Skirmishers", "Throwing weapons",
             ["10% more stamina, and it comes back 10% faster"]),
    ]),
    ("Bows and crossbows", [
        role("AR", "Archers", "Bows", ["<b>Quick hands:</b> reload 8% faster", "Arrows pierce 5% of armour"]),
        role("LB", "Longbowmen", "Longbows, hand picked", ["Reload 8% faster, pierce 5% of armour",
                                                         "Their own range edge is still to come"]),
        role("HYA", "Hybrid Archers", "Archers who also fight hand to hand, such as the Rangers of Ithilien", ["Reload 8% faster, pierce 5% of armour"], small=True),
        role("XB", "Crossbowmen", "Crossbows", ["Bolts pierce 10% of armour"]),
    ]),
]

PAGE2 = [
    ("On horseback", [
        role("L", "Lancers", "A lance or polearm on a horse", ["+30% damage when they hit at a gallop"]),
        role("CU", "Cuirassiers", "Every other melee rider", ["+10% melee damage", "30% harder to unhorse"]),
        role("CT", "Cataphracts", "Heavy lancers, hand picked", ["The lancer's charge, and 30% harder to unhorse"]),
        role("HA", "Horse Archers", "A bow on a horse", ["Reload 10% faster", "15% more stamina, and it comes back faster"]),
        role("OR", "Outriders", "Light scouts, hand picked", ["10% more stamina, and it comes back 10% faster"]),
        role("MS", "Mounted Skirmishers", "Light raiders, hand picked", ["10% more stamina, and it comes back 10% faster"]),
    ]),
    ("Beasts and war machines", [
        role("BE", "Beasts", "Trolls and other creatures that fight on their own",
             ["Half as easy to push back or frighten", "Cannot be knocked down (extra heavy and colossal)"]),
        role("BR", "Beast Riders", "Wargs, spiders, rams, elks, mûmakil",
             ["+30% damage when they hit at speed", "Half as easy to frighten",
              "A war mûmak or elephant tramples up to 30% harder at a run"]),
        role("CH", "Chariots", "Nine chariot troops of Rhûn and Erebor",
             ["The team rams what it runs into: double charge damage",
              "The crewman's weapon hits +30% at speed",
              "The animals take three times the damage from missiles"]),
        role("A", "Assassin mark", "84 named troops. Orange on the troop page; in the tree, the tier colour",
             ["+15% melee damage and 15% armour piercing",
              "If they shoot: +15% missile damage and 10% faster reload"]),
    ]),
    ("Leaders", [
        role("CO", "Commander", "The general of each side",
             ["Every friend within 12 m regains 2 morale a second, up to 80"]),
        role("CP", "Captain", "Every other hero on the field",
             ["Every friend within 8 m regains 1 morale a second, up to 70"]),
    ]),
]

WEIGHTS = """
<div class="group">Weight: how much armour they wear</div>
<div class="w">
 <div class="box"><h3>Light</h3><p>15% more stamina, and it comes back 25% faster.</p></div>
 <div class="box"><h3>Medium</h3><p>10% harder to knock down, 8% harder to stagger.</p></div>
 <div class="box"><h3>Heavy</h3><p>20% harder to knock down, 15% to stagger, 10% chance to turn an arrow. Less stamina.</p></div>
 <div class="box"><h3>Extra heavy</h3><p>Trolls and great beasts. Cannot be knocked down at all.</p></div>
</div>
"""


def page(stem, part, title, sub, groups, extra=""):
    body = []
    for gname, cards in groups:
        body.append(f'<div class="group">{gname}</div><div class="cards">{"".join(cards)}</div>')
    html = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="width" content="1200">
<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head><body><div id="card">
<div class="kicker">Troop roles · part {part} of 2</div>
<h1>{title}</h1>
<div class="sub">{sub}</div>
<div class="rule"></div>
{''.join(body)}
{extra}
<div class="note">All numbers are starting values. We tune them as you play.<br>A kingdom's specialty multiplies these bonuses by 1.15, 1.3 or 1.5.</div>
</div></body></html>"""
    (SRC / f"{stem}.html").write_text(html, encoding="utf-8")
    print("wrote", stem)


page("roles_1", 1, "What Every Soldier Is For",
     "Every troop now has a role. The letters are the code you see on its card in the troop tree.", PAGE1)
page("roles_2", 2, "Riders, Beasts and Leaders",
     "Roles come from the gear a troop carries. A few elite roles we chose by hand.", PAGE2, WEIGHTS)
