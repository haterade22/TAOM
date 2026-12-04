using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>The armies of the battle the run is on (#1670), or null when the arm file names none.</summary>
    DuelArmies? DuelArmies { get; }

    /// <summary>The string id of the troop's culture in the game, or <c>none</c>.</summary>
    string DuelCulture(string troopId);

    /// <summary>Gives the mission the arm file's fixed step and stops the scene's drawing, each only when the file asks for it, until the mission closes; the pace the mission runs at from its next tick (#1678).
    /// A write: call it after the in-mission-tick marker.</summary>
    DuelPace DuelSetPace();

    /// <summary>Adds the duel's tally logic to the mission once, with A on the player's side or on the enemy's. A write: call it after the in-mission-tick marker.</summary>
    void DuelArm(bool aOnPlayerSide);

    /// <summary>The live human men of <paramref name="troopId"/> on the player's side (<paramref name="enemies"/> false) or on the other side, the hero left out, with their mean place. It reads agents:
    /// call it after the in-mission-tick marker.</summary>
    DuelSideReading ReadDuelSide(bool enemies, string troopId);

    /// <summary>Takes every formation of both sides off AI control and orders it to stop, so neither side moves before the charge; a side the duel walls gets Shield Wall at its own place
    /// instead. A write: call it after the in-mission-tick marker.</summary>
    void DuelHoldBoth();

    /// <summary>Takes every formation of both sides off AI control and orders it to charge, or a walled side to keep its Shield Wall; the watch gives it again at each read, since the AI takes back
    /// a formation that empties, and the player's team when the hero dies. A write: call it after the in-mission-tick marker.</summary>
    void DuelChargeBoth();

    /// <summary>Sets the duel's counts back to zero, so they start with the watch. A write: call it after the in-mission-tick marker.</summary>
    void DuelRestartTally();

    /// <summary>Moves the hero to the first place behind his own side that is inside the boundary and on the navmesh; the metres moved, 0 when no place was good, NaN when there is no live hero. A write: call it after the in-mission-tick marker.</summary>
    float DuelMoveHeroAside();

    /// <summary>The duel's own counts so far; all zero before <see cref="DuelArm"/>.</summary>
    DuelTallyReading ReadDuelTally();
}
