using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CustomBattles.Muster;

namespace TAOM.Tests.Features.CustomBattles;

/// <summary>The muster screen's troop cap (both sides together): 1000, or the Large Battles slot cap when it applies.</summary>
[TestClass]
public class ArmySpecTroopCapTests
{
    [TestCleanup]
    public void Reset() => ArmySpec.CapProvider = null;

    private static ArmySpec Spec(int perSide)
    {
        var spec = new ArmySpec();
        spec.Player.Units.Add(new ArmySpec.UnitSpec { Troop = "no_such_troop", Count = perSide });
        spec.Enemy.Units.Add(new ArmySpec.UnitSpec { Troop = "no_such_troop", Count = perSide });
        return spec;
    }

    private static bool HasLimitProblem(ArmySpec spec) => spec.TooManyProblem() != null;

    [TestMethod]
    public void WithoutAProvider_TheCapIsOneThousand()
    {
        Assert.AreEqual(1000, ArmySpec.MaxTroops);
        Assert.IsTrue(HasLimitProblem(Spec(600)));
    }

    [TestMethod]
    public void AProviderValue_RaisesTheCapAndTheValidation()
    {
        ArmySpec.CapProvider = () => 2000;

        Assert.AreEqual(2000, ArmySpec.MaxTroops);
        Assert.IsFalse(HasLimitProblem(Spec(900)));
        Assert.IsTrue(HasLimitProblem(Spec(1100)));
    }

    [TestMethod]
    public void AProviderReturningNull_KeepsOneThousand()
    {
        ArmySpec.CapProvider = () => null;

        Assert.AreEqual(1000, ArmySpec.MaxTroops);
    }

    [TestMethod]
    public void AProviderBelowOneThousand_NeverLowersTheCap()
    {
        ArmySpec.CapProvider = () => 600;

        Assert.AreEqual(1000, ArmySpec.MaxTroops);
    }
}
