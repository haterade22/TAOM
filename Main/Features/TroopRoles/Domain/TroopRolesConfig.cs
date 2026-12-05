using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>charge impact: melee damage and knockdown chance grow from MinSpeed to FullSpeed, the attacker's own speed in metres a second.</summary>
public sealed class ChargeImpactRow
{
    public float MinSpeed { get; set; }

    public float FullSpeed { get; set; }

    public float DamagePercent { get; set; }

    public float KnockdownChance { get; set; }
}

/// <summary>Percent more damage against a rider or a mount, and against the races named here (race names, turned into ids on first use).</summary>
public sealed class BonusVsRow
{
    public float MountedPercent { get; set; }

    public float BeastPercent { get; set; }

    public Dictionary<string, float>? Races { get; set; }
}

/// <summary>Percent more damage taken from the named weapon classes (WeaponClass names).</summary>
public sealed class WeakToRow
{
    public List<string>? WeaponClasses { get; set; }

    public bool ThrustOnly { get; set; }

    public float Percent { get; set; }
}

/// <summary>missileWard: the chance to ignore a missile while a shield is in the hand.</summary>
public sealed class ChanceRow
{
    public float Chance { get; set; }
}

/// <summary>armorPiercing: the share of the victim's armour ignored.</summary>
public sealed class ShareRow
{
    public float Share { get; set; }
}

public sealed class RallyAuraRow
{
    public float Radius { get; set; }

    public float MoralePerSecond { get; set; }

    public float Ceiling { get; set; }
}

/// <summary>Multipliers on a soldier's stamina pool and regeneration; a missing one is one.</summary>
public sealed class StaminaRow
{
    public float Pool { get; set; } = 1f;

    public float Regen { get; set; } = 1f;
}

/// <summary>might: percent more (or, below zero, less) damage for the attacker's melee blows and for his missiles.</summary>
public sealed class MightRow
{
    public float MeleePercent { get; set; }

    public float MissilePercent { get; set; }
}

/// <summary>
/// resist: percent less (or, below zero, more) damage the victim takes from a damage type, and from any missile. A missile takes its
/// type's percent and the missile percent, one after the other. Since #1652 slice 4 the row also holds five resistances to the engine's
/// knock decisions, to stagger and to fear: a percent raises the resistance (or, for fear, lowers the drain) and below zero lowers it.
/// The last three of those belong to a race in other files, so a races row may not carry them (<see cref="TraitValidator"/>).
/// </summary>
public sealed class ResistRow
{
    public float CutPercent { get; set; }

    public float PiercePercent { get; set; }

    public float BluntPercent { get; set; }

    public float MissilePercent { get; set; }

    /// <summary>Percent more resistance to a knockdown (the value the engine multiplies by max health). Race-level: combat_mechanics_config.json.</summary>
    public float KnockdownPercent { get; set; }

    /// <summary>Percent more resistance to a knock-back.</summary>
    public float KnockbackPercent { get; set; }

    /// <summary>Percent more resistance to being dismounted.</summary>
    public float DismountPercent { get; set; }

    /// <summary>Percent more stagger threshold: the damage a blow may do without flinching him. Race-level: combat_mechanics_config.json.</summary>
    public float StaggerPercent { get; set; }

    /// <summary>Percent less of the poison a poisoned missile gives him (#1652 slice 9), from -300 to 90 like the damage percents. Baked: a dynamic entry may not carry it. A races row may, because no other file owns it.</summary>
    public float PoisonPercent { get; set; }

    /// <summary>Percent less of the dread aura's drain, of the drain that suppress and demoralize leave, and of the morale lost when the side's general falls (sway). Race-level: dread_aura_config.json.</summary>
    public float FearPercent { get; set; }
}

/// <summary>poison (#1652 slice 9): a missile of the attacker's that hits and does damage poisons the victim for <see cref="Seconds"/>, who loses <see cref="DamagePerSecond"/> health a second, never below one.</summary>
public sealed class PoisonRow
{
    public float DamagePerSecond { get; set; }

    public float Seconds { get; set; }
}

