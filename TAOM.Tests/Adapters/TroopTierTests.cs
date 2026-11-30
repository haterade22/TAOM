using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;

namespace TAOM.Tests.Adapters;

/// <summary>
/// The troop tier a morale model reads on the engine's worker thread. The formula is the engine's own
/// (DefaultCharacterStatsModel.GetTier, BasicCharacterObject.GetBattleTier), with TAOM's ceiling of 10
/// (TaomCharacterStatsModel.MaxCharacterTier) in place of the engine's 6 or 7.
/// </summary>
[TestClass]
public class TroopTierTests
{
    private static readonly int[] Levels = { 1, 5, 6, 10, 11, 36, 41, 51, 80 };
    private static readonly int[] Expected = { 0, 0, 1, 1, 2, 7, 8, 10, 10 };

    private sealed class HeroCharacter : BasicCharacterObject
    {
        public override bool IsHero => true;
    }

    // The engine's expression, written the way the engine writes it: a float ceiling, a floor at 0, a ceiling at the maximum.
    private static int Engine(int level) => Math.Min(Math.Max((int)Math.Ceiling((level - 5f) / 5f), 0), TroopTier.Max);

    [TestMethod]
    public void TroopTier_MatchesEngineFormula()
    {
        for (var i = 0; i < Levels.Length; i++)
        {
            Assert.AreEqual(Expected[i], TroopTier.FromLevel(Levels[i]), "level " + Levels[i]);
            Assert.AreEqual(Engine(Levels[i]), TroopTier.FromLevel(Levels[i]), "level " + Levels[i] + " against the engine's expression");
        }
    }

    [TestMethod]
    public void FromLevel_EveryLevelFromBelowZeroTo200_MatchesTheEngineFormula()
    {
        for (var level = -20; level <= 200; level++)
            Assert.AreEqual(Engine(level), TroopTier.FromLevel(level), "level " + level);
    }

    [TestMethod]
    public void Max_IsTaomsCharacterTierCeiling()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopProgression/Models/TaomCharacterStatsModel.cs", stripComments: true);
        StringAssert.Contains(source, "MaxCharacterTier => " + TroopTier.Max + ";");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TroopTier_OfACharacter_MatchesEngineFormula()
    {
        for (var i = 0; i < Levels.Length; i++)
            Assert.AreEqual(Expected[i], TroopTier.Of(new BasicCharacterObject { Level = Levels[i] }), "level " + Levels[i]);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TroopTier_Hero_IsTop()
    {
        Assert.AreEqual(TroopTier.Max, TroopTier.Of(new HeroCharacter { Level = 1 }));
        Assert.AreEqual(TroopTier.Max, TroopTier.Of(new HeroCharacter { Level = 80 }));
    }

    [TestMethod]
    public void Of_NoCharacter_IsZero() => Assert.AreEqual(0, TroopTier.Of(null));
}
