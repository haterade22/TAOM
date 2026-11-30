using TAOM.Core.Validation;

namespace TAOM.Features.WeaponChoice;

/// <summary>The kind of mission, as the favour rule reads it.</summary>
public enum BattleKind : byte
{
    /// <summary>Not a field battle, siege or sally-out: the rule changes nothing.</summary>
    None = 0,
    Field,

    /// <summary>A siege or a sally-out.</summary>
    Siege,
}

/// <summary>The three numbers of the favour rule (MCM sliders, docs/features/weapon-choice.md). Immutable.</summary>
public readonly struct WeaponChoiceTuning
{
    public const float DefaultSkillFavor = 1.3f;
    public const float DefaultSiegePolearmFavor = 0.5f;
    public const float DefaultChargePolearmFavor = 3f;

    public WeaponChoiceTuning(float skillFavor, float siegePolearmFavor, float chargePolearmFavor)
    {
        SkillFavor = skillFavor;
        SiegePolearmFavor = siegePolearmFavor;
        ChargePolearmFavor = chargePolearmFavor;
    }

    /// <summary>Field battle: the polearm favour of a soldier better with his polearm; its inverse when he is better with his sidearm.</summary>
    public float SkillFavor { get; }

    /// <summary>Siege and sally-out: the polearm favour, at most 1.</summary>
    public float SiegePolearmFavor { get; }

    /// <summary>Field battle: the polearm favour while enemy cavalry rides at the soldier's formation.</summary>
    public float ChargePolearmFavor { get; }

    public static WeaponChoiceTuning Default => new(DefaultSkillFavor, DefaultSiegePolearmFavor, DefaultChargePolearmFavor);
}

/// <summary>
/// The polearm favour of a foot soldier who carries a polearm and a one or two handed weapon
/// (#1666). The engine's chooser compares <c>best polearm score x polearm favour</c> with
/// <c>best melee score x melee favour</c> and multiplies with no clamp (native, RVA 0x69D9D0 in the
/// v1.5.7 client), so only this one value is written and the melee and ranged favours stay 1: an
/// archer's bow against his sword is not this rule's business. A favour near zero is refused: when
/// every weighted score falls under 0.01 the engine sheathes the weapon.
/// Pure: a number that is not finite or outside its range has no effect.
/// </summary>
public static class WeaponFavorRules
{
    /// <summary>The lowest favour the rule writes.</summary>
    public const float MinFavor = 0.1f;

    /// <summary>The highest favour the rule writes (HorseStandTunables.MaxPolearmFavor is the same 4).</summary>
    public const float MaxFavor = 4f;

    public const float MaxSkillFavor = 3f;

    /// <param name="current">The favour already written for this update (1, or the standing wall's).</param>
    /// <param name="dualCarrier">An AI human on foot who carries a polearm and a one or two handed weapon.</param>
    /// <param name="charged">Enemy cavalry rides at his formation now.</param>
    public static float PolearmFavor(float current, BattleKind kind, bool dualCarrier, bool charged,
        int polearmSkill, int meleeSkill, in WeaponChoiceTuning tuning, bool situationEnabled, bool chargeEnabled)
    {
        if (!dualCarrier || kind == BattleKind.None || !FiniteFloatValidator.IsFinite(current))
            return current;
        var raised = current > 1f;
        var skillValid = situationEnabled && FiniteFloatValidator.IsFiniteInRange(tuning.SkillFavor, 1f, MaxSkillFavor);
        if (kind == BattleKind.Field && charged && chargeEnabled
            && FiniteFloatValidator.IsFiniteInRange(tuning.ChargePolearmFavor, 1f, MaxFavor))
        {
            var floor = skillValid && polearmSkill > meleeSkill && tuning.SkillFavor > current ? tuning.SkillFavor : current;
            return floor > tuning.ChargePolearmFavor ? floor : tuning.ChargePolearmFavor;
        }
        if (!situationEnabled || raised)
            return current;
        if (kind == BattleKind.Siege)
            return FiniteFloatValidator.IsFiniteInRange(tuning.SiegePolearmFavor, MinFavor, 1f) ? tuning.SiegePolearmFavor : current;
        if (!skillValid || polearmSkill == meleeSkill)
            return current;
        return polearmSkill > meleeSkill ? tuning.SkillFavor : 1f / tuning.SkillFavor;
    }

    /// <summary>
    /// True for the kit the rule acts on: a polearm and a one or two handed weapon, and no bow or
    /// crossbow. An archer is left to the engine: a raised polearm favour would also compete with
    /// his bow, whose score this rule cannot see.
    /// </summary>
    public static bool IsDualCarrier(CarriedKind slot0, CarriedKind slot1, CarriedKind slot2, CarriedKind slot3)
    {
        var polearm = false;
        var sidearm = false;
        for (var i = 0; i < 4; i++)
        {
            var kind = i == 0 ? slot0 : i == 1 ? slot1 : i == 2 ? slot2 : slot3;
            if (kind == CarriedKind.Launcher)
                return false;
            polearm |= kind == CarriedKind.Polearm || kind == CarriedKind.PolearmNoShield;
            sidearm |= kind == CarriedKind.OtherMelee;
        }
        return polearm && sidearm;
    }
}
