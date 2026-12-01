namespace TAOM.Features.TroopRoles.Domain;

public enum TroopRoleFunction
{
    Line,
    Shock,
    Spear,
    Skirmisher,
    Berserker,
    Guard,
    Bowman,
    Crossbowman,
    MeleeCavalry,
    ShockCavalry,
    HorseArcher,

    /// <summary>A function only the data gives, by an override (#1652 slice 7): a drummer, a horn-blower, a standard guard. No kit shows it; it stands with the line and carries aura rows.</summary>
    Support,

    /// <summary>A hero function: the general of a side. A hero has no weight and no generated row.</summary>
    Commander,

    /// <summary>A hero function: every hero who is not the general of a side.</summary>
    Captain,

    /// <summary>A troll, or a troop whose mount is a war beast (#1649): given by the classifier's <c>raceRoles</c> and <c>mountRoles</c>, never read from a kit.</summary>
    Beast,
}
