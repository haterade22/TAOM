using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Analytical strike odds verified against exact edge cases and 200,000 simulated strikes.</summary>
[TestClass]
public class StrikeOddsTests
{
    private const int SampleStrikes = 200_000;

    private static (double HitRate, double AverageWound, double KillRate) Simulate(BlowTerms terms, int diceCount, int targetHp, uint seed)
    {
        var dice = new BoardDice(seed);
        long woundsTotal = 0;
        long kills = 0;
        long dieHits = 0;
        long totalDice = (long)SampleStrikes * diceCount;

        for (var strike = 0; strike < SampleStrikes; strike++)
        {
            var hpLeft = targetHp;
            for (var d = 0; d < diceCount; d++)
            {
                var roll = dice.Roll(BlowTerms.DiceFaces);
                var outcome = terms.Judge(roll);
                if (outcome == BlowOutcome.Hit && dice.Chance(terms.WardPercent))
                    outcome = BlowOutcome.Ward;
                if (outcome != BlowOutcome.Hit && outcome != BlowOutcome.Critical)
                    continue;

                dieHits++;
                var rolled = terms.Damage.Roll(dice, outcome == BlowOutcome.Critical);
                var wound = terms.Wound(rolled);
                var dealt = Math.Min(hpLeft, wound);
                hpLeft -= dealt;
            }

            woundsTotal += targetHp - hpLeft;
            if (hpLeft <= 0)
                kills++;
        }

        return ((double)dieHits / totalDice, (double)woundsTotal / SampleStrikes, (double)kills / SampleStrikes);
    }

    [TestMethod]
    public void Of_ZeroDiceOrZeroHp_ReturnsAllZeros()
    {
        var terms = new BlowTerms { Bonus = 5, Defence = 10, Damage = new DamageRoll(1, 6, 0) };

        var noDice = StrikeOdds.Of(terms, 0, 20);
        var noHp = StrikeOdds.Of(terms, 4, 0);

        Assert.AreEqual(0, noDice.Dice);
        Assert.AreEqual(0.0, noDice.HitChance);
        Assert.AreEqual(0.0, noDice.AverageWound);
        Assert.AreEqual(0.0, noDice.KillChance);
        Assert.AreEqual(0, noHp.Dice);
        Assert.AreEqual(0.0, noHp.HitChance);
        Assert.AreEqual(0.0, noHp.AverageWound);
        Assert.AreEqual(0.0, noHp.KillChance);
    }

    [TestMethod]
    public void Of_MissileWithWard_ReducesPlainHitsAndNeverWardsCritical()
    {
        var terms = new BlowTerms
        {
            Missile = true,
            Bonus = 2,
            Defence = 12,
            WardPercent = 100,
            Damage = new DamageRoll(1, 1, 3),
        };

        var odds = StrikeOdds.Of(terms, 1, 20);

        Assert.AreEqual(0.05, odds.HitChance, 1e-9);
        Assert.AreEqual(0.05 * 5, odds.AverageWound, 1e-9);
    }

    [TestMethod]
    public void Of_LargeDamageDice_CapsAverageWoundAtTargetHp()
    {
        var terms = new BlowTerms
        {
            Bonus = 40,
            Defence = 10,
            Damage = new DamageRoll(1, 1, 20),
        };

        var odds = StrikeOdds.Of(terms, 1, 5);

        Assert.AreEqual(0.95, odds.HitChance, 1e-9);
        Assert.AreEqual(0.95 * 5, odds.AverageWound, 1e-9);
        Assert.AreEqual(0.95, odds.KillChance, 1e-9);
    }

    [TestMethod]
    public void Of_MeleeStrike_MatchesTwoHundredThousandRolledStrikesWithinOnePercent()
    {
        var terms = new BlowTerms
        {
            Bonus = 6,
            Defence = 15,
            ShieldDefence = 2,
            ParryMargin = 6,
            Damage = new DamageRoll(2, 6, 1),
            DamagePercent = 25,
            ArmourPercent = 20,
            ResistPercent = 10,
        };
        const int diceCount = 4;
        const int targetHp = 22;

        var expected = StrikeOdds.Of(terms, diceCount, targetHp);
        var actual = Simulate(terms, diceCount, targetHp, seed: 1337);

        Assert.AreEqual(expected.HitChance, actual.HitRate, 0.01);
        Assert.AreEqual(expected.AverageWound, actual.AverageWound, expected.AverageWound * 0.01);
        Assert.AreEqual(expected.KillChance, actual.KillRate, 0.01);
    }

    [TestMethod]
    public void Of_MissileStrikeWithWard_MatchesTwoHundredThousandRolledStrikesWithinOnePercent()
    {
        var terms = new BlowTerms
        {
            Missile = true,
            Bonus = 4,
            Defence = 13,
            WardPercent = 35,
            Damage = new DamageRoll(1, 8, 2),
            DamagePercent = 15,
            ArmourPercent = 15,
            ResistPercent = 15,
        };
        const int diceCount = 5;
        const int targetHp = 18;

        var expected = StrikeOdds.Of(terms, diceCount, targetHp);
        var actual = Simulate(terms, diceCount, targetHp, seed: 9001);

        Assert.AreEqual(expected.HitChance, actual.HitRate, 0.01);
        Assert.AreEqual(expected.AverageWound, actual.AverageWound, expected.AverageWound * 0.01);
        Assert.AreEqual(expected.KillChance, actual.KillRate, 0.01);
    }
}