/// <summary>
/// setSpear (#1652 slice 10): a still spearman's polearm thrust against a charging rider or mount does <see cref="MountedPercent"/> more damage, and it may make the
/// mount rear with <see cref="RearChance"/>. He is still under <see cref="MaxOwnSpeed"/> and the target closes at <see cref="MinClosingSpeed"/> or more, both in
/// metres a second. The chance is declared first: the completeness tests fill a row's floats with 1, 2, 3 and 4 in declaration order, and a chance is at most one.
/// </summary>
public sealed class SetSpearRow
{
    public float RearChance { get; set; }

    public float MountedPercent { get; set; }

    public float MaxOwnSpeed { get; set; } = SpearLimits.DefaultMaxOwnSpeed;

    public float MinClosingSpeed { get; set; } = SpearLimits.DefaultMinClosingSpeed;
}

/// <summary>
/// reach (#1652 slice 10): a polearm thrust that hit with the tip adds <see cref="KnockbackPenetration"/> to the engine's knock-back penetration (0 to 1, a share of the
/// victim's maximum health), and one that missed with the tip does <see cref="NonTipPercent"/> more damage (100 turns the engine's 0.15 into 0.30).
/// </summary>
public sealed class ReachRow
{
    public float KnockbackPenetration { get; set; }

    public float NonTipPercent { get; set; }
}

/// <summary>
/// marksman (#1649): percent faster reload (below zero, slower) and percent less missile spread and AI aim error (below zero, more). Since #1680 also
/// <see cref="RangePercent"/>: the percent the engine's AI missile range grows by until the bow's own speed limits it; the shot itself is not changed
/// (<see cref="MarksmanMath"/>). A bonus only, 0 to 50, and only with a ranged weapon in hand. Baked only.
/// </summary>
public sealed class MarksmanRow
{
    public float ReloadPercent { get; set; }

    public float AccuracyPercent { get; set; }

    public float RangePercent { get; set; }
}

/// <summary>ramCharge (#1670 slice 3): percent more damage on the horse charge of the troop's war machine mount (review L5-1: a mount that is no war machine item gets none). Scaled by the culture factor, as every percent is.</summary>
public sealed class RamChargeRow
{
    public float DamagePercent { get; set; }
}

/// <summary>mountWeakness (#1670 slice 3): percent more damage any missile does to the troop's war machine mount (review L5-1: a mount that is no war machine item gets none). Never scaled; where two rows name it, the larger stands.</summary>
public sealed class MountWeaknessRow
{
    public float MissilePercent { get; set; }
}

/// <summary>shieldBreak (#1675): percent more damage a melee blow of the troop does to the shield that blocks it. Scaled by the culture factor and the tier as the other bonuses are; two rows add.</summary>
public sealed class ShieldBreakRow
{
    public float DamagePercent { get; set; }
}

/// <summary>terror (#1720): percent more morale the dead man's comrades lose when a soldier with this trait kills him. Scaled by the culture factor and the tier; two rows add.</summary>
public sealed class TerrorRow
{
    public float Percent { get; set; }
}

/// <summary>
/// bleed, puncture, sunder, suppress, demoralize and slow (#1690): an effect of the troop's hits that stacks on the victim, or for a slow on his mount. A hit adds <see cref="Step"/> up to <see cref="Cap"/> and keeps the stack for
/// <see cref="Seconds"/>. The unit of the first two is the effect's: health a second for a bleed or a puncture, percent of armour for a sunder, morale a second for a suppress and a demoralize, percent of speed for a slow. Both are scaled, the seconds never.
/// </summary>
public sealed class StackRow
{
    public float Step { get; set; }

    public float Cap { get; set; }

    public float Seconds { get; set; }
}

/// <summary>stun (#1690): the chance, 0 to 1, that a melee blow of the troop with one of the named weapon classes knocks a man on foot down. The merged chance is held to <see cref="EffectLimits.StunChanceMax"/>.</summary>
public sealed class StunRow
{
    public float Chance { get; set; }

    public List<string>? WeaponClasses { get; set; }
}

/// <summary>
/// wheels (#1719): a war machine's wheel sweep while driving forward. Only <see cref="Chance"/> scales by the culture or tier factor (the builder holds the sum to
/// <see cref="EffectLimits.WheelsChanceMax"/>). <see cref="Chance"/>, <see cref="Near"/> and <see cref="Far"/> are declared first so ascending test fills (1, 2, 3, ...) stay valid.
/// </summary>
public sealed class WheelsRow
{
    public float Chance { get; set; }

    public float Near { get; set; }

