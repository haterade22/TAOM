using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.WreckageRecovery;

namespace TAOM.Tests.Features.WreckageRecovery;

/// <summary>
/// The recovery rules (#1644): only wounded troops, tier at or below vanilla's limit, no heroes, none that would desert the
/// main party, each type limited to the number that fell wounded, and a draw without replacement.
/// </summary>
[TestClass]
public class WreckageRecoveryRulesTests
{
    private static WreckageCasualty<string> Wounded(string troop, int tier, int count, bool isHero = false)
        => new(troop, tier, isHero, count);

    private static List<RecoverableTroop<string>> Pool(int tierLimit, params WreckageCasualty<string>[] wounded)
        => WreckageRecoveryRules.Pool(wounded, tierLimit, troop => troop.StartsWith("orc"));

    [TestMethod]
    public void Pool_KeepsWoundedAtOrBelowTheTierLimit()
    {
        var pool = Pool(3, Wounded("gondor_t3", 3, 2), Wounded("gondor_t4", 4, 5));

        CollectionAssert.AreEqual(new[] { "gondor_t3" }, pool.Select(p => p.Troop).ToArray());
        Assert.AreEqual(2, pool[0].Count);
    }

    [TestMethod]
    public void Pool_DropsHeroes()
        => Assert.AreEqual(0, Pool(3, Wounded("wanderer", 1, 1, isHero: true)).Count);

    [TestMethod]
    public void Pool_DropsTroopsThatWouldDesertTheMainParty()
    {
        var pool = Pool(3, Wounded("orc_t2", 2, 7), Wounded("gondor_t2", 2, 1));

        CollectionAssert.AreEqual(new[] { "gondor_t2" }, pool.Select(p => p.Troop).ToArray());
    }

    [TestMethod]
    public void Pool_MergesOneTroopFromBothSides_SummingItsCounts()
    {
        var pool = Pool(3, Wounded("gondor_t2", 2, 2), Wounded("rohan_t1", 1, 1), Wounded("gondor_t2", 2, 3));

        Assert.AreEqual(2, pool.Count);
        Assert.AreEqual(5, pool.Single(p => p.Troop == "gondor_t2").Count);
    }

    [TestMethod]
    public void Pool_DropsStacksWithNoWounded()
        => Assert.AreEqual(0, Pool(3, Wounded("gondor_t2", 2, 0), Wounded("rohan_t1", 1, -1)).Count);

    [TestMethod]
    public void Total_SumsTheCounts()
        => Assert.AreEqual(4, WreckageRecoveryRules.Total(Pool(3, Wounded("a", 1, 1), Wounded("b", 1, 3))));

    [DataTestMethod]
    [DataRow(12, 4, 4)]
    [DataRow(3, 4, 3)]
    [DataRow(5, 0, 0)]
    [DataRow(-2, 4, 0)]
    public void CapFound_NeverExceedsTheRecoverableWounded(int rolled, int recoverable, int expected)
        => Assert.AreEqual(expected, WreckageRecoveryRules.CapFound(rolled, recoverable));

    [TestMethod]
    public void Draw_NeverTakesMoreOfATypeThanFellWounded()
    {
        var pool = Pool(3, Wounded("a", 1, 1), Wounded("b", 1, 2));

        // Always the first remaining troop: a once, then b twice, then the pool is empty.
        var drawn = WreckageRecoveryRules.Draw(pool, 10, _ => 0);

        CollectionAssert.AreEqual(new[] { "a", "b", "b" }, drawn);
    }

    [TestMethod]
    public void Draw_WeighsEachTypeByItsCount()
    {
        var pool = Pool(3, Wounded("a", 3, 3), Wounded("b", 1, 1));

        // Total 4: a roll of 0, 1 or 2 lands on a. A pick by type, not by count, would take index 1, which is b.
        var drawn = WreckageRecoveryRules.Draw(pool, 1, _ => 1);

        CollectionAssert.AreEqual(new[] { "a" }, drawn);
    }

    [TestMethod]
    public void Explanation_ForRecoveredTroops_IsVanillasWoundedTroopsLine()
        => Assert.AreEqual("{=c7tVGjOl}some wounded troops", WreckageRecoveryRules.Explanation(3));

    [TestMethod]
    public void Explanation_ForAnEmptyDraw_IsVanillasNothingOfValueLine_SoTheResultsMenuHasALine()
        => Assert.AreEqual("{=raa8Qxeh}nothing of value", WreckageRecoveryRules.Explanation(0));

    [TestMethod]
    public void Draw_TakesTheAskedCount_AndLeavesThePoolUnchanged()
    {
        var pool = Pool(3, Wounded("a", 1, 5));

        var drawn = WreckageRecoveryRules.Draw(pool, 2, _ => 0);

        Assert.AreEqual(2, drawn.Count);
        Assert.AreEqual(5, pool[0].Count, "the draw works on a copy");
    }

    [DataTestMethod]
    [DataRow(0, false)]
    [DataRow(1, false)]
    [DataRow(2, true)]
    [DataRow(9, true)]
    public void CanOffer_NeedsVanillasSmallestRoll_SoTheSurgeonSavesAtLeastOne(int recoverable, bool expected)
        => Assert.AreEqual(expected, WreckageRecoveryRules.CanOffer(recoverable));

    [TestMethod]
    public void Pool_DropsAStackWithNoTroop()
        => Assert.AreEqual(0, Pool(3, Wounded(null!, 1, 2)).Count);

    [DataTestMethod]
    [DataRow(-5)]
    [DataRow(99)]
    public void Draw_ClampsAnOutOfRangeRoll_AndStillEnds(int roll)
    {
        var pool = Pool(3, Wounded("a", 1, 1), Wounded("b", 1, 1));

        var drawn = WreckageRecoveryRules.Draw(pool, 2, _ => roll);

        CollectionAssert.AreEquivalent(new[] { "a", "b" }, drawn);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Draw_ForNoTroops_ReturnsNothing(int count)
        => Assert.AreEqual(0, WreckageRecoveryRules.Draw(Pool(3, Wounded("a", 1, 3)), count, _ => 0).Count);

    [TestMethod]
    public void Draw_FromAnEmptyPool_ReturnsNothing()
        => Assert.AreEqual(0, WreckageRecoveryRules.Draw(new List<RecoverableTroop<string>>(), 3, _ => 0).Count);
}
