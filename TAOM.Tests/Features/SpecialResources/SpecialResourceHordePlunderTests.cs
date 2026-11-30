using System.Collections.Generic;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Arg = NSubstitute.Arg;
using TAOM.Core.Logging;
using TAOM.Features.HordePlunder;
using TAOM.Features.SpecialResources;
using TAOM.Features.SpecialResources.Domain;

namespace TAOM.Tests.Features.SpecialResources;

/// <summary>
/// Horde Plunder (#1645): a raid pays a listed culture's hero per_raid times its resource multiplier; the other cultures
/// that share the same resource (War Spoils: Mordor, Isengard, Dol Guldur) keep the flat rate.
/// </summary>
[TestClass]
public class SpecialResourceHordePlunderTests
{
    private ISpecialResourceConfigProvider _config = null!;
    private ISpecialResourceStorageService _storage = null!;
    private IHordePlunderSettingsProvider _plunderSettings = null!;
    private HordePlunderService _plunder = null!;

    private static readonly SpecialResource WarSpoils = new(
        id: "war_spoils",
        kingdomIds: new[] { "empire_s", "gundabad" },
        cultureIds: new[] { "mordor", "gundabad" },
        displayName: "War Spoils",
        iconSpriteName: "",
        cap: 10000f,
        startingAmount: 0f,
        dailyPerTown: 0f,
        perBattleVictoryBase: 50f,
        perRaid: 100f,
        perSiegeVictory: 250f,
        perPrisoner: 2f);

    [TestInitialize]
    public void Setup()
    {
        _config = Substitute.For<ISpecialResourceConfigProvider>();
        _config.GetByKingdomId("empire_s").Returns(WarSpoils);
        _config.GetByKingdomId("gundabad").Returns(WarSpoils);
        _storage = Substitute.For<ISpecialResourceStorageService>();
        _storage.Get(Arg.Any<string>(), "war_spoils").Returns(0f);

        var plunderConfig = Substitute.For<IHordePlunderConfigProvider>();
        plunderConfig.GetConfig().Returns(new HordePlunderConfig
        {
            Cultures = new Dictionary<string, HordePlunderCultureEntry>
            {
                ["gundabad"] = new HordePlunderCultureEntry { ResourceRaidMultiplier = 2f },
            },
        });
        _plunderSettings = Substitute.For<IHordePlunderSettingsProvider>();
        _plunderSettings.IsEnabled.Returns(true);
        _plunderSettings.ApplyToPlayer.Returns(true);
        _plunder = new HordePlunderService(plunderConfig, _plunderSettings);
    }

    private SpecialResourceService CreateSut(HordePlunderService? plunder) =>
        new SpecialResourceService(_config, _storage, Substitute.For<IModLogger>(), null, plunder);

    [TestMethod]
    public void EarnFromRaid_HordeCulture_PaysScaledAmount()
    {
        CreateSut(_plunder).EarnFromRaid("hero1", "gundabad", "gundabad");
        _storage.Received(1).Set("hero1", "war_spoils", 200f);
    }

    [TestMethod]
    public void EarnFromRaid_OtherCultureOnSameResource_PaysFlatAmount()
    {
        CreateSut(_plunder).EarnFromRaid("hero1", "empire_s", "mordor");
        _storage.Received(1).Set("hero1", "war_spoils", 100f);
    }

    [TestMethod]
    public void EarnFromRaid_PlayerToggleOff_PaysFlatAmount()
    {
        _plunderSettings.ApplyToPlayer.Returns(false);
        CreateSut(_plunder).EarnFromRaid("hero1", "gundabad", "gundabad");
        _storage.Received(1).Set("hero1", "war_spoils", 100f);
    }

    [TestMethod]
    public void EarnFromRaid_NoPlunderService_PaysFlatAmount()
    {
        CreateSut(null).EarnFromRaid("hero1", "gundabad", "gundabad");
        _storage.Received(1).Set("hero1", "war_spoils", 100f);
    }

    [TestMethod]
    public void RaidPay_HordeCulture_ReturnsScaledBase()
        => Assert.AreEqual(200f, CreateSut(_plunder).RaidPay(WarSpoils, "gundabad"));

    [TestMethod]
    public void RaidPay_OtherCulture_ReturnsBase()
        => Assert.AreEqual(100f, CreateSut(_plunder).RaidPay(WarSpoils, "mordor"));

    [TestMethod]
    public void Container_InjectsRegisteredPlunderService()
    {
        var container = new Container();
        container.RegisterInstance(_config);
        container.RegisterInstance(_storage);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(_plunder);
        container.Register<ISpecialResourceService, SpecialResourceService>(Reuse.Singleton);

        container.Resolve<ISpecialResourceService>().EarnFromRaid("hero1", "gundabad", "gundabad");

        _storage.Received(1).Set("hero1", "war_spoils", 200f);
    }
}
