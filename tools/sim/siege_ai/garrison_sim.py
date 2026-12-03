#!/usr/bin/env python3
"""Garrison simulator: how many men an AI fort's garrison holds, before and after garrison strength (read-only, #1688).

Run:
  python tools/sim/siege_ai/garrison_sim.py                          one row per realm: town, castle and crown garrison, before and after
  python tools/sim/siege_ai/garrison_sim.py --kingdom empire_w       one row per fort of a realm
  python tools/sim/siege_ai/garrison_sim.py --check                  exit 1 when a rule below fails
  python tools/sim/siege_ai/garrison_sim.py --strength-per-fort 600  a richer campaign (default 400, see "not known" below)
  python tools/sim/siege_ai/garrison_sim.py --set wageRelief=0.2     what if: any number of garrison_strength.json, in the game's own ranges
  python tools/sim/siege_ai/garrison_sim.py --garrison-div 20 --castle-base-food 10   what if: the two food numbers
  Exit 2: the live map is not on this machine, its data has a gap (a fort with no realm, a realm with no crown), or a usage error.

Read at run time, never typed in: garrison_strength.json, settlement_food_config.json, the Ladder object of army_targeting.json
(StrategicTerm), fort_tiers.json, the free garrisons of battle_balance_config.json, the wage, size and garrison feats of the owner's
culture (culture files, numbers from TaomCulturalFeats.cs), and the live map (forts, prosperity, hearth, clans, wars, path distances).
The wars are the ones settlement_values.py counts: those of campaign day 44 on.

The model has two levels, and a garrison ends between them. The rows and the rules use the lower one.

Recruitment stops at the smallest of three numbers (GarrisonRecruitmentCampaignBehavior.cs:193-230):
  the size limit      200, or 400 in a town (DefaultPartySizeLimitModel.cs:172-183), times 1 + the rank bonus + the culture's traits
  the wage budget     ideal x 1.5 x economy x prosperity x food x weight, in average wages (ClanVariablesCampaignBehavior.cs:458-475),
                      ideal from FactionHelper.FindIdealGarrisonStrengthPerWalledCenter (:264-290), divided by the wage factor: 1 + the
                      culture's wage feats - the wage relief, not under MIN_WAGE
  what the fort feeds the food balance without a garrison, times men per food (auto recruitment stops at a food change of 0)

The lords' level is the most an AI lord of the owner clan leaves when he needs men (GarrisonTroopsCampaignBehavior.cs:363-392, :492-517):
the smallest of the size limit, the same budget counted in men, and the men fed, inside LORD_CLAMP. The engine counts that budget without
a wage; GarrisonLines.KeepFactor multiplies it by MenPerWage, so the men that the wage relief pays for stay in the fort.

"before" is the same model with no bonus, no relief, no garrison trait, flat weights and the food numbers of BEFORE_FOOD. The local levy
stays inside the same three numbers, so it does not move the end: it shortens the way there, which the last line prints.

Not known from files: a realm's total strength (--strength-per-fort), its clans' gold (economy 1), skills, perks and buildings that raise
the size limit, the mounted wage feat of Rohan (it needs the roster). The owner clan's culture stands for the realm's in the party feats.
So read the rows as a comparison, not as a forecast; the war ledger's t=garrison and t=siege lines give the real numbers of a campaign.

Rules of --check, per realm:
  1. a realm's garrisons hold at least as many men as before
  2. a realm's median castle holds at least CASTLE_GAIN times the men of before
  3. a crown fort holds at least as many men as each standard fort of its kind
  4. no fort loses more than MAX_LOSS of its men (the weights move men from the inland to the front)
"""
import argparse
import json
import math
import os
import re
import sys
from collections import Counter
from dataclasses import dataclass

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ladder_sim as ls  # noqa: E402
import settlement_values as sv  # noqa: E402

