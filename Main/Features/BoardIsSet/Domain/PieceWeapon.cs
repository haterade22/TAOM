namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>One way a squad attacks: the dice of one soldier, how far it reaches in hexes, its damage kind and what it costs in action points.</summary>
internal sealed class PieceWeapon
{
    public PieceWeapon(WeaponFamily family, DamageRoll damage, int range, DamageKind kind, bool repeats = true, int minActions = 1, int weaponClassId = -1)
    {
        Family = family;
        Damage = damage;
        Range = range;
        Kind = kind;
        Repeats = repeats;
        MinActions = minActions;
        WeaponClassId = weaponClassId;
    }

    public WeaponFamily Family { get; }

    public DamageRoll Damage { get; }

    public int Range { get; }

    public DamageKind Kind { get; }

    /// <summary>True for a light weapon, which strikes once for each action point left; a heavy one strikes once.</summary>
    public bool Repeats { get; }

    /// <summary>The action points that must be left to use it: a crossbow needs time to span.</summary>
    public int MinActions { get; }

    /// <summary>The engine's weapon class number, for the traits that name one; -1 for a piece with no weapon.</summary>
    public int WeaponClassId { get; }

    public int StrikesWith(int actions) => actions < MinActions ? 0 : !Repeats ? 1 : Family == WeaponFamily.Bow ? (actions + 1) / 2 : actions;
}
