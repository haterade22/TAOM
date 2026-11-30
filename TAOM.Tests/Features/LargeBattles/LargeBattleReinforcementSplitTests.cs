using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.LargeBattles;
using TAOM.Features.LargeBattles.Domain;

namespace TAOM.Tests.Features.LargeBattles;

/// <summary>
/// Each Custom Battle side may muster up to the whole slot cap, so both sides together can exceed it. The engine then
/// spawns the initial share (the battle size) and keeps the rest as reinforcements: Init moves an initial spawn above the
/// side's share into RemainingSpawnNumber (DefaultBattleMissionAgentSpawnLogic.cs lines 428 to 440), and the custom wave
/// settings cap no wave count (MissionSpawnSettings.maximumReinforcementWaveCount 0), so nothing is cut.
/// </summary>
[TestClass]
public class LargeBattleReinforcementSplitTests
{
    private const float CustomBattleMaxSideRatio = 0.75f;

    private static (int Size, BattleSplit Split) Fit(int slots, int engineSlots, int perSide)
    {
        var settings = Substitute.For<ILargeBattlesSettingsProvider>();
        settings.Get().Returns(new LargeBattlesSettings(true, slots));
        var adapter = Substitute.For<ILargeBattleAdapter>();
        adapter.EngineSlots.Returns(engineSlots);
        var logic = new object();
        var spawnSettings = new object();
        adapter.TryRead(logic, spawnSettings, out Arg.Any<LargeBattleFacts>())
            .Returns(x => { x[2] = new LargeBattleFacts(0, 1000, 0, 0, CustomBattleMaxSideRatio, 1f); return true; });
        var coop = Substitute.For<ICoopSessionProvider>();
        coop.IsAuthority.Returns(true);

        var service = new LargeBattleService(settings, adapter, coop, Substitute.For<IDedicatedServerProvider>(), Substitute.For<IModLogger>());
        int? size = service.FitBattleSize(logic, spawnSettings, perSide, perSide, perSide, perSide);
        Assert.IsNotNull(size);

        var input = new SplitInput(new SideForces(perSide, 0), new SideForces(perSide, 0), perSide, perSide, CustomBattleMaxSideRatio, 1f);
        return (size!.Value, LargeBattleBudget.Split(size.Value, input)!.Value);
    }

    [DataTestMethod]
    [DataRow(2000, 2040, 2000)]
    [DataRow(20000, 20400, 20000)]
    public void TwoFullCapSides_PutTheCapOnTheField_AndKeepTheRestAsReinforcements(int cap, int engineSlots, int perSide)
    {
        var (size, split) = Fit(cap, engineSlots, perSide);

        Assert.AreEqual(cap, size);
        Assert.AreEqual(cap, split.DefenderInitial + split.AttackerInitial);
        Assert.AreEqual(cap / 2, split.DefenderInitial);
        Assert.AreEqual(cap / 2, split.AttackerInitial);
        Assert.AreEqual(cap, split.SlotCost);

        int defenderReinforcements = perSide - split.DefenderInitial;
        int attackerReinforcements = perSide - split.AttackerInitial;
        Assert.AreEqual(cap / 2, defenderReinforcements);
        Assert.AreEqual(cap / 2, attackerReinforcements);
        Assert.AreEqual(2 * perSide, split.DefenderInitial + split.AttackerInitial + defenderReinforcements + attackerReinforcements);
    }

    [TestMethod]
    public void AFullCapSideAgainstAFewMen_KeepsEveryManOfBothSides()
    {
        var input = new SplitInput(new SideForces(2000, 0), new SideForces(100, 0), 2000, 100, CustomBattleMaxSideRatio, 1f);

        var split = LargeBattleBudget.Split(2000, input)!.Value;

        Assert.AreEqual(100, split.AttackerInitial);
        Assert.AreEqual(1900, split.DefenderInitial);
        Assert.AreEqual(100, 2000 - split.DefenderInitial);
    }
}
