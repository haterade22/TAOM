using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Turns merged trait rows into the immutable <see cref="TroopTraits"/>: race names to ids, weapon class names to a mask, chances clamped (the missile ward to <see cref="TraitValidator.MissileWardMax"/>).</summary>
public static class TroopTraitsBuilder
{
    /// <summary>The traits of a merged row, and the dynamic rules (#1652 slice 3) of the entries that were not baked, in the order they were read.</summary>
    public static TroopTraits Build(TraitSet set, IReadOnlyDictionary<string, int> raceIds, IReadOnlyList<DynamicRule>? dynamicRules = null)
    {
        var charge = set.ChargeImpact == null
            ? null
            : new ChargeImpactTrait(set.ChargeImpact.MinSpeed, set.ChargeImpact.FullSpeed, set.ChargeImpact.DamagePercent, Clamp01(set.ChargeImpact.KnockdownChance));
        var bonus = BuildBonus(set.BonusVs, raceIds);
        var weakTo = BuildWeakTo(set.WeakTo);
        var ward = set.MissileWard == null ? 0f : Bound(set.MissileWard.Chance, 0f, TraitValidator.MissileWardMax);
        var pierce = set.ArmorPiercing == null ? 0f : Clamp01(set.ArmorPiercing.Share);
        var rally = set.RallyAura == null ? null : new RallyAuraTrait(set.RallyAura.Radius, set.RallyAura.MoralePerSecond, set.RallyAura.Ceiling);
        var stamina = set.Stamina == null ? null : new StaminaTrait(set.Stamina.Pool, set.Stamina.Regen);
        var auras = AuraBuilder.Build(set.Auras);

        var traits = new TroopTraits
        {
            Charge = charge,
            BonusVs = bonus,
            WeakTo = weakTo,
            MissileWardChance = ward,
            ArmorPiercingShare = pierce,
            Rally = rally,
            Stamina = stamina,
            Auras = auras,
            SourceAuras = AuraBuilder.WithRally(rally, auras),
            Might = BuildMight(set.Might),
            Resist = BuildResist(set.Resist),
            ShockResist = BuildShockResist(set.Resist),
            Poison = BuildPoison(set.Poison),
            PoisonBlade = BuildPoison(set.PoisonBlade),
            SetSpear = BuildSetSpear(set.SetSpear),
            Reach = BuildReach(set.Reach),
            Marksman = BuildMarksman(set.Marksman),
            RamChargePercent = set.RamCharge == null ? 0f : Bound(set.RamCharge.DamagePercent, 0f, TraitValidator.RamChargeMax),
            MountWeaknessPercent = set.MountWeakness == null ? 0f : Bound(set.MountWeakness.MissilePercent, 0f, TraitValidator.MountWeaknessMax),
            ShieldBreakPercent = set.ShieldBreak == null ? 0f : Bound(set.ShieldBreak.DamagePercent, 0f, TraitValidator.ShieldBreakMax),
            Bleed = BuildStack(set.Bleed, EffectLimits.BleedStepMax, EffectLimits.BleedCapMax),
            Puncture = BuildStack(set.Puncture, EffectLimits.BleedStepMax, EffectLimits.BleedCapMax),
            Sunder = BuildStack(set.Sunder, EffectLimits.SunderStepMax, EffectLimits.SunderCapMax),
            Stun = BuildStun(set.Stun),
            Suppress = BuildStack(set.Suppress, EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax),
            Demoralize = BuildStack(set.Demoralize, EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax),
            Slow = BuildStack(set.Slow, EffectLimits.SlowStepMax, EffectLimits.SlowCapMax),
            Wheels = BuildWheels(set.Wheels),
            Unsteady = BuildUnsteady(set.Unsteady),
            ChargeDefence = BuildChargeDefence(set.ChargeDefence),
            TerrorPercent = set.Terror == null ? 0f : Bound(set.Terror.Percent, 0f, TraitValidator.TerrorMax),
            Fearless = set.Fearless == true,
            Reckless = BuildReckless(set.Reckless),
            Hearten = BuildHearten(set.Hearten),
            PoisonPercent = set.Resist == null ? 0f : Bound(set.Resist.PoisonPercent, TraitValidator.ResistMin, TraitValidator.ResistMax),
            HoldsNerve = set.HoldNerve == true,
            HoldsBlock = set.HoldBlock == true,
            Frenzy = BuildFrenzy(set.Frenzy),
            DynamicRules = dynamicRules == null || dynamicRules.Count == 0 ? Array.Empty<DynamicRule>() : ToArray(dynamicRules),
        };
        return traits.IsEmpty ? TroopTraits.None : traits;
    }

