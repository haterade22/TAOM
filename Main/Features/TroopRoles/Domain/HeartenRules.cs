using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Whom a leader's hearten pulse reaches (#1760): every man of his own formation (captain) or every man of his side (commander).</summary>
public enum HeartenReach : byte
{
    Formation,
    Side,
}

/// <summary>
/// A leader's hearten trait (#1760): once every <see cref="IntervalSeconds"/> seconds of battle, rolls <see cref="Chance"/> to cleanse
/// bad role effects from every man in <see cref="Reach"/>. On a win, one 1 / 2 / all roll is drawn per pulse using
/// <see cref="OneShare"/>, <see cref="TwoShare"/> and <see cref="AllShare"/>.
/// </summary>
public sealed class HeartenTrait
{
    public HeartenTrait(float chance, float intervalSeconds, HeartenReach reach, float oneShare, float twoShare, float allShare)
    {
        Chance = chance;
        IntervalSeconds = intervalSeconds;
        Reach = reach;
        OneShare = oneShare;
        TwoShare = twoShare;
        AllShare = allShare;
    }

    public float Chance { get; }

    public float IntervalSeconds { get; }

    public HeartenReach Reach { get; }

    public float OneShare { get; }

    public float TwoShare { get; }

    public float AllShare { get; }
}

/// <summary>Pure roll and reach-name rules for <see cref="HeartenTrait"/> (#1760). Touches no engine type.</summary>
public static class HeartenRules
{
    /// <summary>True when a hearten pulse wins: finite chance above zero and a finite roll in [0, 1) strictly below chance.</summary>
    public static bool Triggers(HeartenTrait? trait, float roll)
    {
        if (trait == null || !(trait.Chance > 0f) || float.IsInfinity(trait.Chance))
            return false;
        if (float.IsNaN(roll) || float.IsInfinity(roll) || roll < 0f || roll >= 1f)
            return false;
        return roll < trait.Chance;
    }

    /// <summary>
    /// How many bad effects each man in reach loses on a winning pulse: 1, 2, or <see cref="int.MaxValue"/> (all).
    /// Drawn once per winning leader pulse. Returns 0 for a null trait or a roll outside [0, 1).
    /// </summary>
    public static int RemoveCount(HeartenTrait? trait, float roll)
    {
        if (trait == null || float.IsNaN(roll) || float.IsInfinity(roll) || roll < 0f || roll >= 1f)
            return 0;
        if (trait.AllShare > 0f && roll >= 1f - trait.AllShare)
            return int.MaxValue;
        if (roll < trait.OneShare)
            return 1;
        if (trait.TwoShare > 0f)
            return 2;
        return trait.AllShare > 0f ? int.MaxValue : 1;
    }

    /// <summary>Parses the data file's reach name ("formation" or "side", case-insensitive).</summary>
    public static bool TryParseReach(string? name, out HeartenReach reach)
    {
        if (string.Equals(name, "formation", StringComparison.OrdinalIgnoreCase))
        {
            reach = HeartenReach.Formation;
            return true;
        }
        if (string.Equals(name, "side", StringComparison.OrdinalIgnoreCase))
        {
            reach = HeartenReach.Side;
            return true;
        }
        reach = default;
        return false;
    }
}
