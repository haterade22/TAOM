using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem;
using TAOM.Features.CareerSystem.Domain;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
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
}
