using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CultureDoctrine;
using TAOM.Features.CultureDoctrine.Domain;

namespace TAOM.Tests.Features.CultureDoctrine;

/// <summary>
/// The two optional tier fields of a doctrine's morale block: <c>neverRoutFromTier</c> and <c>braveryByTier</c>.
/// A culture without them must behave exactly as before, so every case is also run without them.
/// </summary>
[TestClass]
public class CultureMoraleTierTests
{
    private static IReadOnlyDictionary<int, float> ByTier(params (int Tier, float Bravery)[] rows) =>
        rows.ToDictionary(r => r.Tier, r => r.Bravery);

    [TestMethod]
    public void CanPanic_BelowNeverRoutFromTier_True_AtAndAbove_False()
    {
        var morale = new CultureMorale(neverRout: false, bravery: 0f, neverRoutFromTier: 6, braveryByTier: null);

        for (var tier = 0; tier <= 5; tier++)
            Assert.IsTrue(morale.CanPanic(tier), "tier " + tier + " can rout");
        for (var tier = 6; tier <= 10; tier++)
            Assert.IsFalse(morale.CanPanic(tier), "tier " + tier + " never routs");
    }

    [TestMethod]
    public void CanPanic_NeverRoutWithoutTierField_AsToday()
    {
        var never = new CultureMorale(neverRout: true, bravery: 0f);
        var routs = new CultureMorale(neverRout: false, bravery: 0f);

        for (var tier = 0; tier <= 10; tier++)
        {
            Assert.IsFalse(never.CanPanic(tier), "neverRout, tier " + tier);
            Assert.IsTrue(routs.CanPanic(tier), "no neverRout, tier " + tier);
            Assert.IsTrue(CultureMorale.Vanilla.CanPanic(tier), "vanilla, tier " + tier);
        }
    }

    [TestMethod]
    public void CanPanic_NeverRoutWithATierField_NeverRoutWins()
    {
        var morale = new CultureMorale(neverRout: true, bravery: 0f, neverRoutFromTier: 6, braveryByTier: null);

        Assert.IsFalse(morale.CanPanic(0));
        Assert.IsFalse(morale.CanPanic(10));
    }

    [TestMethod]
    public void NoTierFields_InitialMoraleAsToday()
    {
        var brave = new CultureMorale(neverRout: false, bravery: 15f);
        var tierZero = new CultureMorale(neverRout: false, bravery: 15f, neverRoutFromTier: null, braveryByTier: null);

        for (var tier = 0; tier <= 10; tier++)
        {
            Assert.AreEqual(65f, brave.InitialMorale(tier, 50f), "tier " + tier);
            Assert.AreEqual(65f, tierZero.InitialMorale(tier, 50f), "tier " + tier);
            Assert.AreEqual(50f, CultureMorale.Vanilla.InitialMorale(tier, 50f), "tier " + tier);
        }
    }

    [TestMethod]
    public void BraveryByTier_AddsAndClampsTo30()
    {
        var added = new CultureMorale(false, 20f, null, ByTier((1, -15f), (3, 25f)));

        Assert.AreEqual(5f, added.BraveryAt(1), 0.0001f, "20 - 15");
        Assert.AreEqual(20f, added.BraveryAt(2), 0.0001f, "a tier with no key adds 0");
        Assert.AreEqual(30f, added.BraveryAt(3), 0.0001f, "20 + 25 clamps to 30");
        Assert.AreEqual(80f, added.InitialMorale(3, 50f), 0.0001f, "the total, not the sum, is added");

        var low = new CultureMorale(false, -20f, null, ByTier((1, -15f)));
        Assert.AreEqual(-30f, low.BraveryAt(1), 0.0001f, "-20 - 15 clamps to -30");
        Assert.AreEqual(20f, low.InitialMorale(1, 50f), 0.0001f);
    }

    [TestMethod]
    public void BraveryByTier_NaNBaseMorale_PassesThroughUnchanged() =>
        Assert.IsTrue(float.IsNaN(new CultureMorale(false, 5f, null, ByTier((2, 5f))).InitialMorale(2, float.NaN)));

    [TestMethod]
    public void Constructor_BadTierData_IsDroppedNotKept()
    {
        var morale = new CultureMorale(false, 0f, neverRoutFromTier: 11,
            braveryByTier: ByTier((-1, 5f), (11, 5f), (2, float.NaN), (3, 99f), (4, 7f)));

        Assert.IsNull(morale.NeverRoutFromTier, "a tier above the ceiling is no tier");
        Assert.AreEqual(1, morale.BraveryByTier.Count, "only the one good entry is kept");
        Assert.AreEqual(7f, morale.BraveryAt(4));
        Assert.AreEqual(0f, morale.BraveryAt(2), "NaN reads as no adder");
    }
}

