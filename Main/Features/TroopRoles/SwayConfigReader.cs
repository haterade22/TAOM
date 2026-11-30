using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the <c>sway</c> block of a culture row in troop_roles.json (#1652 slices 5 and 6). Every field is optional; a field that is not a finite
/// number in its range, a member the block does not know, a block that is not an object, a rage that lacks one of its two fields, and a block that
/// names both a leader loss and a leader rage reject the whole block with one problem, so a typo is never half applied. The ranges: casualtyLoss,
/// killGain, numbers and winning 0 to 3, leaderLoss 0 to 100, leaderRage.seconds 1 to 300 and leaderRage.meleePercent 1 to 100.
/// </summary>
internal static class SwayConfigReader
{
    internal const float MultiplierMax = 3f;
    internal const float LeaderLossMax = 100f;
    internal const float RageSecondsMin = 1f;
    internal const float RageSecondsMax = 300f;
    internal const float RagePercentMin = 1f;
    internal const float RagePercentMax = 100f;

    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    /// <summary>The trait the block gives, or null with <paramref name="problem"/> set. A missing multiplier is one, a missing weight or loss is zero.</summary>
    internal static SwayTrait? Read(JToken token, out string problem)
    {
        problem = "";
        RawSway? raw;
        try
        {
            raw = token.Type == JTokenType.Object ? token.ToObject<RawSway>(Strict) : null;
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return null;
        }
        if (raw == null)
        {
            problem = "sway must be an object";
            return null;
        }
        if (raw.LeaderLoss.HasValue && raw.LeaderRage != null)
        {
            problem = "a culture may name leaderLoss or leaderRage, not both";
            return null;
        }
        problem = Bad(raw.CasualtyLoss, "casualtyLoss", 0f, MultiplierMax) ?? Bad(raw.KillGain, "killGain", 0f, MultiplierMax)
            ?? Bad(raw.Numbers, "numbers", 0f, MultiplierMax) ?? Bad(raw.Winning, "winning", 0f, MultiplierMax)
            ?? Bad(raw.LeaderLoss, "leaderLoss", 0f, LeaderLossMax) ?? BadRage(raw.LeaderRage) ?? "";
        if (problem.Length > 0)
            return null;
        return new SwayTrait(raw.CasualtyLoss ?? 1f, raw.KillGain ?? 1f, raw.Numbers ?? 0f, raw.Winning ?? 0f, raw.LeaderLoss ?? 0f,
            raw.LeaderRage?.Seconds ?? 0f, raw.LeaderRage?.MeleePercent ?? 0f);
    }

    private static string? BadRage(RawRage? rage)
    {
        if (rage == null)
            return null;
        if (!rage.Seconds.HasValue || !rage.MeleePercent.HasValue)
            return "leaderRage needs both seconds and meleePercent";
        return Bad(rage.Seconds, "leaderRage.seconds", RageSecondsMin, RageSecondsMax) ?? Bad(rage.MeleePercent, "leaderRage.meleePercent", RagePercentMin, RagePercentMax);
    }

    private static string? Bad(float? value, string name, float min, float max) =>
        !value.HasValue || FiniteFloatValidator.IsFiniteInRange(value.Value, min, max) ? null : name + " must be a number from " + min + " to " + max;

    private sealed class RawSway
    {
        public float? CasualtyLoss { get; set; }

        public float? KillGain { get; set; }

        public float? Numbers { get; set; }

        public float? Winning { get; set; }

        public float? LeaderLoss { get; set; }

        public RawRage? LeaderRage { get; set; }
    }

    private sealed class RawRage
    {
        public float? Seconds { get; set; }

        public float? MeleePercent { get; set; }
    }
}
