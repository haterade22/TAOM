"""Crop the chosen art and screenshots into _src/assets/g_*.jpg and write the gallery pages.

Crop boxes come from the panel detector run on 2026-12-01 and from looking at each picture.
"""
from pathlib import Path
from PIL import Image

SRC = Path(__file__).resolve().parent
A = SRC / "assets"
WS = r"E:\LOTRAOMAssets\_auto_workspace"
KK = WS + r"\kingdom_kits"
# The chariot work folder: the one chariot_* folder that holds out\rhun2 (found by pattern, not by name).
CH = str(next(p for p in Path(WS).glob("chariot_*") if (p / "out" / "rhun2").is_dir()))
T = r"E:\Temp\command-trial-runs"
GAME = (0, 50, 1640, 972)  # cuts the debug ring (bottom right) and the team bar (top)

CROPS = {
    "ch_action": (T + r"\20261201-145748\hud_chariot_gaits_4.png", GAME),
    "ch_line": (T + r"\20261201-145748\hud_chariot_gaits_1.png", GAME),
    "ch_rhun_f": (CH + r"\out\rhun2\variants\f\iterations\v31w\views\hero.png", (0, 80, 1600, 980)),
    "ch_rhun_d": (CH + r"\out\rhun2\variants\d\iterations\v30\views\hero.png", (0, 80, 1600, 980)),
    "ch_dwarf_concept": (CH + r"\out\dwarf_sets\set_d\cart\pics\final_compare_with_concepts.png", (900, 18, 1800, 522)),
    "ch_sun_concept": (CH + r"\out\concept_art\rhun_cart_C_sun_car.png", None),
    "riv_frontage": (KK + r"\rivendell\lead_frontage_concept.jpg", None),
    "riv_apse": (KK + r"\rivendell\kit_full\design_v2\concepts\S_building_concepts.png", (14, 86, 1114, 700)),
    "riv_hex": (KK + r"\rivendell\kit_full\design_v2\concepts\S_building_concepts.png", (1128, 748, 2228, 1362)),
    "riv_bridge": (KK + r"\rivendell\kit_full\design_v2\concepts\S_building_concepts.png", (14, 1410, 1114, 2024)),
    "riv_group": (KK + r"\rivendell\kit_full\design_v2\concepts\S_building_concepts.png", (14, 2072, 1114, 2686)),
    "riv_parts": (KK + r"\rivendell\kit_full\forms_set_3\parts\S_forms_set_3_part_sculpts.jpg", (0, 2150, 1800, 3120)),
    "riv_pav": (KK + r"\rivendell\kit_full\forms_set_3\pavilion_ribdome\_look_final_sheet.jpg", (0, 180, 944, 886)),
    "lor_city": (KK + r"\lothlorien\kit_v2\concepts_r1\img\scene_a_city_among_trunks.png", None),
    "lor_day": (KK + r"\lothlorien\kit_v2\concepts_r1\sheet_look2_ab.jpg", (4, 4, 804, 541)),
    "lor_night": (KK + r"\lothlorien\kit_v2\concepts_r1\sheet_look2_ab.jpg", (812, 4, 1612, 541)),
    "mkw_gate": (KK + r"\mirkwood\kit_v2\concepts_r2\sheet_siege_r2.jpg", (0, 0, 800, 446)),
    "mkw_cave": (KK + r"\mirkwood\kit_v2\concepts_r2\sheet_siege_r2.jpg", (800, 0, 1600, 446)),
    "mkw_rock": (KK + r"\mirkwood\kit_v2\concepts_r2\sheet_siege_r2.jpg", (0, 446, 800, 892)),
    "mkw_breach": (KK + r"\mirkwood\kit_v2\concepts_r2\sheet_siege_r2.jpg", (800, 446, 1600, 892)),
    "mkw_throne": (KK + r"\mirkwood\kit_v2\concepts_r2\sheet_siege_r2.jpg", (800, 892, 1600, 1338)),
    "ere_rock": (KK + r"\erebor_gate\package\preview\P_rock_three_quarter_far.png", (230, 0, 1400, 890)),
    "ere_front": (KK + r"\erebor_gate\package\preview\P_front_150m_eye.png", None),
    "ere_breach": (KK + r"\erebor_gate\package\preview\P_close_gate_60m_breached.png", None),
    "bt_thousand": (T + r"\20261130-173418\hud_roles_thousand.png", GAME),
    "bt_seat": (T + r"\20261201-145952\hud_enter.png", (560, 50, 1920, 815)),
    "bt_spiders": (T + r"\20261123-112345\hud_spider_gaits_2.png", GAME),
}


def crop_all():
    for name, (path, box) in CROPS.items():
        im = Image.open(path).convert("RGB")
        if box:
            im = im.crop(box)
        im.thumbnail((1600, 1600))
        im.save(A / f"g_{name}.jpg", quality=90)


