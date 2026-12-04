using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// Turns a troop and its resolved role into a squad. Every percent and effect comes from the role's traits, so a change in troop_roles.json reaches the
/// board with no second table to keep in step. Only a role with few traits of its own gets a board rule here, by its function.
/// </summary>
internal sealed class PieceFactory
{
    private readonly MusterRules _rules;

    public PieceFactory(MusterRules rules) => _rules = rules;

    /// <summary>Whether the troop has a place on the board: no role, a colossal beast and a chariot have none yet.</summary>
    public static bool CanMuster(TroopRoleProfile profile) =>
        profile.HasRole && profile.Weight != TroopRoleWeight.Colossal
        && !(profile.Weight == TroopRoleWeight.ExtraHeavy && profile.Function == TroopRoleFunction.BeastRider)
        && profile.Function is not (TroopRoleFunction.Charioteer or TroopRoleFunction.Machinery or TroopRoleFunction.Commander or TroopRoleFunction.Captain);

    /// <summary>The squad of a troop. <paramref name="traitsOn"/> gives its traits in a battle on that ground; without it no ground is its home.</summary>
    public PieceStats Create(TroopFacts troop, TroopRoleProfile profile, string roleName, Func<GroundCondition, TroopTraits>? traitsOn = null)
    {
        var traits = profile.Traits;
        var tier = TierOf(troop.Level);
        var giant = profile.Weight == TroopRoleWeight.ExtraHeavy;
        var shooter = ShootsFirst(profile.Function);
        var shield = troop.HasShield && !giant;
        var stats = new PieceStats
        {
            TroopId = troop.Id,
            Name = troop.Name,
            RoleName = roleName,
            RoleId = TroopRoleNames.NameOf(profile.Function) ?? "line",
            Call = CallOf(profile.Function),
            Tier = tier,
            RaceId = troop.RaceId,
            Mounted = troop.Mounted,
            Beast = profile.Function == TroopRoleFunction.Beast,
            Figures = giant ? 1 : troop.Mounted ? _rules.MountedFigures : _rules.FootFigures,
            DicePerFigure = giant ? _rules.GiantDice : 1,
            HpPerFigure = HpOf(profile.Weight, troop.Mounted, giant, tier),
            MaxNerve = _rules.NerveBase + tier / 2,
            Attack = _rules.AttackBase + tier,
            Defence = _rules.DefenceBase + tier + (troop.Mounted ? _rules.MountedDefence : 0) + (shield ? _rules.ShieldDefence : 0),
            ShieldDefence = shield ? _rules.ShieldDefence : 0,
            Armour = Math.Max(0, Math.Min(_rules.MaxArmour, troop.ArmourSum / _rules.ArmourSumPerPoint)),
            Move = MoveOf(profile.Weight, troop.Mounted) + (profile.Function == TroopRoleFunction.Outrider ? 1 : 0),
            Melee = MeleeOf(troop, profile.Function, tier, giant),
            Missile = shooter ? MissileOf(troop, profile, tier) : null,
            StrikeBacks = StrikeBacksOf(profile.Function, shooter),
            SlipsAway = profile.Function is TroopRoleFunction.Skirmisher or TroopRoleFunction.MountedSkirmisher or TroopRoleFunction.Outrider,
            HoldsLine = !troop.Mounted && profile.Function is TroopRoleFunction.Line or TroopRoleFunction.Shieldbearer,
            HoldsNerve = traits.HoldsNerve,
            BreaksShields = traits.ShieldBreakPercent > 0f,
        };
        stats = WithTraits(stats, traits);
        return WithCost(stats with { Ground = GroundBook.Rows(stats, traitsOn ?? (_ => traits)) }, troop.CultureId);
    }

    private int TierOf(int level) => Math.Max(1, Math.Min(_rules.MaxTier, (level + _rules.LevelsPerTier - 1) / _rules.LevelsPerTier));

    private int HpOf(TroopRoleWeight weight, bool mounted, bool giant, int tier)
    {
        if (giant)
            return (_rules.HpBase + tier) * _rules.GiantHpFactor;

        var byWeight = weight == TroopRoleWeight.Heavy ? _rules.HpHeavy : weight == TroopRoleWeight.Light ? _rules.HpLight : 0;
        return _rules.HpBase + tier + byWeight + (mounted ? _rules.HpMounted : 0);
    }

    private int MoveOf(TroopRoleWeight weight, bool mounted) => weight switch
    {
        TroopRoleWeight.Light => mounted ? _rules.MoveMountedLight : _rules.MoveLight,
        TroopRoleWeight.Medium => mounted ? _rules.MoveMountedMedium : _rules.MoveMedium,
        TroopRoleWeight.Heavy => mounted ? _rules.MoveMountedHeavy : _rules.MoveHeavy,
        _ => _rules.MoveGiant,
    };

