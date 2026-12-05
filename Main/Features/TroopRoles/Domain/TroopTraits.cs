using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

public sealed class ChargeImpactTrait
{
    public ChargeImpactTrait(float minSpeed, float fullSpeed, float damagePercent, float knockdownChance)
    {
        MinSpeed = minSpeed;
        FullSpeed = fullSpeed;
        DamagePercent = damagePercent;
        KnockdownChance = knockdownChance;
    }

    public float MinSpeed { get; }

    public float FullSpeed { get; }

    public float DamagePercent { get; }

    public float KnockdownChance { get; }
}

public sealed class BonusVsTrait
{
    public BonusVsTrait(float mountedPercent, IReadOnlyDictionary<int, float> racePercents, float beastPercent = 0f)
    {
        MountedPercent = mountedPercent;
        RacePercents = racePercents;
        BeastPercent = beastPercent;
    }

    public float MountedPercent { get; }

    /// <summary>Percent more damage against a victim whose function is beast. A rider, a mount and a beast are one bonus: the larger of this and <see cref="MountedPercent"/> counts.</summary>
    public float BeastPercent { get; }

    /// <summary>Percent more damage by engine race id.</summary>
    public IReadOnlyDictionary<int, float> RacePercents { get; }
}

public sealed class RallyAuraTrait
{
    public RallyAuraTrait(float radius, float moralePerSecond, float ceiling)
    {
        Radius = radius;
        MoralePerSecond = moralePerSecond;
        Ceiling = ceiling;
    }

    public float Radius { get; }

    public float MoralePerSecond { get; }

    public float Ceiling { get; }
}

/// <summary>
/// A ranged troop's reload speed and missile spread (#1649): percent faster to reload, and percent less spread and AI aim error. Since #1680 also the range
/// percent of a longbowman: how much farther out the engine's AI judges a target in range, up to his bow's speed limit (0 or more).
/// </summary>
public sealed class MarksmanTrait
{
    public MarksmanTrait(float reloadPercent, float accuracyPercent, float rangePercent)
    {
        ReloadPercent = reloadPercent;
        AccuracyPercent = accuracyPercent;
        RangePercent = rangePercent;
    }

    public float ReloadPercent { get; }

    public float AccuracyPercent { get; }

    public float RangePercent { get; }
}

public sealed class StaminaTrait
{
    public StaminaTrait(float pool, float regen)
    {
        Pool = pool;
        Regen = regen;
    }

    public float Pool { get; }

    public float Regen { get; }
}

/// <summary>The attacker's damage percent for a melee blow and for a missile; either may be below zero.</summary>
public sealed class MightTrait
{
    public MightTrait(float meleePercent, float missilePercent)
    {
        MeleePercent = meleePercent;
        MissilePercent = missilePercent;
    }

    public float MeleePercent { get; }

    public float MissilePercent { get; }
}

/// <summary>The percent less damage the victim takes from each damage type and from any missile; any may be below zero.</summary>
public sealed class ResistTrait
{
    public ResistTrait(float cutPercent, float piercePercent, float bluntPercent, float missilePercent)
    {
        CutPercent = cutPercent;
        PiercePercent = piercePercent;
        BluntPercent = bluntPercent;
        MissilePercent = missilePercent;
    }

    public float CutPercent { get; }

    public float PiercePercent { get; }

    public float BluntPercent { get; }

    public float MissilePercent { get; }
}

/// <summary>
/// The five resistances of #1652 slice 4, each a percent that is a number from <see cref="TraitValidator.ShockMin"/> to <see cref="TraitValidator.ShockMax"/>.
/// Knockdown, knock-back and dismount raise the resistance the engine reads for the victim, stagger raises the threshold under which a blow does not
/// flinch him, and fear lowers every fear drain of TAOM through <c>CareerTroopHooks.VictimFearFactor</c> and the loss when the general falls (one less the percent). Baked when the profile is built; a dynamic rule never carries one.
/// </summary>
public sealed class ShockResistTrait
{
    public ShockResistTrait(float knockdownPercent, float knockbackPercent, float dismountPercent, float staggerPercent, float fearPercent)
    {
        KnockdownPercent = knockdownPercent;
        KnockbackPercent = knockbackPercent;
        DismountPercent = dismountPercent;
        StaggerPercent = staggerPercent;
        FearPercent = fearPercent;
    }

