using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CustomBattles.Muster;

namespace TAOM.Tests.Features.CustomBattles;

/// <summary>
/// The muster screen's troop cap: 1000 for both sides together as before, or, with Large Battles on, the slot cap for
/// EACH side (the sides' excess over the slots arrives as reinforcements).
/// </summary>
[TestClass]
public class ArmySpecTroopCapTests
{
    [TestCleanup]
    public void Reset() => ArmySpec.CapProvider = null;

    private static ArmySpec Spec(int player, int enemy)
    {
        var spec = new ArmySpec();
        spec.Player.Units.Add(new ArmySpec.UnitSpec { Troop = "no_such_troop", Count = player });
        spec.Enemy.Units.Add(new ArmySpec.UnitSpec { Troop = "no_such_troop", Count = enemy });
        return spec;
    }

    private static bool HasLimitProblem(ArmySpec spec) => spec.TooManyProblem() != null;

    [TestMethod]
    public void WithoutAProvider_TheCapIsOneThousand_BothSidesTogether()
    {
        Assert.AreEqual(1000, ArmySpec.MaxTroops);
        Assert.IsFalse(ArmySpec.LimitIsPerSide);
        Assert.IsTrue(HasLimitProblem(Spec(600, 600)));
        Assert.IsFalse(HasLimitProblem(Spec(500, 500)));
    }

    [TestMethod]
    public void AProviderValue_MakesTheCapTheSlotCapOfEachSide()
    {
        ArmySpec.CapProvider = () => 2000;

        Assert.AreEqual(2000, ArmySpec.MaxTroops);
        Assert.IsTrue(ArmySpec.LimitIsPerSide);
        Assert.IsFalse(HasLimitProblem(Spec(2000, 2000)));
        Assert.IsFalse(HasLimitProblem(Spec(2000, 1)));
        Assert.IsTrue(HasLimitProblem(Spec(2001, 1)));
        Assert.IsTrue(HasLimitProblem(Spec(1, 2001)));
    }

    [TestMethod]
    public void TheOverLimitMessage_NamesTheSideLimit_OnlyWhenItIsPerSide()
    {
        Assert.AreEqual("1200 troops, the engine takes at most 1000", Spec(600, 600).TooManyProblem());

        ArmySpec.CapProvider = () => 2000;

        Assert.AreEqual("2500 troops on one side, the engine takes at most 2000 for each side", Spec(2500, 10).TooManyProblem());
    }

    [TestMethod]
    public void TheCountShownAgainstTheLimit_IsTheSum_OrTheLargerSide()
    {
        Assert.AreEqual(1200, ArmySpec.CountAgainstLimit(700, 500));

        ArmySpec.CapProvider = () => 2000;

        Assert.AreEqual(700, ArmySpec.CountAgainstLimit(700, 500));
        Assert.AreEqual(1500, ArmySpec.CountAgainstLimit(100, 1500));
    }

    [TestMethod]
    public void RoomForASide_IsWhatTheOtherSideLeaves_OrTheWholeCapPerSide()
    {
        Assert.AreEqual(300, ArmySpec.RoomForSide(700));

        ArmySpec.CapProvider = () => 2000;

        Assert.AreEqual(2000, ArmySpec.RoomForSide(1500));
    }

    [TestMethod]
    public void AProviderReturningNull_KeepsOneThousandTogether()
    {
        ArmySpec.CapProvider = () => null;

        Assert.AreEqual(1000, ArmySpec.MaxTroops);
        Assert.IsFalse(ArmySpec.LimitIsPerSide);
    }

    [TestMethod]
    public void AProviderBelowOneThousand_NeverLowersTheCap()
    {
        ArmySpec.CapProvider = () => 600;

        Assert.AreEqual(1000, ArmySpec.MaxTroops);
    }
}
