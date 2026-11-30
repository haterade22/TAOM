using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.HordePlunder;

namespace TAOM.Tests.Features.HordePlunder;

[TestClass]
public class HordePlunderServiceTests
{
    private IHordePlunderConfigProvider _config = null!;
    private IHordePlunderSettingsProvider _settings = null!;
    private HordePlunderService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _config = Substitute.For<IHordePlunderConfigProvider>();
        _config.GetConfig().Returns(new HordePlunderConfig
        {
            Cultures = new Dictionary<string, HordePlunderCultureEntry>
            {
                ["gundabad"] = new HordePlunderCultureEntry { LootMultiplier = 2f, FoodPerRaid = 20, ResourceRaidMultiplier = 2f },
            },
            KingdomRaidScoreMultipliers = new Dictionary<string, float> { ["gundabad"] = 1.5f },
        });
        _settings = Substitute.For<IHordePlunderSettingsProvider>();
        _settings.IsEnabled.Returns(true);
        _settings.ApplyToPlayer.Returns(true);
        _settings.ApplyToAi.Returns(true);
        _sut = new HordePlunderService(_config, _settings);
    }

    // ── ScaleLoot ──

    [TestMethod]
    public void ScaleLoot_ListedCultureAiParty_MultipliesBase()
        => Assert.AreEqual(2.4f, _sut.ScaleLoot("gundabad", isPlayerParty: false, 1.2f), 1e-5f);

    [TestMethod]
    public void ScaleLoot_ListedCulturePlayerParty_MultipliesBase()
        => Assert.AreEqual(2f, _sut.ScaleLoot("gundabad", isPlayerParty: true, 1f), 1e-5f);

    [TestMethod]
    public void ScaleLoot_UnlistedCulture_ReturnsBase()
        => Assert.AreEqual(1f, _sut.ScaleLoot("vlandia", isPlayerParty: false, 1f));

    [TestMethod]
    public void ScaleLoot_NullCulture_ReturnsBase()
        => Assert.AreEqual(1f, _sut.ScaleLoot(null, isPlayerParty: false, 1f));

    [TestMethod]
    public void ScaleLoot_FeatureDisabled_ReturnsBase()
    {
        _settings.IsEnabled.Returns(false);
        Assert.AreEqual(1f, _sut.ScaleLoot("gundabad", isPlayerParty: false, 1f));
    }

    [TestMethod]
    public void ScaleLoot_PlayerPartyWithPlayerOff_ReturnsBase()
    {
        _settings.ApplyToPlayer.Returns(false);
        Assert.AreEqual(1f, _sut.ScaleLoot("gundabad", isPlayerParty: true, 1f));
    }

    [TestMethod]
    public void ScaleLoot_AiPartyWithAiOff_ReturnsBase()
    {
        _settings.ApplyToAi.Returns(false);
        Assert.AreEqual(1f, _sut.ScaleLoot("gundabad", isPlayerParty: false, 1f));
    }

    [TestMethod]
    public void ScaleLoot_PlayerOffStillScalesAi()
    {
        _settings.ApplyToPlayer.Returns(false);
        Assert.AreEqual(2f, _sut.ScaleLoot("gundabad", isPlayerParty: false, 1f), 1e-5f);
    }

    [TestMethod]
    public void ScaleLoot_NaNBase_ReturnsBaseUnchanged()
    {
        Assert.IsTrue(float.IsNaN(_sut.ScaleLoot("gundabad", isPlayerParty: false, float.NaN)));
        _ = _settings.DidNotReceive().IsEnabled;
    }

    [TestMethod]
    public void ScaleLoot_NegativeBase_ReturnsBaseUnchanged()
        => Assert.AreEqual(-1f, _sut.ScaleLoot("gundabad", isPlayerParty: false, -1f));

    // ── FoodPerRaid ──

    [TestMethod]
    public void FoodPerRaid_ListedCulture_ReturnsConfiguredCount()
        => Assert.AreEqual(20, _sut.FoodPerRaid("gundabad", isPlayerParty: false));

    [TestMethod]
    public void FoodPerRaid_UnlistedCulture_ReturnsZero()
        => Assert.AreEqual(0, _sut.FoodPerRaid("vlandia", isPlayerParty: false));

    [TestMethod]
    public void FoodPerRaid_NullCulture_ReturnsZero()
        => Assert.AreEqual(0, _sut.FoodPerRaid(null, isPlayerParty: true));

    [TestMethod]
    public void FoodPerRaid_FeatureDisabled_ReturnsZero()
    {
        _settings.IsEnabled.Returns(false);
        Assert.AreEqual(0, _sut.FoodPerRaid("gundabad", isPlayerParty: false));
    }

    [TestMethod]
    public void FoodPerRaid_PlayerPartyWithPlayerOff_ReturnsZero()
    {
        _settings.ApplyToPlayer.Returns(false);
        Assert.AreEqual(0, _sut.FoodPerRaid("gundabad", isPlayerParty: true));
    }

    [TestMethod]
    public void FoodPerRaid_AiPartyWithAiOff_ReturnsZero()
    {
        _settings.ApplyToAi.Returns(false);
        Assert.AreEqual(0, _sut.FoodPerRaid("gundabad", isPlayerParty: false));
    }

    // ── RaidFoodGrant: the RaidCompleted decision ──

    [TestMethod]
    public void RaidFoodGrant_AttackerWonAndLooted_ReturnsFood()
        => Assert.AreEqual(20, _sut.RaidFoodGrant(attackerWon: true, villageLooted: true, "gundabad", isPlayerParty: false));

    [TestMethod]
    public void RaidFoodGrant_DefenderWon_ReturnsZero()
        => Assert.AreEqual(0, _sut.RaidFoodGrant(attackerWon: false, villageLooted: true, "gundabad", isPlayerParty: false));

    // RaidCompleted is also raised when only the militia fight was won and the village was not looted (#770, #774).
    [TestMethod]
    public void RaidFoodGrant_VillageNotLooted_ReturnsZero()
        => Assert.AreEqual(0, _sut.RaidFoodGrant(attackerWon: true, villageLooted: false, "gundabad", isPlayerParty: false));

    [TestMethod]
    public void RaidFoodGrant_UnlistedCulture_ReturnsZero()
        => Assert.AreEqual(0, _sut.RaidFoodGrant(attackerWon: true, villageLooted: true, "vlandia", isPlayerParty: true));

    [TestMethod]
    public void RaidFoodGrant_PlayerPartyWithPlayerOff_ReturnsZero()
    {
        _settings.ApplyToPlayer.Returns(false);
        Assert.AreEqual(0, _sut.RaidFoodGrant(attackerWon: true, villageLooted: true, "gundabad", isPlayerParty: true));
    }

    // ── ResourceRaidMultiplier (special resources are earned by players only) ──

    [TestMethod]
    public void ResourceRaidMultiplier_ListedCulture_ReturnsConfigured()
        => Assert.AreEqual(2f, _sut.ResourceRaidMultiplier("gundabad"));

    [TestMethod]
    public void ResourceRaidMultiplier_UnlistedCulture_ReturnsOne()
        => Assert.AreEqual(1f, _sut.ResourceRaidMultiplier("mordor"));

    [TestMethod]
    public void ResourceRaidMultiplier_NullCulture_ReturnsOne()
        => Assert.AreEqual(1f, _sut.ResourceRaidMultiplier(null));

    [TestMethod]
    public void ResourceRaidMultiplier_PlayerOff_ReturnsOne()
    {
        _settings.ApplyToPlayer.Returns(false);
        Assert.AreEqual(1f, _sut.ResourceRaidMultiplier("gundabad"));
    }

    [TestMethod]
    public void ResourceRaidMultiplier_FeatureDisabled_ReturnsOne()
    {
        _settings.IsEnabled.Returns(false);
        Assert.AreEqual(1f, _sut.ResourceRaidMultiplier("gundabad"));
    }

    // ── AiRaidScoreMultiplier ──

    [TestMethod]
    public void AiRaidScoreMultiplier_ListedKingdom_ReturnsConfigured()
        => Assert.AreEqual(1.5f, _sut.AiRaidScoreMultiplier("gundabad"));

    [TestMethod]
    public void AiRaidScoreMultiplier_UnlistedKingdom_ReturnsOne()
        => Assert.AreEqual(1f, _sut.AiRaidScoreMultiplier("empire_s"));

    [TestMethod]
    public void AiRaidScoreMultiplier_NullKingdom_ReturnsOne()
        => Assert.AreEqual(1f, _sut.AiRaidScoreMultiplier(null));

    [TestMethod]
    public void AiRaidScoreMultiplier_AiOff_ReturnsOne()
    {
        _settings.ApplyToAi.Returns(false);
        Assert.AreEqual(1f, _sut.AiRaidScoreMultiplier("gundabad"));
    }

    [TestMethod]
    public void AiRaidScoreMultiplier_FeatureDisabled_ReturnsOne()
    {
        _settings.IsEnabled.Returns(false);
        Assert.AreEqual(1f, _sut.AiRaidScoreMultiplier("gundabad"));
    }
}
