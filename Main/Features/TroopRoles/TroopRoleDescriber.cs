using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The role and the traits of a troop in words, for the encyclopedia troop page (#1649). The page is a campaign screen with
/// no mission, so the profile comes from the resolver directly, not from the mission cache and not through the gate; the MCM
/// switch still applies (off: no role and no lines). A hero is shown as the captain he is outside a battle, by his function
/// alone, because he has no weight. Every string is a keyed <see cref="TextObject"/> with the numbers as variables, rounded to
/// whole percents. It runs once when a page opens or refreshes (a resolve and a few small objects), never per frame, so it
/// needs no cache. The rally radius shown is the one the aura reaches, <see cref="TroopRoleService.RallyRadius"/>. The aura rows of #1652 slice 7 are shown as the data gives them.
/// </summary>
public class TroopRoleDescriber
{
    private const float MaxShown = 100000f;

    private static readonly ulong PolearmMask = Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.TwoHandedPolearm) | Bit(WeaponClass.LowGripPolearm);

    private readonly TroopRoleResolver _resolver;
    private readonly TroopRoleService _service;
    private readonly TroopRoleSettingsProvider _settings;

    public TroopRoleDescriber(TroopRoleResolver resolver, TroopRoleService service, TroopRoleSettingsProvider settings)
    {
        _resolver = resolver;
        _service = service;
        _settings = settings;
    }

    public TextObject RoleLabel() => new TextObject("{=taom_troop_role_label}Role");

    /// <summary>"Heavy Shock Infantry" for a troop, "Captain" for a hero; null for a troop with no role and with the switch off.</summary>
    public TextObject? RoleName(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null || !profile.HasRole)
            return null;
        var function = FunctionText(profile.Function);
        if (profile.Function == TroopRoleFunction.Commander || profile.Function == TroopRoleFunction.Captain)
            return function;
        return new TextObject("{=taom_troop_role_name}{WEIGHT} {FUNCTION}")
            .SetTextVariable("WEIGHT", WeightText(profile.Weight))
            .SetTextVariable("FUNCTION", function);
    }

    /// <summary>One line for each trait the troop's profile has, in a fixed order; empty for none and with the switch off.</summary>
    public IReadOnlyList<TextObject> TraitLines(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null)
            return Array.Empty<TextObject>();
        var traits = profile.Traits;
        var lines = new List<TextObject>();
        AddCharge(lines, traits.Charge);
        AddBonus(lines, traits.BonusVs);
        AddMight(lines, traits.Might);
        AddPoison(lines, traits.Poison);
        AddSetSpear(lines, traits.SetSpear);
        AddReach(lines, traits.Reach);
        foreach (var rule in traits.WeakTo)
            lines.Add(WeaknessLine(rule));
        AddResist(lines, traits.Resist);
        AddShockResist(lines, traits.ShockResist);
        AddResistLine(lines, traits.PoisonPercent,
            "{=taom_troop_trait_resist_poison}Resists poison: {PERCENT}% less damage", "{=taom_troop_trait_resist_poison_weak}Weak to poison: takes {PERCENT}% more damage");
        if (traits.MissileWardChance > 0f)
            lines.Add(new TextObject("{=taom_troop_trait_ward}Missile ward: {PERCENT}% chance to turn a missile with shield in hand")
                .SetTextVariable("PERCENT", Whole(traits.MissileWardChance * 100f)));
        if (traits.ArmorPiercingShare > 0f)
            lines.Add(new TextObject("{=taom_troop_trait_pierce}Armour piercing: ignores {PERCENT}% of the armour of the man hit")
                .SetTextVariable("PERCENT", Whole(traits.ArmorPiercingShare * 100f)));
        AddRally(lines, traits.Rally);
        AddAuras(lines, traits.Auras);
        AddStamina(lines, traits.Stamina);
        AddResistLine(lines, traits.Marksman?.ReloadPercent ?? 0f,
            "{=taom_troop_trait_marksman_reload}Quick hands: reloads {PERCENT}% faster", "{=taom_troop_trait_marksman_reload_slow}Slow hands: reloads {PERCENT}% slower");
        AddResistLine(lines, traits.Marksman?.AccuracyPercent ?? 0f,
            "{=taom_troop_trait_marksman_accuracy}Steady aim: {PERCENT}% less missile spread", "{=taom_troop_trait_marksman_accuracy_poor}Unsteady aim: {PERCENT}% more missile spread");
        if (traits.HoldsNerve)
            lines.Add(new TextObject("{=taom_troop_trait_nerve}Never routs"));
        return lines;
    }

    public TextObject WeightText(TroopRoleWeight weight)
    {
        switch (weight)
        {
            case TroopRoleWeight.Light:
                return new TextObject("{=taom_troop_weight_light}Light");
            case TroopRoleWeight.Heavy:
                return new TextObject("{=taom_troop_weight_heavy}Heavy");
            case TroopRoleWeight.ExtraHeavy:
                return new TextObject("{=taom_troop_weight_extraheavy}Extra Heavy");
            case TroopRoleWeight.Colossal:
                return new TextObject("{=taom_troop_weight_colossal}Colossal");
            default:
                return new TextObject("{=taom_troop_weight_medium}Medium");
        }
    }

    public TextObject FunctionText(TroopRoleFunction function)
    {
        switch (function)
        {
            case TroopRoleFunction.Shock:
                return new TextObject("{=taom_troop_function_shock}Shock Infantry");
            case TroopRoleFunction.Spear:
                return new TextObject("{=taom_troop_function_spear}Spear Infantry");
            case TroopRoleFunction.Skirmisher:
                return new TextObject("{=taom_troop_function_skirmisher}Skirmisher");
            case TroopRoleFunction.Berserker:
                return new TextObject("{=taom_troop_function_berserker}Berserker");
            case TroopRoleFunction.Guard:
                return new TextObject("{=taom_troop_function_guard}Guard");
            case TroopRoleFunction.Bowman:
                return new TextObject("{=taom_troop_function_bowman}Bowman");
            case TroopRoleFunction.Crossbowman:
                return new TextObject("{=taom_troop_function_crossbowman}Crossbowman");
            case TroopRoleFunction.MeleeCavalry:
                return new TextObject("{=taom_troop_function_melee_cavalry}Melee Cavalry");
            case TroopRoleFunction.ShockCavalry:
                return new TextObject("{=taom_troop_function_shock_cavalry}Shock Cavalry");
            case TroopRoleFunction.HorseArcher:
                return new TextObject("{=taom_troop_function_horse_archer}Horse Archer");
            case TroopRoleFunction.Support:
                return new TextObject("{=taom_troop_function_support}Support");
            case TroopRoleFunction.Commander:
                return new TextObject("{=taom_troop_function_commander}Commander");
            case TroopRoleFunction.Captain:
                return new TextObject("{=taom_troop_function_captain}Captain");
            case TroopRoleFunction.Beast:
                return new TextObject("{=taom_troop_function_beast}Beast");
            default:
                return new TextObject("{=taom_troop_function_line}Line Infantry");
        }
    }

    /// <summary>The page is outside a battle, so it resolves with neutral conditions: it shows the role a troop has unconditionally, never a conditional row.</summary>
    private TroopRoleProfile? ProfileOf(TroopRoleSubject troop)
    {
        if (!_settings.Enabled)
            return null;
        return troop.IsHero
            ? _resolver.ResolveHero(troop.TroopId, troop.CultureId, troop.Race, isCommander: false, MissionConditions.Neutral)
            : _resolver.Resolve(troop.TroopId, troop.CultureId, troop.Race, MissionConditions.Neutral);
    }

    private static void AddCharge(List<TextObject> lines, ChargeImpactTrait? charge)
    {
        if (charge == null)
            return;
        var damage = Whole(charge.DamagePercent);
        var chance = Whole(charge.KnockdownChance * 100f);
        if (damage > 0 && chance > 0)
            lines.Add(new TextObject("{=taom_troop_trait_charge_knockdown}Charge: up to +{PERCENT}% melee damage and a {CHANCE}% chance to knock a man down at full speed")
                .SetTextVariable("PERCENT", damage).SetTextVariable("CHANCE", chance));
        else if (damage > 0)
            lines.Add(new TextObject("{=taom_troop_trait_charge}Charge: up to +{PERCENT}% melee damage at full speed").SetTextVariable("PERCENT", damage));
        else if (chance > 0)
            lines.Add(new TextObject("{=taom_troop_trait_charge_only_knockdown}Charge: a {CHANCE}% chance to knock a man down at full speed").SetTextVariable("CHANCE", chance));
    }

    private static void AddBonus(List<TextObject> lines, BonusVsTrait? bonus)
    {
        if (bonus == null)
            return;
        var mounted = Whole(bonus.MountedPercent);
        if (mounted > 0)
            lines.Add(new TextObject("{=taom_troop_trait_bonus_mounted}Against riders and mounts: +{PERCENT}% damage").SetTextVariable("PERCENT", mounted));
        var beast = Whole(bonus.BeastPercent);
        if (beast > 0)
            lines.Add(new TextObject("{=taom_troop_trait_bonus_beast}Against beasts: +{PERCENT}% damage").SetTextVariable("PERCENT", beast));
        var race = bonus.RacePercents.Count == 0 ? 0 : Whole(bonus.RacePercents.Values.Max());
        if (race > 0)
            lines.Add(new TextObject("{=taom_troop_trait_bonus_race}Against certain peoples: up to +{PERCENT}% damage").SetTextVariable("PERCENT", race));
    }

    private static void AddMight(List<TextObject> lines, MightTrait? might)
    {
        if (might == null)
            return;
        var melee = Whole(might.MeleePercent);
        if (melee > 0)
            lines.Add(new TextObject("{=taom_troop_trait_might_melee}Might: +{PERCENT}% melee damage").SetTextVariable("PERCENT", melee));
        else if (melee < 0)
            lines.Add(new TextObject("{=taom_troop_trait_might_melee_less}Might: {PERCENT}% less melee damage").SetTextVariable("PERCENT", -melee));
        var missile = Whole(might.MissilePercent);
        if (missile > 0)
            lines.Add(new TextObject("{=taom_troop_trait_might_missile}Might: +{PERCENT}% missile damage").SetTextVariable("PERCENT", missile));
        else if (missile < 0)
            lines.Add(new TextObject("{=taom_troop_trait_might_missile_less}Might: {PERCENT}% less missile damage").SetTextVariable("PERCENT", -missile));
    }

    /// <summary>The attacker's poisoned missiles (#1652 slice 9): the rate with at most one decimal, written with a point whatever the culture, and the whole seconds.</summary>
    private static void AddPoison(List<TextObject> lines, PoisonTrait? poison)
    {
        if (poison == null)
            return;
        var seconds = Whole(poison.Seconds);
        if (seconds > 0 && poison.DamagePerSecond > 0f)
            lines.Add(new TextObject("{=taom_troop_trait_poison}Poisoned missiles: {DPS} damage a second for {SECONDS} s")
                .SetTextVariable("DPS", Math.Min(MaxShown, poison.DamagePerSecond).ToString("0.#", CultureInfo.InvariantCulture)).SetTextVariable("SECONDS", seconds));
    }

    /// <summary>A still spearman's set spear (#1652 slice 10): one line, naming the damage and the chance to rear the mount when both round to a whole percent above zero, and the one that does when only one does.</summary>
    private static void AddSetSpear(List<TextObject> lines, SetSpearTrait? set)
    {
        if (set == null)
            return;
        var percent = Whole(set.MountedPercent);
        var chance = Whole(set.RearChance * 100f);
        if (percent > 0 && chance > 0)
            lines.Add(new TextObject("{=taom_troop_trait_set_spear}Set spear: +{PERCENT}% damage to a charging rider or mount while standing still, and a {CHANCE}% chance to make the mount rear")
                .SetTextVariable("PERCENT", percent).SetTextVariable("CHANCE", chance));
        else if (percent > 0)
            lines.Add(new TextObject("{=taom_troop_trait_set_spear_damage}Set spear: +{PERCENT}% damage to a charging rider or mount while standing still").SetTextVariable("PERCENT", percent));
        else if (chance > 0)
            lines.Add(new TextObject("{=taom_troop_trait_set_spear_rear}Set spear: a {CHANCE}% chance to make a charging mount rear while standing still").SetTextVariable("CHANCE", chance));
    }

    /// <summary>A polearm's reach (#1652 slice 10): one line for the push, when the penetration rounds to a whole percent of the victim's health, and one for the thrust that misses with the tip, when its percent rounds above zero.</summary>
    private static void AddReach(List<TextObject> lines, ReachTrait? reach)
    {
        if (reach == null)
            return;
        if (Whole(reach.KnockbackPenetration * 100f) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_reach}Reach: polearm thrusts push an enemy back"));
        var nonTip = Whole(reach.NonTipPercent);
        if (nonTip > 0)
            lines.Add(new TextObject("{=taom_troop_trait_reach_nontip}Reach: a polearm thrust that misses with the tip does {PERCENT}% more damage").SetTextVariable("PERCENT", nonTip));
    }

    private static void AddResist(List<TextObject> lines, ResistTrait? resist)
    {
        if (resist == null)
            return;
        AddResistLine(lines, resist.CutPercent,
            "{=taom_troop_trait_resist_cut}Resists cutting blows: {PERCENT}% less damage", "{=taom_troop_trait_resist_cut_weak}Weak to cutting blows: takes {PERCENT}% more damage");
        AddResistLine(lines, resist.PiercePercent,
            "{=taom_troop_trait_resist_pierce}Resists piercing blows: {PERCENT}% less damage", "{=taom_troop_trait_resist_pierce_weak}Weak to piercing blows: takes {PERCENT}% more damage");
        AddResistLine(lines, resist.BluntPercent,
            "{=taom_troop_trait_resist_blunt}Resists blunt blows: {PERCENT}% less damage", "{=taom_troop_trait_resist_blunt_weak}Weak to blunt blows: takes {PERCENT}% more damage");
        AddResistLine(lines, resist.MissilePercent,
            "{=taom_troop_trait_resist_missile}Resists missiles: {PERCENT}% less damage", "{=taom_troop_trait_resist_missile_weak}Weak to missiles: takes {PERCENT}% more damage");
    }

    /// <summary>
    /// One line for each of the five resistances of #1652 slice 4 that the unconditional profile has: the first four raise or lower a resistance by a percent, and fear
    /// changes how much of the dread aura's drain he takes, which the service holds to 0 to 2, so a fear resistance beyond 100 is shown as the 100 it comes to.
    /// </summary>
    private static void AddShockResist(List<TextObject> lines, ShockResistTrait? shock)
    {
        if (shock == null)
            return;
        AddResistLine(lines, shock.KnockdownPercent,
            "{=taom_troop_trait_resist_knockdown}Resists being knocked down: +{PERCENT}%", "{=taom_troop_trait_resist_knockdown_weak}Easily knocked down: {PERCENT}% less resistance");
        AddResistLine(lines, shock.KnockbackPercent,
            "{=taom_troop_trait_resist_knockback}Resists being knocked back: +{PERCENT}%", "{=taom_troop_trait_resist_knockback_weak}Easily knocked back: {PERCENT}% less resistance");
        AddResistLine(lines, shock.DismountPercent,
            "{=taom_troop_trait_resist_dismount}Resists being unhorsed: +{PERCENT}%", "{=taom_troop_trait_resist_dismount_weak}Easily unhorsed: {PERCENT}% less resistance");
        AddResistLine(lines, shock.StaggerPercent,
            "{=taom_troop_trait_resist_stagger}Resists staggering: +{PERCENT}%", "{=taom_troop_trait_resist_stagger_weak}Easily staggered: {PERCENT}% less resistance");
        AddResistLine(lines, Math.Min(100f, shock.FearPercent),
            "{=taom_troop_trait_resist_fear}Resists fear: dread drains {PERCENT}% less of his morale", "{=taom_troop_trait_resist_fear_weak}Weak to fear: dread drains {PERCENT}% more of his morale");
    }

    private static void AddResistLine(List<TextObject> lines, float percent, string resists, string weak)
    {
        var whole = Whole(percent);
        if (whole != 0)
            lines.Add(new TextObject(whole > 0 ? resists : weak).SetTextVariable("PERCENT", Math.Abs(whole)));
    }

    /// <summary>The weapon is named only as polearms or as some weapons: the data's weapon classes are finer than a line can say.</summary>
    private static TextObject WeaknessLine(WeakToRule rule)
    {
        var polearm = (rule.WeaponClassMask & ~PolearmMask) == 0;
        var percent = Whole(rule.Percent);
        if (polearm)
            return (rule.ThrustOnly
                ? new TextObject("{=taom_troop_trait_weak_polearm_thrust}Weak to polearm thrusts: +{PERCENT}% damage taken")
                : new TextObject("{=taom_troop_trait_weak_polearm}Weak to polearms: +{PERCENT}% damage taken")).SetTextVariable("PERCENT", percent);
        return (rule.ThrustOnly
            ? new TextObject("{=taom_troop_trait_weak_thrust}Weak to some weapon thrusts: +{PERCENT}% damage taken")
            : new TextObject("{=taom_troop_trait_weak}Weak to some weapons: +{PERCENT}% damage taken")).SetTextVariable("PERCENT", percent);
    }

    private void AddRally(List<TextObject> lines, RallyAuraTrait? rally)
    {
        if (rally == null)
            return;
        var radius = _service.RallyRadius(rally);
        if (radius > 0f && rally.MoralePerSecond > 0f)
            lines.Add(new TextObject("{=taom_troop_trait_rally}Rally: allies within {RADIUS} m regain morale, up to a morale of {CEILING}")
                .SetTextVariable("RADIUS", Whole(radius)).SetTextVariable("CEILING", Whole(rally.Ceiling)));
    }

    /// <summary>
    /// One line for each aura row of the data (#1652 slice 7) in the order the rows were given, and "It grows while he lives" after a row that grows. The rally trait has its own
    /// line above, and a culture's banner aura is the standard's, not a troop's. A percent that rounds to nothing is no line; a morale aura names no number of its own.
    /// </summary>
    private static void AddAuras(List<TextObject> lines, AuraTrait[] auras)
    {
        foreach (var aura in auras)
        {
            var radius = Whole(aura.Radius);
            var percent = Whole(aura.Value);
            TextObject? line = null;
            switch (aura.Kind)
            {
                case AuraKind.Morale:
                    line = new TextObject("{=taom_troop_trait_aura_morale}Aura: allies within {RADIUS} m regain morale");
                    break;
                case AuraKind.Melee when percent > 0:
                    line = new TextObject("{=taom_troop_trait_aura_melee}Aura: allies within {RADIUS} m deal {PERCENT}% more melee damage");
                    break;
                case AuraKind.Charge when percent > 0:
                    line = new TextObject("{=taom_troop_trait_aura_charge}Aura: allies within {RADIUS} m charge {PERCENT}% harder");
                    break;
                case AuraKind.StaminaRegen when percent > 0:
                    line = new TextObject("{=taom_troop_trait_aura_stamina}Aura: allies within {RADIUS} m recover stamina {PERCENT}% faster");
                    break;
            }

            if (line == null)
                continue;
            lines.Add(line.SetTextVariable("RADIUS", radius).SetTextVariable("PERCENT", percent));
            if (aura.Grows)
                lines.Add(new TextObject("{=taom_troop_trait_aura_grows}It grows while he lives"));
        }
    }

    /// <summary>A stamina row that rounds to a hundred percent of both changes nothing, so it gets no line.</summary>
    private static void AddStamina(List<TextObject> lines, StaminaTrait? stamina)
    {
        if (stamina == null)
            return;
        var pool = Whole(stamina.Pool * 100f);
        var regen = Whole(stamina.Regen * 100f);
        if (pool != 100 || regen != 100)
            lines.Add(new TextObject("{=taom_troop_trait_stamina}Stamina: {POOL}% of the usual pool and {REGEN}% of the usual recovery rate")
                .SetTextVariable("POOL", pool).SetTextVariable("REGEN", regen));
    }

    /// <summary>A whole number for display. A value that is not a number, or is beyond a sane size, is zero or the limit: the cast never sees a NaN.</summary>
    private static int Whole(float value)
    {
        if (float.IsNaN(value))
            return 0;
        return (int)Math.Round(Math.Max(-MaxShown, Math.Min(MaxShown, value)));
    }

    private static ulong Bit(WeaponClass weaponClass) => 1UL << (int)weaponClass;
}
