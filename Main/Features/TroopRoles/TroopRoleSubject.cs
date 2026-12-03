namespace TAOM.Features.TroopRoles;

/// <summary>
/// The plain facts about a character that the describer reads, so it holds no engine character (ADR-007). The
/// encyclopedia page converts its character into one of these.
/// </summary>
public readonly struct TroopRoleSubject
{
    /// <summary>A caller that does not know the kit leaves every class set, and the page then names each trait of the role.</summary>
    public TroopRoleSubject(string? troopId, string? cultureId, int race, bool isHero, ulong weaponClasses = ulong.MaxValue)
    {
        TroopId = troopId;
        CultureId = cultureId;
        Race = race;
        IsHero = isHero;
        WeaponClasses = weaponClasses;
    }

    public string? TroopId { get; }

    public string? CultureId { get; }

    public int Race { get; }

    public bool IsHero { get; }

    /// <summary>The weapon classes of the battle kit, one bit for each <c>WeaponClass</c> (<see cref="TAOM.Adapters.CharacterWeaponClasses"/>).</summary>
    public ulong WeaponClasses { get; }
}
