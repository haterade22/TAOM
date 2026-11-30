using Newtonsoft.Json.Linq;
using TAOM.Core.Validation;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The dynamic keys of one <c>when</c> as the loader reads them (#1652 slice 3), before they become an immutable
/// <see cref="DynamicCondition"/>. Each key takes the one kind of value it means: a number above zero for <c>outnumbered</c>, a bool for
/// <c>winning</c> and <c>leaderDead</c>, <c>true</c> alone for <c>still</c> and <c>shieldWall</c> (a false would name every other
/// state), a whole number of one or more for <c>inBody</c>, a fraction above 0 and up to 1 for <c>healthBelow</c>.
/// </summary>
internal sealed class DynamicParts
{
    private float _outnumbered = float.NaN;
    private bool? _winning;
    private bool? _leaderDead;
    private bool _still;
    private bool _shieldWall;
    private bool _braced;
    private int _inBody;
    private float _healthBelow = float.NaN;
    private bool _any;

    /// <summary>
    /// True when <paramref name="member"/> is a dynamic key; its value is then read, and <paramref name="problem"/> is the reason it is
    /// wrong, or empty. False for a key that is not a dynamic one.
    /// </summary>
    internal bool TryRead(JProperty member, out string problem)
    {
        problem = "";
        var value = member.Value;
        switch (member.Name)
        {
            case "outnumbered":
                if (IsNumber(value) && FiniteFloatValidator.IsFinite((float)value) && (float)value > 0f)
                    _outnumbered = (float)value;
                else
                    problem = "when.outnumbered must be a number above 0 (the ratio of enemy to own soldiers)";
                break;
            case "winning":
                if (value.Type == JTokenType.Boolean)
                    _winning = (bool)value;
                else
                    problem = "when.winning must be true or false";
                break;
            case "leaderDead":
                if (value.Type == JTokenType.Boolean)
                    _leaderDead = (bool)value;
                else
                    problem = "when.leaderDead must be true or false";
                break;
            case "still":
                if (value.Type == JTokenType.Boolean && (bool)value)
                    _still = true;
                else
                    problem = "when.still must be true";
                break;
            case "shieldWall":
                if (value.Type == JTokenType.Boolean && (bool)value)
                    _shieldWall = true;
                else
                    problem = "when.shieldWall must be true";
                break;
            case "braced":
                if (value.Type == JTokenType.Boolean && (bool)value)
                    _braced = true;
                else
                    problem = "when.braced must be true";
                break;
            case "inBody":
                if (value.Type == JTokenType.Integer && (long)value >= 1 && (long)value <= int.MaxValue)
                    _inBody = (int)(long)value;
                else
                    problem = "when.inBody must be a whole number of 1 or more";
                break;
            case "healthBelow":
                if (IsNumber(value) && FiniteFloatValidator.IsFinite((float)value) && (float)value > 0f && (float)value <= 1f)
                    _healthBelow = (float)value;
                else
                    problem = "when.healthBelow must be a fraction above 0 and up to 1";
                break;
            default:
                return false;
        }

        _any = true;
        return true;
    }

    /// <summary>The condition the keys made; null when the <c>when</c> named no dynamic key.</summary>
    internal DynamicCondition? ToCondition() =>
        _any ? new DynamicCondition(_outnumbered, _winning, _leaderDead, _still, _shieldWall, _inBody, _healthBelow, _braced) : null;

    private static bool IsNumber(JToken value) => value.Type == JTokenType.Integer || value.Type == JTokenType.Float;
}
