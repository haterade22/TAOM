using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the <c>board</c> block of troop_roles.json (#1652 slice 3): the team battle board's settings. A winning margin that is not a fraction above
/// zero and up to one, and a drift ceiling that is not a number from 50 to 100, each revert to their default with one report; a member the block
/// does not know skips the whole block, so a typo is not half applied. Every report goes to the loader's <c>skip</c>, which counts it and logs the warning.
/// </summary>
internal static class BoardConfigReader
{
    private static readonly JsonSerializer Strict = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
    });

    internal static void Read(JObject hand, BoardConfig into, Action<string, string, string> skip)
    {
        var token = hand["board"];
        if (token == null || token.Type == JTokenType.Null)
            return;
        RawBoard? raw;
        try
        {
            raw = token.Type == JTokenType.Object ? token.ToObject<RawBoard>(Strict) : null;
        }
        catch (Exception ex)
        {
            skip("board", "", ex.Message);
            return;
        }
        if (raw == null)
        {
            skip("board", "", "the block must be an object");
            return;
        }
        if (raw.WinningMargin.HasValue)
        {
            if (FiniteFloatValidator.IsFinite(raw.WinningMargin.Value) && raw.WinningMargin.Value > 0f && raw.WinningMargin.Value <= 1f)
                into.WinningMargin = raw.WinningMargin.Value;
            else
                skip("board", "winningMargin", "winningMargin must be a fraction above 0 and up to 1");
        }

        if (!raw.DriftCeiling.HasValue)
            return;
        if (FiniteFloatValidator.IsFiniteInRange(raw.DriftCeiling.Value, SwayMath.MinDriftCeiling, SwayMath.DefaultDriftCeiling))
            into.DriftCeiling = raw.DriftCeiling.Value;
        else
            skip("board", "driftCeiling", "driftCeiling must be a number from 50 to 100");
    }

    private sealed class RawBoard
    {
        public float? WinningMargin { get; set; }

        public float? DriftCeiling { get; set; }
    }
}