    public float KnockdownPercent { get; }

    public float KnockbackPercent { get; }

    public float DismountPercent { get; }

    public float StaggerPercent { get; }

    public float FearPercent { get; }
}

/// <summary>Frenzy (#1727): below this share of his health limit (10 to 90 percent), the attacker's own swing breaks a block.</summary>
public sealed class FrenzyTrait
{
    public FrenzyTrait(float belowHealthPercent) => BelowHealthPercent = belowHealthPercent;

    public float BelowHealthPercent { get; }
}

/// <summary>What a troop's role, culture, race and override come to. Immutable once built, so any thread may read one.</summary>
public sealed class TroopTraits
{
    public static readonly TroopTraits None = new TroopTraits();

    public ChargeImpactTrait? Charge { get; init; }

    public BonusVsTrait? BonusVs { get; init; }

    public WeakToRule[] WeakTo { get; init; } = Array.Empty<WeakToRule>();

    public float MissileWardChance { get; init; }

    public float ArmorPiercingShare { get; init; }

    public RallyAuraTrait? Rally { get; init; }

    public StaminaTrait? Stamina { get; init; }

    public MarksmanTrait? Marksman { get; init; }

    /// <summary>The ram (#1670 slice 3): percent more damage on the horse charge of the troop's mount, zero for nearly every troop. Read on the damage hook's horse charge branch alone, so it is no attacker trait.</summary>
    public float RamChargePercent { get; init; }

    /// <summary>The weakness of the troop's animals (#1670 slice 3): percent more damage a missile does to his mount, zero for nearly every troop. Read when the mount is hit, so it is no victim trait of his own.</summary>
    public float MountWeaknessPercent { get; init; }

    /// <summary>The shield break (#1675): percent more damage a melee blow of the troop does to the shield that blocks it, zero for most troops. Read where the engine asks for shield damage, so it is no attacker trait of a blow that wounds.</summary>
    public float ShieldBreakPercent { get; init; }

    /// <summary>The bleed a melee hit leaves (#1690); null for nearly every troop. Read by the hit hook, never by the damage hook.</summary>
    public StackTrait? Bleed { get; init; }

    /// <summary>The bleed a piercing melee hit or a wounding missile leaves (#1690); null for nearly every troop. Read by the hit hook, never by the damage hook.</summary>
    public StackTrait? Puncture { get; init; }

    /// <summary>The armour a melee hit or a wounding missile takes from the man hit (#1690, #1719); null for most troops. Read by the hit hook; what the man lost is read for every attacker, whatever his traits.</summary>
    public StackTrait? Sunder { get; init; }

    /// <summary>The chance of a blow to knock a man on foot down (#1690); null for most troops. Read where the engine decides a knockdown.</summary>
    public StunTrait? Stun { get; init; }

    /// <summary>The morale a missile drains from the man it hits or whose shield stops it (#1690); null for every troop that does not shoot. Read by the hit hook.</summary>
    public StackTrait? Suppress { get; init; }

    /// <summary>The morale a melee hit drains from the man hit (#1690); null for every troop but the orc races. Read by the hit hook.</summary>
    public StackTrait? Demoralize { get; init; }

    /// <summary>The speed a hit on a rider or his mount takes from the mount (#1690 slice 3); null for every troop but spearmen, pikemen and skirmishers. Read by the hit hook; what the mount lost is read by its stat pass.</summary>
    public StackTrait? Slow { get; init; }

    /// <summary>The wheel knockdown sweep of a war machine (#1719); null for every troop but charioteers and machinery. Read at agent spawn by the wheel runner.</summary>
    public WheelsTrait? Wheels { get; init; }

