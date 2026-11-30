using System.Collections.Generic;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.HordePlunder;

namespace TAOM.Tests.Features.ArmyTargeting;

/// <summary>
/// Horde Plunder (#1645): the raider score of a listed kingdom is multiplied, so its AI lords pick raids more often.
/// The factor is a Horde Plunder setting, not part of the strategic AI, so it applies with that switch off too.
/// </summary>
[TestClass]
public class HordePlunderRaiderScoreTests
{
    private IArmyTargetingSettingsProvider _settings = null!;
    private IArmyTargetingConfigProvider _configProvider = null!;
    private IHordePlunderSettingsProvider _plunderSettings = null!;
    private HordePlunderService _plunder = null!;

    [TestInitialize]
    public void Setup()
    {
        _settings = Substitute.For<IArmyTargetingSettingsProvider>();
        _settings.EnableArmyStrategicIntelligence.Returns(true);
        _configProvider = Substitute.For<IArmyTargetingConfigProvider>();
        _configProvider.GetConfig().Returns(new ArmyTargetingConfig());

        var plunderConfig = Substitute.For<IHordePlunderConfigProvider>();
        plunderConfig.GetConfig().Returns(new HordePlunderConfig
        {
            KingdomRaidScoreMultipliers = new Dictionary<string, float> { ["gundabad"] = 1.5f },
        });
        _plunderSettings = Substitute.For<IHordePlunderSettingsProvider>();
        _plunderSettings.IsEnabled.Returns(true);
        _plunderSettings.ApplyToAi.Returns(true);
        _plunder = new HordePlunderService(plunderConfig, _plunderSettings);
    }

    private ArmyTargetingService CreateSut(HordePlunderService? plunder) =>
        new ArmyTargetingService(_settings, _configProvider, Substitute.For<IModLogger>(), new ArmyTargetFocusRegistry(), plunder);

    private static TargetScoreContext Raid(string faction, float baseScore) => new TargetScoreContext
    {
        Mission = ArmyTargetingMission.Raider,
        FactionId = faction,
        BaseScore = baseScore,
        TargetSettlementId = "village_x",
    };

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderOfListedKingdom_MultipliesScore()
        => Assert.AreEqual(3f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", 2f)), 1e-5f);

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderOfUnlistedKingdom_KeepsScore()
        => Assert.AreEqual(2f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("empire_s", 2f)));

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderWithStrategicAiOff_StillMultiplies()
    {
        _settings.EnableArmyStrategicIntelligence.Returns(false);
        Assert.AreEqual(3f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", 2f)), 1e-5f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderWithAiOff_KeepsScore()
    {
        _plunderSettings.ApplyToAi.Returns(false);
        Assert.AreEqual(2f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", 2f)));
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderZeroScore_StaysZero()
        => Assert.AreEqual(0f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", 0f)));

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderNegativeScore_IsNotMultiplied()
        => Assert.AreEqual(-2f, CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", -2f)));

    [TestMethod]
    public void ApplyTargetScoreModifiers_RaiderNaNScore_IsNotMultiplied()
        => Assert.IsTrue(float.IsNaN(CreateSut(_plunder).ApplyTargetScoreModifiers(Raid("gundabad", float.NaN))));

    [TestMethod]
    public void ApplyTargetScoreModifiers_NoPlunderService_KeepsRaiderScore()
        => Assert.AreEqual(2f, CreateSut(null).ApplyTargetScoreModifiers(Raid("gundabad", 2f)));

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerOfListedKingdom_IsNotRaidScaled()
    {
        _settings.EnableArmyStrategicIntelligence.Returns(false);
        var context = Raid("gundabad", 2f);
        context.Mission = ArmyTargetingMission.Besieger;
        Assert.AreEqual(2f, CreateSut(_plunder).ApplyTargetScoreModifiers(context));
    }

    // The production container resolves ArmyTargetingService by its constructor; the plunder parameter is optional, so
    // this pins that DryIoc injects the registered service instead of passing the null default.
    [TestMethod]
    public void Container_InjectsRegisteredPlunderService()
    {
        var container = new Container();
        container.RegisterInstance(_settings);
        container.RegisterInstance(_configProvider);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(new ArmyTargetFocusRegistry());
        container.RegisterInstance(_plunder);
        container.Register<IArmyTargetingService, ArmyTargetingService>(Reuse.Singleton);

        var sut = container.Resolve<IArmyTargetingService>();

        Assert.AreEqual(3f, sut.ApplyTargetScoreModifiers(Raid("gundabad", 2f)), 1e-5f);
    }
}
