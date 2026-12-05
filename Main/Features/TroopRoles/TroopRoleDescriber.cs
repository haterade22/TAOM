using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TAOM.Features.CombatMechanics;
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

    private static readonly string[] EffectMarkTemplates =
    {
        "{=taom_troop_trait_bleed}Bleeding wounds: each melee hit costs the man {STEP} health a second for {SECONDS} s, and more hits raise it to {CAP} a second",
        "{=taom_troop_trait_puncture}Puncture: each wound by a point, a thrust, an arrow or a bolt, costs the man {STEP} health a second for {SECONDS} s, and more raise it to {CAP} a second",
        "{=taom_effect_bar_name_poison}Poisoned",
        "{=taom_troop_trait_sunder}Dents armour: each melee or missile hit takes {STEP}% of the man's armour for {SECONDS} s, and more hits raise it to {CAP}%. Every attacker gains by it",
        "{=taom_troop_trait_stun}Stun: a {PERCENT}% chance that a hard hit with a mace or a hammer knocks a man down",
        "{=taom_troop_trait_slow}Slows mounts: each hit that wounds a rider or his mount takes {STEP}% of the mount's speed for {SECONDS} s, up to {CAP}% in all. It shows when riders pass through or ride away",
        "{=taom_troop_trait_suppress}Suppressing fire: each missile that hits a man or his shield costs him up to {STEP} morale a second for {SECONDS} s, and more hits raise it to {CAP} a second. Seasoned men lose less. A shield wall shuts it out",
        "{=taom_troop_trait_demoralize}Demoralises: each melee hit costs the man up to {STEP} morale a second for {SECONDS} s, and more hits raise it to {CAP} a second. Seasoned men lose less",
        "{=taom_troop_trait_wheels}Knockdown: wheels at speed have a {CHANCE}% chance to floor a man beside the cart",
        "{=taom_troop_trait_unsteady}Unsteadies: {CHANCE}% of his charges and blows from the saddle shake a man on foot. He loses up to {MORALE} morale, and for {SECONDS} s he fears {FEAR}% more and his melee blows are {MELEE}% weaker",
    };
    private static readonly ulong MissileMask = Bit(WeaponClass.Bow) | Bit(WeaponClass.Crossbow) | Bit(WeaponClass.Sling) | Bit(WeaponClass.Stone) | Bit(WeaponClass.ThrowingAxe)
        | Bit(WeaponClass.ThrowingKnife) | Bit(WeaponClass.Javelin);

    private static readonly ulong ShieldMask = Bit(WeaponClass.SmallShield) | Bit(WeaponClass.LargeShield);

    private static readonly ulong PolearmMask = Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.TwoHandedPolearm) | Bit(WeaponClass.LowGripPolearm);

    private readonly TroopRoleResolver _resolver;
    private readonly TroopRoleService _service;
    private readonly TroopRoleSettingsProvider _settings;
    private readonly TAOM.Adapters.ITroopNameAdapter _names;
    private readonly IRaceCombatModifiersResolver? _raceModifiers;

    public TroopRoleDescriber(TroopRoleResolver resolver, TroopRoleService service, TroopRoleSettingsProvider settings,
        TAOM.Adapters.ITroopNameAdapter names, IRaceCombatModifiersResolver? raceModifiers = null)
    {
        _resolver = resolver;
        _service = service;
        _settings = settings;
        _names = names;
        _raceModifiers = raceModifiers;
    }

    /// <summary>For a test that names no troop: no character has a name, so a unique troop is shown by its role.</summary>
    internal TroopRoleDescriber(TroopRoleResolver resolver, TroopRoleService service, TroopRoleSettingsProvider settings)
        : this(resolver, service, settings, NoTroopNames.Instance, null)
    {
    }

    private sealed class NoTroopNames : TAOM.Adapters.ITroopNameAdapter
    {
        internal static readonly NoTroopNames Instance = new NoTroopNames();

        public string? NameOf(string troopId) => null;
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
        if (Whole(traits.RamChargePercent) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_ram}Ram charge: +{PERCENT}% damage to whatever it runs down").SetTextVariable("PERCENT", Whole(traits.RamChargePercent)));
        if (Whole(traits.ShieldBreakPercent) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_shield_break}Shield breaker: +{PERCENT}% damage to a shield that blocks its melee blow")
                .SetTextVariable("PERCENT", Whole(traits.ShieldBreakPercent)));
        AddBonus(lines, traits.BonusVs);
        AddMight(lines, traits.Might);
        if (_settings.RoleEffectsEnabled)
        {
            AddEffects(lines, traits, troop.WeaponClasses);
            if (traits.ChargeDefence != null)
                lines.Add(new TextObject("{=taom_troop_trait_charge_defence}Stands against horses: behind his shield in a Shield Wall or a Square, the weight of a horse alone does not floor him from the front"));
            AddHearten(lines, traits.Hearten);
        }
        AddSetSpear(lines, traits.SetSpear);
        AddReach(lines, traits.Reach);
        foreach (var rule in traits.WeakTo)
            lines.Add(WeaknessLine(rule));
        if (Whole(traits.MountWeaknessPercent) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_mount_weak}Its animals are weak to missiles: they take {PERCENT}% more damage")
                .SetTextVariable("PERCENT", Whole(traits.MountWeaknessPercent)));
        AddThickSkin(lines, troop.Race);
        AddResist(lines, traits.Resist);
        AddShockResist(lines, traits.ShockResist, showFear: !(_settings.RoleEffectsEnabled && traits.Fearless));
        AddResistLine(lines, traits.PoisonPercent,
            "{=taom_troop_trait_resist_poison}Resists poison: {PERCENT}% less damage", "{=taom_troop_trait_resist_poison_weak}Weak to poison: takes {PERCENT}% more damage");
        if (traits.MissileWardChance > 0f && (troop.WeaponClasses & ShieldMask) != 0UL)
            lines.Add(new TextObject("{=taom_troop_trait_ward}Missile ward: {PERCENT}% chance to turn a missile with shield in hand")
                .SetTextVariable("PERCENT", Whole(traits.MissileWardChance * 100f)));
        var wall = profile.HasRole ? Whole(_resolver.ShieldWallMissilePercent(profile.Function)) : 0;
        if (wall > 0)
            lines.Add(new TextObject("{=taom_troop_trait_shield_wall}Shield wall: {PERCENT}% less damage from missiles while his formation is in the shield wall")
                .SetTextVariable("PERCENT", wall));
        var woodland = _resolver.WoodlandMissileResist(troop.IsHero ? null : troop.TroopId, troop.CultureId, profile.HasRole ? profile.Function : (TroopRoleFunction?)null);
        if (Whole(woodland.Forest) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_woodland_forest}Woodland cover: {PERCENT}% less damage from missiles in a forest").SetTextVariable("PERCENT", Whole(woodland.Forest)));
        if (Whole(woodland.ForestOrNight) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_woodland_forest_night}Woodland cover: {PERCENT}% less damage from missiles in a forest or at night")
                .SetTextVariable("PERCENT", Whole(woodland.ForestOrNight)));
        if (traits.ArmorPiercingShare > 0f)
            lines.Add(new TextObject("{=taom_troop_trait_pierce}Armour piercing: ignores {PERCENT}% of the armour of the man hit")
                .SetTextVariable("PERCENT", Whole(traits.ArmorPiercingShare * 100f)));
        AddRally(lines, traits.Rally);
        AddAuras(lines, traits.Auras);
        if (Whole(traits.TerrorPercent) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_terror}Terror: a kill shakes the dead man's comrades {PERCENT}% more")
                .SetTextVariable("PERCENT", Whole(traits.TerrorPercent)));
        AddStamina(lines, traits.Stamina);
        AddResistLine(lines, traits.Marksman?.ReloadPercent ?? 0f,
            "{=taom_troop_trait_marksman_reload}Quick hands: reloads {PERCENT}% faster", "{=taom_troop_trait_marksman_reload_slow}Slow hands: reloads {PERCENT}% slower");
        AddResistLine(lines, traits.Marksman?.AccuracyPercent ?? 0f,
            "{=taom_troop_trait_marksman_accuracy}Steady aim: {PERCENT}% less missile spread", "{=taom_troop_trait_marksman_accuracy_poor}Unsteady aim: {PERCENT}% more missile spread");
        if (Whole(traits.Marksman?.RangePercent ?? 0f) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_marksman_range}Long shot: shoots from up to {PERCENT}% farther away")
                .SetTextVariable("PERCENT", Whole(traits.Marksman?.RangePercent ?? 0f)));
        if (traits.HoldsBlock)
            lines.Add(new TextObject("{=taom_troop_trait_hold_block}Steady block: no man's swing breaks his guard; a troll's does"));
        else if (_resolver.ShieldWallHoldsBlock(troop.IsHero ? null : troop.TroopId, troop.CultureId,
            profile.HasRole ? profile.Function : (TroopRoleFunction?)null, troop.Race,
            profile.HasRole ? profile.Weight : (TroopRoleWeight?)null))
            lines.Add(new TextObject("{=taom_troop_trait_hold_block_wall}Steady block: in a shield wall no man's swing breaks his guard; a troll's does"));
        if (traits.Frenzy != null && Whole(traits.Frenzy.BelowHealthPercent) > 0)
            lines.Add(new TextObject("{=taom_troop_trait_frenzy}Frenzy: below {PERCENT}% of his health his swing breaks a guard, but no steady block")
                .SetTextVariable("PERCENT", Whole(traits.Frenzy.BelowHealthPercent)));
        if (traits.HoldsNerve)
            lines.Add(new TextObject("{=taom_troop_trait_nerve}Never routs"));
        return lines;
    }

    /// <summary>
    /// The effect marks of a troop's hits (#1722), each with the line that explains it, in the order of <see cref="EffectMark"/>. It asks what the lines of <see cref="TraitLines"/> ask: the weapons that
    /// an effect needs, and the options. The role's own data alone: a career's share is not in it, or each man of a led company would wear the leader's mark. Empty for none and with the switch off.
    /// </summary>
    public IReadOnlyList<KeyValuePair<EffectMark, TextObject>> Marks(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null || !_settings.RoleEffectsEnabled)
            return Array.Empty<KeyValuePair<EffectMark, TextObject>>();
        var marks = new List<KeyValuePair<EffectMark, TextObject>>();
        AddEffects(marks, profile.Traits, troop.WeaponClasses);
        marks.Sort((a, b) => a.Key.CompareTo(b.Key));
        return marks;
    }

    /// <summary>The function of a troop's role (#1722), for its picture; null for a troop with no role and with the switch off.</summary>
    public TroopRoleFunction? FunctionOf(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        return profile == null || !profile.HasRole ? (TroopRoleFunction?)null : profile.Function;
    }

    /// <summary>
    /// What a career adds to a hero's own hits and to those of the soldiers of his party (#1690 slice 5), for the career screen: each group a heading and then the effect lines, the same
    /// lines the troop page gives a role (<see cref="AddEffects"/>), with every weapon counted. Empty with the troop roles or the role effects off, and for a group the career gives no share.
    /// </summary>
    public IReadOnlyList<string> CareerLines(TroopTraits? hero, TroopTraits? troops)
    {
        var lines = new List<string>();
        if (!_settings.Enabled || !_settings.RoleEffectsEnabled)
            return lines;
        AddCareerGroup(lines, hero, "{=taom_career_battle_hero}Your career adds to your own hits:");
        AddCareerGroup(lines, troops, "{=taom_career_battle_troops}Your career adds to the hits of your party's soldiers:");
        return lines;
    }

    private static void AddCareerGroup(List<string> lines, TroopTraits? traits, string heading)
    {
        if (traits == null)
            return;
        var effects = new List<TextObject>();
        AddEffects(effects, traits, ulong.MaxValue);
        if (effects.Count == 0)
            return;
        lines.Add(new TextObject(heading).ToString());
        foreach (var effect in effects)
            lines.Add(effect.ToString());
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

    private static readonly Dictionary<TroopRoleFunction, (string Name, string Code)> FunctionTexts = new Dictionary<TroopRoleFunction, (string Name, string Code)>
    {
        { TroopRoleFunction.Line, ("{=taom_troop_function_line}Melee Infantry", "{=taom_troop_role_code_line}MI") },
        { TroopRoleFunction.Shock, ("{=taom_troop_function_shock}Shock Infantry", "{=taom_troop_role_code_shock}SI") },
        { TroopRoleFunction.Spear, ("{=taom_troop_function_spear}Spear Infantry", "{=taom_troop_role_code_spear}SP") },
        { TroopRoleFunction.Skirmisher, ("{=taom_troop_function_skirmisher}Skirmisher", "{=taom_troop_role_code_skirmisher}SK") },
        { TroopRoleFunction.Berserker, ("{=taom_troop_function_berserker}Berserker", "{=taom_troop_role_code_berserker}B") },
        { TroopRoleFunction.Bowman, ("{=taom_troop_function_bowman}Archer", "{=taom_troop_role_code_bowman}AR") },
        { TroopRoleFunction.Crossbowman, ("{=taom_troop_function_crossbowman}Crossbowman", "{=taom_troop_role_code_crossbowman}XB") },
        { TroopRoleFunction.MeleeCavalry, ("{=taom_troop_function_melee_cavalry}Melee Cavalry", "{=taom_troop_role_code_melee_cavalry}MC") },
        { TroopRoleFunction.ShockCavalry, ("{=taom_troop_function_shock_cavalry}Shock Cavalry", "{=taom_troop_role_code_shock_cavalry}SC") },
        { TroopRoleFunction.HorseArcher, ("{=taom_troop_function_horse_archer}Horse Archer", "{=taom_troop_role_code_horse_archer}HA") },
        { TroopRoleFunction.Support, ("{=taom_troop_function_support}Support", "{=taom_troop_role_code_support}SU") },
        { TroopRoleFunction.Commander, ("{=taom_troop_function_commander}Commander", "{=taom_troop_role_code_commander}CO") },
        { TroopRoleFunction.Captain, ("{=taom_troop_function_captain}Captain", "{=taom_troop_role_code_captain}CP") },
        { TroopRoleFunction.Beast, ("{=taom_troop_function_beast}Beast", "{=taom_troop_role_code_beast}BE") },
        { TroopRoleFunction.Machinery, ("{=taom_troop_function_machinery}Machinery", "{=taom_troop_role_code_machinery}MA") },
        { TroopRoleFunction.BeastRider, ("{=taom_troop_function_beast_rider}Beast Rider", "{=taom_troop_role_code_beast_rider}BR") },
        { TroopRoleFunction.Outrider, ("{=taom_troop_function_outrider}Outrider", "{=taom_troop_role_code_outrider}OR") },
        { TroopRoleFunction.MountedSkirmisher, ("{=taom_troop_function_mounted_skirmisher}Mounted Skirmisher", "{=taom_troop_role_code_mounted_skirmisher}MS") },
        { TroopRoleFunction.Pike, ("{=taom_troop_function_pike}Pike Infantry", "{=taom_troop_role_code_pike}PK") },
        { TroopRoleFunction.Shieldbearer, ("{=taom_troop_function_shieldbearer}Shieldbearer", "{=taom_troop_role_code_shieldbearer}SB") },
        { TroopRoleFunction.DualWielder, ("{=taom_troop_function_dual_wielder}Dual Wielder", "{=taom_troop_role_code_dual_wielder}DW") },
        { TroopRoleFunction.HybridArcher, ("{=taom_troop_function_hybrid_archer}Hybrid Archer", "{=taom_troop_role_code_hybrid_archer}HYA") },
        { TroopRoleFunction.Longbowman, ("{=taom_troop_function_longbowman}Marksman", "{=taom_troop_role_code_longbowman}MK") },
        { TroopRoleFunction.Charioteer, ("{=taom_troop_function_charioteer}Charioteer", "{=taom_troop_role_code_charioteer}CH") },
    };

    public TextObject FunctionText(TroopRoleFunction function) => new TextObject(FunctionTextsOf(function).Name);

    /// <summary>
    /// The short code of a function on a card of the encyclopedia troop tree (#1671 B6): "MI", "SI", "AR". Each is a keyed string, so a translator can change it.
    /// </summary>
    public TextObject RoleCodeText(TroopRoleFunction function) => new TextObject(FunctionTextsOf(function).Code);

    private static (string Name, string Code) FunctionTextsOf(TroopRoleFunction function) => FunctionTexts.TryGetValue(function, out var texts) ? texts : FunctionTexts[TroopRoleFunction.Line];

    /// <summary>The short name of an effect: the label before the colon of its trait line, so a screen that counts effects needs no second key.</summary>
    public string EffectMarkName(EffectMark mark)
    {
        var index = (int)mark;
        var line = new TextObject(EffectMarkTemplates[(uint)index < (uint)EffectMarkTemplates.Length ? index : 0]).ToString();
        var colon = line.IndexOfAny(new[] { ':', '：' });
        return (colon > 0 ? line.Substring(0, colon) : line).Trim();
    }

    /// <summary>The code of the assassin mark on a card (#1671 B6).</summary>
    public TextObject AssassinCodeText() => new TextObject("{=taom_troop_role_code_assassin}A");

    /// <summary>The card's role code (#1671 B6): the function's code, "CP" for a hero; null for a troop with no role and with the switch off.</summary>
    public TextObject? RoleCode(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        return profile == null || !profile.HasRole ? null : RoleCodeText(profile.Function);
    }

    /// <summary>The colour of the card's role code: the tier the kingdom gives the function, pure white for none. The weight's tier shows in the hover.</summary>
    public string RoleCodeColor(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        return TierColor(profile != null && profile.HasRole ? profile.FunctionTier : TroopRoleTier.None);
    }

    /// <summary>The card's second code "A" for a troop with the assassin mark (#1671 B6); null for any other troop and with the switch off.</summary>
    public TextObject? AssassinCode(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        return profile != null && profile.IsAssassin ? AssassinCodeText() : null;
    }

    /// <summary>The colour of the "A": the tier the troop's kingdom gives the assassin mark, pure white for none, for an unmarked troop and with the switch off.</summary>
    public string AssassinCodeColor(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        return TierColor(profile != null && profile.IsAssassin ? profile.AssassinTier : TroopRoleTier.None);
    }

    /// <summary>The assassin line of a card's hover (#1671): "Assassin", or "Rare: Assassin" when the kingdom gives the mark a tier; null for any other troop and with the switch off.</summary>
    public TextObject? AssassinLine(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null || !profile.IsAssassin)
            return null;
        var tier = profile.AssassinTier;
        return tier == TroopRoleTier.None ? AssassinText() : TierRow(tier, AssassinText());
    }

    /// <summary>A tier's name (#1670): "Uncommon", "Rare", "Legendary", "Unique". The empty text for <see cref="TroopRoleTier.None"/>, which is never shown.</summary>
    public TextObject TierText(TroopRoleTier tier)
    {
        switch (tier)
        {
            case TroopRoleTier.Uncommon:
                return new TextObject("{=taom_troop_tier_uncommon}Uncommon");
            case TroopRoleTier.Rare:
                return new TextObject("{=taom_troop_tier_rare}Rare");
            case TroopRoleTier.Legendary:
                return new TextObject("{=taom_troop_tier_legendary}Legendary");
            case TroopRoleTier.Unique:
                return new TextObject("{=taom_troop_tier_unique}Unique");
            default:
                return TextObject.GetEmpty();
        }
    }

    /// <summary>
    /// The colour a tier is drawn in (#1670): unique red, legendary orange, rare the purple below it, uncommon the green below that. <see cref="TroopRoleTier.None"/> (the Normal tier) has no name
    /// on a page and is drawn pure white: the role code of a card shows it, and Gauntlet parses a bound colour by Substring, so an empty string would throw. A new tier needs an enum value, a name and a colour here.
    /// </summary>
    public static string TierColor(TroopRoleTier tier)
    {
        switch (tier)
        {
            case TroopRoleTier.Uncommon:
                return "#6FD66AFF";
            case TroopRoleTier.Rare:
                return "#C28BFFFF";
            case TroopRoleTier.Legendary:
                return "#FF8000FF";
            case TroopRoleTier.Unique:
                return "#FF3B2EFF";
            default:
                return "#FFFFFFFF";
        }
    }

    /// <summary>The higher of the tier the troop's culture gives its function and the one it gives its weight (#1670); None for a hero, no role, and the switch off.</summary>
    public TroopRoleTier TierOf(TroopRoleSubject troop) => TierOf(ProfileOf(troop));

    /// <summary>
    /// The words of the row under the Role line (#1670): "Legendary role", "Assassin" for a troop with the assassin mark (slice 2), and "Assassin, Legendary role"
    /// for one with both; null when the row is hidden. The parts are joined by the engine's comma, so the mark stands before the tier without a new sentence.
    /// </summary>
    public TextObject? TierMarker(TroopRoleSubject troop)
    {
        var parts = MarkerParts(ProfileOf(troop));
        return parts.Count == 0 ? null : GameTexts.GameTextHelper.MergeTextObjectsWithComma(parts, false);
    }

    /// <summary>
    /// The colour of the row under the Role line: the legendary colour for a troop with the assassin mark (#1670 slice 2), whatever his tier, else his tier's. A troop whose
    /// function or mark is Unique (#1716) is drawn in the Unique colour, marked or not.
    /// </summary>
    public string MarkerColor(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null || !profile.IsAssassin)
            return TierColor(TierOf(profile));
        var shown = TierOf(profile) > profile.AssassinTier ? TierOf(profile) : profile.AssassinTier;
        return TierColor(shown > TroopRoleTier.Legendary ? shown : TroopRoleTier.Legendary);
    }

    /// <summary>The assassin mark's name (#1670 slice 2), on the troop page's marker row and among a kingdom's tiered roles.</summary>
    public TextObject AssassinText() => new TextObject("{=taom_troop_assassin}Assassin");

    /// <summary>One line for each tiered part of the troop's role (#1670), highest first and the function before the weight at one tier: "Legendary: Melee Infantry", "Rare: Heavy troops".</summary>
    public IReadOnlyList<TextObject> TierLines(TroopRoleSubject troop)
    {
        var profile = ProfileOf(troop);
        if (profile == null || !profile.HasRole)
            return Array.Empty<TextObject>();
        var parts = new[]
        {
            (Tier: profile.FunctionTier, Text: FunctionText(profile.Function)),
            (Tier: profile.WeightTier, Text: WeightRoleText(profile.Weight)),
        };
        return parts.Where(p => p.Tier != TroopRoleTier.None).OrderByDescending(p => p.Tier).Select(p => TierRow(p.Tier, p.Text)).ToList();
    }

    /// <summary>
    /// The rows of a kingdom page's "Specialist roles" (#1670): one for each tier the culture uses, highest first, its functions in enum order, then
    /// its weights, then the assassin mark (slice 2) when the mark loaded (<see cref="TroopRoleResolver.HasAssassinMark"/>), joined by the engine's comma, each in its tier's colour. It reads <see cref="TroopRoleResolver.SpecialtiesOf"/>, the lookup the battle
    /// scales by, so the page cannot disagree with the battle. Empty for a null or unknown culture, a culture with none, and the switch off.
    /// </summary>
    public IReadOnlyList<TroopRoleSpecialtyLine> SpecialtyLines(string? cultureId)
    {
        if (!_settings.Enabled)
            return Array.Empty<TroopRoleSpecialtyLine>();
        var specialties = _resolver.SpecialtiesOf(cultureId);
        var hasMark = _resolver.HasAssassinMark;
        var lines = new List<TroopRoleSpecialtyLine>();
        foreach (var tier in Enum.GetValues(typeof(TroopRoleTier)).Cast<TroopRoleTier>().Where(t => t != TroopRoleTier.None).OrderByDescending(t => t))
        {
            var roles = specialties.Functions.Where(p => p.Value == tier).Select(p => p.Key).OrderBy(f => f).Select(FunctionText)
                .Concat(specialties.Weights.Where(p => p.Value == tier).Select(p => p.Key).OrderBy(w => w).Select(WeightRoleText))
                .ToList();
            if (specialties.Assassin == tier && hasMark)
                roles.Add(AssassinText());
            if (tier == TroopRoleTier.Unique)
                roles.AddRange(UniqueTroopNames(cultureId, roles));
            if (roles.Count > 0)
            {
                var merged = GameTexts.GameTextHelper.MergeTextObjectsWithComma(roles, false);
                lines.Add(new TroopRoleSpecialtyLine(tier, TierRow(tier, merged), merged, TierColor(tier)));
            }
        }
        return lines;
    }

    /// <summary>
    /// The names of the culture's unique troops (#1716) for the Unique row, after its roles: the character's own name without its culture tag ("[Rohan] "), or the
    /// troop's function when the character is not loaded. A name that is already in the row, or that another troop of the culture gave, is left out, so no entry shows twice.
    /// </summary>
    private List<TextObject> UniqueTroopNames(string? cultureId, List<TextObject> shown)
    {
        var seen = new HashSet<string>(shown.Select(t => t.ToString()), StringComparer.Ordinal);
        var names = new List<TextObject>();
        foreach (var troop in _resolver.UniqueTroopsOf(cultureId))
        {
            var name = _names.NameOf(troop.Id);
            var text = string.IsNullOrWhiteSpace(name) ? FunctionText(troop.Function) : new TextObject("{=!}" + CultureTag.Replace(name!, ""));
            if (seen.Add(text.ToString()))
                names.Add(text);
        }
        return names;
    }

    private static readonly Regex CultureTag = new Regex(@"^\[[^\]]*\]\s*", RegexOptions.Compiled);

    public TextObject SpecialtiesTitle() => new TextObject("{=taom_troop_specialties_title}Specialist roles");

    private static TroopRoleTier TierOf(TroopRoleProfile? profile)
    {
        if (profile == null || !profile.HasRole)
            return TroopRoleTier.None;
        return profile.FunctionTier > profile.WeightTier ? profile.FunctionTier : profile.WeightTier;
    }

    private List<TextObject> MarkerParts(TroopRoleProfile? profile)
    {
        var parts = new List<TextObject>();
        if (profile != null && profile.IsAssassin)
            parts.Add(AssassinText());
        var tier = TierOf(profile);
        if (tier != TroopRoleTier.None)
            parts.Add(new TextObject("{=taom_troop_tier_marker}{TIER} role").SetTextVariable("TIER", TierText(tier)));
        return parts;
    }

    private TextObject TierRow(TroopRoleTier tier, TextObject roles) =>
        new TextObject("{=taom_troop_tier_row}{TIER}: {ROLES}").SetTextVariable("TIER", TierText(tier)).SetTextVariable("ROLES", roles);

    private TextObject WeightRoleText(TroopRoleWeight weight) =>
        new TextObject("{=taom_troop_specialty_weight}{WEIGHT} troops").SetTextVariable("WEIGHT", WeightText(weight));

    /// <summary>The page is outside a battle, so it resolves with neutral conditions: it shows the role a troop has unconditionally, and of the conditional rows only the shield wall's missile and steady-block lines and the woodland cover, which <see cref="TraitLines"/> reads from the resolver.</summary>
    private TroopRoleProfile? ProfileOf(TroopRoleSubject troop)
    {
        if (!_settings.Enabled)
            return null;
        return troop.IsHero
            ? _resolver.ResolveHero(troop.TroopId, troop.CultureId, troop.Race, troop.IsCommander, MissionConditions.Neutral)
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

    /// <summary>The attacker's poisoned strikes or missiles: the rate with at most two decimals, written with a point whatever the culture, and the whole seconds.</summary>
    private static TextObject? PoisonBladeLine(StackTrait? poison) =>
        PoisonLine(poison, "{=taom_troop_trait_poison_blade}Poisoned strikes: {DPS} damage a second for {SECONDS} s");

    private static TextObject? PoisonMissileLine(StackTrait? poison) =>
        PoisonLine(poison, "{=taom_troop_trait_poison}Poisoned missiles: {DPS} damage a second for {SECONDS} s");

    private static TextObject? PoisonLine(StackTrait? poison, string text)
    {
        var seconds = Whole(poison?.Seconds ?? 0f);
        if (poison == null || seconds <= 0 || poison.Step <= 0f)
            return null;
        return new TextObject(text).SetTextVariable("DPS", Decimal(poison.Step)).SetTextVariable("SECONDS", seconds);
    }

    /// <summary>
    /// The role effects (#1690), shown only while the Role Effects option is on. The steps and caps have at most two decimals without trailing zeros, because a
    /// culture's tier makes fractions of them (a legendary bleed is 1.5 up to 7.5). The stun shows only for a troop whose kit has one of its weapons: most shock troops have none. The suppressing fire needs a weapon that shoots or is thrown.
    /// </summary>
    private static void AddEffects(List<TextObject> lines, TroopTraits traits, ulong weaponClasses)
    {
        var blade = PoisonBladeLine(traits.PoisonBlade);
        if (blade != null)
            lines.Add(blade);
        var missile = PoisonMissileLine((weaponClasses & MissileMask) != 0UL ? traits.Poison : null);
        if (missile != null)
            lines.Add(missile);
        var marks = new List<KeyValuePair<EffectMark, TextObject>>();
        AddEffects(marks, traits, weaponClasses);
        foreach (var mark in marks)
            if (mark.Key != EffectMark.Poison)
                lines.Add(mark.Value);
        if (traits.Fearless)
            lines.Add(new TextObject("{=taom_troop_trait_fearless}Fearless: nothing lowers his morale, and he never routs"));
        if (traits.Reckless != null && weaponClasses != 0UL)
            lines.Add(new TextObject("{=taom_troop_trait_reckless}Reckless: each kill gives him {MORALE} morale, and the bolder he is, the sooner it makes him reckless for {SECONDS} s: he obeys no order, hits {DAMAGE}% harder and swings {SWING}% faster, and each kill adds {MORE} s, up to {CAP} s in all")
                .SetTextVariable("MORALE", Decimal(traits.Reckless.KillMorale))
                .SetTextVariable("SECONDS", Whole(traits.Reckless.Seconds))
                .SetTextVariable("DAMAGE", Decimal(traits.Reckless.DamagePercent))
                .SetTextVariable("SWING", Decimal(traits.Reckless.SwingPercent))
                .SetTextVariable("MORE", Decimal(traits.Reckless.KillSeconds))
                .SetTextVariable("CAP", Whole(traits.Reckless.MaxSeconds)));
    }

    private static void AddEffects(List<KeyValuePair<EffectMark, TextObject>> marks, TroopTraits traits, ulong weaponClasses)
    {
        if (traits.Bleed != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Bleed, new TextObject(EffectMarkTemplates[(int)EffectMark.Bleed])
                .SetTextVariable("STEP", Decimal(traits.Bleed.Step)).SetTextVariable("CAP", Decimal(traits.Bleed.Cap)).SetTextVariable("SECONDS", Whole(traits.Bleed.Seconds))));
        if (traits.Puncture != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Puncture, new TextObject(EffectMarkTemplates[(int)EffectMark.Puncture])
                .SetTextVariable("STEP", Decimal(traits.Puncture.Step)).SetTextVariable("CAP", Decimal(traits.Puncture.Cap)).SetTextVariable("SECONDS", Whole(traits.Puncture.Seconds))));
        var poison = PoisonBladeLine(traits.PoisonBlade) ?? PoisonMissileLine((weaponClasses & MissileMask) != 0UL ? traits.Poison : null);
        if (poison != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Poison, poison));
        if (traits.Sunder != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Sunder, new TextObject(EffectMarkTemplates[(int)EffectMark.Sunder])
                .SetTextVariable("STEP", Decimal(traits.Sunder.Step)).SetTextVariable("CAP", Decimal(traits.Sunder.Cap)).SetTextVariable("SECONDS", Whole(traits.Sunder.Seconds))));
        if (((traits.Stun?.WeaponClassMask ?? 0UL) & weaponClasses) != 0UL && Whole(traits.Stun!.Chance * 100f) > 0)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Stun, new TextObject(EffectMarkTemplates[(int)EffectMark.Stun])
                .SetTextVariable("PERCENT", Whole(traits.Stun!.Chance * 100f))));
        if (traits.Suppress != null && (weaponClasses & MissileMask) != 0UL)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Suppress, new TextObject(EffectMarkTemplates[(int)EffectMark.Suppress])
                .SetTextVariable("STEP", Decimal(traits.Suppress.Step)).SetTextVariable("CAP", Decimal(traits.Suppress.Cap)).SetTextVariable("SECONDS", Whole(traits.Suppress.Seconds))));
        if (traits.Demoralize != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Demoralize, new TextObject(EffectMarkTemplates[(int)EffectMark.Demoralize])
                .SetTextVariable("STEP", Decimal(traits.Demoralize.Step)).SetTextVariable("CAP", Decimal(traits.Demoralize.Cap)).SetTextVariable("SECONDS", Whole(traits.Demoralize.Seconds))));
        if (traits.Slow != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Slow, new TextObject(EffectMarkTemplates[(int)EffectMark.Slow])
                .SetTextVariable("STEP", Decimal(traits.Slow.Step)).SetTextVariable("CAP", Decimal(traits.Slow.Cap)).SetTextVariable("SECONDS", Whole(traits.Slow.Seconds))));
        if (traits.Wheels != null && Whole(traits.Wheels.Chance * 100f) > 0)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Knockdown, new TextObject(EffectMarkTemplates[(int)EffectMark.Knockdown])
                .SetTextVariable("CHANCE", Whole(traits.Wheels.Chance * 100f))));
        if (traits.Unsteady != null)
            marks.Add(new KeyValuePair<EffectMark, TextObject>(EffectMark.Unsteady, new TextObject(EffectMarkTemplates[(int)EffectMark.Unsteady])
                .SetTextVariable("CHANCE", Decimal(traits.Unsteady.Chance * 100f)).SetTextVariable("MORALE", Decimal(traits.Unsteady.Morale)).SetTextVariable("SECONDS", Whole(traits.Unsteady.Seconds))
                .SetTextVariable("FEAR", Decimal(traits.Unsteady.FearPercent)).SetTextVariable("MELEE", Decimal(traits.Unsteady.MeleePercent))));
    }

    private static string Decimal(float value) => Math.Min(MaxShown, value).ToString("0.##", CultureInfo.InvariantCulture);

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

    /// <summary>The race's share of a blow that passes the damage model. A blow that writes its own damage (a trample, a creature's bite, a bleed) never asks it, so the line names weapons and missiles.</summary>
    private void AddThickSkin(List<TextObject> lines, int race)
    {
        if (_raceModifiers == null)
            return;
        var multiplier = _raceModifiers.IncomingDamageMultiplier(race);
        if (!(multiplier >= 0f) || !(multiplier < 1f))
            return;
        var percent = Whole((1f - multiplier) * 100f);
        if (percent > 0)
            lines.Add(new TextObject("{=taom_troop_trait_thick_skin}Thick skin: weapons and missiles do {PERCENT}% less damage").SetTextVariable("PERCENT", percent));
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
    /// changes how much he takes of every fear that passes <c>CareerTroopHooks.ScaleFearDrain</c> (#1719) and of the loss when the general falls, which the service holds to 0 to 2, so a fear resistance beyond 100 is shown as the 100 it comes to.
    /// </summary>
    private static void AddShockResist(List<TextObject> lines, ShockResistTrait? shock, bool showFear)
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
        if (showFear)
            AddResistLine(lines, shock.FearPercent,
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

    private static void AddHearten(List<TextObject> lines, HeartenTrait? hearten)
    {
        if (hearten == null)
            return;
        var chance = Whole(hearten.Chance * 100f);
        var seconds = Whole(hearten.IntervalSeconds);
        if (chance <= 0 || seconds <= 0)
            return;
        var template = hearten.Reach == HeartenReach.Side
            ? "{=taom_troop_trait_hearten_side}Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his side"
            : "{=taom_troop_trait_hearten_formation}Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his formation";
        lines.Add(new TextObject(template).SetTextVariable("SECONDS", seconds).SetTextVariable("CHANCE", chance));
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
