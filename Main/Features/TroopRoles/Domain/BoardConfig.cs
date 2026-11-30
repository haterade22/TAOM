namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The settings of the team battle board (troop_roles.json "board", #1652 slice 3). Every value has a default.</summary>
public sealed class BoardConfig
{
    /// <summary>How far below the enemy's removed share a side's own must be for it to be winning, as a fraction of a side's soldiers.</summary>
    public float WinningMargin { get; set; } = TeamBattleMath.DefaultWinningMargin;

    /// <summary>The top of the morale drift (<c>board.driftCeiling</c>), 50 to 100 morale points: the highest a soldier's morale may be raised to by the drift, whatever his own initial morale was.</summary>
    public float DriftCeiling { get; set; } = SwayMath.DefaultDriftCeiling;
}
