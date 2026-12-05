using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// Combines trait rows. Each side carries the factor its strength values are multiplied by as they are added
/// (percents, chances, shares, a rally's rate, the percents of might and resist, the value, growth and cap of an aura, a set spear's percent and chance, a reach's penetration and percent, a marksman's three percents, a ram's percent, a shield break's percent, a terror's percent, the step and cap of a bleed, a puncture, a sunder, a suppress, a demoralize and a slow, a stun's chance, and the part of a stamina value above one: a stamina penalty is never scaled); speeds, radius, ceiling, an aura's step, an effect's seconds and a mount weakness are never scaled. The second
/// side wins where the rows cannot add: a charge's speeds, and a tie between two rally rates. Never changes a row.
/// </summary>
public static class TraitMerge
{
    public static TraitSet Combine(TraitSet? first, float firstFactor, TraitSet? second, float secondFactor) =>
        new TraitSet
        {
            ChargeImpact = Charge(first?.ChargeImpact, firstFactor, second?.ChargeImpact, secondFactor),
            BonusVs = Bonus(first?.BonusVs, firstFactor, second?.BonusVs, secondFactor),
            WeakTo = Weakness(first?.WeakTo, second?.WeakTo),
            MissileWard = Ward(first?.MissileWard, firstFactor, second?.MissileWard, secondFactor),
            ArmorPiercing = Pierce(first?.ArmorPiercing, firstFactor, second?.ArmorPiercing, secondFactor),
            RallyAura = Rally(first?.RallyAura, firstFactor, second?.RallyAura, secondFactor),
            Stamina = Stamina(first?.Stamina, firstFactor, second?.Stamina, secondFactor),
            Might = MightOf(first?.Might, firstFactor, second?.Might, secondFactor),
            Resist = ResistOf(first?.Resist, firstFactor, second?.Resist, secondFactor),
            HoldNerve = first?.HoldNerve == null && second?.HoldNerve == null ? (bool?)null : first?.HoldNerve == true || second?.HoldNerve == true,
            HoldBlock = first?.HoldBlock == null && second?.HoldBlock == null ? (bool?)null : first?.HoldBlock == true || second?.HoldBlock == true,
            Frenzy = FrenzyOf(first?.Frenzy, second?.Frenzy),
            Auras = AurasOf(first?.Auras, firstFactor, second?.Auras, secondFactor),
            Poison = PoisonOf(first?.Poison, firstFactor, second?.Poison, secondFactor),
            PoisonBlade = PoisonOf(first?.PoisonBlade, firstFactor, second?.PoisonBlade, secondFactor),
            SetSpear = SetSpearOf(first?.SetSpear, firstFactor, second?.SetSpear, secondFactor),
            Reach = ReachOf(first?.Reach, firstFactor, second?.Reach, secondFactor),
            Marksman = MarksmanOf(first?.Marksman, firstFactor, second?.Marksman, secondFactor),
            RamCharge = first?.RamCharge == null && second?.RamCharge == null
                ? null
                : new RamChargeRow { DamagePercent = Scaled(first?.RamCharge?.DamagePercent, firstFactor) + Scaled(second?.RamCharge?.DamagePercent, secondFactor) },
            MountWeakness = MountWeaknessOf(first?.MountWeakness, second?.MountWeakness),
            ShieldBreak = first?.ShieldBreak == null && second?.ShieldBreak == null
                ? null
                : new ShieldBreakRow { DamagePercent = Scaled(first?.ShieldBreak?.DamagePercent, firstFactor) + Scaled(second?.ShieldBreak?.DamagePercent, secondFactor) },
            Bleed = StackOf(first?.Bleed, firstFactor, second?.Bleed, secondFactor),
            Puncture = StackOf(first?.Puncture, firstFactor, second?.Puncture, secondFactor),
            Sunder = StackOf(first?.Sunder, firstFactor, second?.Sunder, secondFactor),
            Stun = StunOf(first?.Stun, firstFactor, second?.Stun, secondFactor),
            Suppress = StackOf(first?.Suppress, firstFactor, second?.Suppress, secondFactor),
            Demoralize = StackOf(first?.Demoralize, firstFactor, second?.Demoralize, secondFactor),
            Slow = StackOf(first?.Slow, firstFactor, second?.Slow, secondFactor),
            Wheels = WheelsOf(first?.Wheels, firstFactor, second?.Wheels, secondFactor),
            Unsteady = UnsteadyOf(first?.Unsteady, firstFactor, second?.Unsteady, secondFactor),
            ChargeDefence = ChargeDefenceOf(first?.ChargeDefence, second?.ChargeDefence),
            Terror = first?.Terror == null && second?.Terror == null
                ? null
                : new TerrorRow { Percent = Scaled(first?.Terror?.Percent, firstFactor) + Scaled(second?.Terror?.Percent, secondFactor) },
            Fearless = first?.Fearless == null && second?.Fearless == null ? (bool?)null : first?.Fearless == true || second?.Fearless == true,
            Reckless = RecklessOf(first?.Reckless, firstFactor, second?.Reckless, secondFactor),
            Hearten = HeartenOf(first?.Hearten, firstFactor, second?.Hearten, secondFactor),
        };

