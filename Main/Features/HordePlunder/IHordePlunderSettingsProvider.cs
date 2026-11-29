namespace TAOM.Features.HordePlunder;

/// <summary>Live MCM-over-JSON switches for Horde Plunder, so the service stays free of MCM plumbing.</summary>
public interface IHordePlunderSettingsProvider
{
    bool IsEnabled { get; }
    bool ApplyToPlayer { get; }
    bool ApplyToAi { get; }
}
