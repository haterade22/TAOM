using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The lowercase names the data file and the check lines use for the three condition axes. A name is exact: no case folding.
/// <c>none</c> is the absence of a condition, so a row cannot ask for it and <c>TryX</c> refuses it.
/// </summary>
public static class ConditionNames
{
    private static readonly Dictionary<string, LightCondition> Lights = new Dictionary<string, LightCondition>(StringComparer.Ordinal)
    {
        ["day"] = LightCondition.Day,
        ["night"] = LightCondition.Night,
    };

    private static readonly Dictionary<string, WeatherCondition> Weathers = new Dictionary<string, WeatherCondition>(StringComparer.Ordinal)
    {
        ["clear"] = WeatherCondition.Clear,
        ["rain"] = WeatherCondition.Rain,
        ["snow"] = WeatherCondition.Snow,
        ["fog"] = WeatherCondition.Fog,
    };

    private static readonly Dictionary<string, GroundCondition> Grounds = new Dictionary<string, GroundCondition>(StringComparer.Ordinal)
    {
        ["plain"] = GroundCondition.Plain,
        ["steppe"] = GroundCondition.Steppe,
        ["desert"] = GroundCondition.Desert,
        ["forest"] = GroundCondition.Forest,
        ["snow"] = GroundCondition.Snow,
        ["swamp"] = GroundCondition.Swamp,
        ["mountain"] = GroundCondition.Mountain,
    };

    public static bool TryLight(string? name, out LightCondition light)
    {
        light = LightCondition.None;
        return name != null && Lights.TryGetValue(name, out light);
    }

    public static bool TryWeather(string? name, out WeatherCondition weather)
    {
        weather = WeatherCondition.None;
        return name != null && Weathers.TryGetValue(name, out weather);
    }

    public static bool TryGround(string? name, out GroundCondition ground)
    {
        ground = GroundCondition.None;
        return name != null && Grounds.TryGetValue(name, out ground);
    }

    public static string NameOf(LightCondition light) => light == LightCondition.Day ? "day" : light == LightCondition.Night ? "night" : "none";

    public static string NameOf(WeatherCondition weather)
    {
        switch (weather)
        {
            case WeatherCondition.Clear:
                return "clear";
            case WeatherCondition.Rain:
                return "rain";
            case WeatherCondition.Snow:
                return "snow";
            case WeatherCondition.Fog:
                return "fog";
            default:
                return "none";
        }
    }

    public static string NameOf(GroundCondition ground)
    {
        foreach (var pair in Grounds)
            if (pair.Value == ground)
                return pair.Key;
        return "none";
    }
}