    private static BonusVsTrait? BuildBonus(BonusVsRow? row, IReadOnlyDictionary<string, int> raceIds)
    {
        if (row == null)
            return null;
        var percents = new Dictionary<int, float>();
        if (row.Races != null)
            foreach (var pair in row.Races)
                if (raceIds.TryGetValue(pair.Key, out var id))
                    percents[id] = pair.Value;
        var mounted = row.MountedPercent > 0f ? row.MountedPercent : 0f;
        var beast = row.BeastPercent > 0f ? row.BeastPercent : 0f;
        return mounted <= 0f && beast <= 0f && percents.Count == 0 ? null : new BonusVsTrait(mounted, percents, beast);
    }

    private static WeakToRule[] BuildWeakTo(List<WeakToRow>? rows)
    {
        var rules = new List<WeakToRule>();
        if (rows != null)
            foreach (var row in rows)
                if (row.Percent > 0f && WeakToRule.TryParseMask(row.WeaponClasses, out var mask, out _))
                    rules.Add(new WeakToRule(mask, row.ThrustOnly, row.Percent));
        return rules.ToArray();
    }

    /// <summary>The sum of rows, held to the range one row may name; a value that is not a number counts as zero. All zero builds no trait.</summary>
    internal static MightTrait? BuildMight(MightRow? row)
    {
        if (row == null)
            return null;
        var melee = Bound(row.MeleePercent, TraitValidator.MightMin, TraitValidator.MightMax);
        var missile = Bound(row.MissilePercent, TraitValidator.MightMin, TraitValidator.MightMax);
        return melee == 0f && missile == 0f ? null : new MightTrait(melee, missile);
    }

    internal static ResistTrait? BuildResist(ResistRow? row)
    {
        if (row == null)
            return null;
        var cut = Bound(row.CutPercent, TraitValidator.ResistMin, TraitValidator.ResistMax);
        var pierce = Bound(row.PiercePercent, TraitValidator.ResistMin, TraitValidator.ResistMax);
        var blunt = Bound(row.BluntPercent, TraitValidator.ResistMin, TraitValidator.ResistMax);
        var missile = Bound(row.MissilePercent, TraitValidator.ResistMin, TraitValidator.ResistMax);
        return cut == 0f && pierce == 0f && blunt == 0f && missile == 0f ? null : new ResistTrait(cut, pierce, blunt, missile);
    }

    /// <summary>
    /// The five resistances of a resist row, held to <see cref="TraitValidator.ShockMin"/> to <see cref="TraitValidator.ShockMax"/>
    /// (and <see cref="TraitValidator.FearResistMax"/> for fear); a value that is not a number counts as zero, and all zero builds no trait.
    /// </summary>
    internal static ShockResistTrait? BuildShockResist(ResistRow? row)
    {
        if (row == null)
            return null;
        var knockdown = Bound(row.KnockdownPercent, TraitValidator.ShockMin, TraitValidator.ShockMax);
        var knockback = Bound(row.KnockbackPercent, TraitValidator.ShockMin, TraitValidator.ShockMax);
        var dismount = Bound(row.DismountPercent, TraitValidator.ShockMin, TraitValidator.ShockMax);
        var stagger = Bound(row.StaggerPercent, TraitValidator.ShockMin, TraitValidator.ShockMax);
        var fear = Bound(row.FearPercent, TraitValidator.ShockMin, TraitValidator.FearResistMax);
        return knockdown == 0f && knockback == 0f && dismount == 0f && stagger == 0f && fear == 0f
            ? null
            : new ShockResistTrait(knockdown, knockback, dismount, stagger, fear);
    }