    public float Far { get; set; }

    public float Length { get; set; }

    public float MinSpeed { get; set; }

    public float Damage { get; set; }

    public float CooldownSeconds { get; set; }
}

/// <summary>
/// unsteady (#1719): a rider's chance on a horse charge or saddle melee blow to shake a man on foot. Chance is declared first so
/// reflection completeness tests assign 1 to it; the merged values are held to <see cref="EffectLimits"/>.
/// </summary>
public sealed class UnsteadyRow
{
    public float Chance { get; set; }

    public float Morale { get; set; }

    public float FearPercent { get; set; }

    public float MeleePercent { get; set; }

    public float Seconds { get; set; }
}

/// <summary>chargeDefence: a shield wall holding against a frontal horse charge up to <see cref="MaxChargerWeight"/> inside <see cref="ArcDegrees"/>.</summary>
public sealed class ChargeDefenceRow
{
    public float ArcDegrees { get; set; }

    public float MaxChargerWeight { get; set; }
}

/// <summary>
/// reckless: a beast's kill morale gain and rage trigger. Properties are ordered so ascending reflection test fills (1, 2, 3, ...) stay within limits and keep maxSeconds at or above seconds.
/// </summary>
public sealed class RecklessRow
{
    public float Chance { get; set; }

    public float KillSeconds { get; set; }

    public float Seconds { get; set; }

    public float MaxSeconds { get; set; }

    public float DamagePercent { get; set; }

    public float SwingPercent { get; set; }

    public float KillMorale { get; set; }

    public float CalmSeconds { get; set; }
}

/// <summary>frenzy (#1727): below this percent of his health limit (10 to 90), the attacker's own swing breaks a block. Static rows only, never scaled.</summary>
public sealed class FrenzyRow
{
    public float BelowHealthPercent { get; set; }
}

/// <summary>hearten (#1760): a leader's periodic chance to cleanse bad role effects from his formation or side. Only <see cref="Chance"/> scales by a culture factor, held to <see cref="EffectLimits.HeartenChanceMax"/>.</summary>
public sealed class HeartenRow
{
    public float Chance { get; set; }

    public float IntervalSeconds { get; set; }

    public string? Reach { get; set; }

    public float OneShare { get; set; }

    public float TwoShare { get; set; }

    public float AllShare { get; set; }
}

/// <summary>The traits one row names. A trait the row does not name is null, which is what lets an override replace by name.</summary>
public sealed class TraitSet
{
    public ChargeImpactRow? ChargeImpact { get; set; }

    public BonusVsRow? BonusVs { get; set; }

    public List<WeakToRow>? WeakTo { get; set; }

    public ChanceRow? MissileWard { get; set; }

    public ShareRow? ArmorPiercing { get; set; }

    public RallyAuraRow? RallyAura { get; set; }

    public StaminaRow? Stamina { get; set; }

    public MightRow? Might { get; set; }

    public ResistRow? Resist { get; set; }

    /// <summary>holdNerve: the troop never panics from morale. Null when the row does not name it, so an override can replace it by name.</summary>
    public bool? HoldNerve { get; set; }

    /// <summary>holdBlock (#1727): on foot, the troop keeps his block against a man's crush-through swing; trolls and listed monsters still break it. Allowed in static and dynamic rows.</summary>
    public bool? HoldBlock { get; set; }

    /// <summary>frenzy (#1727): below this share of his health limit, the attacker's own swing breaks a block. Static rows only, never scaled.</summary>
    public FrenzyRow? Frenzy { get; set; }

    /// <summary>auras (#1652 slice 7): a list of aura rows, so one source carries several. Null when the row names none; an override that names it replaces the list whole.</summary>
    public List<AuraRow>? Auras { get; set; }

    /// <summary>poison (#1652 slice 9): the attacker's poisoned missiles. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public PoisonRow? Poison { get; set; }

    /// <summary>poisonBlade: the attacker's poisoned melee strikes and spider bites. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public PoisonRow? PoisonBlade { get; set; }

    /// <summary>setSpear (#1652 slice 10): a still spearman against a charging rider or mount. Baked only: a dynamic entry may not carry it. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public SetSpearRow? SetSpear { get; set; }

    /// <summary>reach (#1652 slice 10): a polearm thrust's knock-back penetration and its non-tip softening. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public ReachRow? Reach { get; set; }

