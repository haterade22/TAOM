using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the reader took off the engine, and what it made of it: the conditions, and the raw numbers the check log prints beside them.</summary>
public readonly struct ConditionsReading
{
    public ConditionsReading(MissionConditions conditions, float hour, string? scene, float rain, float snow, float fog)
    {
        Conditions = conditions;
        Hour = hour;
        Scene = scene;
        Rain = rain;
        Snow = snow;
        Fog = fog;
    }

    public MissionConditions Conditions { get; }

    public float Hour { get; }

    public string? Scene { get; }

    public float Rain { get; }

    public float Snow { get; }

    public float Fog { get; }

    /// <summary>The one line written at the gate. The densities come last so a threshold can be tuned from the line.</summary>
    public string ToLogLine()
    {
        var c = Conditions;
        return "[TroopRoles] conditions: light=" + ConditionNames.NameOf(c.Light) + " weather=" + ConditionNames.NameOf(c.Weather)
            + " ground=" + ConditionNames.NameOf(c.Ground) + " siege=" + (c.Siege ? "true" : "false")
            + " hour=" + Number(Hour, "0.0") + " scene=" + (Scene ?? "")
            + " rain=" + Number(Rain, "0.00") + " snow=" + Number(Snow, "0.00") + " fog=" + Number(Fog, "0.00");
    }

    private static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>
/// The decisions behind a battle's static conditions (#1652): which light an hour is, which weather the scene's densities make, which
/// ground a scene name or the terrain gives. Numbers and names in, a condition out, so every rule has a plain test; the reader that
/// takes the numbers off the engine's scene and mission converts and decides nothing. Every float is a positive requirement, so a
/// reading that is not a number gives <c>None</c> for its axis: a rule never fires on a guess.
/// </summary>
public static class MissionConditionRules
{
    /// <summary>One reading of a mission from its raw numbers.</summary>
    public static ConditionsReading Read(float hour, float rain, float snow, float fog, string? sceneName, bool hasValidTerrain, TerrainType terrain, bool siege,
        ConditionsConfig bands) =>
        new ConditionsReading(
            new MissionConditions(LightOf(hour, bands), WeatherOf(rain, snow, fog, bands), GroundOf(sceneName, hasValidTerrain, terrain, bands), siege),
            hour, sceneName, rain, snow, fog);

    /// <summary>A mission whose scene could not be read: in a mission, with nothing known.</summary>
    public static ConditionsReading Unread() =>
        new ConditionsReading(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.None, false), float.NaN, null, float.NaN, float.NaN, float.NaN);

    /// <summary>
    /// Day from <see cref="ConditionsConfig.DayFrom"/> up to <see cref="ConditionsConfig.NightFrom"/>, night otherwise. An hour outside
    /// 0 to 24, or not a number, is no light. The engine's own <c>Scene.IsDayTime</c> is not used: it is true for 02:00 to 21:59.
    /// </summary>
    public static LightCondition LightOf(float hour, ConditionsConfig bands)
    {
        if (!(hour >= 0f && hour <= 24f))
            return LightCondition.None;
        return hour >= bands.DayFrom && hour < bands.NightFrom ? LightCondition.Day : LightCondition.Night;
    }

    /// <summary>
    /// Snow, then rain, then fog, the first whose density reaches its threshold; clear when none does. Snow beats rain because a scene
    /// that does both is a snowing one, and precipitation beats fog because a fog density is nonzero in many mornings. One density that is
    /// not a number makes the whole axis unknown.
    /// </summary>
    public static WeatherCondition WeatherOf(float rain, float snow, float fog, ConditionsConfig bands)
    {
        if (!IsReading(rain) || !IsReading(snow) || !IsReading(fog))
            return WeatherCondition.None;
        if (snow >= bands.SnowFrom)
            return WeatherCondition.Snow;
        if (rain >= bands.RainFrom)
            return WeatherCondition.Rain;
        return fog >= bands.FogFrom ? WeatherCondition.Fog : WeatherCondition.Clear;
    }

    /// <summary>The scene-name table first; a terrain the mission declares only when no scene prefix fits. An invalid terrain is no ground.</summary>
    public static GroundCondition GroundOf(string? sceneName, bool hasValidTerrain, TerrainType terrain, ConditionsConfig bands)
    {
        var byScene = GroundOfScene(sceneName, bands.SceneGrounds);
        if (byScene != GroundCondition.None)
            return byScene;
        return hasValidTerrain ? GroundOfTerrain(terrain) : GroundCondition.None;
    }

    /// <summary>The ground of the longest table key the scene's name starts with, ignoring case; none for an empty name or no match.</summary>
    public static GroundCondition GroundOfScene(string? sceneName, IReadOnlyDictionary<string, GroundCondition> table)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return GroundCondition.None;
        var best = GroundCondition.None;
        var bestLength = 0;
        foreach (var pair in table)
        {
            if (pair.Key.Length > bestLength && sceneName!.StartsWith(pair.Key, System.StringComparison.OrdinalIgnoreCase))
            {
                best = pair.Value;
                bestLength = pair.Key.Length;
            }
        }
        return best;
    }

    /// <summary>The ground of an engine terrain. Water stands for an invalid one (Mission.TerrainType), so it and every other wet or built terrain is none.</summary>
    public static GroundCondition GroundOfTerrain(TerrainType terrain)
    {
        switch (terrain)
        {
            case TerrainType.Plain:
            case TerrainType.RuralArea:
                return GroundCondition.Plain;
            case TerrainType.Steppe:
                return GroundCondition.Steppe;
            case TerrainType.Desert:
            case TerrainType.Dune:
                return GroundCondition.Desert;
            case TerrainType.Forest:
                return GroundCondition.Forest;
            case TerrainType.Snow:
                return GroundCondition.Snow;
            case TerrainType.Swamp:
                return GroundCondition.Swamp;
            case TerrainType.Mountain:
            case TerrainType.Canyon:
            case TerrainType.Cliff:
                return GroundCondition.Mountain;
            default:
                return GroundCondition.None;
        }
    }

    private static bool IsReading(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
