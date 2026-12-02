using System;

namespace TAOM.Features.SiegeGateLink;

public sealed class SiegeGateLinkConfig
{
    public bool Enabled { get; set; }
    public string[] Scenes { get; set; } = Array.Empty<string>();
    public int SquadMax { get; set; } = 12;
    public double SquadShare { get; set; } = 0.35d;
    public int SmallArmyMax { get; set; } = 6;
    public double GiveUpSeconds { get; set; } = 30d;

    public bool IsSceneListed(string? sceneName) =>
        sceneName != null && Array.Exists(Scenes, scene => string.Equals(scene, sceneName, StringComparison.Ordinal));
}
