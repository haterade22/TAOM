using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LargeBattles.Domain;

namespace TAOM.Tests.Features.LargeBattles;

[TestClass]
public class LargeBattleBudgetTests
{
    private static SplitInput Input(SideForces def, SideForces att, int? defInitial = null, int? attInitial = null,
        float ratio = 0.75f, float advantage = 1f) =>
        new(def, att, defInitial ?? def.Troops, attInitial ?? att.Troops, ratio, advantage);

    [DataTestMethod]
    [DataRow(2000, 2040, 40, 2000)]
    [DataRow(2000, 2040, 100, 1940)]
    [DataRow(1500, 2040, 40, 1500)]
    [DataRow(2000, 1020, 40, 980)]
    [DataRow(2000, 30, 40, 0)]
    [DataRow(20000, 2040, 40, 2000)]
    [DataRow(20000, 16320, 40, 16280)]
    [DataRow(20000, 20400, 40, 20000)]
    public void EffectiveSlotCap_IsTheSettingUnderTheEngineCapacityLessTheReserve(int setting, int engine, int reserve, int expected) =>
        Assert.AreEqual(expected, LargeBattleBudget.EffectiveSlotCap(setting, engine, reserve));

    [TestMethod]
    public void EffectiveSlotCap_FollowsALaterEngineRaise() =>
        Assert.AreEqual(2000, LargeBattleBudget.EffectiveSlotCap(2000, 8160, LargeBattleBudget.ReserveSlots));

    [TestMethod]
    public void SlotCost_FootSoldiersCostOneSlotEach() =>
        Assert.AreEqual(50, LargeBattleBudget.SlotCost(new SideForces(100, 0), 50));

    [TestMethod]
    public void SlotCost_RidersCostTwo() =>
        Assert.AreEqual(100, LargeBattleBudget.SlotCost(new SideForces(100, 100), 50));

    [TestMethod]
    public void SlotCost_AssumesEveryRiderIsAmongTheFirstTroopsSpawned() =>
        Assert.AreEqual(80, LargeBattleBudget.SlotCost(new SideForces(100, 30), 50));

    [TestMethod]
    public void SlotCost_FewerInitialTroopsThanRiders_CostsTwoEach() =>
        Assert.AreEqual(40, LargeBattleBudget.SlotCost(new SideForces(100, 30), 20));

    [TestMethod]
    public void SlotCost_NothingSpawned_CostsNothing() =>
        Assert.AreEqual(0, LargeBattleBudget.SlotCost(new SideForces(100, 30), 0));

    [TestMethod]
    public void SideForces_MountedNeverExceedsTroops() =>
        Assert.AreEqual(10, new SideForces(10, 99).Mounted);

    [TestMethod]
    public void Split_EvenSides_SplitTheBattleSizeInHalf()
    {
        var split = LargeBattleBudget.Split(2000, Input(new SideForces(3000, 0), new SideForces(3000, 0)))!.Value;

        Assert.AreEqual(1000, split.DefenderInitial);
        Assert.AreEqual(1000, split.AttackerInitial);
        Assert.AreEqual(2000, split.SlotCost);
    }

    [TestMethod]
    public void Split_ALopsidedBattle_CapsTheLargerSideAtTheRatio()
    {
        var split = LargeBattleBudget.Split(1000, Input(new SideForces(100, 0), new SideForces(5000, 0)))!.Value;

        Assert.AreEqual(100, split.DefenderInitial);
        Assert.AreEqual(900, split.AttackerInitial);
    }

    [TestMethod]
    public void Split_NeverSpawnsMoreThanTheCallerAskedFor()
    {
        var split = LargeBattleBudget.Split(2000, Input(new SideForces(3000, 0), new SideForces(3000, 0), 200, 300))!.Value;

        Assert.AreEqual(200, split.DefenderInitial);
        Assert.AreEqual(300, split.AttackerInitial);
    }

    [TestMethod]
    public void Split_NoTroops_IsNull() =>
        Assert.IsNull(LargeBattleBudget.Split(1000, Input(new SideForces(0, 0), new SideForces(0, 0))));

    [TestMethod]
    public void Split_DefenderAdvantage_ShiftsTheInitialSpawnToTheDefender()
    {
        var even = LargeBattleBudget.Split(1000, Input(new SideForces(2000, 0), new SideForces(2000, 0)))!.Value;
        var favoured = LargeBattleBudget.Split(1000, Input(new SideForces(2000, 0), new SideForces(2000, 0), advantage: 1.4f))!.Value;

        Assert.IsTrue(favoured.DefenderInitial > even.DefenderInitial);
    }