    /// <summary>marksman (#1649): a ranged troop's reload speed and missile spread. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public MarksmanRow? Marksman { get; set; }

    /// <summary>ramCharge (#1670 slice 3): the horse charge of the troop's mount. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public RamChargeRow? RamCharge { get; set; }

    /// <summary>mountWeakness (#1670 slice 3): what a missile does to the troop's mount. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public MountWeaknessRow? MountWeakness { get; set; }

    /// <summary>shieldBreak (#1675): what a melee blow does to a shield that blocks it. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public ShieldBreakRow? ShieldBreak { get; set; }

    /// <summary>bleed (#1690): what a melee hit leaves on the man hit. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Bleed { get; set; }

    /// <summary>puncture (#1690): the bleed a piercing melee hit or a wounding missile leaves on the man hit. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Puncture { get; set; }

    /// <summary>sunder (#1690, #1719): the armour a melee hit or a wounding missile takes from the man hit, for every attacker. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Sunder { get; set; }

    /// <summary>stun (#1690): the chance of a blunt weapon to knock a man down. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StunRow? Stun { get; set; }

    /// <summary>suppress (#1690): the morale a missile of the troop drains from the man it hits, or whose shield stops it. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Suppress { get; set; }

    /// <summary>demoralize (#1690): the morale a melee hit of the troop drains from the man hit. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Demoralize { get; set; }

    /// <summary>slow (#1690 slice 3): the speed a hit, melee or missile, on a rider or his mount takes from the mount. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public StackRow? Slow { get; set; }

    /// <summary>wheels (#1719): a war machine's side wheel knockdown sweep while moving forward at speed. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public WheelsRow? Wheels { get; set; }

    /// <summary>unsteady (#1719): a rider's chance to shake a man on foot on a charge or saddle melee blow. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public UnsteadyRow? Unsteady { get; set; }

    /// <summary>chargeDefence: a shield wall's defence against a frontal horse charge. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public ChargeDefenceRow? ChargeDefence { get; set; }

    /// <summary>terror (#1720): percent more morale the dead man's comrades lose on a kill. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public TerrorRow? Terror { get; set; }

    /// <summary>fearless: when role effects are live, nothing through the morale model or sway lowers or raises his morale and he never panics. Baked only.</summary>
    public bool? Fearless { get; set; }

    /// <summary>reckless: kill morale gain and rage state for a fearless beast when role effects are live. Baked only.</summary>
    public RecklessRow? Reckless { get; set; }

    /// <summary>hearten (#1760): a leader's periodic chance to cleanse bad role effects from men in his formation or on his side. Baked only. Null when the row names none; an override that names it replaces the base's whole.</summary>
    public HeartenRow? Hearten { get; set; }
}

/// <summary>
/// One culture's tuning: Scale on every strength value, and a multiplier per function or weight row. A role named in <see cref="Specialties"/> takes its
/// tier's factor in place of the multiplier; the loader refuses a row that names a role in both.
/// </summary>
public sealed class CultureRow
{
    public float Scale { get; set; } = 1f;

    public Dictionary<TroopRoleFunction, float> Functions { get; } = new Dictionary<TroopRoleFunction, float>();

    public Dictionary<TroopRoleWeight, float> Weights { get; } = new Dictionary<TroopRoleWeight, float>();

    /// <summary>The roles the culture has made its own (#1670), the <c>specialties</c> member; the shared empty row when it names none or its member was skipped.</summary>
    public SpecialtyRow Specialties { get; set; } = SpecialtyRow.Empty;
}

/// <summary>
/// A culture's specialties (#1670): each function or weight it names, with its tier, and the tier it gives the assassin mark (slice 2), None when it names
/// none. Read-only once loaded, so the shared <see cref="Empty"/> row is safe to hand out. A hero function is never here: the loader refuses commander and captain.
/// </summary>
public sealed class SpecialtyRow
{
    public static readonly SpecialtyRow Empty = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier>(), new Dictionary<TroopRoleWeight, TroopRoleTier>());

    public SpecialtyRow(IReadOnlyDictionary<TroopRoleFunction, TroopRoleTier> functions, IReadOnlyDictionary<TroopRoleWeight, TroopRoleTier> weights,
        TroopRoleTier assassin = TroopRoleTier.None)
    {
        Functions = functions;
        Weights = weights;
        Assassin = assassin;
    }

    public IReadOnlyDictionary<TroopRoleFunction, TroopRoleTier> Functions { get; }

    public IReadOnlyDictionary<TroopRoleWeight, TroopRoleTier> Weights { get; }

    /// <summary>The tier whose factor scales the assassins row for the culture's listed troops (#1670 slice 2); None when the culture does not name the mark.</summary>
    public TroopRoleTier Assassin { get; }

    public bool IsEmpty => Functions.Count == 0 && Weights.Count == 0 && Assassin == TroopRoleTier.None;
}