    /// <summary>The traits the override names replace the base's whole; the rest of the base stays.</summary>
    public static TraitSet Replace(TraitSet baseSet, TraitSet? overrides) =>
        overrides == null
            ? baseSet
            : new TraitSet
            {
                ChargeImpact = overrides.ChargeImpact ?? baseSet.ChargeImpact,
                BonusVs = overrides.BonusVs ?? baseSet.BonusVs,
                WeakTo = overrides.WeakTo ?? baseSet.WeakTo,
                MissileWard = overrides.MissileWard ?? baseSet.MissileWard,
                ArmorPiercing = overrides.ArmorPiercing ?? baseSet.ArmorPiercing,
                RallyAura = overrides.RallyAura ?? baseSet.RallyAura,
                Stamina = overrides.Stamina ?? baseSet.Stamina,
                Might = overrides.Might ?? baseSet.Might,
                Resist = overrides.Resist ?? baseSet.Resist,
                HoldNerve = overrides.HoldNerve ?? baseSet.HoldNerve,
                HoldBlock = overrides.HoldBlock ?? baseSet.HoldBlock,
                Frenzy = overrides.Frenzy ?? baseSet.Frenzy,
                Auras = overrides.Auras ?? baseSet.Auras,
                Poison = overrides.Poison ?? baseSet.Poison,
                PoisonBlade = overrides.PoisonBlade ?? baseSet.PoisonBlade,
                SetSpear = overrides.SetSpear ?? baseSet.SetSpear,
                Reach = overrides.Reach ?? baseSet.Reach,
                Marksman = overrides.Marksman ?? baseSet.Marksman,
                RamCharge = overrides.RamCharge ?? baseSet.RamCharge,
                MountWeakness = overrides.MountWeakness ?? baseSet.MountWeakness,
                ShieldBreak = overrides.ShieldBreak ?? baseSet.ShieldBreak,
                Bleed = overrides.Bleed ?? baseSet.Bleed,
                Puncture = overrides.Puncture ?? baseSet.Puncture,
                Sunder = overrides.Sunder ?? baseSet.Sunder,
                Stun = overrides.Stun ?? baseSet.Stun,
                Suppress = overrides.Suppress ?? baseSet.Suppress,
                Demoralize = overrides.Demoralize ?? baseSet.Demoralize,
                Slow = overrides.Slow ?? baseSet.Slow,
                Wheels = overrides.Wheels ?? baseSet.Wheels,
                Unsteady = overrides.Unsteady ?? baseSet.Unsteady,
                ChargeDefence = overrides.ChargeDefence ?? baseSet.ChargeDefence,
                Terror = overrides.Terror ?? baseSet.Terror,
                Fearless = overrides.Fearless ?? baseSet.Fearless,
                Reckless = overrides.Reckless ?? baseSet.Reckless,
                Hearten = overrides.Hearten ?? baseSet.Hearten,
            };

    private static ChargeImpactRow? Charge(ChargeImpactRow? a, float aFactor, ChargeImpactRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var speeds = b ?? a!;
        return new ChargeImpactRow
        {
            MinSpeed = speeds.MinSpeed,
            FullSpeed = speeds.FullSpeed,
            DamagePercent = Scaled(a?.DamagePercent, aFactor) + Scaled(b?.DamagePercent, bFactor),
            KnockdownChance = Scaled(a?.KnockdownChance, aFactor) + Scaled(b?.KnockdownChance, bFactor),
        };
    }

