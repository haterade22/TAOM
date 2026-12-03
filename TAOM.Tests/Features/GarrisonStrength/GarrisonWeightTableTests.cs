using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.GarrisonStrength;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
public class GarrisonWeightTableTests
{
    private const float Tol = 0.0001f;

    private GarrisonWeightTable _sut = null!;
    private GarrisonStrengthService _service = null!;

    [TestInitialize]
    public void Setup()
    {
        _sut = new GarrisonWeightTable();
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(new GarrisonStrengthConfig { Enabled = true });
        _service = new GarrisonStrengthService(provider);
    }

    private float WeightOf(string realm, string fort)
    {
        Assert.IsTrue(_sut.TryWeight(realm, fort, out var weight), "the table of " + realm + " is stored");
        return weight;
    }

    private void Store(string realm, params (string Fort, float Raw)[] forts) =>
        _sut.Store(realm, forts.ToDictionary(f => f.Fort, f => f.Raw));

    [TestMethod]
    public void TryWeight_NothingStored_IsFalse_AndTheWeightIsOne()
    {
        Assert.IsFalse(_sut.TryWeight("gondor", "castle_a", out var weight));
        Assert.AreEqual(1f, weight, 0f);
    }

    [TestMethod]
    public void Store_ScalesTheRawWeightsToAMeanOfOne()
    {
        Store("gondor", ("a", 1f), ("b", 2f), ("c", 3f));

        Assert.AreEqual(0.5f, WeightOf("gondor", "a"), Tol);
        Assert.AreEqual(1f, WeightOf("gondor", "b"), Tol);
        Assert.AreEqual(1.5f, WeightOf("gondor", "c"), Tol);
    }

    [TestMethod]
    public void Store_AnyRealm_HasTheMeanWeightOfOne_SoItsTotalDoesNotMove()
    {
        var raws = new[] { 0.7f, 1f, 1.25f, 1.6f, 2.9f, 4.8f, 1f, 1f };
        Store("rohan", raws.Select((r, i) => ("fort" + i, r)).ToArray());

        float sum = raws.Select((_, i) => WeightOf("rohan", "fort" + i)).Sum();

        Assert.AreEqual(raws.Length, sum, 0.001f);
    }

    [TestMethod]
    public void Store_ARealmOfOne_GetsOne() => Assert.AreEqual(1f, StoreOne(7.3f), Tol);

    private float StoreOne(float raw)
    {
        Store("lonely", ("only", raw));
        return WeightOf("lonely", "only");
    }

    [TestMethod]
    public void Store_EachRealmIsItsOwnMean()
    {
        Store("gondor", ("g1", 1f), ("g2", 3f));
        Store("mordor", ("m1", 10f), ("m2", 30f));

        Assert.AreEqual(WeightOf("gondor", "g1"), WeightOf("mordor", "m1"), Tol);
        Assert.AreEqual(0.5f, WeightOf("mordor", "m1"), Tol);
        Assert.AreEqual(1.5f, WeightOf("mordor", "m2"), Tol);
    }

    [TestMethod]
    public void Store_CrownAboveKeyAboveStandard_AtEqualExposure()
    {
        Store("rohan",
            ("standard", _service.RawWeight(FortTier.Standard, 2f)),
            ("key", _service.RawWeight(FortTier.Key, 2f)),
            ("crown", _service.RawWeight(FortTier.Crown, 2f)));

        float standard = WeightOf("rohan", "standard");
        float key = WeightOf("rohan", "key");
        float crown = WeightOf("rohan", "crown");

        Assert.IsTrue(standard < key && key < crown, standard + " " + key + " " + crown);
    }

    [TestMethod]
    public void Store_AFrontFortAboveAnInlandFort_AtEqualRank()
    {
        Store("gondor",
            ("front", _service.RawWeight(FortTier.Standard, 3f)),
            ("inland", _service.RawWeight(FortTier.Standard, 1f)));

        Assert.IsTrue(WeightOf("gondor", "front") > WeightOf("gondor", "inland"));
    }

    [TestMethod]
    public void TryWeight_AFortMissingFromAFreshTable_IsTrueWithWeightOne()
    {
        Store("gondor", ("a", 2f), ("b", 4f));

        Assert.IsTrue(_sut.TryWeight("gondor", "village_x", out var weight));
        Assert.AreEqual(1f, weight, 0f);
    }

    [TestMethod]
    public void TryWeight_ARealmWithNoTable_IsFalse()
    {
        Store("gondor", ("a", 2f));

        Assert.IsFalse(_sut.TryWeight("mordor", "a", out var weight));
        Assert.AreEqual(1f, weight, 0f);
    }

    [TestMethod]
    public void Store_TheLastReadRealmAgain_GivesTheNewWeights()
    {
        Store("gondor", ("a", 1f), ("b", 3f));
        Assert.AreEqual(0.5f, WeightOf("gondor", "a"), Tol);

        Store("gondor", ("a", 3f), ("b", 1f));

        Assert.AreEqual(1.5f, WeightOf("gondor", "a"), Tol);
    }

    [TestMethod]
    public void TryWeight_TwoRealmsInTurn_EachReadsItsOwnTable()
    {
        Store("gondor", ("a", 1f), ("b", 3f));
        Store("mordor", ("a", 3f), ("b", 1f));

        for (int i = 0; i < 2; i++)
        {
            Assert.AreEqual(0.5f, WeightOf("gondor", "a"), Tol);
            Assert.AreEqual(1.5f, WeightOf("mordor", "a"), Tol);
        }

        Assert.IsFalse(_sut.TryWeight("rohan", "a", out _));
        Assert.AreEqual(1.5f, WeightOf("mordor", "a"), Tol, "a miss does not change the realm that was read last");
    }

    [TestMethod]
    public void Clear_DropsEveryRealm_TheLastReadOneToo()
    {
        Store("gondor", ("g", 2f));
        Store("mordor", ("m", 2f));
        WeightOf("mordor", "m");

        _sut.Clear();

        Assert.IsFalse(_sut.TryWeight("gondor", "g", out _));
        Assert.IsFalse(_sut.TryWeight("mordor", "m", out _));
    }

    [TestMethod]
    public void Store_ARealmWithNoForts_IsAStoredEmptyTable_SoItIsNotRebuiltAllDay()
    {
        Store("empty");

        Assert.AreEqual(1f, WeightOf("empty", "anything"), 0f);
    }
}