    /// <summary>
    /// The poison of a merged row (#1652 slice 9): a <see cref="StackTrait"/> whose step and cap are both the rate (so it never stacks), held to the top of its range, with the seconds held to its range; a rate that is not above zero (or not a number)
    /// builds no trait. A seconds value that is not a number is the shortest time.
    /// </summary>
    internal static StackTrait? BuildPoison(PoisonRow? row)
    {
        if (row == null)
            return null;
        var rate = Bound(row.DamagePerSecond, 0f, PoisonLimits.MaxDamagePerSecond);
        if (!(rate > 0f))
            return null;
        var seconds = float.IsNaN(row.Seconds) ? PoisonLimits.MinSeconds : Math.Max(PoisonLimits.MinSeconds, Math.Min(PoisonLimits.MaxSeconds, row.Seconds));
        return new StackTrait(rate, rate, seconds);
    }

    /// <summary>
    /// The set spear of a merged row (#1652 slice 10): the percent held to 0 to 300 and the chance to 0 to 1 (a value that is not a number counts as zero), the speeds to 0 to 20 (one that is not a
    /// number takes the default). No trait for a row whose percent and chance both come to nothing.
    /// </summary>
    internal static SetSpearTrait? BuildSetSpear(SetSpearRow? row)
    {
        if (row == null)
            return null;
        var mounted = Bound(row.MountedPercent, 0f, SpearLimits.MountedMax);
        var chance = Bound(row.RearChance, 0f, SpearLimits.ChanceMax);
        if (!(mounted > 0f || chance > 0f))
            return null;
        return new SetSpearTrait(mounted, chance, Speed(row.MaxOwnSpeed, SpearLimits.DefaultMaxOwnSpeed), Speed(row.MinClosingSpeed, SpearLimits.DefaultMinClosingSpeed));
    }

    /// <summary>The reach of a merged row (#1652 slice 10): the penetration held to 0 to 1 and the percent to 0 to 500; no trait for a row that comes to nothing.</summary>
    internal static ReachTrait? BuildReach(ReachRow? row)
    {
        if (row == null)
            return null;
        var penetration = Bound(row.KnockbackPenetration, 0f, SpearLimits.PenetrationMax);
        var nonTip = Bound(row.NonTipPercent, 0f, SpearLimits.NonTipMax);
        return penetration > 0f || nonTip > 0f ? new ReachTrait(penetration, nonTip) : null;
    }

    /// <summary>The marksman trait of a merged row (#1649, and the range percent of #1680): each percent held to its limits; no trait for a row of zeros.</summary>
    internal static MarksmanTrait? BuildMarksman(MarksmanRow? row)
    {
        if (row == null)
            return null;
        var reload = Bound(row.ReloadPercent, MarksmanMath.ReloadMin, MarksmanMath.ReloadMax);
        var accuracy = Bound(row.AccuracyPercent, MarksmanMath.AccuracyMin, MarksmanMath.AccuracyMax);
        var range = Bound(row.RangePercent, MarksmanMath.RangeMin, MarksmanMath.RangeMax);
        return reload != 0f || accuracy != 0f || range != 0f ? new MarksmanTrait(reload, accuracy, range) : null;
    }

    /// <summary>
    /// The stacking effect of a merged row (#1690): the step and the cap held to their limits and the seconds to their range; a step or a cap that is not above zero (or not a
    /// number) builds no trait. A seconds value that is not a number is the shortest time.
    /// </summary>
    internal static StackTrait? BuildStack(StackRow? row, float stepMax, float capMax)
    {
        if (row == null)
            return null;
        var step = Bound(row.Step, 0f, stepMax);
        var cap = Bound(row.Cap, 0f, capMax);
        if (!(step > 0f && cap > 0f))
            return null;
        var seconds = float.IsNaN(row.Seconds) ? EffectLimits.MinSeconds : Math.Max(EffectLimits.MinSeconds, Math.Min(EffectLimits.MaxSeconds, row.Seconds));
        return new StackTrait(step, cap, seconds);
    }

