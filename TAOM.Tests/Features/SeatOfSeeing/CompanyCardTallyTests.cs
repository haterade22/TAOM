using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The strength baseline of each company and the "+" while reinforcements have just joined it.</summary>
[TestClass]
public class CompanyCardTallyTests
{
    [TestMethod]
    public void Observe_InDeployment_TheBaselineIsWhoIsAliveNow()
    {
        var tally = new CompanyCardTally();

        tally.Observe(0, 60, 0, 0, battle: false, now: 0f);
        tally.Observe(0, 100, 0, 0, battle: false, now: 1f);
        tally.Observe(0, 70, 0, 0, battle: false, now: 2f);

        Assert.AreEqual(70, tally.Baseline(0));
        Assert.IsTrue(tally.HadSoldiers(0));
    }

    [TestMethod]
    public void Observe_DuringTheSettleSeconds_ATransferMovesTheBaselineToo()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: false, now: 0f);
        tally.Observe(1, 40, 0, 0, battle: false, now: 0f);
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(1, 40, 0, 0, battle: true, now: 10f);

        tally.Observe(0, 70, joined: 0, moved: -30, battle: true, now: 11f);
        tally.Observe(1, 70, joined: 0, moved: 30, battle: true, now: 11f);

        Assert.AreEqual(70, tally.Baseline(0));
        Assert.AreEqual(70, tally.Baseline(1));
    }

    [TestMethod]
    public void Observe_DuringTheSettleSeconds_TakesTheMaxAndIgnoresJoiners()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 80, 0, 0, battle: true, now: 10f);

        tally.Observe(0, 100, joined: 100, moved: 0, battle: true, now: 12.9f);

        Assert.AreEqual(100, tally.Baseline(0));
        Assert.IsFalse(tally.Reinforced(0, 12.9f));
    }

    [TestMethod]
    public void Observe_AfterTheSettleSeconds_AJoinerRaisesTheBaselineAndShowsPlus()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(0, 70, 0, 0, battle: true, now: 20f);

        tally.Observe(0, 90, joined: 20, moved: 0, battle: true, now: 21f);

        Assert.AreEqual(120, tally.Baseline(0));
        Assert.IsTrue(tally.Reinforced(0, 21f));
    }

    [TestMethod]
    public void Reinforced_IsGoneAtTenSeconds_AndNotBefore()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(0, 100, joined: 5, moved: 0, battle: true, now: 20f);

        Assert.IsTrue(tally.Reinforced(0, 29.9f));
        Assert.IsFalse(tally.Reinforced(0, 30f));
    }

    [TestMethod]
    public void Reinforced_ANewJoinerRestartsTheTimer()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(0, 100, 5, 0, battle: true, now: 20f);
        tally.Observe(0, 105, 5, 0, battle: true, now: 28f);

        Assert.IsTrue(tally.Reinforced(0, 37f));
    }

    [TestMethod]
    public void Observe_Losses_NeverLowerTheBaseline()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);

        tally.Observe(0, 40, 0, 0, battle: true, now: 30f);
        tally.Observe(0, 0, 0, 0, battle: true, now: 31f);

        Assert.AreEqual(100, tally.Baseline(0));
        Assert.IsTrue(tally.HadSoldiers(0));
    }

    [TestMethod]
    public void Observe_ASoldierMovedOut_LowersTheSourceBaselineWithHim()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(0, 60, 0, 0, battle: true, now: 20f);

        tally.Observe(0, 30, joined: 0, moved: -30, battle: true, now: 21f);

        Assert.AreEqual(70, tally.Baseline(0));
        Assert.IsFalse(tally.Reinforced(0, 21f));
    }

    [TestMethod]
    public void Observe_SoldiersMovedIn_RaiseTheTargetBaselineAndShowNoPlus()
    {
        var tally = new CompanyCardTally();
        tally.Observe(1, 40, 0, 0, battle: true, now: 10f);
        tally.Observe(1, 40, 0, 0, battle: true, now: 20f);

        tally.Observe(1, 70, joined: 0, moved: 30, battle: true, now: 21f);

        Assert.AreEqual(70, tally.Baseline(1));
        Assert.IsFalse(tally.Reinforced(1, 21f));
    }

    [TestMethod]
    public void Observe_AMoveOutBeyondTheLosses_NeverDropsTheBaselineBelowWhoIsAlive()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: true, now: 10f);
        tally.Observe(0, 100, 0, 0, battle: true, now: 20f);

        tally.Observe(0, 100, joined: 0, moved: -150, battle: true, now: 21f);

        Assert.AreEqual(100, tally.Baseline(0));
    }

    [TestMethod]
    public void Companies_AreTalliedSeparately()
    {
        var tally = new CompanyCardTally();
        tally.Observe(0, 100, 0, 0, battle: false, now: 0f);
        tally.Observe(3, 25, 0, 0, battle: false, now: 0f);

        Assert.AreEqual(100, tally.Baseline(0));
        Assert.AreEqual(25, tally.Baseline(3));
        Assert.AreEqual(0, tally.Baseline(5));
        Assert.IsFalse(tally.HadSoldiers(5));
    }

    [TestMethod]
    public void Observe_AnIndexOutsideTheEightCompanies_IsIgnored()
    {
        var tally = new CompanyCardTally();

        tally.Observe(-1, 10, 0, 0, battle: false, now: 0f);
        tally.Observe(8, 10, 0, 0, battle: false, now: 0f);

        Assert.AreEqual(0, tally.Baseline(-1));
        Assert.AreEqual(0, tally.Baseline(8));
        Assert.IsFalse(tally.Reinforced(8, 1f));
    }
}