[TestClass]
public class CultureMoraleTierWiringTests
{
    [DataTestMethod]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs")]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomCustomBattleMoraleModel.cs")]
    public void BothMoraleModels_AskTheServiceWithTheSoldiersTier(string path)
    {
        var source = TAOM.Tests.Infrastructure.RepoPaths.ReadSource(path, stripComments: true);

        StringAssert.Contains(source, "_morale.CanPanic(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character))");
        StringAssert.Contains(source, "_morale.InitialMorale(AgentAggressionApplier.CultureOf(agent), TroopTier.Of(agent.Character), base.GetEffectiveInitialMorale(agent, baseMorale))");
    }
}

[TestClass]
public class CultureMoraleTierServiceTests
{
    private static CultureMoraleService Build(bool moraleOn)
    {
        var doctrine = new Doctrine("gundabad", new TacticEntry[0], isDefault: false,
            new CultureMorale(false, 0f, 6, new Dictionary<int, float> { [1] = -15f, [2] = -10f, [3] = -5f }),
            CultureAggression.Vanilla, FormationRouting.None);
        var catalog = new DoctrineCatalog(enabled: true, DoctrineCatalog.VanillaDefault(), new[] { doctrine });
        var config = Substitute.For<ICultureDoctrineConfigProvider>();
        config.GetCatalog().Returns(catalog);
        var settings = Substitute.For<ICultureDoctrineSettingsProvider>();
        settings.IsMoraleEnabled.Returns(moraleOn);
        return new CultureMoraleService(config, settings);
    }

    [TestMethod]
    public void CanPanic_On_FollowsTheTier()
    {
        var morale = Build(true);

        Assert.IsTrue(morale.CanPanic("gundabad", 5));
        Assert.IsFalse(morale.CanPanic("gundabad", 6));
        Assert.IsFalse(morale.CanPanic("gundabad", 10));
        Assert.IsTrue(morale.CanPanic("vlandia", 10), "a culture with no row routs at every tier");
        Assert.IsTrue(morale.CanPanic(null, 10));
    }

    [TestMethod]
    public void InitialMorale_On_AddsTheTiersBravery()
    {
        var morale = Build(true);

        Assert.AreEqual(35f, morale.InitialMorale("gundabad", 1, 50f), 0.0001f);
        Assert.AreEqual(40f, morale.InitialMorale("gundabad", 2, 50f), 0.0001f);
        Assert.AreEqual(50f, morale.InitialMorale("gundabad", 4, 50f), 0.0001f, "no key for tier 4");
        Assert.AreEqual(50f, morale.InitialMorale("vlandia", 1, 50f), 0.0001f);
    }

    [TestMethod]
    public void Morale_Off_IsVanillaAtEveryTier()
    {
        var morale = Build(false);

        Assert.IsTrue(morale.CanPanic("gundabad", 10));
        Assert.AreEqual(50f, morale.InitialMorale("gundabad", 1, 50f));
    }
}

[TestClass]
public class CultureMoraleTierConfigTests
{
    private string _dir = null!;
    private IModLogger _logger = null!;
    private CultureDoctrineConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _dir = Path.Combine(Path.GetTempPath(), "TAOM_MoraleTier_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_dir, "culture_doctrine"));
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_dir);
        _logger = Substitute.For<IModLogger>();
        _sut = new CultureDoctrineConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    private CultureMorale LoadMorale(string moraleJson)
    {
        File.WriteAllText(Path.Combine(_dir, "culture_doctrine", "culture_doctrines.json"),
            @"{ ""doctrines"": { ""default"": { ""tactics"": [] }, ""gundabad"": { ""tactics"": [], ""morale"": " + moraleJson + " } } }");
        return _sut.GetCatalog().Resolve("gundabad").Morale;
    }

