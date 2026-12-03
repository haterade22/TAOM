"""The troop duel calculator's HTML report (#1670): one self-contained page.

No external script, style or font. Every table sorts by a click on its header and filters by the box
above it. Light and dark follow the system, and a button switches them.
"""
from __future__ import annotations

import html
import json

STYLE = """
:root{--bg:#fbfbf8;--fg:#1d1d1b;--mute:#6b6b66;--line:#d9d8d0;--head:#efeee8;--hi:#fff3c4;--good:#1f7a3a;--bad:#a12a2a}
@media (prefers-color-scheme:dark){:root{--bg:#17181a;--fg:#e6e4df;--mute:#9a988f;--line:#34363a;--head:#222428;--hi:#3d3820;--good:#6fcf8a;--bad:#f08a8a}}
:root.light{--bg:#fbfbf8;--fg:#1d1d1b;--mute:#6b6b66;--line:#d9d8d0;--head:#efeee8;--hi:#fff3c4;--good:#1f7a3a;--bad:#a12a2a}
:root.dark{--bg:#17181a;--fg:#e6e4df;--mute:#9a988f;--line:#34363a;--head:#222428;--hi:#3d3820;--good:#6fcf8a;--bad:#f08a8a}
body{background:var(--bg);color:var(--fg);font:14px/1.45 system-ui,-apple-system,Segoe UI,sans-serif;margin:0 24px 48px}
h1{font-size:22px;margin:20px 0 4px}h2{font-size:17px;margin:28px 0 6px;border-bottom:1px solid var(--line)}
p,li{max-width:70em}.mute{color:var(--mute)}
table{border-collapse:collapse;margin:6px 0 4px;font-size:12.5px}
th,td{border:1px solid var(--line);padding:2px 6px;text-align:left;vertical-align:top}
th{background:var(--head);cursor:pointer;position:sticky;top:0;user-select:none}
td.n{text-align:right;font-variant-numeric:tabular-nums}
tr:hover td{background:var(--hi)}
input.filter{margin:4px 0;padding:3px 6px;width:22em;background:var(--bg);color:var(--fg);border:1px solid var(--line)}
.wrap{max-height:70vh;overflow:auto;border:1px solid var(--line);display:inline-block;max-width:100%}
#theme{position:fixed;top:10px;right:16px;padding:3px 10px}
nav a{margin-right:12px}code{font-size:12px}
"""

SCRIPT = """
document.getElementById('theme').onclick=function(){var r=document.documentElement;
 var dark=r.classList.contains('dark')||(!r.classList.contains('light')&&matchMedia('(prefers-color-scheme:dark)').matches);
 r.classList.remove('dark','light');r.classList.add(dark?'light':'dark');};
document.querySelectorAll('table.t').forEach(function(t){
 t.querySelectorAll('th').forEach(function(th,i){var asc=false;th.onclick=function(){asc=!asc;
  var b=t.tBodies[0],rows=Array.prototype.slice.call(b.rows);
  rows.sort(function(x,y){var a=x.cells[i].dataset.v,c=y.cells[i].dataset.v;var fa=parseFloat(a),fc=parseFloat(c);
   var r=(!isNaN(fa)&&!isNaN(fc))?(fa===fc?0:fa-fc):String(a).localeCompare(String(c));return asc?r:-r;});
  rows.forEach(function(r){b.appendChild(r);});};});});
document.querySelectorAll('input.filter').forEach(function(f){f.oninput=function(){var q=f.value.toLowerCase();
 var t=document.getElementById(f.dataset.t);Array.prototype.forEach.call(t.tBodies[0].rows,function(r){
 r.style.display=r.textContent.toLowerCase().indexOf(q)>=0?'':'none';});};});
"""


def _cell(value) -> str:
    if value is None:
        return '<td class="n" data-v="Infinity">never</td>'
    if isinstance(value, bool):
        text = "yes" if value else ""
        return f'<td data-v="{int(value)}">{text}</td>'
    if isinstance(value, (int, float)):
        shown = f"{value:g}" if isinstance(value, int) else f"{value:.3g}" if abs(value) < 10 else f"{value:.1f}"
        return f'<td class="n" data-v="{value}">{shown}</td>'
    text = html.escape(str(value))
    return f'<td data-v="{text}">{text}</td>'


# The assassin row and the machinery traits come from the design data (DESIGN_V2). The game's own C# for them is
# not on trunk, so no C# test pins this port of them.
DESIGN_ONLY_NOTE = ("The assassin row and the ramCharge and mountWeakness traits are design data, not yet in the game's "
                    "code on trunk: what they change here is UNVERIFIED against the game.")


