namespace TAOM.Features.TroopRoles;

/// <summary>
/// The four plain facts about a character that the describer reads, so it holds no engine character (ADR-007). The
/// encyclopedia page converts its character into one of these.
/// </summary>
public readonly struct TroopRoleSubject
{
    public TroopRoleSubject(string? troopId, string? cultureId, int race, bool isHero)
    {
        TroopId = troopId;
        CultureId = cultureId;
        Race = race;
        IsHero = isHero;
    }

    public string? TroopId { get; }

    public string? CultureId { get; }

    public int Race { get; }

    public bool IsHero { get; }
}
