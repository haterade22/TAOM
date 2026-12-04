using System;
using System.Collections.Generic;
using TAOM.Core.Validation;
using TAOM.Features.RaceAbilities.Domain;

namespace TAOM.Features.RaceAbilities;

/// <summary>
/// Pure trigger evaluation, effect scaling and combat/morale arithmetic shared by Hero Abilities, Hero Auras,
/// the Long Defeat and the six model hooks (ADR-007). Engine floats can arrive as NaN, so every gate fails
/// closed and arithmetic hands its input back unchanged when the result would not be finite.
/// </summary>
public sealed class RaceAbilityService
{
    public const float CavalryClosingSpeed = 3f;

    public static bool TookDamage(float lastHealth, float health) => lastHealth >= 0f && health < lastHealth;

    public bool IsOffCooldown(float? lastFiredAt, float now, float cooldownSeconds)
    {
        if (!lastFiredAt.HasValue)
            return FiniteFloatValidator.IsFinite(now);
        var elapsed = now - lastFiredAt.Value;
        return FiniteFloatValidator.IsFinite(elapsed) && elapsed >= cooldownSeconds;
    }

    public RaceAbilityTriggerKind? FiringTrigger(RaceAbilityProfile profile, RaceAbilitySenses senses)
    {
        if (profile.Requires.Count == 0 && profile.AnyOf.Count == 0)
            return null;
        foreach (var trigger in profile.Requires)
            if (!Holds(trigger, senses))
                return null;
        if (profile.AnyOf.Count == 0)
            return profile.Requires[0].ParsedKind;
        foreach (var trigger in profile.AnyOf)
            if (Holds(trigger, senses))
                return trigger.ParsedKind;
        return null;
    }

    private static bool Holds(RaceAbilityTrigger trigger, RaceAbilitySenses senses)
    {
        switch (trigger.ParsedKind)
        {
            case RaceAbilityTriggerKind.Always:
                return true;
            case RaceAbilityTriggerKind.EnemyWithin:
                return CountEnemies(senses, trigger.Range, woundedBelow: null, closingOnly: false) >= 1;
            case RaceAbilityTriggerKind.EnemiesWithin:
                return CountEnemies(senses, trigger.Range, woundedBelow: null, closingOnly: false) >= trigger.Count;
            case RaceAbilityTriggerKind.NoEnemyWithin:
                return CountEnemies(senses, trigger.Range, woundedBelow: null, closingOnly: false) == 0;
            case RaceAbilityTriggerKind.HealthBelow:
                return senses.HealthFraction <= trigger.Fraction;
            case RaceAbilityTriggerKind.MoraleBelow:
                return senses.Morale >= 0f && senses.Morale <= trigger.Fraction * 100f;
            case RaceAbilityTriggerKind.TookDamage:
                return senses.TookDamage;
            case RaceAbilityTriggerKind.Mounted:
                return senses.Mounted;
            case RaceAbilityTriggerKind.WoundedEnemyWithin:
                return CountEnemies(senses, trigger.Range, trigger.Fraction, closingOnly: false) >= 1;
            case RaceAbilityTriggerKind.CavalryClosing:
                return CountEnemies(senses, trigger.Range, woundedBelow: null, closingOnly: true) >= 1;
            case RaceAbilityTriggerKind.RangedTargetWithin:
                return senses.WieldsRanged && CountEnemies(senses, trigger.Range, woundedBelow: null, closingOnly: false) >= 1;
            default:
                return false;
        }
    }

    private static int CountEnemies(RaceAbilitySenses senses, float range, float? woundedBelow, bool closingOnly)
    {
        var count = 0;
        foreach (var enemy in senses.Enemies)
        {
            if (!(enemy.Distance <= range))
                continue;
            if (closingOnly && !enemy.CavalryClosing)
                continue;
            if (woundedBelow.HasValue && !(enemy.HealthFraction <= woundedBelow.Value))
                continue;
            count++;
        }
        return count;
    }

    public RaceAbilityScanPlan PlanScan(RaceAbilityProfile profile, RaceAbilitySenses self)
    {
        foreach (var trigger in profile.Requires)
            if (!CanStillHold(trigger, self))
                return default;
        if (profile.AnyOf.Count > 0)
        {
            var any = false;
            foreach (var trigger in profile.AnyOf)
                any |= CanStillHold(trigger, self);
            if (!any)
                return default;
        }

        float enemy = 0f, closing = 0f;
        Widen(profile.Requires, self, ref enemy, ref closing);
        Widen(profile.AnyOf, self, ref enemy, ref closing);
        return new RaceAbilityScanPlan(enemy, closing);
    }

    private static void Widen(List<RaceAbilityTrigger> triggers, RaceAbilitySenses self, ref float enemy, ref float closing)
    {
        foreach (var trigger in triggers)
        {
            if (!CanStillHold(trigger, self))
                continue;
            switch (trigger.ParsedKind)
            {
                case RaceAbilityTriggerKind.EnemyWithin:
                case RaceAbilityTriggerKind.EnemiesWithin:
                case RaceAbilityTriggerKind.NoEnemyWithin:
                case RaceAbilityTriggerKind.WoundedEnemyWithin:
                case RaceAbilityTriggerKind.RangedTargetWithin:
                    enemy = Math.Max(enemy, trigger.Range);
                    break;
                case RaceAbilityTriggerKind.CavalryClosing:
                    enemy = Math.Max(enemy, trigger.Range);
                    closing = Math.Max(closing, trigger.Range);
                    break;
            }
        }
    }