/// <summary>One row of troop_roles_generated.json.</summary>
public sealed class TroopRoleRow
{
    public TroopRoleRow(TroopRoleWeight weight, TroopRoleFunction function, IReadOnlyList<string>? variants = null)
    {
        Weight = weight;
        Function = function;
        Variants = variants ?? Array.Empty<string>();
    }

    public TroopRoleWeight Weight { get; }

    public TroopRoleFunction Function { get; }

    /// <summary>The names of the function's variants this troop gets (#1691), in the file's order; empty for nearly every troop.</summary>
    public IReadOnlyList<string> Variants { get; }
}

/// <summary>
/// Both files, validated: the weight and function rows, the culture, race and troop-override rows of troop_roles.json
/// and the troops of troop_roles_generated.json. A row that failed validation is not here; SkippedRows counts them.
/// </summary>
public sealed class TroopRolesConfig
{
    public Dictionary<TroopRoleWeight, TraitSet> Weights { get; } = new Dictionary<TroopRoleWeight, TraitSet>();

    public Dictionary<TroopRoleFunction, TraitSet> Functions { get; } = new Dictionary<TroopRoleFunction, TraitSet>();

    /// <summary>The small trait rows (#1691) a function's troops get in addition, by name: the row's <c>variants</c> member. The generated file says which troop gets which.</summary>
    public Dictionary<TroopRoleFunction, Dictionary<string, TraitSet>> FunctionVariants { get; } = new Dictionary<TroopRoleFunction, Dictionary<string, TraitSet>>();

    /// <summary>Variants shared by every function except <see cref="TroopRoleFunction.Beast"/>, loaded from <c>everyFunction.variants</c> and applied at factor one after culture and tier scaling.</summary>
    public Dictionary<string, TraitSet> SharedVariants { get; } = new Dictionary<string, TraitSet>(StringComparer.Ordinal);

    public Dictionary<string, CultureRow> Cultures { get; } = new Dictionary<string, CultureRow>(StringComparer.Ordinal);

    /// <summary>The factor of each tier that loaded from <c>specialtyTiers</c> (#1670), a number from 1 to 3.</summary>
    public Dictionary<TroopRoleTier, float> SpecialtyTiers { get; } = new Dictionary<TroopRoleTier, float>();

    public Dictionary<string, TraitSet> Races { get; } = new Dictionary<string, TraitSet>(StringComparer.Ordinal);

    /// <summary>Only the traits of each override: its weight and function are already merged into the generated file.</summary>
    public Dictionary<string, TraitSet> TraitOverrides { get; } = new Dictionary<string, TraitSet>(StringComparer.Ordinal);

    public Dictionary<string, TroopRoleRow> Troops { get; } = new Dictionary<string, TroopRoleRow>(StringComparer.Ordinal);

    /// <summary>The assassins row (#1670 slice 2, the <c>assassins</c> block's <c>traits</c>); null when the block is absent or was skipped, and then nobody is marked.</summary>
    public TraitSet? AssassinTraits { get; set; }

    /// <summary>
    /// The missile part of the mark (#1670 review L7-1, the block's <c>rangedTraits</c>): added beside <see cref="AssassinTraits"/>, at the same tier factor, only for a
    /// listed troop whose function shoots, so no page of a man with no bow names a missile line. Null when the block names none.
    /// </summary>
    public TraitSet? AssassinRangedTraits { get; set; }

