using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Logging;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Domain;

namespace TAOM.Tests.Features.CombatMechanics;

[TestClass]
public class RaceCombatModifiersResolverTests
{
    private ICombatMechanicsConfigProvider _configProvider;
    private ICombatMechanicsSettingsProvider _settings;
    private IRaceManager _raceManager;
    private IModLogger _logger;
    private CombatMechanicsConfig _config;
    private RaceCombatModifiersResolver _sut;

    [TestInitialize]
    public void SetUp()
    {
        _configProvider = Substitute.For<ICombatMechanicsConfigProvider>();
        _settings = Substitute.For<ICombatMechanicsSettingsProvider>();
        _raceManager = Substitute.For<IRaceManager>();
        _logger = Substitute.For<IModLogger>();

        _config = new CombatMechanicsConfig();
        _config.RaceModifiers.Clear();
        _configProvider.GetConfig().Returns(_config);
        _settings.RaceCombatModifiersEnabled.Returns(true);

        _sut = new RaceCombatModifiersResolver(_configProvider, _settings, _raceManager, _logger);
    }

    private void AddRace(string name, int id, RaceCombatModifiers modifiers)
    {
        _config.RaceModifiers[name] = modifiers;
        _raceManager.IsValidRaceName(name).Returns(true);
        _raceManager.GetRaceIdFromName(name).Returns(id);
        _raceManager.IsValidRaceId(id).Returns(true);
    }

    [TestMethod]
    public void Resolve_Disabled_ReturnsNeutral()
    {
        AddRace("dwarf", 3, new RaceCombatModifiers { KnockdownResistanceMultiplier = 2.5f });
        _settings.RaceCombatModifiersEnabled.Returns(false);

        var result = _sut.Resolve(3);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
    }

    [TestMethod]
    public void Resolve_NullRaceId_ReturnsNeutral()
    {
        var result = _sut.Resolve(null);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
    }

    [TestMethod]
    public void Resolve_InvalidRaceId_ReturnsNeutral_WithoutNameLookup()
    {
        // Validate-before-lookup regression (Codex #33 class): an invalid id must never be
        // resolved through GetRaceNameFromId's "human" fallback into a real modifier row.
        AddRace("human", 0, new RaceCombatModifiers { CtbAttackBonus = 99f });
        _raceManager.IsValidRaceId(42).Returns(false);

        var result = _sut.Resolve(42);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
        _raceManager.DidNotReceive().GetRaceNameFromId(Arg.Any<int>());
    }

    [TestMethod]
    public void Resolve_ValidRaceWithRow_ReturnsConfiguredModifiers()
    {
        var dwarf = new RaceCombatModifiers { KnockdownResistanceMultiplier = 2.5f, StaggerThresholdMultiplier = 1.5f };
        AddRace("dwarf", 3, dwarf);

        var result = _sut.Resolve(3);

        Assert.AreSame(dwarf, result);
    }

    [TestMethod]
    public void Resolve_ValidRaceWithoutRow_ReturnsNeutral()
    {
        AddRace("dwarf", 3, new RaceCombatModifiers());
        _raceManager.IsValidRaceId(7).Returns(true);

        var result = _sut.Resolve(7);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
    }

