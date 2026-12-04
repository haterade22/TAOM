using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The careers block (#1690 slice 5): themes for the hero and for the soldiers of his party, and three maps that pick a theme. A bad block is skipped whole with one count,
// a bad theme alone, a bad map row alone. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class CareerConfigTests
{
    private const float Delta = 0.0001f;
    private const string Wounds = "\"wounds\": { \"hero\": { \"bleed\": { \"step\": 1.5, \"cap\": 7.5, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 0.2, \"cap\": 1, \"seconds\": 6 } } }";
    private const string Dents = "\"dents\": { \"hero\": { \"sunder\": { \"step\": 7.5, \"cap\": 37.5, \"seconds\": 8 } }, \"troops\": { \"sunder\": { \"step\": 1, \"cap\": 5, \"seconds\": 8 } } }";

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private IPathService _pathService = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Career_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        _pathService = Substitute.For<IPathService>();
        _pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    /// <summary>A new provider for each call: one provider reads the file once and keeps it.</summary>
    private TroopRolesConfig Load(string hand)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ " + hand + " }");
        return new TroopRolesConfigProvider(_pathService, _logger).GetConfig();
    }

    private TroopRolesConfig LoadBlock(string members) => Load("\"careers\": { " + members + " }");

    private TroopRolesConfig LoadThemes(string themes, string maps = "") =>
        LoadBlock("\"themes\": { " + themes + " }" + (maps.Length == 0 ? "" : ", " + maps));

    [TestMethod]
    public void GetConfig_NoBlock_GivesNoRowsAndNoSkip()
    {
        var config = Load("\"cultures\": {}");

        Assert.IsFalse(config.Careers.HasRows);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_ANullBlock_GivesNoRowsAndNoSkip()
    {
        var config = Load("\"careers\": null");

        Assert.IsFalse(config.Careers.HasRows);
        Assert.AreEqual(0, config.SkippedRows);
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("careers")));
    }

    [TestMethod]
    public void GetConfig_ABlock_LoadsItsThemesAndMaps()
    {
        var config = LoadThemes(Wounds + ", " + Dents,
            "\"byArchetype\": { \"Infantry\": \"dents\", \"Cavalry\": \"wounds\" }, \"troopsByCulture\": { \"x\": \"wounds\" }, \"heroByCareer\": { \"c\": \"dents\" }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.Careers.HasRows);
        var wounds = config.Careers.Themes["wounds"];
        Assert.AreEqual(1.5f, wounds.Hero.Bleed!.Step, Delta);
        Assert.AreEqual(7.5f, wounds.Hero.Bleed.Cap, Delta);
        Assert.AreEqual(0.2f, wounds.Troops.Bleed!.Step, Delta);
        Assert.AreSame(config.Careers.Themes["dents"], config.Careers.ByArchetype["Infantry"]);
        Assert.AreSame(wounds, config.Careers.TroopsByCulture["x"]);
        Assert.AreSame(config.Careers.Themes["dents"], config.Careers.HeroByCareer["c"]);
    }

    [TestMethod]
    public void GetConfig_ABlockThatIsNoObject_IsSkippedWhole()
    {
        var config = Load("\"careers\": [ 1 ]");

        Assert.IsFalse(config.Careers.HasRows);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("careers")));
    }

    [TestMethod]
    public void GetConfig_ABlockWithAnUnknownMember_IsSkippedWhole()
    {
        var config = LoadBlock("\"themes\": { " + Wounds + " }, \"troopsByCareer\": { \"c\": \"wounds\" }");

        Assert.IsFalse(config.Careers.HasRows, "a typo never loads half");
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("careers") && s.Contains("troopsByCareer")));
    }

    [TestMethod]
    public void GetConfig_UnderscoreKeys_AreNotes()
    {
        var config = LoadBlock("\"_note\": \"x\", \"themes\": { \"_n\": \"y\", " + Wounds + " }, \"byArchetype\": { \"_n\": \"z\", \"Cavalry\": \"wounds\" }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Careers.Themes.Count);
        Assert.AreEqual(1, config.Careers.ByArchetype.Count);
    }

    [DataTestMethod]
    [DataRow("\"themes\": [ 1 ]", "themes", DisplayName = "themes that are no object")]
    [DataRow("\"themes\": { \"t\": 3 }", "t", DisplayName = "a theme that is no object")]
    [DataRow("\"byArchetype\": \"wounds\"", "byArchetype", DisplayName = "a map that is no object")]
    [DataRow("\"troopsByCulture\": [ \"wounds\" ]", "troopsByCulture", DisplayName = "a map that is a list")]
    [DataRow("\"heroByCareer\": { \"c\": 7 }", "c", DisplayName = "a theme name that is a number")]
    public void GetConfig_AMemberOfTheWrongShape_IsSkippedWithOneCount(string members, string named)
    {
        var config = LoadBlock(members);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Careers.HasRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("careers") && s.Contains(named)));
    }

    [TestMethod]
    public void GetConfig_ANoteInsideATraitRow_SkipsThatTheme()
    {
        var config = LoadThemes("\"noted\": { \"hero\": { \"_note\": \"x\", \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }, " + Wounds);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Careers.Themes.ContainsKey("noted"), "a trait row is read as a function row is: it takes no note");
    }

    [TestMethod]
    public void GetConfig_AThemeWithoutBothSides_IsSkipped()
    {
        var config = LoadThemes("\"half\": { \"hero\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }, " + Wounds);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Careers.Themes.ContainsKey("half"));
        Assert.IsTrue(config.Careers.Themes.ContainsKey("wounds"), "the other theme loads");
    }

    [TestMethod]
    public void GetConfig_AThemeWithAThirdMember_IsSkipped()
    {
        var config = LoadThemes("\"odd\": { \"hero\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } }, \"army\": {} }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.Careers.Themes.Count);
    }

    [TestMethod]
    public void GetConfig_AThemeWithATraitTheHitHookDoesNotRead_IsSkipped()
    {
        var might = LoadThemes("\"m\": { \"hero\": { \"might\": { \"meleePercent\": 5 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, might.SkippedRows);
        Assert.AreEqual(0, might.Careers.Themes.Count);

        var stun = LoadThemes("\"s\": { \"hero\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } }, \"troops\": { \"stun\": { \"chance\": 0.05, \"weaponClasses\": [ \"Mace\" ] } } }");
        Assert.AreEqual(1, stun.SkippedRows);
        Assert.AreEqual(0, stun.Careers.Themes.Count, "the stun is refused: the hit hook reads nothing else than the stack effects");

        var slow = LoadThemes("\"w\": { \"hero\": { \"slow\": { \"step\": 10, \"cap\": 20, \"seconds\": 4 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, slow.SkippedRows);
        Assert.AreEqual(0, slow.Careers.Themes.Count, "a career slows no mount: the career count of a hit knows no slow");

        var puncture = LoadThemes("\"p\": { \"hero\": { \"puncture\": { \"step\": 0.5, \"cap\": 1, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, puncture.SkippedRows);
        Assert.AreEqual(0, puncture.Careers.Themes.Count, "a career theme uses bleed, never puncture");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'Puncture' is not an effect of a career: only bleed, sunder, suppress and demoralize")));

        var unsteady = LoadThemes("\"u\": { \"hero\": { \"unsteady\": { \"chance\": 0.25, \"morale\": 5, \"fearPercent\": 25, \"meleePercent\": 10, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, unsteady.SkippedRows);
        Assert.AreEqual(0, unsteady.Careers.Themes.Count, "a career theme never carries unsteady");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'Unsteady' is not an effect of a career: only bleed, sunder, suppress and demoralize")));

        var chargeDefence = LoadThemes("\"cd\": { \"hero\": { \"chargeDefence\": { \"arcDegrees\": 120, \"maxChargerWeight\": 550 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, chargeDefence.SkippedRows);
        Assert.AreEqual(0, chargeDefence.Careers.Themes.Count, "a career theme never carries chargeDefence");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'ChargeDefence' is not an effect of a career: only bleed, sunder, suppress and demoralize")));

        var fearless = LoadThemes("\"f\": { \"hero\": { \"fearless\": true }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, fearless.SkippedRows);
        Assert.AreEqual(0, fearless.Careers.Themes.Count, "a career theme never carries fearless");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'Fearless' is not an effect of a career: only bleed, sunder, suppress and demoralize")));

        var reckless = LoadThemes("\"r\": { \"hero\": { \"reckless\": { \"killMorale\": 6, \"chance\": 0.4, \"seconds\": 8, \"killSeconds\": 2, \"maxSeconds\": 30, \"calmSeconds\": 15, \"damagePercent\": 5, \"swingPercent\": 5 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, reckless.SkippedRows);
        Assert.AreEqual(0, reckless.Careers.Themes.Count, "a career theme never carries reckless");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("'Reckless' is not an effect of a career: only bleed, sunder, suppress and demoralize")));
    }

    [TestMethod]
    public void GetConfig_AThemeWithARowThatHoldsNothing_IsSkipped()
    {
        var config = LoadThemes("\"empty\": { \"hero\": {}, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(0, config.Careers.Themes.Count);
    }

    [TestMethod]
    public void GetConfig_AThemeOutOfRange_IsSkipped()
    {
        var step = LoadThemes("\"big\": { \"hero\": { \"bleed\": { \"step\": 6, \"cap\": 7, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, step.SkippedRows, "a step over the limit");
        Assert.AreEqual(0, step.Careers.Themes.Count);

        var nan = LoadThemes("\"nan\": { \"hero\": { \"bleed\": { \"step\": \"NaN\", \"cap\": 7, \"seconds\": 6 } }, \"troops\": { \"bleed\": { \"step\": 1, \"cap\": 2, \"seconds\": 6 } } }");
        Assert.AreEqual(1, nan.SkippedRows, "a NaN");
        Assert.AreEqual(0, nan.Careers.Themes.Count);
    }

    [TestMethod]
    public void GetConfig_AnArchetypeNobodyKnows_IsSkipped()
    {
        var config = LoadThemes(Wounds, "\"byArchetype\": { \"Wizard\": \"wounds\", \"1\": \"wounds\", \"Cavalry\": \"wounds\" }");

        Assert.AreEqual(2, config.SkippedRows, "the name and the number");
        CollectionAssert.AreEqual(new[] { "Cavalry" }, new System.Collections.Generic.List<string>(config.Careers.ByArchetype.Keys));
    }

    [TestMethod]
    public void GetConfig_ARowThatNamesNoTheme_SkipsThatRowOnly()
    {
        var config = LoadThemes(Wounds,
            "\"byArchetype\": { \"Infantry\": \"nope\", \"Cavalry\": \"wounds\" }, \"troopsByCulture\": { \"a\": \"nope\", \"b\": \"wounds\" }, \"heroByCareer\": { \"c\": \"nope\", \"d\": \"wounds\" }");

        Assert.AreEqual(3, config.SkippedRows);
        Assert.AreEqual(1, config.Careers.ByArchetype.Count);
        Assert.AreEqual(1, config.Careers.TroopsByCulture.Count);
        Assert.AreEqual(1, config.Careers.HeroByCareer.Count);
        Assert.IsTrue(config.Careers.Themes.ContainsKey("wounds"));
    }

    [TestMethod]
    public void GetConfig_OnlyTheBlock_MakesTheConfigHaveRowsAndEffects()
    {
        var config = LoadThemes(Wounds);
        var resolver = TroopRolesTestData.Resolver(config);

        Assert.IsTrue(config.HasAnyRows, "the mission gate reads HasAnyRows");
        Assert.IsTrue(resolver.HasAnyEffect);
        Assert.AreSame(config.Careers, resolver.Careers);
    }
}