    /// <summary>A rider's chance to shake a man on foot on a wounding horse charge or saddle melee blow (#1719); null for foot troops. Read by the hit hook, never by the damage hook.</summary>
    public UnsteadyTrait? Unsteady { get; init; }

    /// <summary>A shield wall's defence against a frontal horse charge; null for every troop without the trait.</summary>
    public ChargeDefenceTrait? ChargeDefence { get; init; }

    /// <summary>Terror (#1720): percent more morale the dead man's comrades lose when this soldier kills him, zero for nearly every troop. Read on the death morale hook alone.</summary>
    public float TerrorPercent { get; init; }

    /// <summary>True when a row gave the troop <c>fearless</c>: active only while role effects are live.</summary>
    public bool Fearless { get; init; }

    /// <summary>Reckless kill morale gain and rage parameters for a fearless beast; null for nearly every troop.</summary>
    public RecklessTrait? Reckless { get; init; }

    /// <summary>Hearten (#1760): a leader's periodic chance to cleanse bad role effects from his formation or side; null for nearly every troop.</summary>
    public HeartenTrait? Hearten { get; init; }

    public MightTrait? Might { get; init; }

    public ResistTrait? Resist { get; init; }

    /// <summary>The knock, stagger and fear resistances (#1652 slice 4); null for nearly every troop, which is how a hook skips them with one test. Kept apart from <see cref="Resist"/> so a troop that has only these never enters the damage path.</summary>
    public ShockResistTrait? ShockResist { get; init; }

    /// <summary>The attacker's poisoned missiles (#1652 slice 9), as a non-stacking stack trait (<c>Step == Cap</c>); null for nearly every troop. Read by the hit hook, never by the damage hook.</summary>
    public StackTrait? Poison { get; init; }

    /// <summary>The attacker's poisoned melee strikes and spider bites, as a non-stacking stack trait (<c>Step == Cap</c>); null for nearly every troop. Read by the hit and bite hooks, never by the damage hook.</summary>
    public StackTrait? PoisonBlade { get; init; }

    /// <summary>The victim's poison resistance percent (#1652 slice 9), baked: below zero is a weakness, zero for nearly every troop. Read by the poison tick.</summary>
    public float PoisonPercent { get; init; }

    /// <summary>A still spearman's bonus against a charging rider or mount and his chance to rear the mount (#1652 slice 10); null for nearly every troop.</summary>
    public SetSpearTrait? SetSpear { get; init; }

    /// <summary>A polearm thrust's knock-back penetration and its non-tip softening (#1652 slice 10); null for nearly every troop.</summary>
    public ReachTrait? Reach { get; init; }

    /// <summary>The aura rows of the data (#1652 slice 7), built; empty for nearly every troop.</summary>
    public AuraTrait[] Auras { get; init; } = Array.Empty<AuraTrait>();

    /// <summary>
    /// What a source pulses (#1652 slice 7): the rally trait folded in first as a morale aura with no growth, then <see cref="Auras"/>. Empty for a troop that is
    /// no source, which is how the registration skips him with one length test.
    /// </summary>
    public AuraTrait[] SourceAuras { get; init; } = Array.Empty<AuraTrait>();

    /// <summary>True when a row gave the troop <c>holdNerve</c> unconditionally: his morale never makes him panic.</summary>
    public bool HoldsNerve { get; init; }

    /// <summary>True when a row gave the troop <c>holdBlock</c> unconditionally: on foot, no man's swing breaks his block.</summary>
    public bool HoldsBlock { get; init; }

    /// <summary>Frenzy (#1727): below this share of his health limit, his own swing breaks a block; null for nearly every troop.</summary>
    public FrenzyTrait? Frenzy { get; init; }

