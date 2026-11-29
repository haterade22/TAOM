using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.LargeBattles;

namespace TAOM.Tests.Features.LargeBattles;

[TestClass]
public class LargeBattleServiceTests
{
    private sealed class Rig
    {
        public readonly ILargeBattlesSettingsProvider Settings = Substitute.For<ILargeBattlesSettingsProvider>();
        public readonly ILargeBattleAdapter Adapter = Substitute.For<ILargeBattleAdapter>();
        public readonly ICoopSessionProvider Coop = Substitute.For<ICoopSessionProvider>();
        public readonly IDedicatedServerProvider Dedicated = Substitute.For<IDedicatedServerProvider>();
        public readonly object Logic = new();
        public readonly object SpawnSettings = new();

        public Rig(bool enabled = true, int slots = 2000)
        {
            Settings.Get().Returns(new LargeBattlesSettings(enabled, slots));
            Coop.IsAuthority.Returns(true);
            Adapter.EngineSlots.Returns(2040);
            Facts(new LargeBattleFacts(0, 1000, 0, 0, 0.75f, 1f));
        }

        public void Facts(LargeBattleFacts facts) =>
            Adapter.TryRead(Logic, SpawnSettings, out Arg.Any<LargeBattleFacts>()).Returns(x => { x[2] = facts; return true; });

        public int? Fit() => new LargeBattleService(Settings, Adapter, Coop, Dedicated, Substitute.For<IModLogger>())
            .FitBattleSize(Logic, SpawnSettings, 3000, 3000, 3000, 3000);

        public LargeBattleService Service() => new(Settings, Adapter, Coop, Dedicated, Substitute.For<IModLogger>());
    }

    [TestMethod]
    public void Off_ChangesNothing_AndReadsNoEngineState()
    {
        var rig = new Rig(enabled: false);

        Assert.IsNull(rig.Fit());
        rig.Adapter.DidNotReceiveWithAnyArgs().TryRead(default!, default!, out _);
        rig.Adapter.DidNotReceiveWithAnyArgs().SetBattleSize(default!, 0);
        Assert.IsNull(rig.Service().CustomBattleMaxArmySize());
        Assert.IsNull(rig.Service().CustomBattleMaxTotalTroops());
    }

    [TestMethod]
    public void On_RaisesTheBattleSizeToTheSlotBudget()
    {
        var rig = new Rig();

        Assert.AreEqual(2000, rig.Fit());
        rig.Adapter.Received(1).SetBattleSize(rig.Logic, 2000);
    }

    [TestMethod]
    public void TheSetting_LimitsTheBattle() => Assert.AreEqual(1200, new Rig(slots: 1200).Fit());

    [TestMethod]
    public void TheEngineCapacity_LessTheReserve_LimitsTheBattle()
    {
        var rig = new Rig();
        rig.Adapter.EngineSlots.Returns(1500);

        Assert.AreEqual(1460, rig.Fit());
    }

    [DataTestMethod]
    [DataRow(2040, 2000)]
    [DataRow(8160, 8120)]
    [DataRow(20400, 20000)]
    public void ATwentyThousandSetting_IsHeldToTheEngineCapacity(int engine, int expected)
    {
        var rig = new Rig(slots: 20000);
        rig.Adapter.EngineSlots.Returns(engine);

        Assert.AreEqual(expected, rig.Service().FitBattleSize(rig.Logic, rig.SpawnSettings, 12000, 12000, 12000, 12000));
        Assert.AreEqual(expected, rig.Service().CustomBattleMaxTotalTroops());
        Assert.AreEqual(expected * 3 / 4, rig.Service().CustomBattleMaxArmySize());
    }

    [TestMethod]
    public void AgentsAlreadyInTheMission_UseUpTheBudget()
    {
        var rig = new Rig();
        rig.Facts(new LargeBattleFacts(100, 1000, 0, 0, 0.75f, 1f));

        Assert.AreEqual(1900, rig.Fit());
    }

    [TestMethod]
    public void ABattleTheAdapterRefuses_StaysVanilla()
    {
        var rig = new Rig();
        rig.Adapter.TryRead(rig.Logic, rig.SpawnSettings, out Arg.Any<LargeBattleFacts>()).Returns(false);

        Assert.IsNull(rig.Fit());
        rig.Adapter.DidNotReceiveWithAnyArgs().SetBattleSize(default!, 0);
    }

    [TestMethod]
    public void ARiderBattle_GainsNothingOverVanilla()
    {
        var rig = new Rig();
        rig.Facts(new LargeBattleFacts(0, 1000, 3000, 3000, 0.75f, 1f));

        Assert.IsNull(rig.Fit());
    }

    [TestMethod]
    public void TheRiders_AreCostedAsIfTheySpawnFirst()
    {
        var rig = new Rig();
        rig.Facts(new LargeBattleFacts(0, 1000, 300, 300, 0.75f, 1f));

        Assert.AreEqual(1400, rig.Fit());
    }

    [DataTestMethod]
    [DataRow(0.75f, 1.0f, 1400)]
    [DataRow(0.75f, 1.8f, 1600)]
    [DataRow(0.5f, 1.8f, 1400)]
    public void TheSpawnSettingsRatios_ShapeTheSplitAndSoTheBudget(float maxSideRatio, float defenderAdvantage, int expected)
    {
        var rig = new Rig();
        rig.Facts(new LargeBattleFacts(0, 1000, 0, 600, maxSideRatio, defenderAdvantage));

        Assert.AreEqual(expected, rig.Fit());
    }

    [TestMethod]
    public void InACoopSession_ChangesNothing()
    {
        var rig = new Rig();
        rig.Coop.IsSessionActive.Returns(true);

        Assert.IsNull(rig.Fit());
        Assert.IsNull(rig.Service().CustomBattleMaxArmySize());
        Assert.IsNull(rig.Service().CustomBattleMaxTotalTroops());
        rig.Adapter.DidNotReceiveWithAnyArgs().SetBattleSize(default!, 0);
    }

    [TestMethod]
    public void OnADedicatedServer_ChangesNothing()
    {
        var rig = new Rig();
        rig.Dedicated.IsDedicatedServer.Returns(true);

        Assert.IsNull(rig.Fit());
    }

    [TestMethod]
    public void AClientThatDefersToTheHost_ChangesNothing()
    {
        var rig = new Rig();
        rig.Coop.ShouldDeferToHost.Returns(true);

        Assert.IsNull(rig.Fit());
    }

    [TestMethod]
    public void CustomBattleMaxArmySize_IsThreeQuartersOfTheSlotCap()
    {
        Assert.AreEqual(1500, new Rig().Service().CustomBattleMaxArmySize());
        Assert.AreEqual(900, new Rig(slots: 1200).Service().CustomBattleMaxArmySize());
    }

    [TestMethod]
    public void CustomBattleMaxTotalTroops_IsTheWholeSlotCap_AndNullWhenItDoesNotApply()
    {
        Assert.AreEqual(2000, new Rig().Service().CustomBattleMaxTotalTroops());
        Assert.AreEqual(1200, new Rig(slots: 1200).Service().CustomBattleMaxTotalTroops());
    }

    [TestMethod]
    public void AFaultInTheAdapter_ReachesTheCallerSoThePatchCanKeepVanilla()
    {
        var rig = new Rig();
        rig.Adapter.When(a => a.SetBattleSize(Arg.Any<object>(), Arg.Any<int>())).Do(_ => throw new InvalidOperationException("field gone"));

        Assert.ThrowsException<InvalidOperationException>(() => rig.Fit());
    }
}
