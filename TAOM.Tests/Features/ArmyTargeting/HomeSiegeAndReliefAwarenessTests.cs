using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.ArmyTargeting;

[TestClass]
public class HomeSiegeAndReliefAwarenessTests
{
    private IArmyTargetingSettingsProvider _settings = null!;
    private IArmyTargetingConfigProvider _configProvider = null!;
    private ArmyTargetingConfig _config = null!;
    private ArmyTargetFocusRegistry _focus = null!;

    [TestInitialize]
    public void Setup()
    {
        _settings = Substitute.For<IArmyTargetingSettingsProvider>();
        _settings.EnableArmyStrategicIntelligence.Returns(true);
        _settings.EnableWarTheaters.Returns(true);
        _settings.CommitmentMultiplier.Returns(4.0f);
        _settings.MaxPriorityBoost.Returns(3.0f);
        _settings.EvilAggressionScale.Returns(1.0f);
        _settings.BorderRescueRadiusInTownGaps.Returns(3.2f);
        _settings.DefenderPriorityMultiplier.Returns(1.6f);

        _config = new ArmyTargetingConfig
        {
            Theaters = new List<string> { "south", "central" },
            KingdomTheaters = new Dictionary<string, List<string>>
            {
                ["empire_s"] = new List<string> { "south", "central" },
                ["empire_w"] = new List<string> { "south", "central" },
            },
            FactionPriorityTargets = new Dictionary<string, List<string>>
            {
                ["empire_s"] = new List<string> { "town_EW3", "town_EW2" },
            },
            FactionAggressionMultipliers = new Dictionary<string, float>
            {
                ["empire_s"] = 2.0f,
            },
        };

        _configProvider = Substitute.For<IArmyTargetingConfigProvider>();
        _configProvider.GetConfig().Returns(_config);
        _focus = new ArmyTargetFocusRegistry();
    }

    private ArmyTargetingService CreateSut(IModLogger? logger = null) =>
        new ArmyTargetingService(_settings, _configProvider, logger ?? Substitute.For<IModLogger>(), _focus);

    [TestMethod]
    public void HomeSiege_DoesNotSpendTheOneLogLineOfTheTargetFactor()
    {
        var logger = Substitute.For<IModLogger>();
        var sut = CreateSut(logger);

        sut.ApplyTargetScoreModifiers(BesiegerCtx(hasReachableHomeSiege: true));
        logger.DidNotReceive().LogDebug(Arg.Is<string>(line => line.Contains("target x")));

        sut.ApplyTargetScoreModifiers(BesiegerCtx());
        logger.Received(1).LogDebug(Arg.Is<string>(line => line.Contains("target x")));
    }

    private static TargetScoreContext BesiegerCtx(
        float baseScore = 100f,
        bool hasReachableHomeSiege = false,
        float nearestReliefThreatInTownGaps = float.PositiveInfinity,
        string committedTargetId = "town_EW3") =>
        new TargetScoreContext
        {
            BaseScore = baseScore,
            Mission = ArmyTargetingMission.Besieger,
            FactionId = "empire_s",
            TargetFactionId = "empire_w",
            TargetSettlementId = "town_EW3",
            CommittedTargetId = committedTargetId,
            HasReachableHomeSiege = hasReachableHomeSiege,
            NearestReliefThreatInTownGaps = nearestReliefThreatInTownGaps,
        };

    private static TargetScoreContext DefenderCtx(
        float baseScore = 100f,
        bool isTargetBesiegedFortification = false,
        string targetSettlementId = "town_ES1") =>
        new TargetScoreContext
        {
            BaseScore = baseScore,
            Mission = ArmyTargetingMission.Defender,
            FactionId = "empire_s",
            TargetFactionId = "empire_s",
            TargetSettlementId = targetSettlementId,
            IsTargetBesiegedFortification = isTargetBesiegedFortification,
        };

    // ------------------------------------------------------------------ home-siege rule (Besieger)

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerWithoutHomeSiege_KeepsCommitmentPriorityAndTheater()
    {
        // 100 * 4 (commitment) * 3 (priority) * 1.25 (primary theater) = 1500
        float score = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(hasReachableHomeSiege: false));