    /// <summary>
    /// The conditional entries with a dynamic key whose static keys held when the profile was resolved (#1652 slice 3), in the order the rows
    /// were read. Empty for nearly every troop, which is how a hook path skips all dynamic work with one length test.
    /// </summary>
    public DynamicRule[] DynamicRules { get; init; } = Array.Empty<DynamicRule>();

    /// <summary>True when the profile has a dynamic rule; the hooks read the inputs of a rule only then.</summary>
    public bool HasDynamic => DynamicRules.Length > 0;

    /// <summary>True when the damage arithmetic has something of the attacker's to apply. A set spear is one; a reach is only when it softens the non-tip thrust, because its penetration is read by the knock-back seam alone.</summary>
    public bool HasAttackerTraits => Charge != null || BonusVs != null || ArmorPiercingShare > 0f || Might != null || SetSpear != null || (Reach != null && Reach.NonTipPercent > 0f) || (HasDynamic && AnyRule(MightRules));

    public bool HasVictimTraits => WeakTo.Length > 0 || MissileWardChance > 0f || Resist != null || (HasDynamic && AnyRule(ResistRules));

    public bool HasRally => Rally != null;

    public bool HasAuras => Auras.Length > 0;

    /// <summary>True when the troop pulses anything: a rally that reaches somewhere, or an aura.</summary>
    public bool HasAuraSource => SourceAuras.Length > 0;

    public bool HasStamina => Stamina != null;

    /// <summary>True when his missiles poison. Not an attacker trait of the damage path: <see cref="HasAttackerTraits"/> ignores it, so a poisoner enters no damage arithmetic.</summary>
    public bool HasPoison => Poison != null;

    /// <summary>True when a melee hit of his leaves something on the man hit or on his mount (#1690). Not an attacker trait of the damage path, like the poison.</summary>
    public bool HasMeleeEffect => Bleed != null || Puncture != null || Sunder != null || Demoralize != null || Slow != null || Unsteady != null || PoisonBlade != null;

    /// <summary>True when the troop can hold his nerve: unconditionally, or while a dynamic rule holds.</summary>
    public bool CanHoldNerve => HoldsNerve || (HasDynamic && AnyRule(NerveRules));

    /// <summary>True when the troop can hold his block: unconditionally, or while a dynamic rule holds.</summary>
    public bool CanHoldBlock => HoldsBlock || (HasDynamic && AnyRule(BlockRules));

    /// <summary>The inputs the profile's dynamic rules read, so a hook reads no more than that. None without a rule.</summary>
    public DynamicNeeds DynamicNeeds
    {
        get
        {
            var needs = DynamicNeeds.None;
            for (var i = 0; i < DynamicRules.Length; i++)
                needs |= DynamicRules[i].Condition.Needs;
            return needs;
        }
    }

    /// <summary>True when no trait does anything; <see cref="TroopTraitsBuilder"/> then returns <see cref="None"/>.</summary>
    public bool IsEmpty => !(HasAttackerTraits || HasVictimTraits || HasRally || HasAuras || HasStamina || HoldsNerve || HoldsBlock || Frenzy != null || HasDynamic || ShockResist != null || HasPoison || PoisonPercent != 0f || Reach != null || Marksman != null
        || RamChargePercent > 0f || MountWeaknessPercent > 0f || ShieldBreakPercent > 0f || HasMeleeEffect || Stun != null || Suppress != null || Wheels != null || ChargeDefence != null || TerrorPercent > 0f || Fearless || Reckless != null || Hearten != null);

    private static readonly Func<DynamicRule, bool> MightRules = rule => rule.Might != null;

    private static readonly Func<DynamicRule, bool> ResistRules = rule => rule.Resist != null;

    private static readonly Func<DynamicRule, bool> NerveRules = rule => rule.HoldNerve;

    private static readonly Func<DynamicRule, bool> BlockRules = rule => rule.HoldBlock;

    private bool AnyRule(Func<DynamicRule, bool> test)
    {
        for (var i = 0; i < DynamicRules.Length; i++)
            if (test(DynamicRules[i]))
                return true;
        return false;
    }
}