    private static bool CanStillHold(RaceAbilityTrigger trigger, RaceAbilitySenses self) => trigger.ParsedKind switch
    {
        RaceAbilityTriggerKind.Always or RaceAbilityTriggerKind.HealthBelow or RaceAbilityTriggerKind.MoraleBelow
            or RaceAbilityTriggerKind.TookDamage or RaceAbilityTriggerKind.Mounted
            => Holds(trigger, self),
        RaceAbilityTriggerKind.RangedTargetWithin => self.WieldsRanged,
        _ => true,
    };

    public bool IsClosing(float offsetX, float offsetY, float velocityX, float velocityY)
    {
        var length = (float)Math.Sqrt(offsetX * offsetX + offsetY * offsetY);
        if (!(length > 0.001f))
            return false;
        var closing = (offsetX * velocityX + offsetY * velocityY) / length;
        return closing > CavalryClosingSpeed;
    }

    public RaceAbilityEffects Scale(RaceAbilityEffects effects, float factor)
    {
        if (!FiniteFloatValidator.IsFinite(factor) || !(factor > 0f))
            factor = 1f;
        return new RaceAbilityEffects
        {
            MoveSpeedPercent = Percent(effects.MoveSpeedPercent, factor, 300f),
            AccelerationPercent = Percent(effects.AccelerationPercent, factor, 300f),
            SwingSpeedPercent = Percent(effects.SwingSpeedPercent, factor, 300f),
            DrawSpeedPercent = Percent(effects.DrawSpeedPercent, factor, 300f),
            ReloadSpeedPercent = Percent(effects.ReloadSpeedPercent, factor, 300f),
            MissileSpeedPercent = Percent(effects.MissileSpeedPercent, factor, 300f),
            MountSpeedPercent = Percent(effects.MountSpeedPercent, factor, 300f),
            MeleeDamagePercent = Percent(effects.MeleeDamagePercent, factor, 300f),
            RangedDamagePercent = Percent(effects.RangedDamagePercent, factor, 300f),
            DamageReductionPercent = Math.Min(90f, Math.Max(0f, effects.DamageReductionPercent * factor)),
            MissileDamageReductionPercent = Math.Min(90f, Math.Max(0f, effects.MissileDamageReductionPercent * factor)),
            KnockdownResistancePercent = Percent(effects.KnockdownResistancePercent, factor, 1000f),
            KnockbackResistancePercent = Percent(effects.KnockbackResistancePercent, factor, 1000f),
            DismountResistancePercent = Percent(effects.DismountResistancePercent, factor, 1000f),
            BlockAbilityPercent = Percent(effects.BlockAbilityPercent, factor, 300f),
            ParryAbilityPercent = Percent(effects.ParryAbilityPercent, factor, 300f),
            AttackEagernessPercent = Percent(effects.AttackEagernessPercent, factor, 300f),
            AimErrorPercent = Percent(effects.AimErrorPercent, factor, 300f),
            ShrugOffBlows = effects.ShrugOffBlows,
            MoraleFloor = effects.MoraleFloor,
        };
    }

    private static float Percent(float value, float factor, float max) => Math.Min(max, Math.Max(-95f, value * factor));

    public float AmplifyHit(float damage, RaceAbilityEffects? attacker, bool isMissile, bool isHorseCharge, bool isFallDamage) =>
        attacker == null || isHorseCharge || isFallDamage
            ? damage
            : Times(damage, isMissile ? attacker.RangedDamagePercent : attacker.MeleeDamagePercent);

    public float Reduce(float damage, RaceAbilityEffects? victim, bool victimIsMount, bool isFallDamage, bool isMissile) =>
        victim == null || victimIsMount || isFallDamage
            ? damage
            : Times(damage, -Math.Min(90f, victim.DamageReductionPercent + (isMissile ? victim.MissileDamageReductionPercent : 0f)));

    public float ScaleResistance(float baseResistance, float percent) => Times(baseResistance, percent);

    public float MoraleTopUp(float morale, float floor) =>
        floor > 0f && morale < floor ? floor - morale : 0f;

    public bool HoldsNerve(RaceAbilityEffects? effects) => effects != null && effects.MoraleFloor > 0f;

    public static float Times(float value, float percent) =>
        percent == 0f ? value : Finite(value * (1f + percent / 100f), value);

    public static float Over(float value, float percent) =>
        percent == 0f ? value : Finite(value / (1f + percent / 100f), value);

    public static float Chance(float value, float percent)
    {
        var result = Times(value, percent);
        return FiniteFloatValidator.IsFinite(result) ? Math.Min(1f, Math.Max(0f, result)) : result;
    }

    private static float Finite(float result, float fallback) =>
        FiniteFloatValidator.IsFinite(result) ? result : fallback;
}