        Assert.AreEqual(1500f, score, 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerWithReachableHomeSiege_DropsTaomBesiegerFactorsToOne()
    {
        float score = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(hasReachableHomeSiege: true));

        Assert.AreEqual(100f, score, 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_ForeignTheaterTargetDuringHomeSiege_KeepsTheForeignPenalty()
    {
        _config.KingdomTheaters["empire_w"] = new List<string> { "north" };
        _config.ForeignTheaterWeight = 0.35f;

        float peace = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(committedTargetId: null!));
        float siege = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(hasReachableHomeSiege: true, committedTargetId: null!));

        Assert.AreEqual(105f, peace, 0.01f, "100 * 3 (priority) * 0.35");
        Assert.AreEqual(35f, siege, 0.01f, "the priority boost goes, the distance penalty stays");
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerWithHomeSiege_KeepsWarChronicleFocusUnchanged()
    {
        _focus.Replace(new[] { new ArmyTargetFocus("town_EW3", new[] { "empire_s" }, "empire_w", 1.5f) });

        float score = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(hasReachableHomeSiege: true));

        Assert.AreEqual(150f, score, 0.01f);
    }

    // ------------------------------------------------------------------ home-siege rule (Defender)

    [TestMethod]
    public void ApplyTargetScoreModifiers_DefenderOfBesiegedFortification_UsesBesiegedFortDefenderMultiplier()
    {
        float score = CreateSut().ApplyTargetScoreModifiers(DefenderCtx(isTargetBesiegedFortification: true));

        Assert.AreEqual(300f, score, 0.01f);
    }