CSS = """
#card { width: 1200px; }
.g { display: grid; gap: 14px; }
.g2 { grid-template-columns: 1fr 1fr; }
.g3 { grid-template-columns: 1fr 1fr 1fr; }
.ph { aspect-ratio: 16 / 9; }
.ph.tall { aspect-ratio: 4 / 3; }
.ph.wide { aspect-ratio: 2.36 / 1; }
.txt { font-size: 24px; line-height: 1.38; margin: 18px 4px 8px; }
.txt b { color: var(--gold2); }
.status { display: flex; gap: 10px; flex-wrap: wrap; justify-content: center; margin-top: 18px; }
"""


def photo(name, title, sub="", cls=""):
    small = f"<small>{sub}</small>" if sub else ""
    return f'<div class="photo ph {cls}"><img src="assets/g_{name}.jpg"><div class="cap">{title}{small}</div></div>'


def page(stem, kicker, title, sub, body, status):
    tags = "".join(f'<span class="tag {c}">{t}</span>' for t, c in status)
    html = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="width" content="1200">
<link rel="stylesheet" href="_base.css"><style>{CSS}</style></head><body><div id="card">
<div class="kicker">{kicker}</div><h1>{title}</h1><div class="sub">{sub}</div><div class="rule"></div>
{body}
<div class="status">{tags}</div>
</div></body></html>"""
    (SRC / f"{stem}.html").write_text(html, encoding="utf-8")
    print("wrote", stem)


def pages():
    page("gal_chariots", "War chariots of the East and the Mountain", "The Chariots Roll",
         "Rhûn's wains and Erebor's ram chariots, from concept to the battlefield.",
         photo("ch_action", "In battle", "chariots at the gallop, in a test battle this week", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("ch_rhun_f", "The black chariot of Rhûn", "the look of Khamûl's Black Chariot", "")
         + photo("ch_rhun_d", "The lacquered war-wain", "red lacquer and bronze", "")
         + photo("ch_sun_concept", "The Sun-Chariot", "concept art", "")
         + photo("ch_dwarf_concept", "The dwarven lord's car", "concept art: the Steel Chariot's look", "")
         + "</div>",
         [("Rhûn sets: supporters' build", "green"), ("Nine chariot troops: dev build", "blue"),
          ("Orc warg chariots: next", "red")])
    page("gal_rivendell", "Kingdom kits · Imladris", "Rivendell",
         "A full set of walls, halls and gardens for the Last Homely House, carved the way elves would carve it.",
         photo("riv_frontage", "The siege wall", "concept art: towers, rib-domes and a breach", "wide")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("riv_apse", "The apse hall", "concept art") + photo("riv_hex", "The garden pavilion", "concept art")
         + photo("riv_bridge", "The hoop bridge", "concept art") + photo("riv_group", "The valley houses", "concept art")
         + photo("riv_parts", "Carved parts, sculpted", "gables, brackets, leaf windows, rib-domes", "tall")
         + photo("riv_pav", "The rib-dome pavilion", "our model, textured", "tall")
         + "</div>",
         [("Forms approved", "green"), ("Carving and textures: in work", "blue"), ("Not in the game yet", "red")])
    page("gal_lothlorien", "Kingdom kits · Lothlórien", "Lothlórien",
         "Houses and walks high in the mallorn trees, joined by stairs that wind up the trunks.",
         photo("lor_city", "A city among the trunks", "concept art", "tall")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("lor_day", "A talan by day", "concept art") + photo("lor_night", "And by night", "concept art")
         + "</div>",
         [("First tree house: approved", "green"), ("Mallorn tree detail: in work", "blue"), ("Not in the game yet", "red")])
    page("gal_mirkwood", "Kingdom kits · Lasgalen", "Mirkwood",
         "Thranduil's realm: walls grown from roots and stone, a gate in the hill, and a throne in the deep.",
         photo("mkw_gate", "The root-pillared wall", "concept art", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("mkw_cave", "The cave gate", "concept art") + photo("mkw_rock", "The wall on the rock", "concept art")
         + photo("mkw_breach", "When the wall breaks", "concept art") + photo("mkw_throne", "The throne court", "concept art")
         + "</div>",
         [("Siege wall form: approved", "green"), ("Hand-carved detail: in work", "blue"), ("Not in the game yet", "red")])
    page("gal_erebor", "Kingdom kits · the Lonely Mountain", "The Gate of Erebor",
         "The front gate of the dwarf kingdom, cut into the mountain, built for a siege.",
         photo("ere_rock", "Our gate, set in the mountain", "our clay model: the form before the stone and the carving", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("ere_front", "The gate front, at 150 m", "as an army on the field sees it")
         + photo("ere_breach", "The breached gate, at 60 m", "clay: rubble where the wall falls")
         + "</div>",
         [("Broken-wall layout: approved", "green"), ("Master-craft detail: being redone", "blue"), ("Not in the game yet", "red")])
    page("gal_battle", "From the field", "Battles This Month",
         "Screenshots from our test battles in the current build.",
         photo("bt_thousand", "A thousand orcs", "a Gondor captain faces the host", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("bt_seat", "The Seat of Seeing", "the commander's view, high over the lines")
         + photo("bt_spiders", "Spider riders", "a wedge of spiders on the charge")
         + "</div>",
         [("Taken in game, 23 Nov to 1 Dec", "")])


if __name__ == "__main__":
    crop_all()
    pages()
