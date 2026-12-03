using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The cap on the merged missile ward (#1670 slice 5): rows add and tiers multiply, so a heavy guard of a culture with a legendary guard came to
/// 0.88 to 0.90. The builder holds the sum to <see cref="TraitValidator.MissileWardMax"/>, 0.75; a chance under it is not changed.
/// </summary>
[TestClass]
public class TroopTraitsBuilderTests
{
    private const float Delta = 0.0001f;

    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private static float WardOf(float chance) =>
        TroopTraitsBuilder.Build(new TraitSet { MissileWard = new ChanceRow { Chance = chance } }, NoRaces).MissileWardChance;

    [TestMethod]
    public void Build_AMergedWardAboveTheCap_BuildsToTheCap()
    {
        Assert.AreEqual(0.75f, WardOf(0.9f), Delta);
        Assert.AreEqual(0.75f, WardOf(1.5f), Delta, "a sum above one is held to the cap, not to one");
    }

    [TestMethod]
    public void Build_AWardUnderTheCap_IsUnchanged()
    {
        Assert.AreEqual(0.6f, WardOf(0.6f), Delta);
    }

    [TestMethod]
    public void Build_AWardThatIsNotANumber_BuildsNoWard()
    {
        Assert.AreEqual(0f, WardOf(float.NaN));
    }

    [TestMethod]
    public void MissileWardMax_IsThreeQuarters()
    {
        Assert.AreEqual(0.75f, TraitValidator.MissileWardMax, Delta);
    }
}