    private static BonusVsRow? Bonus(BonusVsRow? a, float aFactor, BonusVsRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var races = new Dictionary<string, float>(StringComparer.Ordinal);
        AddRaces(races, a, aFactor);
        AddRaces(races, b, bFactor);
        return new BonusVsRow
        {
            MountedPercent = Scaled(a?.MountedPercent, aFactor) + Scaled(b?.MountedPercent, bFactor),
            BeastPercent = Scaled(a?.BeastPercent, aFactor) + Scaled(b?.BeastPercent, bFactor),
            Races = races,
        };
    }

    private static void AddRaces(Dictionary<string, float> sum, BonusVsRow? row, float factor)
    {
        if (row?.Races == null)
            return;
        foreach (var pair in row.Races)
            sum[pair.Key] = (sum.TryGetValue(pair.Key, out var so) ? so : 0f) + pair.Value * factor;
    }

    private static List<WeakToRow>? Weakness(List<WeakToRow>? a, List<WeakToRow>? b)
    {
        if (a == null && b == null)
            return null;
        var all = new List<WeakToRow>();
        if (a != null)
            all.AddRange(a);
        if (b != null)
            all.AddRange(b);
        return all;
    }

    private static ChanceRow? Ward(ChanceRow? a, float aFactor, ChanceRow? b, float bFactor) =>
        a == null && b == null ? null : new ChanceRow { Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor) };

    private static ShareRow? Pierce(ShareRow? a, float aFactor, ShareRow? b, float bFactor) =>
        a == null && b == null ? null : new ShareRow { Share = Scaled(a?.Share, aFactor) + Scaled(b?.Share, bFactor) };

    private static RallyAuraRow? Rally(RallyAuraRow? a, float aFactor, RallyAuraRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var useFirst = b == null || (a != null && a.MoralePerSecond > b.MoralePerSecond);
        var winner = useFirst ? a! : b!;
        return new RallyAuraRow
        {
            Radius = winner.Radius,
            MoralePerSecond = winner.MoralePerSecond * (useFirst ? aFactor : bFactor),
            Ceiling = winner.Ceiling,
        };
    }

    private static StaminaRow? Stamina(StaminaRow? a, float aFactor, StaminaRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new StaminaRow
            {
                Pool = StaminaScaled(a?.Pool, aFactor) * StaminaScaled(b?.Pool, bFactor),
                Regen = StaminaScaled(a?.Regen, aFactor) * StaminaScaled(b?.Regen, bFactor),
            };

    /// <summary>A stamina multiplier above one is a bonus and its excess is scaled by the side's factor (<c>1 + (value - 1) * factor</c>); one or below is a penalty and is taken as it is. A missing value is one.</summary>
    private static float StaminaScaled(float? value, float factor) =>
        value is > 1f ? 1f + (value.Value - 1f) * factor : value ?? 1f;

    private static MarksmanRow? MarksmanOf(MarksmanRow? a, float aFactor, MarksmanRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new MarksmanRow
            {
                ReloadPercent = Scaled(a?.ReloadPercent, aFactor) + Scaled(b?.ReloadPercent, bFactor),
                AccuracyPercent = Scaled(a?.AccuracyPercent, aFactor) + Scaled(b?.AccuracyPercent, bFactor),
                RangePercent = Scaled(a?.RangePercent, aFactor) + Scaled(b?.RangePercent, bFactor),
            };

    /// <summary>The weakness of a troop's animals (#1670 slice 3) is never scaled: a culture that has made the war machine its own has no weaker horses. The larger row stands.</summary>
    private static MountWeaknessRow? MountWeaknessOf(MountWeaknessRow? a, MountWeaknessRow? b) =>
        a == null && b == null
            ? null
            : new MountWeaknessRow { MissilePercent = Math.Max(a?.MissilePercent ?? 0f, b?.MissilePercent ?? 0f) };

    private static MightRow? MightOf(MightRow? a, float aFactor, MightRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new MightRow
            {
                MeleePercent = Scaled(a?.MeleePercent, aFactor) + Scaled(b?.MeleePercent, bFactor),
                MissilePercent = Scaled(a?.MissilePercent, aFactor) + Scaled(b?.MissilePercent, bFactor),
            };

    private static ResistRow? ResistOf(ResistRow? a, float aFactor, ResistRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new ResistRow
            {
                CutPercent = Scaled(a?.CutPercent, aFactor) + Scaled(b?.CutPercent, bFactor),
                PiercePercent = Scaled(a?.PiercePercent, aFactor) + Scaled(b?.PiercePercent, bFactor),
                BluntPercent = Scaled(a?.BluntPercent, aFactor) + Scaled(b?.BluntPercent, bFactor),
                MissilePercent = Scaled(a?.MissilePercent, aFactor) + Scaled(b?.MissilePercent, bFactor),
                KnockdownPercent = Scaled(a?.KnockdownPercent, aFactor) + Scaled(b?.KnockdownPercent, bFactor),
                KnockbackPercent = Scaled(a?.KnockbackPercent, aFactor) + Scaled(b?.KnockbackPercent, bFactor),
                DismountPercent = Scaled(a?.DismountPercent, aFactor) + Scaled(b?.DismountPercent, bFactor),
                StaggerPercent = Scaled(a?.StaggerPercent, aFactor) + Scaled(b?.StaggerPercent, bFactor),
                FearPercent = Scaled(a?.FearPercent, aFactor) + Scaled(b?.FearPercent, bFactor),
                PoisonPercent = Scaled(a?.PoisonPercent, aFactor) + Scaled(b?.PoisonPercent, bFactor),
            };

    /// <summary>The rates add, each scaled by its side's factor; the seconds are never scaled, and the longer of the two stands.</summary>
    private static PoisonRow? PoisonOf(PoisonRow? a, float aFactor, PoisonRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new PoisonRow
            {
                DamagePerSecond = Scaled(a?.DamagePerSecond, aFactor) + Scaled(b?.DamagePerSecond, bFactor),
                Seconds = Math.Max(a?.Seconds ?? 0f, b?.Seconds ?? 0f),
            };

    /// <summary>The steps and the caps of a stacking effect (#1690) add, each scaled by its side's factor; the seconds are never scaled, and the longer of the two stands.</summary>
    private static StackRow? StackOf(StackRow? a, float aFactor, StackRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new StackRow
            {
                Step = Scaled(a?.Step, aFactor) + Scaled(b?.Step, bFactor),
                Cap = Scaled(a?.Cap, aFactor) + Scaled(b?.Cap, bFactor),
                Seconds = Math.Max(a?.Seconds ?? 0f, b?.Seconds ?? 0f),
            };

    /// <summary>The chances of a stun (#1690) add, each scaled by its side's factor; the weapon classes of both sides count.</summary>
    private static StunRow? StunOf(StunRow? a, float aFactor, StunRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var classes = new List<string>();
        if (a?.WeaponClasses != null)
            classes.AddRange(a.WeaponClasses);
        if (b?.WeaponClasses != null)
            classes.AddRange(b.WeaponClasses);
        return new StunRow { Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor), WeaponClasses = classes };
    }

    /// <summary>Only the knockdown chance of a chariot's wheels (#1719) scales by the culture or tier factor; the strip geometry, speed, damage and cooldown never scale, and the second side's stand.</summary>
    private static WheelsRow? WheelsOf(WheelsRow? a, float aFactor, WheelsRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var shape = b ?? a!;
        return new WheelsRow
        {
            Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor),
            MinSpeed = shape.MinSpeed,
            Near = shape.Near,
            Far = shape.Far,
            Length = shape.Length,
            Damage = shape.Damage,
            CooldownSeconds = shape.CooldownSeconds,
        };
    }

    /// <summary>The chance, morale, fearPercent and meleePercent of unsteady (#1719) add, each scaled by its side's factor; seconds are never scaled, and the longer stands.</summary>
    private static UnsteadyRow? UnsteadyOf(UnsteadyRow? a, float aFactor, UnsteadyRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new UnsteadyRow
            {
                Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor),
                Morale = Scaled(a?.Morale, aFactor) + Scaled(b?.Morale, bFactor),
                FearPercent = Scaled(a?.FearPercent, aFactor) + Scaled(b?.FearPercent, bFactor),
                MeleePercent = Scaled(a?.MeleePercent, aFactor) + Scaled(b?.MeleePercent, bFactor),
                Seconds = Math.Max(a?.Seconds ?? 0f, b?.Seconds ?? 0f),
            };

    /// <summary>Neither field of chargeDefence is a strength, so neither scales; the second row wins when both name it.</summary>
    private static ChargeDefenceRow? ChargeDefenceOf(ChargeDefenceRow? a, ChargeDefenceRow? b) =>
        a == null && b == null
            ? null
            : new ChargeDefenceRow { ArcDegrees = (b ?? a!).ArcDegrees, MaxChargerWeight = (b ?? a!).MaxChargerWeight };

    /// <summary>Frenzy (#1727) is a health threshold, never scaled by a culture factor or tier; the second row wins when both name it.</summary>
    private static FrenzyRow? FrenzyOf(FrenzyRow? a, FrenzyRow? b) =>
        a == null && b == null
            ? null
            : new FrenzyRow { BelowHealthPercent = (b ?? a!).BelowHealthPercent };

    /// <summary>The chance, killMorale, damagePercent and swingPercent of reckless add, each scaled by its side's factor; times are never scaled and the longer stands.</summary>
    private static RecklessRow? RecklessOf(RecklessRow? a, float aFactor, RecklessRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new RecklessRow
            {
                Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor),
                KillMorale = Scaled(a?.KillMorale, aFactor) + Scaled(b?.KillMorale, bFactor),
                DamagePercent = Scaled(a?.DamagePercent, aFactor) + Scaled(b?.DamagePercent, bFactor),
                SwingPercent = Scaled(a?.SwingPercent, aFactor) + Scaled(b?.SwingPercent, bFactor),
                Seconds = Math.Max(a?.Seconds ?? 0f, b?.Seconds ?? 0f),
                KillSeconds = Math.Max(a?.KillSeconds ?? 0f, b?.KillSeconds ?? 0f),
                MaxSeconds = Math.Max(a?.MaxSeconds ?? 0f, b?.MaxSeconds ?? 0f),
                CalmSeconds = Math.Max(a?.CalmSeconds ?? 0f, b?.CalmSeconds ?? 0f),
            };

    /// <summary>Only the chance of hearten (#1760) scales by its side's factor (held to <see cref="EffectLimits.HeartenChanceMax"/> in the builder); interval, reach and shares never scale, and the second side's stand.</summary>
    private static HeartenRow? HeartenOf(HeartenRow? a, float aFactor, HeartenRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var shape = b ?? a!;
        return new HeartenRow
        {
            Chance = Scaled(a?.Chance, aFactor) + Scaled(b?.Chance, bFactor),
            IntervalSeconds = shape.IntervalSeconds,
            Reach = shape.Reach,
            OneShare = shape.OneShare,
            TwoShare = shape.TwoShare,
            AllShare = shape.AllShare,
        };
    }

    /// <summary>The percent and the chance add, each scaled by its side's factor (the builder holds the chance to one); the speeds are never scaled, and the second side's stand, as a charge's do.</summary>
    private static SetSpearRow? SetSpearOf(SetSpearRow? a, float aFactor, SetSpearRow? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var speeds = b ?? a!;
        return new SetSpearRow
        {
            MountedPercent = Scaled(a?.MountedPercent, aFactor) + Scaled(b?.MountedPercent, bFactor),
            RearChance = Scaled(a?.RearChance, aFactor) + Scaled(b?.RearChance, bFactor),
            MaxOwnSpeed = speeds.MaxOwnSpeed,
            MinClosingSpeed = speeds.MinClosingSpeed,
        };
    }

    /// <summary>The penetration and the percent add, each scaled by its side's factor; the builder holds each to its range.</summary>
    private static ReachRow? ReachOf(ReachRow? a, float aFactor, ReachRow? b, float bFactor) =>
        a == null && b == null
            ? null
            : new ReachRow
            {
                KnockbackPenetration = Scaled(a?.KnockbackPenetration, aFactor) + Scaled(b?.KnockbackPenetration, bFactor),
                NonTipPercent = Scaled(a?.NonTipPercent, aFactor) + Scaled(b?.NonTipPercent, bFactor),
            };

    /// <summary>The rows of both sides, one list: a source carries every row it was given. Each row's value, growth and cap are scaled by its side's factor.</summary>
    private static List<AuraRow>? AurasOf(List<AuraRow>? a, float aFactor, List<AuraRow>? b, float bFactor)
    {
        if (a == null && b == null)
            return null;
        var all = new List<AuraRow>();
        if (a != null)
            foreach (var row in a)
                all.Add(row.Scaled(aFactor));
        if (b != null)
            foreach (var row in b)
                all.Add(row.Scaled(bFactor));
        return all;
    }

    private static float Scaled(float? value, float factor) => (value ?? 0f) * factor;
}