    private static int StrikeBacksOf(TroopRoleFunction function, bool shooter) => function switch
    {
        TroopRoleFunction.Shieldbearer or TroopRoleFunction.DualWielder or TroopRoleFunction.Beast => 2,
        TroopRoleFunction.HybridArcher => 1,
        _ => shooter ? 0 : 1,
    };

    private static RoleCall CallOf(TroopRoleFunction function) => function switch
    {
        TroopRoleFunction.Line or TroopRoleFunction.Shieldbearer or TroopRoleFunction.Spear or TroopRoleFunction.Pike
            or TroopRoleFunction.Support or TroopRoleFunction.Captain or TroopRoleFunction.Commander => RoleCall.Watch,
        TroopRoleFunction.Bowman or TroopRoleFunction.Longbowman or TroopRoleFunction.Crossbowman or TroopRoleFunction.HybridArcher => RoleCall.Volley,
        TroopRoleFunction.Shock or TroopRoleFunction.Berserker or TroopRoleFunction.DualWielder or TroopRoleFunction.Beast => RoleCall.Shove,
        TroopRoleFunction.Skirmisher or TroopRoleFunction.MountedSkirmisher or TroopRoleFunction.Outrider or TroopRoleFunction.HorseArcher
            or TroopRoleFunction.MeleeCavalry or TroopRoleFunction.ShockCavalry or TroopRoleFunction.BeastRider => RoleCall.Skirmish,
        _ => RoleCall.None,
    };

    private static bool ShootsFirst(TroopRoleFunction function) => function is TroopRoleFunction.Bowman or TroopRoleFunction.Longbowman
        or TroopRoleFunction.Crossbowman or TroopRoleFunction.HorseArcher or TroopRoleFunction.HybridArcher or TroopRoleFunction.Skirmisher
        or TroopRoleFunction.MountedSkirmisher;

    private static PieceWeapon MeleeOf(TroopFacts troop, TroopRoleFunction function, int tier, bool giant)
    {
        var wanted = function is TroopRoleFunction.Spear or TroopRoleFunction.Pike or TroopRoleFunction.ShockCavalry ? WeaponFamily.Polearm
            : function is TroopRoleFunction.Shock or TroopRoleFunction.Berserker ? WeaponFamily.TwoHanded
            : WeaponFamily.OneHanded;
        var hands = troop.Weapons.Where(w => w.Family is WeaponFamily.OneHanded or WeaponFamily.TwoHanded or WeaponFamily.Polearm).ToList();
        var weapon = hands.Find(w => w.Family == wanted) ?? hands.FirstOrDefault();
        var family = weapon?.Family ?? WeaponFamily.Unarmed;
        var kind = weapon?.Kind ?? DamageKind.Blunt;
        var classId = weapon?.WeaponClassId ?? -1;
        if (giant)
            return new PieceWeapon(family, new DamageRoll(1, 12, 5 + tier / 2), 1, kind, repeats: false, weaponClassId: classId);

        return family switch
        {
            WeaponFamily.TwoHanded => new PieceWeapon(family, new DamageRoll(1, 10, 4 + tier / 2), 1, kind, repeats: false, weaponClassId: classId),
            WeaponFamily.Polearm when troop.Mounted => new PieceWeapon(family, new DamageRoll(1, 10, 3 + tier / 2), 1, kind, repeats: false, weaponClassId: classId),
            WeaponFamily.Polearm => new PieceWeapon(family, new DamageRoll(1, 8, tier / 3), 1, kind, weaponClassId: classId),
            WeaponFamily.OneHanded => new PieceWeapon(family, new DamageRoll(1, 6, 1 + tier / 3), 1, kind, weaponClassId: classId),
            _ => new PieceWeapon(family, new DamageRoll(1, 4, tier / 3), 1, kind),
        };
    }

    private PieceWeapon? MissileOf(TroopFacts troop, TroopRoleProfile profile, int tier)
    {
        var weapon = troop.Weapons.FirstOrDefault(w => w.Family is WeaponFamily.Bow or WeaponFamily.Crossbow or WeaponFamily.Thrown);
        var farther = (profile.Traits.Marksman?.RangePercent ?? 0f) > 0f ? 1 : 0;
        return weapon?.Family switch
        {
            WeaponFamily.Bow => new PieceWeapon(WeaponFamily.Bow, new DamageRoll(1, 4, tier / 3), _rules.BowRange + farther, weapon.Kind,
                weaponClassId: weapon.WeaponClassId),
            WeaponFamily.Crossbow => new PieceWeapon(WeaponFamily.Crossbow, new DamageRoll(1, 8, 3 + tier / 2), _rules.CrossbowRange + farther, weapon.Kind, repeats: false, minActions: 2,
                weaponClassId: weapon.WeaponClassId),
            WeaponFamily.Thrown => new PieceWeapon(WeaponFamily.Thrown, new DamageRoll(1, 6, 1 + tier / 3), _rules.ThrownRange + farther, weapon.Kind, weaponClassId: weapon.WeaponClassId),
            _ => null,
        };
    }

