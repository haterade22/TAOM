using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

// The shipped careers block (#1690 slice 5) against the real career file and the real archetype map: every career gives its hero and the soldiers of his party an effect, every
// career of the Shadow's cultures gives them dread, and the shares are what the design says. A career added later fails the first test until the data names its theme.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedCareerEffectsTests
{
    private const float Delta = 0.0001f;

    private sealed class Career
    {
        public Career(string id, string archetype, IReadOnlyList<string> cultures)
        {
            Id = id;
            Archetype = archetype;
            Cultures = cultures;
        }

        public string Id { get; }

        public string Archetype { get; }

        public IReadOnlyList<string> Cultures { get; }
    }

    private static string ModuleData(params string[] parts) => RepoPaths.RepoPath(new[] { "Main", "_Module", "ModuleData" }.Concat(parts).ToArray());

    private static TroopRolesConfig Config()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>()).GetConfig();
    }

    private static List<Career> Careers()
    {
        var map = CareerSystemIoC.GetCareerArchetypeMap();
        var careers = new List<Career>();
        foreach (var element in XDocument.Load(ModuleData("career_system", "taom_careers.xml")).Descendants("Career"))
        {
            var id = element.Attribute("id")!.Value;
            Assert.IsTrue(map.TryGetValue(id, out var archetype), "career " + id + " has no archetype in CareerSystemIoC.GetCareerArchetypeMap");
            var cultures = element.Descendants("Culture").Select(c => c.Attribute("id")?.Value).Where(c => !string.IsNullOrEmpty(c)).Select(c => c!).ToList();
            careers.Add(new Career(id, archetype.ToString(), cultures));
        }
        return careers;
    }

    private static HashSet<string> EvilCultures() =>
        new HashSet<string>(JObject.Parse(File.ReadAllText(ModuleData("execution", "alignment.json"))).Properties().Where(p => p.Value.Value<string>() == "evil").Select(p => p.Name), StringComparer.Ordinal);

    private static bool Any(TroopTraits traits) => traits.Bleed != null || traits.Sunder != null || traits.Suppress != null || traits.Demoralize != null;

    [TestMethod]
    public void TheBlock_LoadsWithNoSkip()
    {
        var config = Config();

        Assert.AreEqual(0, config.SkippedRows, "a skipped row of the shipped data");
        CollectionAssert.AreEquivalent(new[] { "wounds", "dents", "volley", "dread" }, config.Careers.Themes.Keys.ToArray());
    }

    [TestMethod]
    public void EveryShippedCareer_GivesItsHeroAndHisTroopsAnEffect()
    {
        var config = Config().Careers;
        var careers = Careers();

        Assert.IsTrue(careers.Count > 0);
        foreach (var career in careers)
        {
            var hero = config.HeroTheme(career.Id, career.Archetype);
            var troops = config.TroopsTheme(career.Archetype, career.Cultures);
            Assert.IsNotNull(hero, career.Id + " gives its hero no effect: name a theme in careers.heroByCareer or byArchetype of troop_roles.json");
            Assert.IsNotNull(troops, career.Id + " gives its troops no effect: name a theme in careers.troopsByCulture or byArchetype of troop_roles.json");
            Assert.IsTrue(Any(hero!.Hero), career.Id + " hero row");
            Assert.IsTrue(Any(troops!.Troops), career.Id + " troops row");
        }
    }

    [TestMethod]
    public void EveryCareerOfAnEvilCulture_GivesItsTroopsDread()
    {
        var config = Config().Careers;
        var evil = EvilCultures();

        foreach (var career in Careers().Where(c => c.Cultures.Any(evil.Contains)))
            Assert.AreEqual("dread", config.TroopsTheme(career.Archetype, career.Cultures)!.Name, career.Id + " has a culture that alignment.json calls evil");
    }

    [TestMethod]
    public void EveryCareerOfAKingdomThatLeansToEvil_GivesItsTroopsDread()
    {
        var config = Config().Careers;
        var leans = JObject.Parse(File.ReadAllText(ModuleData("diplomacy", "war_pledge.json")))["leans"]!
            .Where(lean => lean.Value<string>("lean") == "Evil").Select(lean => lean.Value<string>("kingdom")!).ToList();

        Assert.IsTrue(leans.Count > 0, "war_pledge.json names realms that lean to evil");
        foreach (var career in Careers().Where(c => c.Cultures.Any(leans.Contains)))
            Assert.AreEqual("dread", config.TroopsTheme(career.Archetype, career.Cultures)!.Name, career.Id + " is of a realm that war_pledge.json calls Evil");
    }

    [TestMethod]
    public void TheThemes_AreSharedOutAsTheDesignSays()
    {
        var config = Config().Careers;
        var careers = Careers();
        var hero = careers.GroupBy(c => config.HeroTheme(c.Id, c.Archetype)!.Name).ToDictionary(g => g.Key, g => g.Count());
        var troops = careers.GroupBy(c => config.TroopsTheme(c.Archetype, c.Cultures)!.Name).ToDictionary(g => g.Key, g => g.Count());

        Assert.AreEqual(24, hero["dents"], "hero dents");
        Assert.AreEqual(30, hero["volley"], "hero volley");
        Assert.AreEqual(32, hero["wounds"], "hero wounds");
        Assert.AreEqual(5, hero["dread"], "hero dread");
        Assert.AreEqual(17, troops["dents"], "troops dents");
        Assert.AreEqual(15, troops["volley"], "troops volley");
        Assert.AreEqual(13, troops["wounds"], "troops wounds");
        Assert.AreEqual(46, troops["dread"], "troops dread");
    }

    [TestMethod]
    public void EveryCareerAndCultureOfTheBlock_Exists()
    {
        var config = Config().Careers;
        var careers = Careers();
        var ids = new HashSet<string>(careers.Select(c => c.Id), StringComparer.Ordinal);
        var cultures = new HashSet<string>(careers.SelectMany(c => c.Cultures), StringComparer.Ordinal);

        foreach (var id in config.HeroByCareer.Keys)
            Assert.IsTrue(ids.Contains(id), "heroByCareer names '" + id + "', which is no career of taom_careers.xml");
        foreach (var id in config.TroopsByCulture.Keys)
            Assert.IsTrue(cultures.Contains(id), "troopsByCulture names '" + id + "', which no career lists as eligible");
    }

    [TestMethod]
    public void TheTroopsShare_IsAtMostHalfOfTheRolesOwnRow()
    {
        var config = Config();
        var themes = config.Careers.Themes;
        var shock = config.Functions[TroopRoleFunction.Shock].Sunder!;
        var berserker = config.Functions[TroopRoleFunction.Berserker].Bleed!;
        var bowman = config.Functions[TroopRoleFunction.Bowman].Suppress!;
        var orc = config.Races["orc"].Demoralize!;

        AssertHalf(themes["dents"].Troops.Sunder!, shock, "dents against shock");
        AssertHalf(themes["wounds"].Troops.Bleed!, berserker, "wounds against berserker");
        AssertHalf(themes["volley"].Troops.Suppress!, bowman, "volley against bowman");
        AssertHalf(themes["dread"].Troops.Suppress!, bowman, "dread suppress against bowman");
        AssertHalf(themes["dread"].Troops.Demoralize!, orc, "dread against the orc race");
    }

    [TestMethod]
    public void AManOfNoCareer_KeepsTheStackOfTheLedMenBesideHimAlive()
    {
        var config = Config();
        var themes = config.Careers.Themes;

        AssertKeeps(config.Functions[TroopRoleFunction.Shock].Sunder!, themes["dents"].Troops.Sunder!, "dents");
        AssertKeeps(config.Functions[TroopRoleFunction.Berserker].Bleed!, themes["wounds"].Troops.Bleed!, "wounds");
        AssertKeeps(config.Functions[TroopRoleFunction.Bowman].Suppress!, themes["volley"].Troops.Suppress!, "volley");
        AssertKeeps(config.Functions[TroopRoleFunction.Bowman].Suppress!, themes["dread"].Troops.Suppress!, "the arrows of dread");
    }

    [TestMethod]
    public void TheWoundsShare_IsLargeBesideTheSlightBleedOfTheSpear_AndSmallBesideTheBerserkers()
    {
        var config = Config();
        var share = config.Careers.Themes["wounds"].Troops.Bleed!;

        var spear = config.Functions[TroopRoleFunction.Spear].Puncture!;
        Assert.IsTrue(share.Step <= spear.Step / 2f + Delta, "spear: the step is at most half of the role's");
        Assert.AreEqual(spear.Cap, share.Cap, Delta, "spear: a led man's cap is twice his own; role-effects.md says so under \"Why the soldiers' share is small\"");

        var pike = config.Functions[TroopRoleFunction.Pike].Puncture!;
        Assert.IsTrue(share.Step <= pike.Step / 2f + Delta, "pike: the step is at most half of the role's");
        Assert.AreEqual(0.75f, pike.Step, Delta);
        Assert.AreEqual(1.5f, pike.Cap, Delta);
    }

    private static void AssertKeeps(StackRow role, StackTrait share, string what) =>
        Assert.IsTrue(role.Cap >= EffectStackTable<object>.KeepsFrom * (role.Cap + share.Cap), what + ": the cap " + role.Cap + " of the role does not refresh the led men's " + (role.Cap + share.Cap)
            + ", so they shut out the comrades beside them (EffectStackTable.KeepsFrom)");

    private static void AssertHalf(StackTrait share, StackRow role, string what)
    {
        Assert.IsTrue(share.Step <= role.Step / 2f + Delta, what + ": step " + share.Step + " over half of " + role.Step);
        Assert.IsTrue(share.Cap <= role.Cap / 2f + Delta, what + ": cap " + share.Cap + " over half of " + role.Cap);
    }

    [TestMethod]
    public void NoHeroRow_HasAnEffect()
    {
        var config = Config();
        var heroes = new[] { TroopRoleFunction.Captain, TroopRoleFunction.Commander };
        const string Why = " names an effect: a hero's sum is built while he is a captain and not again when the engine names him the general, so a hero row with an effect would be lost or wrong";

        foreach (var function in heroes)
        {
            Assert.IsFalse(Has(config.Functions[function]), function + " row" + Why);
            if (config.FunctionConditionals.TryGetValue(function, out var conditionals))
                foreach (var row in conditionals)
                    Assert.IsFalse(Has(row.Traits), function + " conditional row" + Why);
        }
        foreach (var rows in config.CultureConditionals.Values.Concat(config.RaceConditionals.Values).Concat(config.WeightConditionals.Values))
            foreach (var row in rows.Where(r => heroes.Any(h => r.AppliesTo(h))))
                Assert.IsFalse(Has(row.Traits), "a conditional row that reaches a hero" + Why);
    }

    private static bool Has(TraitSet set) => TroopRolesTestData.EffectRows.Any(p => p.GetValue(set) != null);
}
