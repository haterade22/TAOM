using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// A culture's sway row reaches the troop's profile (#1652 slices 5 and 6), whether or not the troop has a role, so the hooks read it from the one
// cache they already read. A culture with no sway row resolves exactly as before, down to the shared None profile.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayResolverTests
{
    private static SwayTrait Sway(float numbers = 1f) => new SwayTrait(0.5f, 1f, numbers, 0f, 0f, 0f, 0f);

    private static TroopRolesConfig Config()
    {
        var config = OneTroop("grunt", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.1f);
        config.Sways["orcs"] = Sway();
        return config;
    }

    [TestMethod]
    public void Resolve_ATroopOfACultureWithSway_CarriesItBesideItsRole()
    {
        var config = Config();

        var profile = Resolver(config).Resolve("grunt", "orcs", HumanRaceId);

        Assert.IsTrue(profile.HasRole);
        Assert.AreSame(config.Sways["orcs"], profile.Sway);
        Assert.AreEqual(0.1f, profile.Traits.MissileWardChance, 0.0001f, "the role's own traits are as before");
    }

    [TestMethod]
    public void Resolve_ATroopWithNoRoleRaceOrOverride_OfACultureWithSway_GetsAProfileThatOnlyCarriesTheSway()
    {
        var profile = Resolver(Config()).Resolve("stranger", "orcs", HumanRaceId);

        Assert.IsNotNull(profile.Sway);
        Assert.IsFalse(profile.HasRole, "no role: the encyclopedia shows no line for it");
        Assert.AreSame(TroopTraits.None, profile.Traits, "and no trait does anything");
        Assert.AreNotSame(TroopRoleProfile.None, profile);
    }

    [TestMethod]
    public void Resolve_ACultureWithNoSway_ANoRowTroop_IsTheSharedNoneProfile()
    {
        var profile = Resolver(Config()).Resolve("stranger", "elves", HumanRaceId);

        Assert.AreSame(TroopRoleProfile.None, profile);
        Assert.IsNull(profile.Sway);
    }

    [TestMethod]
    public void Resolve_ATroopWithARole_OfACultureWithNoSway_HasNoSway()
    {
        var profile = Resolver(Config()).Resolve("grunt", "elves", HumanRaceId);

        Assert.IsTrue(profile.HasRole);
        Assert.IsNull(profile.Sway);
    }

    [TestMethod]
    public void Resolve_NoCultureAtAll_HasNoSway()
    {
        Assert.IsNull(Resolver(Config()).Resolve("grunt", null, HumanRaceId).Sway);
        Assert.AreSame(TroopRoleProfile.None, Resolver(Config()).Resolve("stranger", null, HumanRaceId));
    }

    [TestMethod]
    public void Resolve_AConfigWithNoSwayRows_IsExactlyAsBefore()
    {
        var config = OneTroop("grunt", TroopRoleWeight.Medium, TroopRoleFunction.Line);

        var profile = Resolver(config).Resolve("grunt", "orcs", HumanRaceId);

        Assert.IsNull(profile.Sway);
        Assert.AreSame(TroopRoleProfile.None, Resolver(config).Resolve("stranger", "orcs", HumanRaceId));
    }

    [TestMethod]
    public void ResolveHero_ACultureWithSway_GivesTheHeroItToo()
    {
        var resolver = Resolver(Config());

        Assert.IsNotNull(resolver.ResolveHero("hero", "orcs", HumanRaceId, isCommander: false).Sway);
        Assert.IsNotNull(resolver.ResolveHero("hero", "orcs", HumanRaceId, isCommander: true).Sway);
        Assert.IsNull(resolver.ResolveHero("hero", "elves", HumanRaceId, isCommander: false).Sway);
    }

    [TestMethod]
    public void Resolver_HasAnySway_FollowsTheConfig()
    {
        Assert.IsTrue(Resolver(Config()).HasAnySway);
        Assert.IsFalse(Resolver(OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line)).HasAnySway);
    }

    [TestMethod]
    public void Resolver_HasAnyLeaderLoss_OnlyForARowThatCarriesOne()
    {
        var config = Config();
        Assert.IsFalse(Resolver(config).HasAnyLeaderLoss);

        config.Sways["goblins"] = new SwayTrait(1f, 1f, 0f, 0f, 15f, 0f, 0f);

        Assert.IsTrue(Resolver(config).HasAnyLeaderLoss);
    }

    [TestMethod]
    public void Resolve_ASwayRow_DoesNotChangeWhatTheTroopsOwnRowsGive()
    {
        var without = Config();
        without.Sways.Clear();

        var a = Resolver(Config()).Resolve("grunt", "orcs", HumanRaceId);
        var b = Resolver(without).Resolve("grunt", "orcs", HumanRaceId);

        Assert.AreEqual(b.Traits.MissileWardChance, a.Traits.MissileWardChance);
        Assert.AreEqual(b.HasRole, a.HasRole);
        Assert.AreEqual(b.Function, a.Function);
    }
}