    private PieceStats WithTraits(PieceStats stats, TroopTraits traits) => stats with
    {
        MeleePercent = Whole(traits.Might?.MeleePercent),
        MissilePercent = Whole(traits.Might?.MissilePercent),
        MissileAttack = traits.Marksman != null ? 1 : 0,
        ChargePercent = Whole(traits.Charge?.DamagePercent),
        ChargeStaggerPercent = Whole(traits.Charge?.KnockdownChance * 100f),
        StunPercent = Whole(StunOf(traits, stats.Melee) * 100f),
        VersusMountedPercent = Whole(traits.BonusVs?.MountedPercent),
        VersusBeastPercent = Whole(traits.BonusVs?.BeastPercent),
        VersusRacePercent = traits.BonusVs == null ? stats.VersusRacePercent : traits.BonusVs.RacePercents.ToDictionary(p => p.Key, p => Whole(p.Value)),
        WeakToClassPercent = WeakTo(traits),
        ArmourPiercePercent = Whole(traits.ArmorPiercingShare * 100f),
        WardPercent = stats.ShieldDefence > 0 ? Whole(traits.MissileWardChance * 100f) : 0,
        ResistCutPercent = Whole(traits.Resist?.CutPercent),
        ResistPiercePercent = Whole(traits.Resist?.PiercePercent),
        ResistBluntPercent = Whole(traits.Resist?.BluntPercent),
        ResistMissilePercent = Whole(traits.Resist?.MissilePercent),
        ResistStaggerPercent = Whole(traits.ShockResist?.KnockdownPercent),
        SetsSpear = traits.SetSpear != null && stats.Melee.Family == WeaponFamily.Polearm,
        SetSpearPercent = Whole(traits.SetSpear?.MountedPercent),
        SetSpearRearPercent = Whole(traits.SetSpear?.RearChance * 100f),
        RallyRadius = traits.Rally == null ? 0 : Math.Max(1, Whole(traits.Rally.Radius / 4f)),
        MeleeEffects = Effects(
            Effect(BoardEffect.Bleed, traits.Bleed, _rules.BleedPerStep),
            Effect(BoardEffect.Sunder, traits.Sunder, 1f / _rules.SunderPerPoint),
            Effect(BoardEffect.Demoralize, traits.Demoralize, 1f),
            Effect(BoardEffect.Slow, traits.Slow, 1f / _rules.SlowPerHex)),
        MissileEffects = Effects(
            Effect(BoardEffect.Suppress, traits.Suppress, 1f),
            Effect(BoardEffect.Slow, traits.Slow, 1f / _rules.SlowPerHex),
            Effect(BoardEffect.Poison, traits.Poison, _rules.PoisonPerStep)),
    };

    private static PieceStats WithCost(PieceStats stats, string kingdom) => stats with { Cost = PieceCost.Of(stats, kingdom) };

    private static float StunOf(TroopTraits traits, PieceWeapon melee) =>
        traits.Stun != null && melee.WeaponClassId >= 0 && (traits.Stun.WeaponClassMask & (1UL << melee.WeaponClassId)) != 0 ? traits.Stun.Chance : 0f;

    private static IReadOnlyDictionary<int, int> WeakTo(TroopTraits traits)
    {
        var weak = new Dictionary<int, int>();
        foreach (var rule in traits.WeakTo)
            for (var classId = 0; classId < 64; classId++)
                if ((rule.WeaponClassMask & (1UL << classId)) != 0)
                    weak[classId] = (weak.TryGetValue(classId, out var held) ? held : 0) + Whole(rule.Percent);
        return weak;
    }

    private EffectRule? Effect(BoardEffect effect, StackTrait? trait, float unit) =>
        trait == null ? null : new EffectRule(effect, AtLeastOne(trait.Step * unit), Math.Max(AtLeastOne(trait.Step * unit), Whole(trait.Cap * unit)), Rounds(trait.Seconds));

    private static IReadOnlyList<EffectRule> Effects(params EffectRule?[] rules) => rules.OfType<EffectRule>().ToList();

    private int Rounds(float seconds) => AtLeastOne(seconds / _rules.SecondsPerRound);

    private static int AtLeastOne(float value) => Math.Max(1, Whole(value));

    private static int Whole(float? value) =>
        value is { } v && v > -10000f && v < 10000f ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : 0;
}