    [TestMethod]
    public void Resolve_UnknownConfigKey_SkippedAndWarned()
    {
        _config.RaceModifiers["not_a_race"] = new RaceCombatModifiers { CtbAttackBonus = 50f };
        _raceManager.IsValidRaceName("not_a_race").Returns(false);
        _raceManager.IsValidRaceId(5).Returns(true);

        var result = _sut.Resolve(5);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("not_a_race")));
    }

    [TestMethod]
    public void Resolve_NullRow_ReturnsNeutralNotNull()
    {
        _config.RaceModifiers["elf"] = null;
        _raceManager.IsValidRaceName("elf").Returns(true);
        _raceManager.GetRaceIdFromName("elf").Returns(9);
        _raceManager.IsValidRaceId(9).Returns(true);

        var result = _sut.Resolve(9);

        Assert.IsNotNull(result);
        Assert.AreSame(RaceCombatModifiers.Neutral, result);
    }

    // ── Base hit points (Mike, 2026-09-25: both trolls have 200 health) ──────────────────────

    [TestMethod]
    public void BaseHitPointsBonus_RowWithBaseHitPoints_ReturnsTheLiftAboveTheEngineBase()
    {
        AddRace("cave_troll", 9, new RaceCombatModifiers { BaseHitPoints = 200 });

        Assert.AreEqual(100, _sut.BaseHitPointsBonus(9));
    }

    [TestMethod]
    public void BaseHitPointsBonus_RowWithoutBaseHitPoints_ReturnsZero()
    {
        AddRace("dwarf", 3, new RaceCombatModifiers { KnockdownResistanceMultiplier = 2.5f });

        Assert.AreEqual(0, _sut.BaseHitPointsBonus(3));
    }

    [TestMethod]
    public void BaseHitPointsBonus_RaceModifiersDisabled_ReturnsZero()
    {
        AddRace("cave_troll", 9, new RaceCombatModifiers { BaseHitPoints = 200 });
        _settings.RaceCombatModifiersEnabled.Returns(false);

        Assert.AreEqual(0, _sut.BaseHitPointsBonus(9));
    }

    [TestMethod]
    public void BaseHitPointsBonus_InvalidOrNullRaceId_ReturnsZero()
    {
        AddRace("cave_troll", 9, new RaceCombatModifiers { BaseHitPoints = 200 });
        _raceManager.IsValidRaceId(42).Returns(false);

        Assert.AreEqual(0, _sut.BaseHitPointsBonus(42));
        Assert.AreEqual(0, _sut.BaseHitPointsBonus(null));
    }

    // Per-agent gate order: an agent with no race id never reads the toggle.
    [TestMethod]
    public void Resolve_NullRaceId_NeverReadsTheToggle()
    {
        _settings.ClearReceivedCalls();

        var result = _sut.Resolve(null);

        Assert.AreSame(RaceCombatModifiers.Neutral, result);
        _ = _settings.DidNotReceive().RaceCombatModifiersEnabled;
    }

    // ---- Incoming damage (2026-11-23: both trolls take half of every hit) ----

    [TestMethod]
    public void IncomingDamageMultiplier_RowWithAMultiplier_ReturnsIt()
    {
        AddRace("hill_troll", 9, new RaceCombatModifiers { IncomingDamageMultiplier = 0.5f });

        Assert.AreEqual(0.5f, _sut.IncomingDamageMultiplier(9), 0.0001f);
    }

    [TestMethod]
    public void IncomingDamageMultiplier_RowWithoutOne_IsNeutral()
    {
        AddRace("dwarf", 3, new RaceCombatModifiers { KnockdownResistanceMultiplier = 2.5f });

        Assert.AreEqual(1f, _sut.IncomingDamageMultiplier(3), 0.0001f);
    }

    [TestMethod]
    public void IncomingDamageMultiplier_RaceModifiersDisabled_IsNeutral()
    {
        AddRace("hill_troll", 9, new RaceCombatModifiers { IncomingDamageMultiplier = 0.5f });
        _settings.RaceCombatModifiersEnabled.Returns(false);

        Assert.AreEqual(1f, _sut.IncomingDamageMultiplier(9), 0.0001f);
    }

    [TestMethod]
    public void IncomingDamageMultiplier_InvalidUnknownOrNullRaceId_IsNeutral()
    {
        AddRace("hill_troll", 9, new RaceCombatModifiers { IncomingDamageMultiplier = 0.5f });
        _raceManager.IsValidRaceId(42).Returns(false);
        _raceManager.IsValidRaceId(7).Returns(true);

        Assert.AreEqual(1f, _sut.IncomingDamageMultiplier(42), 0.0001f, "an invalid id never reaches the human fallback row");
        Assert.AreEqual(1f, _sut.IncomingDamageMultiplier(7), 0.0001f, "a race with no row");
        Assert.AreEqual(1f, _sut.IncomingDamageMultiplier(null), 0.0001f);
    }

    [TestMethod]
    public void NeutralRow_TakesFullDamage()
    {
        Assert.AreEqual(1f, RaceCombatModifiers.Neutral.IncomingDamageMultiplier);
        Assert.AreEqual(1f, new RaceCombatModifiers().IncomingDamageMultiplier);
    }
}
