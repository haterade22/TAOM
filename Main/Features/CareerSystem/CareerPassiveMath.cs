using System;

namespace TAOM.Features.CareerSystem;

// Pure, TaleWorlds-free arithmetic for the two career passives whose consumers are otherwise
// untestable entry points — the Ammo MissionBehavior.OnAgentBuild callback and the StealthBonus
// hunt-score postfix. Keeping the math here makes it 100% unit-testable (ADR-008) and
// the call sites thin boundaries (gamemodels.md rule 4). The other passive math already lives in
// the testable CareerAgentStatService / CareerPassiveService.
public static class CareerPassiveMath
{
    /// <summary>
    /// New ammo amount for a ranged slot given a multiplicative <paramref name="bonus"/>
    /// (0.10 = +10% of the slot's modified max). Never shrinks below the current amount and
    /// clamps to <see cref="short.MaxValue"/> (the engine stores ammo as a short).
    /// </summary>
    public static int BoostAmmo(int modifiedMaxAmount, int currentAmount, float bonus)
    {
        if (bonus <= 0f) return currentAmount;
        int boosted = (int)Math.Round(modifiedMaxAmount * (1f + bonus));
        if (boosted > short.MaxValue) boosted = short.MaxValue;
        return boosted > currentAmount ? boosted : currentAmount;
    }

    /// <summary>
    /// An enemy lord's score for hunting a party, lowered by its leader's StealthBonus (#614): 0.10 stealth keeps 90% of
    /// the score, 1 or more keeps none. Zero, a negative or a non-finite stealth keeps the vanilla score exactly, and so
    /// does a score that is not a positive finite number.
    /// </summary>
    public static float ScaleHuntScore(float score, float stealth)
        => stealth > 0f && !float.IsInfinity(stealth) && score > 0f && !float.IsInfinity(score)
            ? score * Math.Max(0f, 1f - stealth)
            : score;
}
