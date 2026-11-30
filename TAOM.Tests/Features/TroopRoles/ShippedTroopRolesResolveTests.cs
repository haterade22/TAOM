using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The two shipped files through the real resolver, with literals read from them: what a culture's row, a weight row and a
// function row come to for real troop ids. A number in the data that changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedTroopRolesResolveTests
{
    private const float Delta = 0.0001f;

    private static TroopRoleResolver Shipped()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var provider = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
        return new TroopRoleResolver(provider, RaceManager(("cave_troll", 11), ("hill_troll", 12)));
    }

    [TestMethod]
    public void GundabadGrunt_ShockInGundabad_ChargeIsScaledByTheCulturesShockFactor()
    {
        var charge = Shipped().Resolve("gundabad_grunt", "gundabad", HumanRaceId).Traits.Charge!;

        Assert.AreEqual(25f * 1.3f, charge.DamagePercent, Delta);
        Assert.AreEqual(32.5f, charge.DamagePercent, Delta);
        Assert.AreEqual(0.15f * 1.3f, charge.KnockdownChance, Delta);
        Assert.AreEqual(0.195f, charge.KnockdownChance, Delta);
        Assert.AreEqual(2f, charge.MinSpeed, Delta, "speeds are never scaled");
        Assert.AreEqual(4.5f, charge.FullSpeed, Delta);
    }

    [TestMethod]
    public void GundabadSnowRecruit_IsAShockTroopOfTheSameCulture_AndGetsTheSameFactor()
    {
        var profile = Shipped().Resolve("gundabad_snow_recruit", "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.Shock, profile.Function);
        Assert.AreEqual(32.5f, profile.Traits.Charge!.DamagePercent, Delta);
        Assert.AreEqual(0.195f, profile.Traits.Charge.KnockdownChance, Delta);
    }

    [TestMethod]
    public void GundabadBolgsIronfang_GuardHasTheRallyAuraAndAHalfChanceWard()
    {
        var profile = Shipped().Resolve("gundabad_bolgs_ironfang", "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.Guard, profile.Function);
        Assert.AreEqual(0.5f, profile.Traits.MissileWardChance, Delta, "the guard row's 0.5; the medium weight row adds nothing and the culture has no guard factor");
        Assert.IsNotNull(profile.Traits.Rally);
        Assert.AreEqual(8f, profile.Traits.Rally!.Radius, Delta);
        Assert.AreEqual(1.5f, profile.Traits.Rally.MoralePerSecond, Delta);
        Assert.AreEqual(70f, profile.Traits.Rally.Ceiling, Delta);
    }

    [TestMethod]
    public void GundabadLurker_HeavyBowman_TakesTheHeavyWeightRowsWard()
    {
        var traits = Shipped().Resolve("gundabad_lurker", "gundabad", HumanRaceId).Traits;

        Assert.AreEqual(0.1f, traits.MissileWardChance, Delta, "the heavy weight row's 0.1; the bowman row has no ward");
    }

    [TestMethod]
    public void ACultureWithNoRow_LeavesTheTraitsUnscaled()
    {
        var charge = Shipped().Resolve("gundabad_grunt", "no_such_culture", HumanRaceId).Traits.Charge!;
        var noCulture = Shipped().Resolve("gundabad_grunt", null, HumanRaceId).Traits.Charge!;

        Assert.AreEqual(25f, charge.DamagePercent, Delta);
        Assert.AreEqual(0.15f, charge.KnockdownChance, Delta);
        Assert.AreEqual(25f, noCulture.DamagePercent, Delta);
    }
}