def table(tid: str, title: str, columns, rows, note: str = "") -> str:
    head = "".join(f"<th>{html.escape(label)}</th>" for _, label in columns)
    body = "\n".join("<tr>" + "".join(_cell(row.get(key)) for key, _ in columns) + "</tr>" for row in rows)
    return (f'<h2 id="{tid}">{html.escape(title)}</h2>' + (f"<p>{note}</p>" if note else "")
            + f'<input class="filter" data-t="t_{tid}" placeholder="filter {len(rows)} rows">'
            + f'<div class="wrap"><table class="t" id="t_{tid}"><thead><tr>{head}</tr></thead><tbody>\n{body}\n</tbody></table></div>')


def _troop_rows(doc):
    rows = []
    for t in doc["troops"]:
        s, r = t["scores"], t["rating"]
        rows.append({**{k: t[k] for k in ("id", "name", "kingdom", "culture", "level", "tier", "race", "weight", "function")},
                     "tier_mark": " ".join(x for x in (t["function_tier"], t["weight_tier"] and f"{t['weight_tier']} (weight)",
                                                       t["assassin"] and "assassin") if x),
                     "fws": r["function"]["win_share"], "fmm": r["function"]["mean_margin"],
                     "ows": r["overall"]["win_share"], "fws0": r["function_without"]["win_share"],
                     **{k: s[k] for k in ("melee_dps_light", "melee_dps_medium", "melee_dps_heavy", "missile_dps_medium",
                                          "missile_range_m", "charge_medium", "blows_cut", "blows_pierce", "blows_blunt",
                                          "blows_arrow", "health", "shield_hp", "mounted_share", "ward")},
                     "armour_body": s["armour"]["body"], "armour_head": s["armour"]["head"]})
    return rows


TROOP_COLUMNS = [("id", "troop"), ("name", "name"), ("kingdom", "kingdom"), ("level", "level"), ("tier", "tier"),
                 ("race", "race"), ("weight", "weight"), ("function", "function"), ("tier_mark", "specialty"),
                 ("fws", "win share in function"), ("fmm", "mean margin"), ("fws0", "win share without specialty"),
                 ("ows", "overall win share"), ("melee_dps_light", "melee dps light"), ("melee_dps_medium", "melee dps medium"),
                 ("melee_dps_heavy", "melee dps heavy"), ("missile_dps_medium", "missile dps medium"),
                 ("missile_range_m", "range m"), ("charge_medium", "charge dmg"), ("blows_cut", "cuts to die"),
                 ("blows_pierce", "thrusts to die"), ("blows_blunt", "blunt to die"), ("blows_arrow", "arrows to die"),
                 ("health", "health"), ("armour_head", "head armour"), ("armour_body", "body armour"),
                 ("shield_hp", "shield hp"), ("mounted_share", "mounted"), ("ward", "ward")]