    /// <summary>The stun of a merged row (#1690): the chance held to its limit; no trait for a chance that is not above zero or a list that names no weapon class.</summary>
    internal static StunTrait? BuildStun(StunRow? row)
    {
        if (row == null)
            return null;
        var chance = Bound(row.Chance, 0f, EffectLimits.StunChanceMax);
        return chance > 0f && WeakToRule.TryParseMask(row.WeaponClasses, out var mask, out _) ? new StunTrait(chance, mask) : null;
    }

    /// <summary>The wheels trait of a merged row (#1719): the chance held to <see cref="EffectLimits.WheelsChanceMax"/>; no trait when any defining dimension is invalid.</summary>
    internal static WheelsTrait? BuildWheels(WheelsRow? row)
    {
        if (row == null)
            return null;
        var chance = Bound(row.Chance, 0f, EffectLimits.WheelsChanceMax);
        var minSpeed = Bound(row.MinSpeed, 0f, EffectLimits.WheelsSpeedMax);
        var near = Bound(row.Near, 0f, EffectLimits.WheelsNearMax);
        var far = Bound(row.Far, 0f, EffectLimits.WheelsFarMax);
        var length = Bound(row.Length, 0f, EffectLimits.WheelsLengthMax);
        var damage = Bound(row.Damage, 1f, EffectLimits.WheelsDamageMax);
        if (!(chance > 0f && minSpeed > 0f && far > near && length > 0f))
            return null;
        var cooldown = float.IsNaN(row.CooldownSeconds) || float.IsInfinity(row.CooldownSeconds)
            ? EffectLimits.MinSeconds
            : Math.Max(EffectLimits.MinSeconds, Math.Min(EffectLimits.MaxSeconds, row.CooldownSeconds));
        return new WheelsTrait(chance, minSpeed, near, far, length, damage, cooldown);
    }

    /// <summary>The unsteady trait of a merged row (#1719): each value held to its post-merge limit; a chance that is not above zero builds no trait.</summary>
    internal static UnsteadyTrait? BuildUnsteady(UnsteadyRow? row)
    {
        if (row == null)
            return null;
        var chance = Bound(row.Chance, 0f, EffectLimits.UnsteadyChanceMax);
        if (!(chance > 0f))
            return null;
        var morale = Bound(row.Morale, 0f, EffectLimits.UnsteadyMoraleMax);
        var fear = Bound(row.FearPercent, 0f, EffectLimits.UnsteadyFearPercentMax);
        var melee = Bound(row.MeleePercent, 0f, EffectLimits.UnsteadyMeleePercentMax);
        var seconds = float.IsNaN(row.Seconds) ? EffectLimits.MinSeconds : Math.Max(EffectLimits.MinSeconds, Math.Min(EffectLimits.UnsteadyMaxSeconds, row.Seconds));
        return new UnsteadyTrait(chance, morale, fear, melee, seconds);
    }

    /// <summary>The chargeDefence trait of a merged row: returns null when either field is non-finite or outside its limits.</summary>
    internal static ChargeDefenceTrait? BuildChargeDefence(ChargeDefenceRow? row)
    {
        if (row == null)
            return null;
        if (float.IsNaN(row.ArcDegrees) || float.IsInfinity(row.ArcDegrees) || row.ArcDegrees < EffectLimits.ChargeDefenceArcMin || row.ArcDegrees > EffectLimits.ChargeDefenceArcMax)
            return null;
        if (float.IsNaN(row.MaxChargerWeight) || float.IsInfinity(row.MaxChargerWeight) || row.MaxChargerWeight < EffectLimits.ChargeDefenceWeightMin || row.MaxChargerWeight > EffectLimits.ChargeDefenceWeightMax)
            return null;
        return new ChargeDefenceTrait(row.ArcDegrees, row.MaxChargerWeight);
    }

