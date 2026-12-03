namespace TAOM.Features.TroopRoles;

/// <summary>
/// The plain facts about a character that the describer reads, so it holds no engine character (ADR-007). The
/// encyclopedia page converts its character into one of these.
/// </summary>
public readonly struct TroopRoleSubject
{
    /// <summary>A caller that does not know the kit leaves every class set, and the page then names each trait of the role.</summary>
    public TroopRoleSubject(string? troopId, string? cultureId, int race, bool isHero, ulong weaponClasses = ulong.MaxValue, bool isCommander = false)
    {
        TroopId = troopId;
        CultureId = cultureId;
        Race = race;
        IsHero = isHero;
        WeaponClasses = weaponClasses;
        IsCommander = isCommander;
    }

    public string? TroopId { get; }

    public string? CultureId { get; }

    public int Race { get; }

    public bool IsHero { get; }

    /// <summary>The weapon classes of the battle kit, one bit for each <c>WeaponClass</c> (<see cref="TAOM.Adapters.CharacterWeaponClasses"/>).</summary>
    public ulong WeaponClasses { get; }

    /// <summary>The hero is the general of a side in this battle. Never outside a battle: there a hero is a captain.</summary>
    public bool IsCommander { get; }
}
