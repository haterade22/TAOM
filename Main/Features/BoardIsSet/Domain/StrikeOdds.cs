using System;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The odds of one strike, counted over every face of every die. What the player reads before the click and what the AI weighs.</summary>
internal sealed class StrikeOdds
{
    private StrikeOdds(int dice, double hit, double wound, double kill)
    {
        Dice = dice;
        HitChance = hit;
        AverageWound = wound;
        KillChance = kill;
    }

    public int Dice { get; }

    /// <summary>The chance of one die to wound, 0 to 1, the ward already counted.</summary>
    public double HitChance { get; }

    /// <summary>The hit points the strike takes on average, never more than the squad has.</summary>
    public double AverageWound { get; }

    /// <summary>The chance that this one strike destroys the squad.</summary>
    public double KillChance { get; }

    public static StrikeOdds Of(BlowTerms terms, int dice, int targetHp)
    {
        if (dice <= 0 || targetHp <= 0)
            return new StrikeOdds(0, 0, 0, 0);

        var one = WoundChances(terms, targetHp);
        var gone = new double[targetHp + 1];
        gone[0] = 1.0;
        for (var die = 0; die < dice; die++)
        {
            var next = new double[targetHp + 1];
            for (var h = 0; h <= targetHp; h++)
                if (gone[h] > 0)
                    for (var w = 0; w <= targetHp; w++)
                        if (one[w] > 0)
                            next[Math.Min(targetHp, h + w)] += gone[h] * one[w];
            gone = next;
        }

        double average = 0;
        for (var h = 1; h <= targetHp; h++)
            average += h * gone[h];
        return new StrikeOdds(dice, 1.0 - one[0], average, gone[targetHp]);
    }

    /// <summary>The chance of each wound of one die; index 0 is no wound and the last index is the whole squad's hit points or more.</summary>
    private static double[] WoundChances(BlowTerms terms, int targetHp)
    {
        double plain = 0, critical = 0;
        for (var roll = 1; roll <= BlowTerms.DiceFaces; roll++)
        {
            var outcome = terms.Judge(roll);
            if (outcome == BlowOutcome.Critical)
                critical += 1.0 / BlowTerms.DiceFaces;
            else if (outcome == BlowOutcome.Hit)
                plain += 1.0 / BlowTerms.DiceFaces;
        }

        plain *= 1.0 - Math.Min(100, Math.Max(0, terms.WardPercent)) / 100.0;
        var chances = new double[targetHp + 1];
        chances[0] = 1.0 - plain - critical;
        Spread(terms, false, plain, chances);
        Spread(terms, true, critical, chances);
        return chances;
    }

    private static void Spread(BlowTerms terms, bool critical, double chance, double[] chances)
    {
        var sums = SumChances(terms.Damage.DiceRolled(critical), Math.Max(1, terms.Damage.Sides));
        for (var sum = 0; sum < sums.Length; sum++)
            if (sums[sum] > 0)
                chances[Math.Min(chances.Length - 1, terms.Wound(sum + terms.Damage.Bonus))] += chance * sums[sum];
    }

    /// <summary>The chance of each sum of a number of equal dice; the index is the sum.</summary>
    private static double[] SumChances(int dice, int sides)
    {
        var chances = new[] { 1.0 };
        for (var die = 0; die < dice; die++)
        {
            var next = new double[chances.Length + sides];
            for (var sum = 0; sum < chances.Length; sum++)
                for (var face = 1; face <= sides; face++)
                    next[sum + face] += chances[sum] / sides;
            chances = next;
        }

        return chances;
    }
}