CONFIG_PATH = os.path.join(sv.MODULE_DATA, "configs", "garrison_strength.json")
FOOD_PATH = os.path.join(sv.MODULE_DATA, "settlement_food", "settlement_food_config.json")
BEFORE_FOOD = {"garrisonFoodDivisor": 20, "castleBaseFood": 10}  # shipped up to v2.0.43
FEATS_SOURCE = os.path.join(sv.REPO, "Main", "Features", "CulturalFeats", "TaomCulturalFeats.cs")
ENGINE_FEATS = {"aserai_increased_wages": 0.05}  # DefaultCulturalFeats.cs:118
OLD_WAGE_FEATS = ("taom_erebor_garrison_wage", "taom_lothlorien_garrison_wage", "taom_isengard_garrison_wage", "taom_gondor_garrison_wage",
                  "taom_mordor_wage", "taom_gundabad_wage", "taom_umbar_wage", "aserai_increased_wages")
PARTY_SIZE_FEAT = re.compile(r"taom_\w+_party_size")
TRAITS = {"taom_garrison_strong_walls": "limit", "taom_garrison_thin_ranks": "limit", "taom_garrison_costly": "wage",
          "taom_garrison_hungry": "food", "taom_garrison_frugal": "food", "taom_garrison_muster": "muster",
          "taom_garrison_last_stronghold": "hold"}
RANGES = {"limitBonusStandard": (0, 3), "limitBonusKey": (0, 3), "limitBonusCrown": (0, 3), "wageRelief": (0, 0.8),
          "dailyRecruitsCastle": (0, 20), "dailyRecruitsTown": (0, 20), "recruitUpToShareOfLimit": (0, 1),
          "weightExponent": (0, 2), "weightKey": (1, 5), "weightCrown": (1, 5), "enabled": (0, 1)}  # GarrisonStrengthConfigProvider
MIN_WAGE = 0.2                   # GarrisonStrengthService.MinWageMultiplier
AUTO_RECRUITS = 1.0              # DefaultSettlementGarrisonModel.cs:18-25, without buildings
LORD_CLAMP = {True: (75, 500), False: (125, 750)}  # by castle: GarrisonTroopsCampaignBehavior.cs:376-379
CASTLE_GAIN = 1.15
MAX_LOSS = 0.25


@dataclass(frozen=True)
class Knobs:
    """garrison_strength.json plus the food config. Its switch does not reach the culture traits, so they have their own."""
    strength: dict
    food: dict
    traits: bool = True

    @property
    def on(self):
        return bool(self.strength.get("enabled"))

    def limit_bonus(self, tier):
        return self.strength["limitBonus" + tier.capitalize()] if self.on else 0.0

    def tier_weight(self, tier):
        return {"crown": self.strength["weightCrown"], "key": self.strength["weightKey"]}.get(tier, 1.0)

    @property
    def relief(self):
        return self.strength["wageRelief"] if self.on else 0.0


@dataclass(frozen=True)
class Traits:
    """What one culture does to a garrison. limit, wage, food (factors) and muster (recruits a day) are the garrison traits, which
    "before" does not have; hold is the trait of a homeland fort in a siege, which only siege_clock.py reads; old_wage and size are the older feats, and free is a realm that pays and feeds no garrison."""
    limit: float = 0.0
    wage: float = 0.0
    food: float = 0.0
    muster: float = 0.0
    hold: float = 0.0
    old_wage: float = 0.0
    size: float = 0.0
    free: bool = False
    names: tuple = ()


NO_TRAITS = Traits()


def feat_numbers(source):
    """{feat id: number} from the Register and Initialize calls of TaomCulturalFeats.cs."""
    ids = dict(re.findall(r'(_\w+) = Register\("(\w+)"\);', source))
    numbers = re.findall(r'(_\w+)\.Initialize\(\s*"[^"]*",\s*"[^"]*",\s*(-?[\d.]+)f,', source)
    return {ids[var]: float(number) for var, number in numbers if var in ids}


