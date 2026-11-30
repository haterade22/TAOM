using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The light of a battle (#1652): <see cref="None"/> when it was not read, which no rule matches.</summary>
public enum LightCondition
{
    None,
    Day,
    Night,
}

/// <summary>The weather of a battle: <see cref="None"/> when it was not read, <see cref="Clear"/> when it was read and none is falling or hanging.</summary>
public enum WeatherCondition
{
    None,
    Clear,
    Rain,
    Snow,
    Fog,
}

/// <summary>
/// The ground a battle is fought on, from the scene's name or the mission's terrain (<see cref="MissionConditionRules"/>). Kept small
/// on purpose: a value is here because a rule may ask for it. A terrain with no such value (a ford, a bridge, the sea) is <see cref="None"/>.
/// </summary>
public enum GroundCondition
{
    None,
    Plain,
    Steppe,
    Desert,
    Forest,
    Snow,
    Swamp,
    Mountain,
}

/// <summary>
/// What a battle's static conditions are, read once when its gate opens (#1652, docs/features/troop-roles.md). <see cref="Neutral"/>
/// is the value outside a mission, and the one the encyclopedia resolves with: it is <see cref="None"/> on every axis, and no
/// conditional row matches it, a <c>siege: false</c> one included. A value built with the constructor is a mission, even when it read
/// nothing, so its siege flag is a fact and <c>siege: false</c> matches it.
/// </summary>
public readonly struct MissionConditions : IEquatable<MissionConditions>
{
    private readonly bool _inMission;

    public MissionConditions(LightCondition light, WeatherCondition weather, GroundCondition ground, bool siege)
    {
        _inMission = true;
        Light = light;
        Weather = weather;
        Ground = ground;
        Siege = siege;
    }

    /// <summary>None on every axis and not in a mission.</summary>
    public static MissionConditions Neutral => default;

    public LightCondition Light { get; }

    public WeatherCondition Weather { get; }

    public GroundCondition Ground { get; }

    public bool Siege { get; }

    /// <summary>True for a value a mission read; false for <see cref="Neutral"/>.</summary>
    public bool InMission => _inMission;

    public bool Equals(MissionConditions other) =>
        _inMission == other._inMission && Light == other.Light && Weather == other.Weather && Ground == other.Ground && Siege == other.Siege;

    public override bool Equals(object? obj) => obj is MissionConditions other && Equals(other);

    public override int GetHashCode() => ((((_inMission ? 1 : 0) * 31 + (int)Light) * 31 + (int)Weather) * 31 + (int)Ground) * 31 + (Siege ? 1 : 0);
}
