namespace TAOM.Features.TroopRoles;

/// <summary>
/// Where a suppressing missile met the man it hit (#1719): shut out by his shield wall, or the first condition that let it through.
/// The order is the test's own (<see cref="Hooks.RoleEffectRunner.WallStateOf{T}"/>): mounted, then no Shield Wall, then detached, then no shield.
/// </summary>
public enum WallState
{
    Walled,
    Mounted,
    Open,
    Detached,
    NoShield,
}

/// <summary>
/// Why <c>holdBlock</c> did not hold a crushing verdict on a man who can hold his block (#1727), in the order the hook tests it. In a campaign a career's crush hold
/// runs after the hook and can still hold it.
/// </summary>
public enum HoldMiss
{
    Detached,
    Mounted,
    Beast,
    NoWall,
}

/// <summary>Why no career led a man at his spawn (#1690 slice 5), in the order the career reader tests it.</summary>
public enum CareerMiss
{
    /// <summary>The careers block of troop_roles.json has no rows.</summary>
    NoRows,

    /// <summary>No hero: a Custom Battle, a party with no hero leader, or a hero character with no campaign hero.</summary>
    NoLeader,

    /// <summary>The hero has no career, or one the game no longer has.</summary>
    NoCareer,

    /// <summary>The career has no theme for this share.</summary>
    NoTheme,

    /// <summary>Reading the share threw.</summary>
    Fault,
}

/// <summary>Why a melee damage-model call of a raging beast was no landed strike (#1719).</summary>
public enum RageMiss
{
    /// <summary>No collision with an agent: a crush-through call after which the engine makes no blow.</summary>
    Unlanded,

    /// <summary>A shield stopped it.</summary>
    Blocked,

    /// <summary>Any other: a strike on the world, or a hit on an agent that is no body strike.</summary>
    Other,
}