    [DataTestMethod]
    [DataRow(1.0f, 300f)]
    [DataRow(2.9f, 300f)]
    [DataRow(4.5f, 450f)]
    public void ApplyTargetScoreModifiers_DefenderOfBesiegedFortification_NeverGoesBelowThePlayersOwnSlider(float slider, float expected)
    {
        _settings.DefenderPriorityMultiplier.Returns(slider);

        Assert.AreEqual(expected, CreateSut().ApplyTargetScoreModifiers(DefenderCtx(isTargetBesiegedFortification: true)), 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_DefenderOfBesiegedFortification_KeepsWarChronicleFocus()
    {
        _focus.Replace(new[] { new ArmyTargetFocus("town_ES1", new[] { "empire_w" }, "empire_s", 1.5f) });

        float score = CreateSut().ApplyTargetScoreModifiers(DefenderCtx(isTargetBesiegedFortification: true));

        Assert.AreEqual(450f, score, 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_DefenderOfVillageOrUnbesiegedSettlement_KeepsArmyDefenderPriority()
    {
        float score = CreateSut().ApplyTargetScoreModifiers(DefenderCtx(isTargetBesiegedFortification: false));

        Assert.AreEqual(160f, score, 0.01f);
    }

    [DataTestMethod]
    [DataRow(1.0f, 62.5f)]
    [DataRow(1.6f, 100f)]
    [DataRow(3.2f, 200f)]
    [DataRow(float.NaN, 100f)]
    public void ApplyTargetScoreModifiers_DefenderWithALadderScore_TakesTheSliderAgainstItsDefault(float slider, float expected)
    {
        _settings.DefenderPriorityMultiplier.Returns(slider);
        var context = DefenderCtx(isTargetBesiegedFortification: true);
        context.HasLadderScore = true;

        Assert.AreEqual(expected, CreateSut().ApplyTargetScoreModifiers(context), 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_DefenderWithALadderScore_TakesTheWarChronicleFocusAndNoFortFloor()
    {
        _focus.Replace(new[] { new ArmyTargetFocus("town_ES1", new[] { "empire_w" }, "empire_s", 1.5f) });
        var context = DefenderCtx(isTargetBesiegedFortification: true);
        context.HasLadderScore = true;

        Assert.AreEqual(150f, CreateSut().ApplyTargetScoreModifiers(context), 0.01f);
    }

    // ------------------------------------------------------------------ defender reach gate

    [DataTestMethod]
    [DataRow(0f, true)]
    [DataRow(4.0f, true)]
    [DataRow(8.01f, true)]
    [DataRow(8.02f, false)]
    [DataRow(12.0f, false)]
    [DataRow(-0.1f, false)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    [DataRow(float.NegativeInfinity, false)]
    public void IsWithinDefenderSiegeReach_EnforcesCutoffAndRejectsNonFinite(float travelDays, bool expected)
    {
        Assert.AreEqual(expected, CreateSut().IsWithinDefenderSiegeReach(travelDays));
    }

    // ------------------------------------------------------------------ relief awareness strength gate

    [DataTestMethod]
    [DataRow(851f, 1000f, true)]
    [DataRow(850f, 1000f, false)]
    [DataRow(700f, 1000f, false)]
    [DataRow(float.NaN, 1000f, false)]
    [DataRow(float.PositiveInfinity, 1000f, false)]
    [DataRow(1000f, float.NaN, false)]
    [DataRow(1000f, float.PositiveInfinity, false)]
    [DataRow(1000f, 0f, false)]
    [DataRow(1000f, -100f, false)]
    public void IsQualifyingReliefThreat_ChecksRealStrengthThresholdAndRejectsNonFinite(
        float enemyStrength, float ourRealStrength, bool expected)
    {
        Assert.AreEqual(expected, CreateSut().IsQualifyingReliefThreat(enemyStrength, ourRealStrength));
    }

    [TestMethod]
    public void IsQualifyingReliefThreat_MasterSwitchDisabled_ReturnsFalse()
    {
        _settings.EnableArmyStrategicIntelligence.Returns(false);

        Assert.IsFalse(CreateSut().IsQualifyingReliefThreat(5000f, 1000f));
    }

    // ------------------------------------------------------------------ relief awareness penalty bands

    [DataTestMethod]
    [DataRow(0.0f, 0.35f)]
    [DataRow(0.5f, 0.475f)]
    [DataRow(1.0f, 0.60f)]
    [DataRow(2.0f, 0.85f)]
    [DataRow(2.01f, 1.0f)]
    [DataRow(5.0f, 1.0f)]
    [DataRow(-0.1f, 1.0f)]
    [DataRow(float.NaN, 1.0f)]
    [DataRow(float.PositiveInfinity, 1.0f)]
    [DataRow(float.NegativeInfinity, 1.0f)]
    public void ApplyTargetScoreModifiers_ReliefThreat_MatchesLinearRampAndFailsOpenOnInvalidDistance(float gaps, float expected)
    {
        float score = CreateSut().ApplyTargetScoreModifiers(BesiegerCtx(baseScore: 100f, hasReachableHomeSiege: true, nearestReliefThreatInTownGaps: gaps));

        Assert.AreEqual(100f * expected, score, 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerWithNearbyReliefThreat_AppliesPenaltyAfterBaseScore()
    {
        // Home siege active suppresses TAOM besieger factors to 1; relief at 0 gaps multiplies by 0.35.
        float score = CreateSut().ApplyTargetScoreModifiers(
            BesiegerCtx(baseScore: 100f, hasReachableHomeSiege: true, nearestReliefThreatInTownGaps: 0f));

        Assert.AreEqual(35f, score, 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_BesiegerWithZeroOrNaNBaseScore_IsNotModifiedByReliefThreat()
    {
        var sut = CreateSut();

        Assert.AreEqual(0f, sut.ApplyTargetScoreModifiers(BesiegerCtx(baseScore: 0f, nearestReliefThreatInTownGaps: 0f)), 0.0001f);
        Assert.IsTrue(float.IsNaN(sut.ApplyTargetScoreModifiers(BesiegerCtx(baseScore: float.NaN, nearestReliefThreatInTownGaps: 0f))));
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_MasterSwitchOff_TurnsAllThreeLeversOff()
    {
        _settings.EnableArmyStrategicIntelligence.Returns(false);
        var sut = CreateSut();

        Assert.AreEqual(100f, sut.ApplyTargetScoreModifiers(
            BesiegerCtx(baseScore: 100f, hasReachableHomeSiege: false, nearestReliefThreatInTownGaps: 0f)), 0.01f);
        Assert.AreEqual(100f, sut.ApplyTargetScoreModifiers(
            DefenderCtx(baseScore: 100f, isTargetBesiegedFortification: true)), 0.01f);
    }

    [TestMethod]
    public void ApplyTargetScoreModifiers_DefenderDoesNotReceiveReliefThreatPenalty()
    {
        var ctx = DefenderCtx(baseScore: 100f, isTargetBesiegedFortification: true);
        ctx.NearestReliefThreatInTownGaps = 0f;

        Assert.AreEqual(300f, CreateSut().ApplyTargetScoreModifiers(ctx), 0.01f);
    }

    [TestMethod]
    public void SubModule_ConstructsArmyTargetingLifecycleBehaviorPerCampaignAndDropsTheCampaignOnEnd()
    {
        var subModule = RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true);

        StringAssert.Contains(subModule, "new Features.ArmyTargeting.ArmyTargetingLifecycleBehavior(");
        Assert.IsFalse(subModule.Contains("IoC.Resolve<Features.ArmyTargeting.ArmyTargetingLifecycleBehavior>()"),
            "ArmyTargetingLifecycleBehavior must be constructed per campaign so its constructor resets campaign singletons.");
        StringAssert.Contains(subModule, "ITargetScoreContextFactory>()?.Reset();");
    }
}