    /// <summary>The troops that carry the assassin mark, by troop id. They keep their roles; the resolver adds <see cref="AssassinTraits"/> to each.</summary>
    public HashSet<string> Assassins { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The troop ids the <c>uniqueTroops</c> block names (#1716), from every culture: the one set the resolver asks, once for each troop it resolves. Empty when the block is absent, was skipped, or the data gave no factor for the unique tier.</summary>
    public HashSet<string> UniqueTroopIds { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The same ids by the culture that keys them, in file order, for the pages that name a culture's unique troops (#1716).</summary>
    public Dictionary<string, List<string>> UniqueTroops { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);

    /// <summary>
    /// The mount items of a war machine (#1670 review L5-1): the item ids of <c>classifier.mountRoles</c> whose function is machinery or charioteer, without the Item. prefix. The ram
    /// and the mount weakness act only on a mount that stands on one of these, so a crewman on a plain horse gives it neither.
    /// </summary>
    public HashSet<string> WarMachineMounts { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Which formation each function of the player's own troops forms up in (troop_roles.json "playerFormations"); off when the block is absent.</summary>
    public PlayerFormationsConfig PlayerFormations { get; } = new PlayerFormationsConfig();

    /// <summary>The conditional entries of each weight row, in file order (#1652). The row's own traits are in <see cref="Weights"/>.</summary>
    public Dictionary<TroopRoleWeight, List<ConditionalRow>> WeightConditionals { get; } = new Dictionary<TroopRoleWeight, List<ConditionalRow>>();

    public Dictionary<TroopRoleFunction, List<ConditionalRow>> FunctionConditionals { get; } = new Dictionary<TroopRoleFunction, List<ConditionalRow>>();

    /// <summary>A culture's entries are plain trait rows, optionally limited to some functions or some troops (#1720); the culture's scale never reaches them.</summary>
    public Dictionary<string, List<ConditionalRow>> CultureConditionals { get; } = new Dictionary<string, List<ConditionalRow>>(StringComparer.Ordinal);

    public Dictionary<string, List<ConditionalRow>> RaceConditionals { get; } = new Dictionary<string, List<ConditionalRow>>(StringComparer.Ordinal);

    /// <summary>The bands and scene table the mission's conditions are read with; the defaults when the file has no such block.</summary>
    public ConditionsConfig Conditions { get; } = new ConditionsConfig();

    /// <summary>The team battle board's settings (troop_roles.json "board"); the defaults when the file has no such block.</summary>
    public BoardConfig Board { get; } = new BoardConfig();

    /// <summary>The morale sway of each culture that has a valid <c>sway</c> block (#1652 slices 5 and 6), by culture id. No row: the culture's morale is the engine's own.</summary>
    public Dictionary<string, SwayTrait> Sways { get; } = new Dictionary<string, SwayTrait>(StringComparer.Ordinal);

    /// <summary>
    /// The aura each culture's banner bearer gives while he carries the banner (#1652 slice 7, the <c>bannerAura</c> member of a culture row), by culture id.
    /// A culture's scale never reaches it. No row: the culture's bearers give nothing of their own.
    /// </summary>
    public Dictionary<string, AuraTrait[]> BannerAuras { get; } = new Dictionary<string, AuraTrait[]>(StringComparer.Ordinal);

    /// <summary>The valid rules of the <c>banes</c> block (#1652 slice 8), in file order. Race names are still names: <see cref="BaneBook"/> resolves them on first use.</summary>
    public List<BaneRuleRow> Banes { get; } = new List<BaneRuleRow>();

    public int SkippedRows { get; set; }

    /// <summary>The careers block (#1690 slice 5): what a career adds to the hits of its hero and of his party's soldiers. Empty without the block.</summary>
    public CareerEffectsConfig Careers { get; } = new CareerEffectsConfig();

    /// <summary>False when nothing would give any troop a role, a trait, a sway, a banner aura, a bane, the assassin mark or a career's share, so a mission can leave the feature off.</summary>
    public bool HasAnyRows => Troops.Count > 0 || Races.Count > 0 || TraitOverrides.Count > 0 || Sways.Count > 0 || BannerAuras.Count > 0 || Banes.Count > 0
        || (AssassinTraits != null && Assassins.Count > 0) || Careers.HasRows;

    public bool HasAnySway => Sways.Count > 0;

    /// <summary>True when some culture's sway names a leader loss, so a general's fall is worth one pass over his team.</summary>
    public bool HasAnyLeaderLoss
    {
        get
        {
            foreach (var sway in Sways.Values)
                if (sway.HasLeaderLoss)
                    return true;
            return false;
        }
    }
}
