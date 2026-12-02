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
    page("gal_chariots", "东方与山岭的战车", "战车滚滚而来",
         "鲁恩的战车与孤山的战羊战车，从概念图到战场。",
         photo("ch_action", "战斗中", "战车疾驰，摄于本周的一场测试战斗", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("ch_rhun_f", "鲁恩的黑战车", "可哈穆尔的黑战车的外观", "")
         + photo("ch_rhun_d", "漆面战车", "红漆与青铜", "")
         + photo("ch_sun_concept", "太阳战车", "概念图", "")
         + photo("ch_dwarf_concept", "矮人领主的座驾", "概念图：钢铁战车的外观", "")
         + "</div>",
         [("鲁恩套装：赞助者测试版", "green"), ("九种战车兵种：开发测试版", "blue"),
          ("奥克座狼战车：下一步", "red")])
    page("gal_rivendell", "王国套件 · 幽谷", "幽谷",
         "为最后家园打造的一整套城墙、大厅与花园，按精灵的手法雕琢。",
         photo("riv_frontage", "攻城城墙", "概念图：塔楼、肋拱穹顶与缺口", "wide")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("riv_apse", "后殿大厅", "概念图") + photo("riv_hex", "花园亭", "概念图")
         + photo("riv_bridge", "环拱桥", "概念图") + photo("riv_group", "山谷民居", "概念图")
         + photo("riv_parts", "雕刻部件，已雕塑", "山墙、托架、叶形窗、肋拱穹顶", "tall")
         + photo("riv_pav", "肋拱穹顶亭", "我们的模型，已上贴图", "tall")
         + "</div>",
         [("形态已确认", "green"), ("雕刻与贴图：制作中", "blue"), ("尚未进入游戏", "red")])
    page("gal_lothlorien", "王国套件 · 洛丝罗瑞恩", "洛丝罗瑞恩",
         "高居瑁珑树上的房屋与步道，由沿树干盘旋而上的楼梯相连。",
         photo("lor_city", "树干间的城市", "概念图", "tall")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("lor_day", "白昼的树台", "概念图") + photo("lor_night", "夜晚的树台", "概念图")
         + "</div>",
         [("首座树屋：已确认", "green"), ("瑁珑树细节：制作中", "blue"), ("尚未进入游戏", "red")])
    page("gal_mirkwood", "王国套件 · 拉斯嘉兰", "黑森林",
         "瑟兰杜伊的王国：由树根与岩石生长而成的城墙，山丘中的城门，以及深处的王座。",
         photo("mkw_gate", "树根撑起的城墙", "概念图", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("mkw_cave", "洞穴城门", "概念图") + photo("mkw_rock", "岩上的城墙", "概念图")
         + photo("mkw_breach", "城墙破裂之时", "概念图") + photo("mkw_throne", "王座大厅", "概念图")
         + "</div>",
         [("攻城城墙形态：已确认", "green"), ("手工雕刻细节：制作中", "blue"), ("尚未进入游戏", "red")])
    page("gal_erebor", "王国套件 · 孤山", "孤山大门",
         "矮人王国的正门，凿入山体，为攻城而建。",
         photo("ere_rock", "我们的大门，嵌入山中", "我们的白模：石材与雕刻之前的形态", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("ere_front", "大门正面，150 米处", "一支战场上的军队所见")
         + photo("ere_breach", "被攻破的大门，60 米处", "白模：城墙倒塌处的碎石")
         + "</div>",
         [("破墙布局：已确认", "green"), ("大师级工艺细节：正在重做", "blue"), ("尚未进入游戏", "red")])
    page("gal_battle", "来自战场", "本月战斗",
         "当前版本中，我们测试战斗的截图。",
         photo("bt_thousand", "一千奥克", "一位刚铎队长面对大军", "")
         + '<div class="g g2" style="margin-top:14px">'
         + photo("bt_seat", "观望之椅", "指挥官的视角，高悬于战线之上")
         + photo("bt_spiders", "蜘蛛骑手", "一队蜘蛛排成楔形冲锋")
         + "</div>",
         [("游戏内截取，11月23日至12月1日", "")])


if __name__ == "__main__":
    crop_all()
    pages()