def traits_of(feats, numbers, free=False):
    sums = {"limit": 0.0, "wage": 0.0, "food": 0.0, "muster": 0.0, "hold": 0.0}
    names = []
    for feat in feats:
        if feat in TRAITS:
            sums[TRAITS[feat]] += numbers[feat]
            names.append(feat.replace("taom_garrison_", ""))
        elif feat.startswith("taom_garrison_"):
            raise ValueError(f"garrison feat {feat!r} is not in TRAITS: this simulator does not know what it does")
    return Traits(old_wage=sum(numbers[f] for f in feats if f in OLD_WAGE_FEATS),
                  size=sum(numbers[f] for f in feats if PARTY_SIZE_FEAT.fullmatch(f)), free=free, names=tuple(names), **sums)


def load_json(path):
    with open(path, encoding="utf-8-sig") as fh:
        return json.load(fh)


def shipped(overrides=None, food_overrides=None):
    strength = dict(load_json(CONFIG_PATH))
    for name, value in (overrides or {}).items():
        if name not in strength:
            raise ValueError(f"garrison_strength.json has no {name!r}")
        low, high = RANGES[name]
        if not low <= value <= high:
            raise ValueError(f"{name}={value} is outside {low} to {high}: the game refuses it")
        strength[name] = value
    if not strength["limitBonusStandard"] <= strength["limitBonusKey"] <= strength["limitBonusCrown"] or strength["weightKey"] > strength["weightCrown"]:
        raise ValueError("a bonus or a weight falls with the rank: the game refuses it")
    food = dict(load_json(FOOD_PATH))
    food.update({k: v for k, v in (food_overrides or {}).items() if v is not None})
    return Knobs(strength, food)


def before(knobs):
    return Knobs(dict(knobs.strength, enabled=False), dict(knobs.food, **BEFORE_FOOD), traits=False)


def prosperity_effect(prosperity):
    """FactionHelper.cs:225-228."""
    return 2.2 * (0.1 + 0.9 * math.sqrt(min(prosperity, 5000.0) / 5000.0))


def food_effect(hearths):
    """FactionHelper.cs:230-241."""
    points = sum(5 * (1 if h < 200 else 2 if h < 600 else 3) for h in hearths)
    return 0.5 + 0.5 * min(50, points) / 50.0


def raw_weight(strategic_term, tier, knobs):
    return strategic_term ** knobs.strength["weightExponent"] * knobs.tier_weight(tier)


def weights(raw):
    """Each raw weight over the realm's mean, so the realm's budget moves between its forts and does not grow."""
    mean = sum(raw.values()) / len(raw)
    return {fort: value / mean for fort, value in raw.items()}


def ideal_garrison(strength, clans, effects, economy=1.0):
    """FactionHelper.cs:264-290 with one economy effect for the whole realm; effects: prosperity x food x weight per fort."""
    total = sum(effects)
    by_strength = (strength + 500.0 * clans) / 2.0 * 0.5 / (total * economy)
    by_fiefs = 60.0 * economy
    return 5.0 + (by_strength + by_fiefs) / 2.0


def size_limit(is_castle, tier, knobs, traits=NO_TRAITS, party_feats=True):
    """PartyBase.PartySizeLimit of the garrison; the lords' path asks the garrison model alone, without the party size feats."""
    return (200.0 if is_castle else 400.0) * (1.0 + knobs.limit_bonus(tier) + (traits.limit if knobs.traits else 0.0)
                                              + (traits.size if party_feats else 0.0))


def food_per_man(waterworks, knobs, traits=NO_TRAITS):
    """Waterworks scale the engine's garrison term; the trait is a line of its own on the unscaled term (CulturalFeatsService)."""
    if traits.free:
        return 0.0
    return (1.0 + sv.WATERWORKS[waterworks] + (traits.food if knobs.traits else 0.0)) / knobs.food["garrisonFoodDivisor"]