    [TestMethod]
    public void Config_TierFields_AreRead()
    {
        var morale = LoadMorale(@"{ ""neverRout"": false, ""bravery"": 0, ""neverRoutFromTier"": 6, ""braveryByTier"": { ""1"": -15, ""2"": -10, ""3"": -5 } }");

        Assert.AreEqual(6, morale.NeverRoutFromTier);
        Assert.IsTrue(morale.CanPanic(5));
        Assert.IsFalse(morale.CanPanic(6));
        Assert.AreEqual(-15f, morale.BraveryAt(1));
        Assert.AreEqual(-5f, morale.BraveryAt(3));
        Assert.AreEqual(0f, morale.BraveryAt(4));
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Config_NoTierFields_IsAsToday()
    {
        var morale = LoadMorale(@"{ ""neverRout"": true, ""bravery"": 15 }");

        Assert.IsNull(morale.NeverRoutFromTier);
        Assert.AreEqual(0, morale.BraveryByTier.Count);
        Assert.IsFalse(morale.CanPanic(0));
        Assert.AreEqual(65f, morale.InitialMorale(3, 50f));
    }

    [DataTestMethod]
    [DataRow("\"11\"", "5", "braveryByTier")]
    [DataRow("\"-1\"", "5", "braveryByTier")]
    [DataRow("\"three\"", "5", "braveryByTier")]
    [DataRow("\"03\"", "5", "braveryByTier")]
    [DataRow("\"\"", "5", "braveryByTier")]
    [DataRow("\"2\"", "NaN", "braveryByTier")]
    [DataRow("\"2\"", "Infinity", "braveryByTier")]
    [DataRow("\"2\"", "31", "braveryByTier")]
    [DataRow("\"2\"", "-31", "braveryByTier")]
    public void Config_BadTierKeyOrNonFiniteValue_Rejected(string key, string value, string field)
    {
        var morale = LoadMorale(@"{ ""braveryByTier"": { " + key + ": " + value + @", ""1"": -15 } }");

        Assert.AreEqual(1, morale.BraveryByTier.Count, "the bad entry is dropped, the good one kept");
        Assert.AreEqual(-15f, morale.BraveryAt(1));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("morale." + field)));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("contained invalid values")));
    }

    [DataTestMethod]
    [DataRow("11")]
    [DataRow("-1")]
    [DataRow("6.5")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void Config_BadNeverRoutFromTier_Rejected(string value)
    {
        var morale = LoadMorale(@"{ ""neverRout"": false, ""neverRoutFromTier"": " + value + " }");

        Assert.IsNull(morale.NeverRoutFromTier, "a bad tier reverts to none");
        Assert.IsTrue(morale.CanPanic(10));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("morale.neverRoutFromTier")));
    }

    [DataTestMethod]
    [DataRow("0")]
    [DataRow("10")]
    public void Config_NeverRoutFromTier_AtTheEdges_Kept(string value) =>
        Assert.AreEqual(int.Parse(value), LoadMorale(@"{ ""neverRoutFromTier"": " + value + " }").NeverRoutFromTier);
}

[TestClass]
public class ShippedMoraleTierTests
{
    private static readonly string[] Edited = { "gundabad", "gundabad_raiders" };

    private static DoctrineCatalog Load()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(TAOM.Tests.Infrastructure.RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new CultureDoctrineConfigProvider(pathService, Substitute.For<IModLogger>()).GetCatalog();
    }

    [TestMethod]
    public void ShippedDoctrines_OnlyTheTwoEditedRowsHaveTierFields()
    {
        var catalog = Load();

        foreach (var id in catalog.CultureIds.Concat(new[] { "no_such_culture" }))
        {
            var morale = catalog.Resolve(id).Morale;
            if (Edited.Contains(id))
            {
                Assert.IsFalse(morale.NeverRout, id + " routs below its tier now");
                Assert.AreEqual(6, morale.NeverRoutFromTier, id);
                Assert.AreEqual(0f, morale.Bravery, id);
                CollectionAssert.AreEquivalent(new Dictionary<int, float> { [1] = -15f, [2] = -10f, [3] = -5f }.ToList(), morale.BraveryByTier.ToList(), id);
            }
            else
            {
                Assert.IsNull(morale.NeverRoutFromTier, id);
                Assert.AreEqual(0, morale.BraveryByTier.Count, id);
            }
        }
    }

    [TestMethod]
    public void ShippedDoctrines_EveryOtherCulture_BehavesAsBeforeAtEveryTier()
    {
        var catalog = Load();

        foreach (var id in catalog.CultureIds.Where(c => !Edited.Contains(c)))
        {
            var morale = catalog.Resolve(id).Morale;
            for (var tier = 0; tier <= 10; tier++)
            {
                Assert.AreEqual(!morale.NeverRout, morale.CanPanic(tier), id + " tier " + tier);
                Assert.AreEqual(50f + morale.Bravery, morale.InitialMorale(tier, 50f), id + " tier " + tier);
            }
        }
    }

    [TestMethod]
    public void ShippedGundabad_RoutsBelowTierSix_AndHoldsFromIt()
    {
        var catalog = Load();

        foreach (var id in Edited)
        {
            var morale = catalog.Resolve(id).Morale;
            Assert.IsTrue(morale.CanPanic(5), id);
            Assert.IsFalse(morale.CanPanic(6), id);
            Assert.AreEqual(35f, morale.InitialMorale(1, 50f), id);
            Assert.AreEqual(50f, morale.InitialMorale(6, 50f), id);
        }
    }
}
