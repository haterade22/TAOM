using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the two blocks of troop_roles.json that tune the mission's conditions (#1652 slice 1): <c>conditions</c> (the day band and the
/// three density thresholds) and <c>grounds.scenes</c> (a scene-name start to a ground). A value that fails reverts to its default with
/// one report; a member the block does not know skips the whole block, so a typo is not half applied. Every report goes to the loader's
/// <c>skip</c>, which counts it and logs the warning.
/// </summary>
internal static class ConditionsConfigReader
{
    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    internal static void Read(JObject hand, ConditionsConfig into, Action<string, string, string> skip)
    {
        ReadBands(hand["conditions"], into, skip);
        ReadGrounds(hand["grounds"], into, skip);
    }

    private static void ReadBands(JToken? token, ConditionsConfig into, Action<string, string, string> skip)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        RawBands? raw;
        try
        {
            raw = token.Type == JTokenType.Object ? token.ToObject<RawBands>(Strict) : null;
        }
        catch (Exception ex)
        {
            skip("conditions", "", ex.Message);
            return;
        }
        if (raw == null)
        {
            skip("conditions", "", "the block must be an object");
            return;
        }
        var day = Hour(raw.DayFrom, "dayFrom", ConditionsConfig.DefaultDayFrom, skip);
        var night = Hour(raw.NightFrom, "nightFrom", ConditionsConfig.DefaultNightFrom, skip);
        if (!(day < night))
        {
            skip("conditions", "dayFrom", "dayFrom must be below nightFrom; both keep their defaults");
            day = ConditionsConfig.DefaultDayFrom;
            night = ConditionsConfig.DefaultNightFrom;
        }
        into.DayFrom = day;
        into.NightFrom = night;
        into.RainFrom = Density(raw.RainFrom, "rainFrom", ConditionsConfig.DefaultDensityFrom, skip);
        into.SnowFrom = Density(raw.SnowFrom, "snowFrom", ConditionsConfig.DefaultDensityFrom, skip);
        into.FogFrom = Density(raw.FogFrom, "fogFrom", ConditionsConfig.DefaultFogFrom, skip);
    }

    private static float Hour(float? value, string name, float fallback, Action<string, string, string> skip)
    {
        if (!value.HasValue)
            return fallback;
        if (FiniteFloatValidator.IsFiniteInRange(value.Value, 0f, 24f))
            return value.Value;
        skip("conditions", name, name + " must be an hour from 0 to 24");
        return fallback;
    }

    private static float Density(float? value, string name, float fallback, Action<string, string, string> skip)
    {
        if (!value.HasValue)
            return fallback;
        if (FiniteFloatValidator.IsFinite(value.Value) && value.Value > 0f)
            return value.Value;
        skip("conditions", name, name + " must be a number above 0");
        return fallback;
    }

    private static void ReadGrounds(JToken? token, ConditionsConfig into, Action<string, string, string> skip)
    {
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject block))
        {
            skip("grounds", "", "the block must be an object");
            return;
        }
        foreach (var member in block.Properties())
        {
            if (member.Name != "scenes")
            {
                skip("grounds", "", "unknown member '" + member.Name + "' (the block has scenes)");
                return;
            }
        }
        if (block["scenes"] == null)
            return;
        if (!(block["scenes"] is JObject scenes))
        {
            skip("grounds", "scenes", "scenes must be an object of scene-name starts to grounds");
            return;
        }
        foreach (var scene in scenes.Properties())
            ReadScene(scene, into, skip);
    }

    private static void ReadScene(JProperty scene, ConditionsConfig into, Action<string, string, string> skip)
    {
        if (scene.Name.StartsWith("_", StringComparison.Ordinal))
            return;
        if (string.IsNullOrWhiteSpace(scene.Name))
            skip("grounds.scenes", scene.Name, "an empty scene-name start would match every scene");
        else if (scene.Value.Type != JTokenType.String || !ConditionNames.TryGround((string?)scene.Value, out var ground))
            skip("grounds.scenes", scene.Name, "the ground must be plain, steppe, desert, forest, snow, swamp or mountain");
        else if (into.SceneGrounds.ContainsKey(scene.Name))
            skip("grounds.scenes", scene.Name, "another start that differs only in case is already set");
        else
            into.SceneGrounds[scene.Name] = ground;
    }

    private sealed class RawBands
    {
        public float? DayFrom { get; set; }

        public float? NightFrom { get; set; }

        public float? RainFrom { get; set; }

        public float? SnowFrom { get; set; }

        public float? FogFrom { get; set; }
    }
}