def render(doc: dict) -> str:
    meta = doc["meta"]
    parts = [f"<h1>Troop duel calculator: {meta['troops_rated']} troops, {html.escape(meta['mode'])} mode</h1>",
             _intro(doc), _nav()]
    parts.append(table("troops", "Every troop with its scores", TROOP_COLUMNS, _troop_rows(doc),
                       "Win share: the share of duels won against every other troop of the same function (a draw is half). "
                       "Mean margin: the geometric mean of the opponent's kill time over this troop's. Overall: against the "
                       "panel, the median troop of each function. Damage a second is an index (see the unknowns)."))
    parts.append(table("minmax", "Best and worst of each role (the min-max view)", [
        ("function", "function"), ("troops", "troops"), ("best", "best"), ("best_kingdom", "kingdom"),
        ("best_win_share", "win share"), ("worst", "worst"), ("worst_kingdom", "kingdom"), ("worst_win_share", "win share"),
        ("win_share_gap", "gap"), ("duel_margin", "best vs worst margin"), ("dps_gap", "dps gap (medium)")], doc["min_max"],
        "Gap: the best troop's win share less the worst's. Best vs worst margin: their own duel, the slower kill "
        "time over the faster."))
    parts.append(table("minmaxtier", "Best and worst of each role at each tier", [
        ("function", "function"), ("tier", "tier"), ("troops", "troops"), ("best", "best"), ("best_kingdom", "kingdom"),
        ("best_win_share", "win share"), ("worst", "worst"), ("worst_kingdom", "kingdom"), ("worst_win_share", "win share"),
        ("win_share_gap", "gap"), ("duel_margin", "best vs worst margin"), ("dps_gap", "dps gap (medium)")],
        doc["min_max_by_tier"], "The same view inside one engine tier, for a tier with two troops or more."))
    parts.append(_kingdoms(doc))
    lv = doc["level"]
    rows = level_rows(lv)
    parts.append(table("level", "Best and worst for their level", [
        ("id", "troop"), ("kingdom", "kingdom"), ("function", "function"), ("level", "level"), ("win_share", "overall"),
        ("residual", "above the line")], rows,
        f"Overall win share against level, least squares: {lv['intercept']} + {lv['slope']} x level. The 40 furthest above "
        "and the 40 furthest below the line; every troop is in the JSON."))
    parts.append(_kingdom_rank(doc))
    parts.append(table("specialty", "What the specialty tiers and the assassin mark change", [
        ("id", "troop"), ("kingdom", "kingdom"), ("function", "function"), ("weight", "weight"), ("function_tier", "function tier"),
        ("weight_tier", "weight tier"), ("assassin", "assassin"), ("with", "win share with"), ("without", "without"),
        ("change", "change"), ("margin_with", "margin with"), ("margin_without", "margin without"),
        ("overall_with", "overall with"), ("overall_without", "overall without")], doc["specialty_effect"],
        "Each round robin is run twice: with the tiers and the assassin row, and with every troop at its culture's old "
        "factors and no assassin row. Overall: the win share against the panel (the median troop of each function), "
        "with this troop's tiers and mark and without them, the panel unchanged."
        + ("" if meta["has_specialties"] else " This data has no specialtyTiers, so the table "
                                          "holds only what the old factors and an assassins block give.")
        + " " + DESIGN_ONLY_NOTE))
    parts.append(table("tiervs", "What a tier changes against each kind of opponent", [
        ("function", "function"), ("tier", "tier"), ("opponent", "opponent"), ("troops", "troops"),
        ("mean_log2_with", "log2 margin with"), ("mean_log2_without", "log2 margin without"),
        ("mean_change", "change"), ("winners_changed", "winners changed"), ("largest", "largest change")],
        [{**r, "largest": ", ".join(r["largest"])} for r in doc["tier_effect_by_opponent"]],
        "Each troop with a tier or the assassin mark duels the panel (the median troop of each function) twice: with "
        "its tiers and mark, and without them; the panel troops stay as they are. A row is one function, one tier "
        "(unique, legendary, rare or uncommon, the higher of the function and weight tier; assassin for any troop with the mark) "
        "and the opponent's function. Log2 margin: log2 of the opponent's time to kill this troop over this troop's "
        "time to kill the opponent, so above 0 the troop wins (1 is twice as fast). Change: the mean of with less "
        "without. Winners changed: the share of duels whose result (win, draw, loss) changes. Largest change: the "
        "troops the tiers move most." + " " + DESIGN_ONLY_NOTE))
    parts.append(table("machines", "War machines and war beasts", [
        ("id", "troop"), ("kingdom", "kingdom"), ("function", "function"), ("weight", "weight"), ("race", "race"),
        ("health", "health"), ("mount_hp", "animal hp"), ("charge_medium", "charge dmg"), ("ram_percent", "ram %"),
        ("mount_weakness", "animal missile weakness %"), ("melee_dps_medium", "melee dps"), ("function_rating", "win share"),
        ("overall", "overall")], doc["war_machines_and_beasts"], DESIGN_ONLY_NOTE))
    parts.append(table("factors", "Roles where a factor changes little", [
        ("kind", "kind"), ("name", "role"), ("troops", "troops"), ("factor", "factor"), ("attack", "kill time shorter by"),
        ("defence", "time to be killed longer by"), ("little", "changes little")], doc["factor_change"],
        "Each troop of the role resolved with the role's factor at 1 and at the rare factor, against the role's "
        "median troop. A role changes little when both shares are under LITTLE_CHANGE_SHARE."))
    cross = doc["cross_function"]
    parts.append(table("cross", "Top troops across functions", [("id", "troop"), ("win_share", "win share"),
                                                                ("mean_margin", "mean margin")],
                       [{"id": i, **cross["rating"][i]} for i in cross["ids"]],
                       "A round robin of the top TOP_PER_FUNCTION troops of each function by their function rating. The win "
                       "share is inside this sample: against the other top troops, not against every troop."))
    parts.append(_pairs(doc))
    parts.append(table("unknowns", "What this calculator does not know", [("topic", "topic"), ("text", "what")], doc["unknowns"]))
    parts.append(table("assumptions", "Every number the calculator chose", [("name", "name"), ("value", "value"), ("why", "why")],
                       [{**a, "value": json.dumps(a["value"])} for a in doc["assumptions"]]))
    return ("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Troop duel calculator</title>"
            f"<style>{STYLE}</style></head><body><button id=\"theme\">light / dark</button>"
            + "\n".join(parts) + f"<script>{SCRIPT}</script></body></html>\n")