def men_fed(is_castle, prosperity, hearths, waterworks, knobs, traits=NO_TRAITS):
    """The garrison at which the fort's food change reaches 0 in peace."""
    balance = sv.fort_food_balance(not is_castle, prosperity, hearths, knobs.food, 0, waterworks)
    per_man = food_per_man(waterworks, knobs, traits)
    if per_man == 0.0:
        return math.inf if balance > 0.0 else 0.0
    return max(0.0, balance / per_man)


def wage_factor(knobs, traits=NO_TRAITS):
    """What a garrison man costs against the engine's wage; the relief never takes it under MIN_WAGE, a free garrison costs nothing."""
    if traits.free:
        return 0.0
    feats = 1.0 + traits.old_wage + (traits.wage if knobs.traits else 0.0)
    return feats - max(0.0, min(knobs.relief, feats - MIN_WAGE))


def men_per_wage(knobs):
    """GarrisonStrengthService.MenPerWage: how many men the relief keeps for the wage of one."""
    return 1.0 / (1.0 - knobs.relief)


def recruit_level(limit, budget_men, fed, knobs, traits=NO_TRAITS):
    """Where recruitment stops: the smallest of the three; a cheaper man means more men of the same budget."""
    factor = wage_factor(knobs, traits)
    return min(limit, budget_men / factor if factor else math.inf, fed)


def lord_level(is_castle, limit, budget_men, fed, knobs):
    """The most men that AI lords of the owner clan leave in the fort when they need men themselves."""
    low, high = LORD_CLAMP[is_castle]
    return max(low, min(high, limit, budget_men * men_per_wage(knobs), fed))


def refill_days(is_castle, tier, knobs, traits=NO_TRAITS):
    """Days from an empty fort to the levy's share of the size limit, when wage and food allow."""
    levy = knobs.strength["dailyRecruitsCastle" if is_castle else "dailyRecruitsTown"] if knobs.on else 0.0
    muster = traits.muster if knobs.traits else 0.0
    return size_limit(is_castle, tier, knobs, traits) * knobs.strength["recruitUpToShareOfLimit"] / (AUTO_RECRUITS + levy + muster)


def realm_levels(forts, knobs, strength_per_fort, clans):
    """{fort id: (recruitment stops at, lords leave)} for one realm.
    forts: {id: dict(castle, prosperity, hearths, waterworks, tier, strategic, traits)}."""
    flat = {f: 1.0 for f in forts}
    weight = weights({f: raw_weight(x["strategic"], x["tier"], knobs) for f, x in forts.items()}) if knobs.on else flat
    effect = {f: prosperity_effect(x["prosperity"]) * food_effect(x["hearths"]) * weight[f] for f, x in forts.items()}
    ideal = ideal_garrison(strength_per_fort * len(forts), clans, list(effect.values()))
    out = {}
    for f, x in forts.items():
        budget = ideal * 1.5 * effect[f]
        fed = men_fed(x["castle"], x["prosperity"], x["hearths"], x["waterworks"], knobs, x["traits"])
        out[f] = (recruit_level(size_limit(x["castle"], x["tier"], knobs, x["traits"]), budget, fed, knobs, x["traits"]),
                  lord_level(x["castle"], size_limit(x["castle"], x["tier"], knobs, x["traits"], party_feats=False), budget, fed, knobs))
    return out


def held(levels):
    """{fort id: men}: the lower of the two levels, the garrison that neither recruitment nor the lords take away."""
    return {f: min(pair) for f, pair in levels.items()}


def wage_bill(forts, men, knobs):
    """The realm's garrison pay a day, in average wages."""
    return sum(men[f] * wage_factor(knobs, forts[f]["traits"]) for f in forts)


