using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The bands and thresholds the mission's conditions are read with (troop_roles.json "conditions" and "grounds"). Every value has
/// a default, so a file with no such block loads as it did before. The rain and snow thresholds are estimates: nothing in the
/// managed code gives the range of the engine's rain and snow densities, so the conditions line of each battle prints them. Fog is off
/// unless the data names <c>fogFrom</c>: a clear noon battle read a fog value of 1.00 (run 20261129-015912), so the engine's value is not a
/// share of fogginess, and a default threshold would call a clear battle foggy.
/// </summary>
public sealed class ConditionsConfig
{
    /// <summary>The hour the day starts; the hour a day ends is <see cref="NightFrom"/>.</summary>
    public const float DefaultDayFrom = 6f;

    public const float DefaultNightFrom = 20f;

    /// <summary>The density from which rain or snow counts. Vanilla treats any rain above zero as rain (AgentStatCalculateModel.cs:55), which would make a drizzle a weather.</summary>
    public const float DefaultDensityFrom = 0.1f;

    /// <summary>The fog threshold when the data names none: no finite fog value reaches it, so fog is never reported.</summary>
    public const float DefaultFogFrom = float.PositiveInfinity;

    public float DayFrom { get; set; } = DefaultDayFrom;

    public float NightFrom { get; set; } = DefaultNightFrom;

    public float RainFrom { get; set; } = DefaultDensityFrom;

    public float SnowFrom { get; set; } = DefaultDensityFrom;

    public float FogFrom { get; set; } = DefaultFogFrom;

    /// <summary>A scene name's start, to the ground of that scene. The longest start that fits a scene's name wins; case is ignored.</summary>
    public Dictionary<string, GroundCondition> SceneGrounds { get; } = new Dictionary<string, GroundCondition>(StringComparer.OrdinalIgnoreCase);
}
