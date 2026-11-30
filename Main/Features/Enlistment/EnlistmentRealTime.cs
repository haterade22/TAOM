namespace TAOM.Features.Enlistment;

/// <summary>
/// Converts the tuned length of a player-facing threshold into real seconds (#578). Campaign.TickMapTime
/// advances 4320 x 0.25 x SpeedUpMultiplier campaign seconds per real second, so in Play mode (or fast forward with the slider at 1) one
/// campaign hour is 3.33 real seconds, and at the Extra Fast Forward maximum of 128 it is 26 ms. The floor is 0.9 of that so frame jitter at x1 cannot make it outlast the campaign half.
/// A threshold that models what the player experiences (reading a screen, using a settlement stop)
/// is held for at least this many real seconds at any multiplier. Fiction timers (wages, contract
/// days, grace days) stay in campaign time and never use it.
/// </summary>
public static class EnlistmentRealTime
{
    public const double SecondsPerCampaignHourAtX1 = 3600.0 / (4320.0 * 0.25);

    public const double FloorFraction = 0.9;

    public static double Seconds(double campaignHours) => campaignHours * SecondsPerCampaignHourAtX1 * FloorFraction;
}