    /// <summary>The frenzy trait of a merged row (#1727): returns null when the threshold is non-finite or outside 10 to 90.</summary>
    internal static FrenzyTrait? BuildFrenzy(FrenzyRow? row)
    {
        if (row == null)
            return null;
        return float.IsNaN(row.BelowHealthPercent) || float.IsInfinity(row.BelowHealthPercent) || row.BelowHealthPercent < TraitValidator.FrenzyMin || row.BelowHealthPercent > TraitValidator.FrenzyMax
            ? null
            : new FrenzyTrait(row.BelowHealthPercent);
    }

    /// <summary>The reckless trait of a merged row: each strength and time held to its post-merge limit and maxSeconds never below seconds; a chance not above zero builds no trait.</summary>
    internal static RecklessTrait? BuildReckless(RecklessRow? row)
    {
        if (row == null)
            return null;
        var chance = Bound(row.Chance, 0f, EffectLimits.RecklessChanceMax);
        if (!(chance > 0f))
            return null;
        var killMorale = Bound(row.KillMorale, 0f, EffectLimits.RecklessKillMoraleMax);
        var damage = Bound(row.DamagePercent, 0f, EffectLimits.RecklessDamagePercentMax);
        var swing = Bound(row.SwingPercent, 0f, EffectLimits.RecklessSwingPercentMax);
        var seconds = float.IsNaN(row.Seconds) ? EffectLimits.MinSeconds : Math.Max(EffectLimits.MinSeconds, Math.Min(EffectLimits.MaxSeconds, row.Seconds));
        var killSeconds = Bound(row.KillSeconds, 0f, EffectLimits.RecklessKillSecondsMax);
        var maxSeconds = float.IsNaN(row.MaxSeconds) ? seconds : Math.Max(seconds, Math.Min(EffectLimits.RecklessMaxSecondsMax, row.MaxSeconds));
        var calmSeconds = Bound(row.CalmSeconds, 0f, EffectLimits.RecklessCalmSecondsMax);
        return new RecklessTrait(killMorale, chance, seconds, killSeconds, maxSeconds, calmSeconds, damage, swing);
    }

    /// <summary>The hearten trait of a merged row (#1760): chance held to <see cref="EffectLimits.HeartenChanceMax"/>; returns null when any defining field is invalid.</summary>
    private static bool IsShare(float value) => value >= 0f && value <= 1f;

    internal static HeartenTrait? BuildHearten(HeartenRow? row)
    {
        if (row == null)
            return null;
        var chance = Bound(row.Chance, 0f, EffectLimits.HeartenChanceMax);
        if (!(chance > 0f))
            return null;
        if (float.IsNaN(row.IntervalSeconds) || float.IsInfinity(row.IntervalSeconds)
            || row.IntervalSeconds < EffectLimits.HeartenMinIntervalSeconds || row.IntervalSeconds > EffectLimits.HeartenMaxIntervalSeconds)
            return null;
        if (!HeartenRules.TryParseReach(row.Reach, out var reach))
            return null;
        if (!IsShare(row.OneShare) || !IsShare(row.TwoShare) || !IsShare(row.AllShare)
            || Math.Abs(row.OneShare + row.TwoShare + row.AllShare - 1f) > 0.001f)
            return null;
        return new HeartenTrait(chance, row.IntervalSeconds, reach, row.OneShare, row.TwoShare, row.AllShare);
    }

    private static float Speed(float value, float fallback) => float.IsNaN(value) ? fallback : Math.Max(0f, Math.Min(SpearLimits.SpeedMax, value));

    private static DynamicRule[] ToArray(IReadOnlyList<DynamicRule> rules)
    {
        var array = new DynamicRule[rules.Count];
        for (var i = 0; i < array.Length; i++)
            array[i] = rules[i];
        return array;
    }

    private static float Bound(float value, float min, float max) => float.IsNaN(value) ? 0f : Math.Max(min, Math.Min(max, value));

    private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
}
