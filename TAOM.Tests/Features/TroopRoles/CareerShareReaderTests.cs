using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem;
using TAOM.Features.CareerSystem.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The two shares of a hero's career (#1690 slice 5) as the career screen and the spawn read them: career book, archetype map and registry on one side, the careers block on the other.
// Who a man's leader is needs an engine agent and is game-tested.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class CareerShareReaderTests
{
    private readonly TroopRolesConfig _config = new TroopRolesConfig();
    private readonly ICareerDataService _data = Substitute.For<ICareerDataService>();
    private readonly ICareerArchetypeService _archetypes = Substitute.For<ICareerArchetypeService>();
    private readonly ICareerRegistry _registry = Substitute.For<ICareerRegistry>();

    private CareerShareReader Sut() => new CareerShareReader(Resolver(_config), _data, _archetypes, _registry, Substitute.For<IModLogger>());

    private static CareerTheme Theme(string name) => new CareerTheme(name, new TroopTraits { Bleed = new StackTrait(1.5f, 7.5f, 6f) }, new TroopTraits { Bleed = new StackTrait(0.2f, 1f, 6f) });

    private CareerTheme Add(string name)
    {
        var theme = Theme(name);
        _config.Careers.Themes[name] = theme;
        return theme;
    }

    private void Career(string hero, string career, CareerArchetype? archetype, params string[] cultures)
    {
        _data.GetCareerStringId(hero).Returns(career);
        _archetypes.TryGetArchetype(career, out Arg.Any<CareerArchetype>()).Returns(call =>
        {
            call[1] = archetype ?? default;
            return archetype.HasValue;
        });
        _registry.GetCareer(career).Returns(new CareerDefinition(career, "", "", "", "", 0, "", cultures, Array.Empty<string>()));
    }

    [TestMethod]
    public void SharesOf_AHeroWithNoRowOfHisOwn_TakesHisArchetypesThemeTwice()
    {
        var dents = Add("dents");
        _config.Careers.ByArchetype["Infantry"] = dents;
        Career("hero", "warden", CareerArchetype.Infantry, "gondor");

        var shares = Sut().SharesOf("hero");

        Assert.AreSame(dents.Hero, shares.Hero);
        Assert.AreSame(dents.Troops, shares.Troops);
    }

    [TestMethod]
    public void SharesOf_TheHeroFollowsTheCareer_AndTheSoldiersTheCulture()
    {
        var dents = Add("dents");
        var wounds = Add("wounds");
        var dread = Add("dread");
        _config.Careers.ByArchetype["Infantry"] = dents;
        _config.Careers.HeroByCareer["uruk"] = wounds;
        _config.Careers.TroopsByCulture["mordor"] = dread;
        Career("hero", "uruk", CareerArchetype.Infantry, "mordor", "empire_s");

        var shares = Sut().SharesOf("hero");

        Assert.AreSame(wounds.Hero, shares.Hero);
        Assert.AreSame(dread.Troops, shares.Troops);
    }

    [TestMethod]
    public void SharesOf_ACareerThatNoLongerExists_AHeroWithNone_OrABlockWithNoTheme_GivesNothing()
    {
        Career("hero", "gone", null);
        Assert.AreEqual((null, null), Sut().SharesOf("hero"), "no theme in the data");

        _config.Careers.ByArchetype["Infantry"] = Add("dents");
        Assert.AreEqual((null, null), Sut().SharesOf("hero"), "a career id that the map does not know");
        Career("old_hero", "removed", CareerArchetype.Infantry, "gondor");
        _registry.GetCareer("removed").Returns((CareerDefinition?)null);
        Assert.AreEqual((null, null), Sut().SharesOf("old_hero"), "a career of an old save that the game no longer has: the career screen shows none");
        Assert.AreEqual((null, null), Sut().SharesOf("another_hero"), "no career");
        Assert.AreEqual((null, null), Sut().SharesOf(""));
    }

    [TestMethod]
    public void ShareFor_EachManNobodyLeads_NamesWhy_AndALedManGetsHisShare()
    {
        Assert.IsNull(Sut().ShareFor("hero", ownShare: true, out var miss));
        Assert.AreEqual(CareerMiss.NoRows, miss, "a block with no rows");
        Assert.IsNull(Sut().ShareFor(null, ownShare: false, out miss));
        Assert.AreEqual(CareerMiss.NoRows, miss, "with no rows that is the reason before the leader, as ShareOf tests it");

        var dents = Add("dents");
        _config.Careers.ByArchetype["Infantry"] = dents;
        Assert.IsNull(Sut().ShareFor(null, ownShare: false, out miss));
        Assert.AreEqual(CareerMiss.NoLeader, miss, "a soldier with no hero over him: a Custom Battle");
        Assert.IsNull(Sut().ShareFor("plain_hero", ownShare: true, out miss));
        Assert.AreEqual(CareerMiss.NoCareer, miss, "a hero with no career");
        Career("old_hero", "removed", CareerArchetype.Infantry, "gondor");
        _registry.GetCareer("removed").Returns((CareerDefinition?)null);
        Assert.IsNull(Sut().ShareFor("old_hero", ownShare: true, out miss));
        Assert.AreEqual(CareerMiss.NoCareer, miss, "a career the game no longer has");
        Career("odd_hero", "odd", null);
        Assert.IsNull(Sut().ShareFor("odd_hero", ownShare: false, out miss));
        Assert.AreEqual(CareerMiss.NoTheme, miss, "a career with no theme for this share");

        Career("hero", "warden", CareerArchetype.Infantry, "gondor");
        Assert.AreSame(dents.Troops, Sut().ShareFor("hero", ownShare: false, out _));
        Assert.AreSame(dents.Hero, Sut().ShareFor("hero", ownShare: true, out _));
    }

    [TestMethod]
    public void CountCareerMiss_EachReason_CountsItsOwnField()
    {
        var telemetry = new TroopRoleTelemetry();
        foreach (CareerMiss miss in Enum.GetValues(typeof(CareerMiss)))
            for (var i = 0; i <= (int)miss; i++)
                telemetry.CountCareerMiss(miss);

        var s = telemetry.Snapshot();
        Assert.AreEqual((1L, 2L, 3L, 4L, 5L), (s.CareerNoRows, s.CareerNoLeader, s.CareerNoCareer, s.CareerNoTheme, s.CareerFault), "each reason its own count (its place plus one)");
    }

    /// <summary>A null agent stands for one the reader cannot read: with no rows it is never read, with rows it throws inside the guard.</summary>
    [TestMethod]
    public void ShareOf_NoRowsOrAFault_CountsWhyOnce_AndLogsTheFirstFaultAlone()
    {
        var telemetry = new TroopRoleTelemetry();
        var logger = Substitute.For<IModLogger>();
        Assert.IsNull(new CareerShareReader(Resolver(_config), _data, _archetypes, _registry, logger).ShareOf(null!, telemetry), "no rows: the man is not read");
        Add("dents");
        var withRows = new CareerShareReader(Resolver(_config), _data, _archetypes, _registry, logger);
        Assert.IsNull(withRows.ShareOf(null!, telemetry), "a fault");
        Assert.IsNull(withRows.ShareOf(null!, telemetry), "a second fault");

        var s = telemetry.Snapshot();
        Assert.AreEqual((1L, 2L), (s.CareerNoRows, s.CareerFault));
        logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("career share of a man could not be read")));
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/CareerShareReader.cs", stripComments: true);
        StringAssert.Matches(source, new Regex(@"if \(share == null\)\s+telemetry\.CountCareerMiss\(miss\);"), "a man with no share is counted by why");
    }
}