def live_realms():
    """({kingdom: (clan count, {fort id: facts})}, [gap, ...]) from the live map."""
    ctx = sv.load_context()
    world = ls.World.live()
    culture_feats = sv.load_culture_feats()
    with open(FEATS_SOURCE, encoding="utf-8-sig") as fh:
        numbers = dict(ENGINE_FEATS, **feat_numbers(fh.read()))
    clans = Counter(k for k in sv.load_clans().values() if k)
    realms, gaps = {}, []
    for r in sv.analyse(ctx)["rows"]:
        culture, home = r["f"]["owner_culture"], world.forts[r["id"]]
        if not culture_feats.get(culture):
            gaps.append(f"{r['id']}: no feats for its owner's culture {culture!r}")
        realms.setdefault(r["kingdom"], {})[r["id"]] = {
            "name": r["name"], "castle": r["castle"], "prosperity": r["f"]["prosperity"],
            "hearths": [v["hearth"] for v in r["f"]["villages"]], "waterworks": r["f"]["waterworks"],
            "tier": home.tier if home.kingdom == r["kingdom"] else "standard",
            "traits": traits_of(culture_feats.get(culture, []), numbers, r["free_garrison"]),
            "strategic": ls.strategic_term(ls.CHOSEN, world.exposure(r["id"], r["kingdom"]))}
    out = {k: (clans[k], forts) for k, forts in sorted(realms.items())}
    return out, gaps + data_gaps(ctx["forts"], ctx["tiers"], out)


def data_gaps(all_forts, tiers, realms):
    """What would make a rule pass because its realm, its crown or its clans are missing."""
    gaps = [f"{f['id']}: its owner {f['owner']!r} has no realm" for f in all_forts.values() if not f["kingdom"]]
    gaps += [f"{k}: in fort_tiers.json, with no fort on the map" for k in tiers if k not in realms]
    for kingdom, (clans, forts) in realms.items():
        if not clans:
            gaps.append(f"{kingdom}: no clan")
        if all(x["tier"] != "crown" for x in forts.values()):
            gaps.append(f"{kingdom}: no crown fort")
    return gaps or ([] if realms else ["no fort on the map"])


def failures(kingdom, forts, old, new):
    bad = []
    if sum(new.values()) < sum(old.values()):
        bad.append(f"{kingdom}: the garrisons hold {sum(new.values()):.0f} men, {sum(old.values()):.0f} before")
    castles = [f for f in forts if forts[f]["castle"]]
    if castles:
        gain = sv.median([new[f] for f in castles]) / sv.median([old[f] for f in castles])
        if gain < CASTLE_GAIN:
            bad.append(f"{kingdom}: the median castle holds {gain:.2f} times the men of before, under {CASTLE_GAIN}")
    for crown in (f for f in forts if forts[f]["tier"] == "crown"):
        for f in forts:
            if forts[f]["tier"] == "standard" and forts[f]["castle"] == forts[crown]["castle"] and new[f] > new[crown] + 0.5:
                bad.append(f"{kingdom}: {forts[f]['name']} holds {new[f]:.0f} men, the crown fort {forts[crown]['name']} {new[crown]:.0f}")
    for f in forts:
        if new[f] < old[f] * (1.0 - MAX_LOSS):
            bad.append(f"{kingdom}: {forts[f]['name']} falls from {old[f]:.0f} to {new[f]:.0f} men")
    return bad


def pair(before_men, after_men, forts):
    return f"{sv.median([before_men[f] for f in forts]):.0f} > {sv.median([after_men[f] for f in forts]):.0f}" if forts else "-"


def realm_row(kingdom, forts, old, new):
    towns, castles = [f for f in forts if not forts[f]["castle"]], [f for f in forts if forts[f]["castle"]]
    crowns = [f for f in forts if forts[f]["tier"] == "crown"]
    crown_text = ", ".join(f"{forts[f]['name']} {old[f]:.0f} > {new[f]:.0f}" for f in crowns) or "-"
    names = sorted({name for f in forts for name in forts[f]["traits"].names})
    return (f"| {kingdom} | {len(forts)} | {pair(old, new, towns)} | {pair(old, new, castles)} | {crown_text} "
            f"| {sum(new.values()) / sum(old.values()):.2f} | {', '.join(names) or '-'} |")


