using System;
using System.Collections.Generic;
using TAOM.Core.Validation;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The semantic check of one trait row (config-providers.md): every number is finite and not negative (might and resist
/// are the exception: they may be negative, within <see cref="MightMin"/> to <see cref="MightMax"/> and <see cref="ResistMin"/>
/// to <see cref="ResistMax"/>, and the five resistances of the resist row, #1652 slice 4, from <see cref="ShockMin"/> to <see cref="ShockMax"/>), a charge's full speed is above its minimum, and every weapon class is a real one. A chance, share or knockdown chance above
/// one is allowed, because rows add and the sum is clamped at the end. Returns what is wrong, or null.
/// </summary>
public static class TraitValidator
{
    /// <summary>A might below -90 would leave a tenth of the damage or less, and above 300 would multiply it by four: the range of one row. The builder holds the sum of rows to it too.</summary>
    public const float MightMin = -90f;

    public const float MightMax = 300f;

    public const float ResistMin = -300f;

    public const float ResistMax = 90f;

    /// <summary>
    /// The range of the five resistances of the resist row (#1652 slice 4): knockdown, knock-back, dismount, stagger and fear. The first four
    /// multiply a value by one plus the percent, as might multiplies damage, so they take might's range: below -90 would leave less than a tenth,
    /// and a value of -100 or less would reach zero or turn the threshold negative. Fear is one less the percent, held to 0 to 2 by the service, so
    /// the one range serves all five.
    /// </summary>
    public const float ShockMin = -90f;

    public const float ShockMax = 300f;

    /// <summary>The highest merged fear resistance a troop row may reach in the builder, covering role, variant, conditional and shared veteran rows together.</summary>
    public const float FearResistMax = 75f;

    /// <summary>The most a ram (#1670 slice 3) may add to a horse charge: six times the damage. The builder holds the sum of rows to it too.</summary>
    public const float RamChargeMax = 500f;

    /// <summary>The most a mount weakness (#1670 slice 3) may add to a missile at the mount: six times the damage.</summary>
    public const float MountWeaknessMax = 500f;

    /// <summary>The most a shield break (#1675) may add to a melee blow's shield damage: three times the damage. The builder holds the sum of rows to it too.</summary>
    public const float ShieldBreakMax = 200f;

    /// <summary>The most terror (#1720) may add to the comrades' morale loss on a kill: triple the loss. The builder holds the sum of rows to it too.</summary>
    public const float TerrorMax = 200f;

    /// <summary>
    /// The most the merged missile ward (#1670 slice 5) may be: three missiles in four. Rows add and tiers multiply, so a heavy elite shieldbearer of a culture with a
    /// legendary shieldbearer came to 0.88 to 0.90 and was close to proof against arrows while his shield was in hand. One row may still name more; the builder
    /// holds the sum to this. Before the specialty tiers no troop passed it (the elite's 0.5 and the heavy weight's 0.1 times a culture factor of 1.2 at most).
    /// </summary>
    public const float MissileWardMax = 0.75f;

    /// <summary>The allowed health percent threshold for <c>frenzy</c> (#1727): strictly below this share of max health triggers crush-through.</summary>
    public const float FrenzyMin = 10f;

    public const float FrenzyMax = 90f;

    private const string CombatMechanicsFile = "combat_mechanics/combat_mechanics_config.json";

    private const string DreadAuraFile = "dread_aura/dread_aura_config.json";

    /// <summary>The traits a dynamic entry may carry: the ones read at each use, which are a per-blow percent and a per-ask answer.</summary>
    private static readonly string[] DynamicTraits = { nameof(TraitSet.Might), nameof(TraitSet.Resist), nameof(TraitSet.HoldNerve), nameof(TraitSet.HoldBlock) };

    /// <summary>
    /// The extra check of an entry that has a dynamic key (#1652 slice 3, #1727): it may carry might, resist, <c>holdNerve: true</c> and <c>holdBlock: true</c> only, and
    /// at least one of them must do something. Every other trait acts through a mechanism that is not asked at each use (a rally pulse, a
    /// stamina pool read once, a chance rolled by a hook), so it would hold or fail at the wrong time. Found by reflection over
    /// <see cref="TraitSet"/>, so a trait added later is refused here until it is given a mechanism. Null when the entry is fine.
    /// </summary>
    public static string? DynamicProblem(TraitSet set)
    {
        foreach (var property in typeof(TraitSet).GetProperties())
            if (Array.IndexOf(DynamicTraits, property.Name) < 0 && property.GetValue(set) != null)
                return property.Name + " cannot be in an entry with a dynamic condition: only might, resist, holdNerve and holdBlock are asked at each use";
        if (HasShockField(set.Resist, out var shockField))
            return "resist." + shockField + " cannot be in an entry with a dynamic condition: only the damage percents of resist are asked at each use";
        return set.Might != null || set.Resist != null || set.HoldNerve == true || set.HoldBlock == true
            ? null
            : "an entry with a dynamic condition needs might, resist, holdNerve: true or holdBlock: true, or it does nothing";
    }

    /// <summary>True when the row names any of the five baked resistances or the poison resistance (non-zero), and which: the first in the row's order.</summary>
    private static bool HasShockField(ResistRow? resist, out string field)
    {
        field = "";
        if (resist == null)
            return false;
        if (resist.KnockdownPercent != 0f)
            field = "knockdownPercent";
        else if (resist.KnockbackPercent != 0f)
            field = "knockbackPercent";
        else if (resist.DismountPercent != 0f)
            field = "dismountPercent";
        else if (resist.StaggerPercent != 0f)
            field = "staggerPercent";
        else if (resist.FearPercent != 0f)
            field = "fearPercent";
        else if (resist.PoisonPercent != 0f)
            field = "poisonPercent";
        return field.Length > 0;
    }

    /// <summary>
    /// The check of one row where the reader knows which section it is reading. A races row may not carry the three resistances a race already
    /// owns in another file (#1652 slice 4): knockdown and stagger are <c>raceModifiers</c> in the combat mechanics file and fear is <c>raceResist</c> in
    /// the dread aura file, so one value would have two homes and two multipliers. Knock-back and dismount have no race-level home and are allowed.
    /// A value of zero names nothing and passes.
    /// </summary>
    public static string? Problem(TraitSet set, bool raceRow) => Problem(set) ?? (raceRow ? RaceOwnedProblem(set.Resist) : null);

    private static string? RaceOwnedProblem(ResistRow? resist)
    {
        if (resist == null)
            return null;
        if (resist.KnockdownPercent != 0f)
            return "resist.knockdownPercent is not read on a races row: a race's knockdown resistance is raceModifiers.knockdownResistanceMultiplier in " + CombatMechanicsFile;
        if (resist.StaggerPercent != 0f)
            return "resist.staggerPercent is not read on a races row: a race's stagger threshold is raceModifiers.staggerThresholdMultiplier in " + CombatMechanicsFile;
        if (resist.FearPercent != 0f)
            return "resist.fearPercent is not read on a races row: a race's fear resistance is raceResist in " + DreadAuraFile;
        return null;
    }

    public static string? Problem(TraitSet set) =>
        ChargeProblem(set.ChargeImpact)
        ?? BonusProblem(set.BonusVs)
        ?? WeakToProblem(set.WeakTo)
        ?? Single(set.MissileWard?.Chance, "missileWard.chance")
        ?? Single(set.ArmorPiercing?.Share, "armorPiercing.share")
        ?? RallyProblem(set.RallyAura)
        ?? StaminaProblem(set.Stamina)
        ?? MightProblem(set.Might)
        ?? ResistProblem(set.Resist)
        ?? PoisonProblem(set.Poison, "poison")
        ?? PoisonProblem(set.PoisonBlade, "poisonBlade")
        ?? SetSpearProblem(set.SetSpear)
        ?? ReachProblem(set.Reach)
        ?? MarksmanProblem(set.Marksman)
        ?? (set.RamCharge == null ? null : Ranged(set.RamCharge.DamagePercent, "ramCharge.damagePercent", 0f, RamChargeMax))
        ?? (set.MountWeakness == null ? null : Ranged(set.MountWeakness.MissilePercent, "mountWeakness.missilePercent", 0f, MountWeaknessMax))
        ?? (set.ShieldBreak == null ? null : Ranged(set.ShieldBreak.DamagePercent, "shieldBreak.damagePercent", 0f, ShieldBreakMax))
        ?? StackProblem(set.Bleed, "bleed", EffectLimits.BleedStepMax, EffectLimits.BleedCapMax)
        ?? StackProblem(set.Puncture, "puncture", EffectLimits.BleedStepMax, EffectLimits.BleedCapMax)
        ?? StackProblem(set.Sunder, "sunder", EffectLimits.SunderStepMax, EffectLimits.SunderCapMax)
        ?? StunProblem(set.Stun)
        ?? StackProblem(set.Suppress, "suppress", EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax)
        ?? StackProblem(set.Demoralize, "demoralize", EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax)
        ?? StackProblem(set.Slow, "slow", EffectLimits.SlowStepMax, EffectLimits.SlowCapMax)
        ?? WheelsProblem(set.Wheels)
        ?? UnsteadyProblem(set.Unsteady)
        ?? ChargeDefenceProblem(set.ChargeDefence)
        ?? TerrorProblem(set.Terror)
        ?? RecklessProblem(set.Reckless)
        ?? FrenzyProblem(set.Frenzy)
        ?? HeartenProblem(set.Hearten)
        ?? AuraValidator.Problem(set.Auras, "auras");

    private static string? ChargeProblem(ChargeImpactRow? charge)
    {
        if (charge == null)
            return null;
        var problem = Single(charge.MinSpeed, "chargeImpact.minSpeed")
            ?? Single(charge.FullSpeed, "chargeImpact.fullSpeed")
            ?? Single(charge.DamagePercent, "chargeImpact.damagePercent")
            ?? Single(charge.KnockdownChance, "chargeImpact.knockdownChance");
        return problem ?? (charge.FullSpeed > charge.MinSpeed ? null : "chargeImpact.fullSpeed must be above chargeImpact.minSpeed");
    }

    private static string? BonusProblem(BonusVsRow? bonus)
    {
        if (bonus == null)
            return null;
        var problem = Single(bonus.MountedPercent, "bonusVs.mountedPercent") ?? Single(bonus.BeastPercent, "bonusVs.beastPercent");
        if (problem != null || bonus.Races == null)
            return problem;
        foreach (var pair in bonus.Races)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                return "bonusVs.races has an empty race name";
            problem = Single(pair.Value, "bonusVs.races." + pair.Key);
            if (problem != null)
                return problem;
        }
        return null;
    }

    private static string? WeakToProblem(List<WeakToRow>? rows)
    {
        if (rows == null)
            return null;
        foreach (var row in rows)
        {
            if (row == null)
                return "weakTo has an empty entry";
            if (!WeakToRule.TryParseMask(row.WeaponClasses, out _, out var badName))
                return badName == null
                    ? "weakTo needs at least one weapon class"
                    : "weakTo names " + badName + ", which is not a weapon class";
            var problem = Single(row.Percent, "weakTo.percent");
            if (problem != null)
                return problem;
        }
        return null;
    }

    private static string? RallyProblem(RallyAuraRow? rally) =>
        rally == null
            ? null
            : Single(rally.Radius, "rallyAura.radius") ?? Single(rally.MoralePerSecond, "rallyAura.moralePerSecond") ?? Single(rally.Ceiling, "rallyAura.ceiling");

    private static string? StaminaProblem(StaminaRow? stamina) =>
        stamina == null ? null : Single(stamina.Pool, "stamina.pool") ?? Single(stamina.Regen, "stamina.regen");

    private static string? MarksmanProblem(MarksmanRow? marksman) =>
        marksman == null
            ? null
            : Ranged(marksman.ReloadPercent, "marksman.reloadPercent", MarksmanMath.ReloadMin, MarksmanMath.ReloadMax)
              ?? Ranged(marksman.AccuracyPercent, "marksman.accuracyPercent", MarksmanMath.AccuracyMin, MarksmanMath.AccuracyMax)
              ?? Ranged(marksman.RangePercent, "marksman.rangePercent", MarksmanMath.RangeMin, MarksmanMath.RangeMax);

    private static string? MightProblem(MightRow? might) =>
        might == null
            ? null
            : Ranged(might.MeleePercent, "might.meleePercent", MightMin, MightMax) ?? Ranged(might.MissilePercent, "might.missilePercent", MightMin, MightMax);

    private static string? ResistProblem(ResistRow? resist) =>
        resist == null
            ? null
            : Ranged(resist.CutPercent, "resist.cutPercent", ResistMin, ResistMax)
              ?? Ranged(resist.PiercePercent, "resist.piercePercent", ResistMin, ResistMax)
              ?? Ranged(resist.BluntPercent, "resist.bluntPercent", ResistMin, ResistMax)
              ?? Ranged(resist.MissilePercent, "resist.missilePercent", ResistMin, ResistMax)
              ?? Ranged(resist.KnockdownPercent, "resist.knockdownPercent", ShockMin, ShockMax)
              ?? Ranged(resist.KnockbackPercent, "resist.knockbackPercent", ShockMin, ShockMax)
              ?? Ranged(resist.DismountPercent, "resist.dismountPercent", ShockMin, ShockMax)
              ?? Ranged(resist.StaggerPercent, "resist.staggerPercent", ShockMin, ShockMax)
              ?? Ranged(resist.FearPercent, "resist.fearPercent", ShockMin, ShockMax)
              ?? Ranged(resist.PoisonPercent, "resist.poisonPercent", ResistMin, ResistMax);

    /// <summary>The poison row (#1652 slice 9): both numbers finite and inside the limits. A missing member is zero, which is under both limits, so it fails too.</summary>
    private static string? PoisonProblem(PoisonRow? poison, string name) =>
        poison == null
            ? null
            : Ranged(poison.DamagePerSecond, name + ".damagePerSecond", PoisonLimits.MinDamagePerSecond, PoisonLimits.MaxDamagePerSecond)
              ?? Ranged(poison.Seconds, name + ".seconds", PoisonLimits.MinSeconds, PoisonLimits.MaxSeconds);

    /// <summary>The set spear row (#1652 slice 10): the percent from 1 to 300, the chance from 0 to 1 and both speeds from 0 to 20 metres a second, every one a finite number. A missing percent is zero and fails.</summary>
    private static string? SetSpearProblem(SetSpearRow? row) =>
        row == null
            ? null
            : Ranged(row.MountedPercent, "setSpear.mountedPercent", SpearLimits.MountedMin, SpearLimits.MountedMax)
              ?? Ranged(row.RearChance, "setSpear.rearChance", 0f, SpearLimits.ChanceMax)
              ?? Ranged(row.MaxOwnSpeed, "setSpear.maxOwnSpeed", 0f, SpearLimits.SpeedMax)
              ?? Ranged(row.MinClosingSpeed, "setSpear.minClosingSpeed", 0f, SpearLimits.SpeedMax);

    /// <summary>The reach row (#1652 slice 10): the penetration from 0 to 1 and the percent from 0 to 500, both finite. A member left out is zero, which passes.</summary>
    private static string? ReachProblem(ReachRow? row) =>
        row == null
            ? null
            : Ranged(row.KnockbackPenetration, "reach.knockbackPenetration", 0f, SpearLimits.PenetrationMax)
              ?? Ranged(row.NonTipPercent, "reach.nonTipPercent", 0f, SpearLimits.NonTipMax);

    /// <summary>The row of a stacking effect (#1690): a step above zero, a cap that is not below it, and the seconds, every one a finite number inside its limits. A missing member is zero and fails.</summary>
    private static string? StackProblem(StackRow? row, string name, float stepMax, float capMax)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Step, name + ".step", 0f, stepMax)
            ?? Ranged(row.Cap, name + ".cap", 0f, capMax)
            ?? Ranged(row.Seconds, name + ".seconds", EffectLimits.MinSeconds, EffectLimits.MaxSeconds);
        if (problem != null)
            return problem;
        if (!(row.Step > 0f))
            return name + ".step must be above 0";
        return row.Cap >= row.Step ? null : name + ".cap must not be below " + name + ".step";
    }

    /// <summary>A stun row (#1690): a chance above zero and up to one (the builder holds the sum of rows lower), and at least one real weapon class.</summary>
    private static string? StunProblem(StunRow? row)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Chance, "stun.chance", 0f, 1f);
        if (problem != null)
            return problem;
        if (!(row.Chance > 0f))
            return "stun.chance must be above 0";
        if (WeakToRule.TryParseMask(row.WeaponClasses, out _, out var badName))
            return null;
        return badName == null ? "stun needs at least one weapon class" : "stun names " + badName + ", which is not a weapon class";
    }

    /// <summary>The wheels row (#1719): every number finite and inside its range, chance/speed/length above zero, and far above near.</summary>
    private static string? WheelsProblem(WheelsRow? row)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Chance, "wheels.chance", 0f, 1f)
            ?? Ranged(row.MinSpeed, "wheels.minSpeed", 0f, EffectLimits.WheelsSpeedMax)
            ?? Ranged(row.Near, "wheels.near", 0f, EffectLimits.WheelsNearMax)
            ?? Ranged(row.Far, "wheels.far", 0f, EffectLimits.WheelsFarMax)
            ?? Ranged(row.Length, "wheels.length", 0f, EffectLimits.WheelsLengthMax)
            ?? Ranged(row.Damage, "wheels.damage", 1f, EffectLimits.WheelsDamageMax)
            ?? Ranged(row.CooldownSeconds, "wheels.cooldownSeconds", EffectLimits.MinSeconds, EffectLimits.MaxSeconds);
        if (problem != null)
            return problem;
        if (!(row.Chance > 0f))
            return "wheels.chance must be above 0";
        if (!(row.MinSpeed > 0f))
            return "wheels.minSpeed must be above 0";
        if (!(row.Far > row.Near))
            return "wheels.far must be above wheels.near";
        return row.Length > 0f ? null : "wheels.length must be above 0";
    }

    /// <summary>An unsteady row (#1719): a chance above zero and up to one (the builder holds the merged sum lower), finite strengths within limits, and seconds from 1 to 15.</summary>
    private static string? UnsteadyProblem(UnsteadyRow? row)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Chance, "unsteady.chance", 0f, 1f)
            ?? Ranged(row.Morale, "unsteady.morale", 0f, EffectLimits.UnsteadyMoraleMax)
            ?? Ranged(row.FearPercent, "unsteady.fearPercent", 0f, EffectLimits.UnsteadyFearPercentMax)
            ?? Ranged(row.MeleePercent, "unsteady.meleePercent", 0f, EffectLimits.UnsteadyMeleePercentMax)
            ?? Ranged(row.Seconds, "unsteady.seconds", EffectLimits.MinSeconds, EffectLimits.UnsteadyMaxSeconds);
        if (problem != null)
            return problem;
        return row.Chance > 0f ? null : "unsteady.chance must be above 0";
    }

    /// <summary>A chargeDefence row: arc from 30 to 180 degrees and combined charger weight ceiling from 100 to 2000, both finite.</summary>
    private static string? ChargeDefenceProblem(ChargeDefenceRow? row) =>
        row == null
            ? null
            : Ranged(row.ArcDegrees, "chargeDefence.arcDegrees", EffectLimits.ChargeDefenceArcMin, EffectLimits.ChargeDefenceArcMax)
              ?? Ranged(row.MaxChargerWeight, "chargeDefence.maxChargerWeight", EffectLimits.ChargeDefenceWeightMin, EffectLimits.ChargeDefenceWeightMax);

    /// <summary>The terror row (#1720): percent above 0 and up to <see cref="TerrorMax"/>.</summary>
    private static string? TerrorProblem(TerrorRow? terror)
    {
        if (terror == null)
            return null;
        var problem = Ranged(terror.Percent, "terror.percent", 0f, TerrorMax);
        if (problem != null)
            return problem;
        return terror.Percent > 0f ? null : "terror.percent must be above 0";
    }

    /// <summary>A reckless row: chance above 0 and up to 1 (builder holds the merged sum to 0.5), finite strengths and times within limits, and maxSeconds at or above seconds.</summary>
    private static string? RecklessProblem(RecklessRow? row)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Chance, "reckless.chance", 0f, 1f)
            ?? Ranged(row.KillMorale, "reckless.killMorale", 0f, EffectLimits.RecklessKillMoraleMax)
            ?? Ranged(row.DamagePercent, "reckless.damagePercent", 0f, EffectLimits.RecklessDamagePercentMax)
            ?? Ranged(row.SwingPercent, "reckless.swingPercent", 0f, EffectLimits.RecklessSwingPercentMax)
            ?? Ranged(row.Seconds, "reckless.seconds", EffectLimits.MinSeconds, EffectLimits.MaxSeconds)
            ?? Ranged(row.KillSeconds, "reckless.killSeconds", 0f, EffectLimits.RecklessKillSecondsMax)
            ?? Ranged(row.MaxSeconds, "reckless.maxSeconds", EffectLimits.MinSeconds, EffectLimits.RecklessMaxSecondsMax)
            ?? Ranged(row.CalmSeconds, "reckless.calmSeconds", 0f, EffectLimits.RecklessCalmSecondsMax);
        if (problem != null)
            return problem;
        if (!(row.Chance > 0f))
            return "reckless.chance must be above 0";
        return row.MaxSeconds >= row.Seconds ? null : "reckless.maxSeconds must not be below reckless.seconds";
    }

    /// <summary>A frenzy row (#1727): belowHealthPercent must be finite and within 10 to 90.</summary>
    private static string? FrenzyProblem(FrenzyRow? row) =>
        row == null ? null : Ranged(row.BelowHealthPercent, "frenzy.belowHealthPercent", FrenzyMin, FrenzyMax);

    /// <summary>A hearten row (#1760): chance above 0 and up to 1 (builder holds merged sum to 0.5), interval from 1 to 120 s, reach "formation" or "side", and finite non-negative shares summing to 1.</summary>
    private static string? HeartenProblem(HeartenRow? row)
    {
        if (row == null)
            return null;
        var problem = Ranged(row.Chance, "hearten.chance", 0f, 1f)
            ?? Ranged(row.IntervalSeconds, "hearten.intervalSeconds", EffectLimits.HeartenMinIntervalSeconds, EffectLimits.HeartenMaxIntervalSeconds)
            ?? Ranged(row.OneShare, "hearten.oneShare", 0f, 1f)
            ?? Ranged(row.TwoShare, "hearten.twoShare", 0f, 1f)
            ?? Ranged(row.AllShare, "hearten.allShare", 0f, 1f);
        if (problem != null)
            return problem;
        if (!(row.Chance > 0f))
            return "hearten.chance must be above 0";
        if (!HeartenRules.TryParseReach(row.Reach, out _))
            return string.IsNullOrWhiteSpace(row.Reach) ? "hearten.reach must be formation or side" : "hearten.reach names " + row.Reach + ", which must be formation or side";
        var sum = row.OneShare + row.TwoShare + row.AllShare;
        return Math.Abs(sum - 1f) <= 0.001f ? null : "hearten shares (oneShare, twoShare, allShare) must sum to 1";
    }

    private static string? Ranged(float value, string name, float min, float max) =>
        FiniteFloatValidator.IsFiniteInRange(value, min, max)
            ? null
            : name + " must be a number from " + min.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " to " + max.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The check for one value, null when it is a finite number of zero or more.</summary>
    public static string? Single(float? value, string name) =>
        value == null || FiniteFloatValidator.IsFiniteAtLeast(value.Value, 0f) ? null : name + " must be a number of 0 or more";
}
