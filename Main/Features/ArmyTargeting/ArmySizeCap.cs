using System;
using System.Collections.Generic;
using TAOM.Core.Validation;

namespace TAOM.Features.ArmyTargeting;

public static class ArmySizeCap
{
    public const int MinParties = 2;
    public const float MinSiegeStrength = 1000f;
    private const double ShareTolerance = 0.0001;

    public static int MaxParties(float share, int realmWarParties) =>
        Math.Max(MinParties, (int)Math.Ceiling(share * (double)realmWarParties - ShareTolerance));

    public static int Excess(float share, int realmWarParties, int memberCount)
    {
        if (!(share < 1f))
            return 0;
        return Math.Max(0, memberCount + 1 - MaxParties(share, realmWarParties));
    }

    public static int RemoveCount<T>(int excess, T leader, IReadOnlyList<T> members, Func<T, float> strengthOf)
    {
        float kept = strengthOf(leader);
        int firstKept = members.Count;
        while (firstKept > 0 && !(kept >= MinSiegeStrength))
            kept += strengthOf(members[--firstKept]);
        return FiniteFloatValidator.IsFinite(kept) ? Math.Min(excess, firstKept) : 0;
    }
}