def fort_rows(forts, old, new):
    order = sorted(forts, key=lambda f: -new[f])
    return [f"| {forts[f]['name']} | {'castle' if forts[f]['castle'] else 'town'} | {forts[f]['tier']} "
            f"| {forts[f]['strategic']:.2f} | {old[f]:.0f} | {new[f]:.0f} |" for f in order]


def finite(text):
    value = float(text)
    if not math.isfinite(value):
        raise ValueError(text)
    return value


def positive(text):
    value = finite(text)
    if value <= 0.0:
        raise argparse.ArgumentTypeError(f"{text!r} is not above 0")
    return value


def setting(text):
    name, _, value = text.partition("=")
    try:
        return name, finite(value)
    except ValueError:
        raise argparse.ArgumentTypeError(f"{text!r} is not name=number")


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--kingdom")
    ap.add_argument("--strength-per-fort", type=positive, default=400.0)
    ap.add_argument("--set", action="append", type=setting, default=[], metavar="NAME=NUMBER")
    ap.add_argument("--garrison-div", type=positive)
    ap.add_argument("--castle-base-food", type=finite)
    args = ap.parse_args(argv)
    missing = ls.missing_data()
    if missing:
        print("ERROR: not on this machine:\n  " + "\n  ".join(missing), file=sys.stderr)
        return 2
    try:
        knobs = shipped(dict(args.set), {"garrisonFoodDivisor": args.garrison_div, "castleBaseFood": args.castle_base_food})
    except ValueError as err:
        ap.error(str(err))
    realms, gaps = live_realms()
    if gaps:
        print("ERROR: the map data has a gap:\n  " + "\n  ".join(gaps), file=sys.stderr)
        return 2
    if args.kingdom and args.kingdom not in realms:
        ap.error(f"no realm {args.kingdom!r} with a fort")

    old_knobs, bad = before(knobs), []
    men, recruited, pay, count = [0.0, 0.0], [0.0, 0.0], [0.0, 0.0], 0
    if args.kingdom:
        print("| fort | kind | rank | danger | men before | men after |\n|---|---|---|---|---|---|")
    else:
        print("| realm | forts | town median | castle median | crown | all men, after over before | garrison traits |\n|---|---|---|---|---|---|---|")
    for kingdom, (clans, forts) in realms.items():
        if args.kingdom and kingdom != args.kingdom:
            continue
        levels = [realm_levels(forts, k, args.strength_per_fort, clans) for k in (old_knobs, knobs)]
        old, new = held(levels[0]), held(levels[1])
        print("\n".join(fort_rows(forts, old, new)) if args.kingdom else realm_row(kingdom, forts, old, new))
        for i, (k, now) in enumerate(((old_knobs, old), (knobs, new))):
            men[i] += sum(now.values())
            recruited[i] += sum(level for level, _ in levels[i].values())
            pay[i] += wage_bill(forts, now, k)
        count += len(forts)
        bad += failures(kingdom, forts, old, new)
    print(f"\nall garrisons: {men[0]:.0f} > {men[1]:.0f} men, times {men[1] / men[0]:.2f}; pay {pay[1] / pay[0]:.0%} of before"
          if pay[0] else f"\nall garrisons: {men[0]:.0f} > {men[1]:.0f} men, times {men[1] / men[0]:.2f}; no garrison is paid")
    print(f"recruitment alone, with no lord who takes men: {recruited[0]:.0f} > {recruited[1]:.0f} men")
    print("\ndays from empty to {:.0f} percent of the size limit, standard fort: ".format(knobs.strength["recruitUpToShareOfLimit"] * 100)
          + ", ".join(f"{name} {refill_days(castle, 'standard', old_knobs):.0f} > {refill_days(castle, 'standard', knobs):.0f}"
                      for name, castle in (("castle", True), ("town", False))))
    if args.check:
        print("\n".join(bad) if bad else f"garrison check: every rule holds ({count} forts, {1 if args.kingdom else len(realms)} realms)")
        return 1 if bad else 0
    return 0


if __name__ == "__main__":
    sys.exit(main())
