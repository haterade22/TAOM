namespace TAOM.Features.WarOfTheRingMomentum;

/// <summary>
/// Effective tunables: MCM value when available, JSON config fallback otherwise
/// (TaomSettingsProvider precedent). Values already clamped to the same ranges the
/// config provider validates (dual-surface rule).
/// </summary>
public interface IMomentumSettingsProvider
{
    bool MomentumEnabled { get; }

    /// <summary>When false the War of the Ring never ends via momentum — endless-war mode (default).</summary>
    bool VictoryEnabled { get; }

    /// <summary>What a new campaign gets for "War can be won" when the player leaves it alone: MCM, else JSON.</summary>
    bool VictoryNewCampaignDefault { get; }

    int VictoryThreshold { get; }
    float ParticipationMultiplier { get; }
    bool RequireParticipationForVictory { get; }
    int MinimumPlayerEventsForVictory { get; }

    /// <summary>Days after the Full War begins before either side can win, by threshold or by elimination.</summary>
    int MinimumWarDaysForVictory { get; }
    bool ShowMapMeter { get; }
}