    [TestMethod]
    public void Largest_FootSoldiers_FillTheWholeBudget()
    {
        var largest = LargeBattleBudget.Largest(2000, 1000, Input(new SideForces(3000, 0), new SideForces(3000, 0)))!.Value;

        Assert.AreEqual(2000, largest.BattleSize);
        Assert.AreEqual(2000, largest.SlotCost);
    }

    [TestMethod]
    public void Largest_AllRiders_GainNothingOverVanilla() =>
        Assert.IsNull(LargeBattleBudget.Largest(2000, 1000, Input(new SideForces(3000, 3000), new SideForces(3000, 3000))));

    [TestMethod]
    public void Largest_RidersSpawnFirst_StillFitTheEngineSlots()
    {
        // Two sides of 1500 with 400 top-tier riders each: the vanilla spawn takes heroes and highest levels first.
        var input = Input(new SideForces(1500, 400), new SideForces(1500, 400));
        var largest = LargeBattleBudget.Largest(2000, 1000, input)!.Value;

        Assert.AreEqual(1200, largest.BattleSize);
        int worstCase = largest.DefenderInitial + largest.AttackerInitial + 400 + 400;
        Assert.IsTrue(worstCase <= 2000, $"{worstCase} agents");
        Assert.IsTrue(LargeBattleBudget.Split(1201, input)!.Value.SlotCost > 2000);
    }

    [TestMethod]
    public void Largest_FewTroops_StopsAtTheTroopsThatExist() =>
        Assert.IsNull(LargeBattleBudget.Largest(2000, 1000, Input(new SideForces(400, 0), new SideForces(500, 0))));

    [TestMethod]
    public void Largest_BudgetSpentAlready_IsNull() =>
        Assert.IsNull(LargeBattleBudget.Largest(0, 1000, Input(new SideForces(3000, 0), new SideForces(3000, 0))));

    [TestMethod]
    public void Largest_ABudgetBelowVanillaSize_IsNull() =>
        Assert.IsNull(LargeBattleBudget.Largest(800, 1000, Input(new SideForces(3000, 0), new SideForces(3000, 0))));

    [TestMethod]
    public void Largest_TheNextSizeUp_AlwaysBreaksTheBudget()
    {
        foreach (int mountedPercent in new[] { 0, 10, 25, 60, 90 })
        foreach (int budget in new[] { 1100, 1400, 1777, 2000 })
        {
            var input = Input(new SideForces(2500, 2500 * mountedPercent / 100), new SideForces(1800, 1800 * mountedPercent / 100));
            var largest = LargeBattleBudget.Largest(budget, 500, input);
            Assert.IsNotNull(largest, $"{mountedPercent}% / {budget}");
            Assert.IsTrue(largest!.Value.SlotCost <= budget);
            Assert.IsTrue(LargeBattleBudget.Split(largest.Value.BattleSize + 1, input)!.Value.SlotCost > budget
                || largest.Value.BattleSize == 4300, $"{mountedPercent}% / {budget}");
        }
    }

    [DataTestMethod]
    [DataRow(float.NaN, 1f)]
    [DataRow(0.75f, float.NaN)]
    [DataRow(float.PositiveInfinity, 1f)]
    [DataRow(0.75f, float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity, 1f)]
    [DataRow(0.75f, float.NegativeInfinity)]
    public void Split_NonFiniteRatios_ReturnNull(float ratio, float advantage)
    {
        var input = Input(new SideForces(3000, 0), new SideForces(3000, 0), ratio: ratio, advantage: advantage);

        Assert.IsNull(LargeBattleBudget.Split(2000, input));
        Assert.IsNull(LargeBattleBudget.Largest(2000, 1000, input));
    }

    [DataTestMethod]
    [DataRow(-0.01f)]
    [DataRow(-1f)]
    [DataRow(1.01f)]
    [DataRow(2f)]
    public void Split_MaxSideRatioOutsideZeroToOne_ReturnsNull(float ratio)
    {
        var input = Input(new SideForces(300, 0), new SideForces(300, 0), ratio: ratio);

        Assert.IsNull(LargeBattleBudget.Split(100, input));
        Assert.IsNull(LargeBattleBudget.Largest(100, 50, input));
    }
}
