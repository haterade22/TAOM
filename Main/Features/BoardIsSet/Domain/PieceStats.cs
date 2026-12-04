using System;
using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// What a squad of one troop is on the board. Built once from the troop's own record and role (<c>PieceFactory</c>) and never changed in a match. Whole
/// numbers only: two machines must reach the same result from the same commands. A percent is a whole percent: 30 is 30 percent more.
/// </summary>
internal sealed record PieceStats
{
    private static readonly IReadOnlyDictionary<int, int> NoPercents = new Dictionary<int, int>();

    public string TroopId { get; init; } = "";

    public string Name { get; init; } = "";

    /// <summary>The role's name in the player's language.</summary>
    public string RoleName { get; init; } = "";

    /// <summary>The role's id in the data files, which names its mark too.</summary>
    public string RoleId { get; init; } = "line";

    public RoleCall Call { get; init; }

    public int Tier { get; init; } = 1;

    public int Cost { get; init; }

    /// <summary>The soldiers of a full squad.</summary>
    public int Figures { get; init; } = 1;

    public int HpPerFigure { get; init; } = 1;

    /// <summary>The attack dice each soldier rolls: one for a man, more for a troll that stands alone.</summary>
    public int DicePerFigure { get; init; } = 1;

    public int MaxNerve { get; init; } = 1;

    public int Attack { get; init; }

    /// <summary>More attack with missiles alone.</summary>
    public int MissileAttack { get; init; }

    /// <summary>With the shield's part in it.</summary>
    public int Defence { get; init; }

    public int ShieldDefence { get; init; }

    public int Armour { get; init; }

    /// <summary>The hexes of a full move, which costs two action points.</summary>
    public int Move { get; init; } = 1;

    public bool Mounted { get; init; }

    public bool Beast { get; init; }

    public int RaceId { get; init; } = -1;

    public PieceWeapon Melee { get; init; } = new(WeaponFamily.Unarmed, new DamageRoll(1, 4, 0), 1, DamageKind.Blunt);

    public PieceWeapon? Missile { get; init; }

    /// <summary>How many melee attacks the squad answers in a round.</summary>
    public int StrikeBacks { get; init; }

    public IReadOnlyList<EffectRule> MeleeEffects { get; init; } = Array.Empty<EffectRule>();

    public IReadOnlyList<EffectRule> MissileEffects { get; init; } = Array.Empty<EffectRule>();

    public int MeleePercent { get; init; }

    public int MissilePercent { get; init; }

    public int ChargePercent { get; init; }

    /// <summary>The chance that a charge that hits staggers the enemy squad.</summary>
    public int ChargeStaggerPercent { get; init; }

    /// <summary>The chance, for each die that hits, to stagger the enemy squad.</summary>
    public int StunPercent { get; init; }

    public int VersusMountedPercent { get; init; }

    public int VersusBeastPercent { get; init; }

    public IReadOnlyDictionary<int, int> VersusRacePercent { get; init; } = NoPercents;

    /// <summary>The share of the target's armour a blow passes by.</summary>
    public int ArmourPiercePercent { get; init; }

    /// <summary>The chance that a shield catches a missile that would hit.</summary>
    public int WardPercent { get; init; }

    public int ResistCutPercent { get; init; }

    public int ResistPiercePercent { get; init; }

    public int ResistBluntPercent { get; init; }

    public int ResistMissilePercent { get; init; }

    public int ResistStaggerPercent { get; init; }

    /// <summary>Extra damage the squad takes from a weapon class: the class number and the percent.</summary>
    public IReadOnlyDictionary<int, int> WeakToClassPercent { get; init; } = NoPercents;

    /// <summary>True for spears and pikes: they answer a charge or a mounted attack before it lands.</summary>
    public bool SetsSpear { get; init; }

    public int SetSpearPercent { get; init; }

    /// <summary>The chance that a set spear that hits ends a mounted attack.</summary>
    public int SetSpearRearPercent { get; init; }

    public int RallyRadius { get; init; }

    public bool BreaksShields { get; init; }

    /// <summary>True for skirmishers: nobody strikes them when they break away.</summary>
    public bool SlipsAway { get; init; }

    /// <summary>True for the battle line: a better defence beside a friendly foot squad.</summary>
    public bool HoldsLine { get; init; }

    public bool HoldsNerve { get; init; }

    /// <summary>One row for each <see cref="HexKind"/>, in its order.</summary>
    public IReadOnlyList<GroundEffect> Ground { get; init; } = GroundEffect.Common;

    public int MaxHp => Figures * HpPerFigure;

    /// <summary>What a kind of ground does for this squad.</summary>
    public GroundEffect On(HexKind kind) => Ground[(int)kind];

    public int ResistPercent(DamageKind kind) => kind switch
    {
        DamageKind.Cut => ResistCutPercent,
        DamageKind.Pierce => ResistPiercePercent,
        _ => ResistBluntPercent,
    };
}
