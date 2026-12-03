using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;

namespace TAOM.Client.Features.MapTour;

/// <summary>Reads a tour plan from JSON and refuses a bad one with the reason. The keys are in docs/features/map-tour.md.</summary>
internal static class MapTourPlanParser
{
    private static readonly Regex NameShape = new(@"\A[A-Za-z0-9_-]+\z", RegexOptions.Compiled);

    internal static bool TryParse(string json, out MapTourPlan? plan, out string problem)
    {
        plan = null;
        try
        {
            plan = Read(JObject.Parse(json));
            problem = "";
            return true;
        }
        catch (JsonException ex)
        {
            problem = "the tour plan is not a JSON object: " + ex.Message;
        }
        catch (FormatException ex)
        {
            problem = "the tour plan was refused: " + ex.Message;
        }

        return false;
    }

    private static MapTourPlan Read(JObject root)
    {
        var measure = Number(root["measure_seconds"], "measure_seconds", 1.0, 120.0);
        var settle = Number(root["settle_seconds"], "settle_seconds", 0.5, 60.0);
        var heights = Items(root, "heights").Select(h => (float)Number(h, "heights", MapTourPlan.MinHeight, 10_000.0)).ToArray();
        if (heights.Distinct().Count() != heights.Length)
            throw new FormatException("heights holds one number two times");
        if (heights.Any(h => Math.Abs(h * 10.0 - Math.Round(h * 10.0)) > 0.001))
            throw new FormatException("heights holds a number with more than one decimal, and the log names a place by its height with one decimal");

        var stops = Items(root, "stops").Select(Stop).ToArray();
        var twice = stops.GroupBy(s => s.Name).FirstOrDefault(g => g.Count() > 1);
        if (twice != null)
            throw new FormatException("two stops have the name '" + twice.Key + "'");

        return new MapTourPlan(stops, heights, measure, settle);
    }

    private static MapTourStop Stop(JToken token)
    {
        if (token is not JObject stop)
            throw new FormatException("stops holds something that is not an object");

        if (stop["name"] is not JValue { Value: string name } || !NameShape.IsMatch(name))
            throw new FormatException("each stop needs a name of letters, digits, '_' or '-'");

        return new MapTourStop(name, Coordinate(stop, name, "x"), Coordinate(stop, name, "y"));
    }

    private static float Coordinate(JObject stop, string name, string axis) =>
        (float)Number(stop[axis], "stop '" + name + "' " + axis, -100_000.0, 100_000.0);

    private static IReadOnlyList<JToken> Items(JObject root, string key) =>
        root[key] is JArray { Count: > 0 } items ? items.ToList() : throw new FormatException(key + " must be a list with at least one entry");

    private static double Number(JToken? token, string what, double min, double max)
    {
        if (token is { Type: JTokenType.Integer or JTokenType.Float } && (double)token is var value
            && FiniteFloatValidator.IsFinite(value) && value >= min && value <= max)
            return value;

        throw new FormatException(FormattableString.Invariant($"{what} must be a number from {min} to {max}"));
    }
}
