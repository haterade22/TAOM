namespace TAOM.Features.LightenTheHost;

/// <summary>
/// The player's graphics options that Lighten the Host may lower for a big battle. The order is the
/// order of the MCM rows, the log line and the crash file. The names are written to that file, so
/// never rename one.
/// </summary>
public enum HostGraphicsOption
{
    AnimationSampling,
    CharacterDetail,
    ClothSimulation,
    Ragdolls,
    ParticleDetail,
    ShadowType,
}

/// <summary>One option the battle lowered: the player's value before it, and the value set.</summary>
public readonly record struct HostGraphicsChange(HostGraphicsOption Option, int Before, int After);

/// <summary>One option level to write.</summary>
public readonly record struct HostGraphicsSetting(HostGraphicsOption Option, int Level);