def level_rows(level: dict, each_end: int = 40) -> list:
    """The rows of the level table: the each_end furthest above and below the line, or every row when there are no more than
    twice that, so no troop is listed twice."""
    rows = level["rows"]
    return list(rows) if len(rows) <= 2 * each_end else rows[:each_end] + rows[-each_end:]


def _intro(doc) -> str:
    meta = doc["meta"]
    ref = meta["reference_armour"]
    tiers = ", ".join(f"{k} x{v}" for k, v in sorted(meta["specialty_tiers"].items())) or "none in this data"
    items = list(meta["unpriced_items"].items())
    unpriced = ", ".join(f"{k} ({v})" for k, v in items[:20]) or "none"
    if len(items) > 20:
        unpriced += f" and {len(items) - 20} more"
    return ("<p>One man against one man, in the engine's arithmetic, with expected values (no dice). The mode is "
            f"<b>{html.escape(meta['mode'])}</b>: " + ("a Custom Battle: health is the race Monster's hit points, a horse's "
                                                        "charge is 2.5 times a campaign's, shield damage 1.25 times."
                                                        if meta["mode"] == "custom" else
                                                        "a campaign battle: health is 100 or the race's baseHitPoints, no perks.")
            + f" Data: <code>{html.escape(meta['moduledata'])}</code>. {meta['troops_rated']} of {meta['troops_with_role']} "
            f"troops with a role. Specialty tiers: {tiers}. Assassins listed: {meta['assassins_listed']}. "
            "Conditional rows are NOT applied. Reference armour (the REFERENCE_PERCENTILES points of each region over "
            "every troop with a role: light, medium, heavy; head/body/arm/leg): "
            + "; ".join(f"{w} {a['head']}/{a['body']}/{a['arm']}/{a['leg']}" for w, a in ref.items())
            + f". Items the calculator could not price: {html.escape(unpriced)}.</p>")


def _nav() -> str:
    links = [("troops", "troops"), ("minmax", "min-max"), ("minmaxtier", "min-max by tier"), ("kingdoms", "kingdoms"), ("level", "level"),
             ("rank", "kingdoms by role"), ("specialty", "specialties"), ("tiervs", "tiers by opponent"),
             ("machines", "machines and beasts"),
             ("factors", "factors"), ("cross", "across functions"), ("pairs", "pairs to check"),
             ("unknowns", "unknowns"), ("assumptions", "assumptions")]
    return "<nav>" + "".join(f'<a href="#{a}">{t}</a>' for a, t in links) + "</nav>"


def _kingdoms(doc) -> str:
    functions = sorted({f for row in doc["kingdom_best"] for f in row["by_function"]})
    rows = []
    for row in doc["kingdom_best"]:
        r = {"kingdom": row["kingdom"], "culture": row["culture"], "troops": row["troops"], "best": row["best_overall"],
             "ows": row["overall_win_share"]}
        for f in functions:
            cell = row["by_function"].get(f)
            r[f] = f"{cell['id']} ({cell['win_share']:.2f})" if cell else ""
        rows.append(r)
    cols = [("kingdom", "kingdom"), ("culture", "culture"), ("troops", "troops"), ("best", "best overall"),
            ("ows", "overall win share")] + [(f, f) for f in functions]
    return table("kingdoms", "Best troop of each kingdom, overall and for each role", cols, rows)


def _kingdom_rank(doc) -> str:
    rows = []
    for fr in doc["kingdom_rank"]:
        for place, cell in enumerate(fr["by_mean"], 1):
            best_place = 1 + [c["culture"] for c in fr["by_best"]].index(cell["culture"])
            rows.append({"function": fr["function"], "kingdom": cell["kingdom"], "culture": cell["culture"],
                         "troops": cell["troops"], "mean": cell["mean"], "by_mean": place, "best": cell["best"],
                         "by_best": best_place})
    return table("rank", "Kingdoms ranked for each role, by their mean and by their best troop", [
        ("function", "function"), ("kingdom", "kingdom"), ("culture", "culture"), ("troops", "troops"),
        ("mean", "mean win share"), ("by_mean", "place by mean"), ("best", "best win share"), ("by_best", "place by best")], rows)


def _pairs(doc) -> str:
    rows = []
    for kind, label in (("a", "lopsided for A"), ("b", "lopsided for B"), ("even", "near even")):
        for p in doc["pairs_to_check"].get(kind, []):
            rows.append({"kind": label, **p})
    lines = "<br>".join(html.escape(x) for x in doc["pair_lines"])
    return (table("pairs", "Pairs to check in a real battle", [
        ("kind", "kind"), ("function", "function"), ("a", "A"), ("a_kingdom", "A kingdom"), ("b", "B"),
        ("b_kingdom", "B kingdom"), ("predicted", "predicted winner"), ("margin", "margin")], rows)
            + f"<p class=\"mute\"><code>{lines}</code></p>")
