using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.ArmyTargeting.Models;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
[TestCategory("RequiresGame")]
public class TargetScorerTests
{
    private const float Ours = 1000f;
    private const float Tol = 0.001f;

    private BareMap _map = null!;
    private ArmyTargetingConfig _config = null!;
    private IArmyTargetingService _service = null!;
    private IArmyTargetingSettingsProvider _settings = null!;
    private ITargetScoreContextFactory _contexts = null!;
    private ISiegeSituation _sieges = null!;
    private IFortStanding _forts = null!;
    private IFortValueProvider _values = null!;
    private TargetScorer _sut = null!;
    private Kingdom _gondor = null!;
    private Kingdom _mordor = null!;
    private MobileParty _lord = null!;
    private List<float> _asked = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _config = new ArmyTargetingConfig { Ladder = new LadderConfig { Enabled = true, OverallScale = 1f } };
        var provider = Substitute.For<IArmyTargetingConfigProvider>();
        provider.GetConfig().Returns(_config);
        _values = Substitute.For<IFortValueProvider>();
        _values.Get(Arg.Any<string?>()).Returns(FortValue.Unknown);
        _service = Substitute.For<IArmyTargetingService>();
        _service.GetStrengthMultiplier(Arg.Any<string>()).Returns(1f);
        _service.ApplyTargetScoreModifiers(Arg.Any<TargetScoreContext>()).Returns(c => c.Arg<TargetScoreContext>().BaseScore);
        _settings = Substitute.For<IArmyTargetingSettingsProvider>();
        _settings.EnableArmyStrategicIntelligence.Returns(true);
        _contexts = Substitute.For<ITargetScoreContextFactory>();
        _contexts.StrengthForVanilla(Arg.Any<Army.ArmyTypes>(), Arg.Any<MobileParty>(), Arg.Any<float>()).Returns(777f);
        _contexts.NearestHomeSiegeDays(Arg.Any<MobileParty>()).Returns(float.PositiveInfinity);
        _contexts.Create(Arg.Any<Settlement>(), Arg.Any<Army.ArmyTypes>(), Arg.Any<MobileParty>(), Arg.Any<float>(), Arg.Any<float>())
            .Returns(c => new TargetScoreContext { BaseScore = c.ArgAt<float>(4) });
        _sieges = Substitute.For<ISiegeSituation>();
        _forts = Substitute.For<IFortStanding>();
        _forts.Geography(Arg.Any<Settlement>(), Arg.Any<IFaction>()).Returns(1f);
        _forts.ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Any<IFaction>()).Returns(float.PositiveInfinity);
        _sut = new TargetScorer(new TargetLadderService(provider, _values), _service, _settings, _contexts, _sieges, _forts);

        _gondor = Realm();
        _gondor.StringId = "empire_w";
        _mordor = Realm();
        _mordor.StringId = "empire_s";
        _lord = Lord(ClanOf(_gondor));
        _asked = new List<float>();
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private static Settlement FortOf(Kingdom holder, string id, bool castle = false)
    {
        var fort = Fort(ClanOf(holder), castle);
        fort.StringId = id;
        return fort;
    }

    private VanillaTargetScore Engine(Func<float, float> answer) => (_, _, _, strength) =>
    {
        _asked.Add(strength);
        return answer(strength);
    };

    private float Score(Settlement target, Army.ArmyTypes mission, Func<float, float> answer) =>
        _sut.Score(Engine(answer), target, mission, _lord, Ours);

    private void HomeIs(string fortId, string home, FortTier tier = FortTier.Standard) =>
        _values.Get(fortId).Returns(new FortValue(home, tier, 1f));

    [TestMethod]
    public void Attack_AsksTheEngineForTheAttackOdds_AndTakesTheAttackRung()
    {
        var town = FortOf(_mordor, "town_ES2");

        Assert.AreEqual(45f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 4.5");
        Assert.AreEqual(15f, Score(FortOf(_mordor, "castle_ES1", castle: true), Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 1.5");
        Assert.AreEqual(2000f, _asked[0], Tol);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[1], Tol);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[2], Tol);
        Assert.AreEqual(3, _asked.Count, "weak and normal for the town, normal only for the castle");
        _contexts.Received(1).Create(town, Army.ArmyTypes.Besieger, _lord, Ours, Arg.Is<float>(s => Math.Abs(s - 45f) < Tol));
    }

    [TestMethod]
    public void Attack_HopelessForAnAggressiveRealm_AsksTheEngineOnce()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2f);

        Assert.AreEqual(0f, Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 0f));

        CollectionAssert.AreEqual(new[] { 2000f }, _asked, "the higher strength fails, so the lower one fails too");
        _forts.DidNotReceive().ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Any<IFaction>());
    }

    [TestMethod]
    public void Attack_OnlyTheAggressionMakesItLegal_CountsAtRungOne()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2f);

        float score = Score(FortOf(_mordor, "castle_ES1", castle: true), Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(10f, score, Tol);
    }

    [TestMethod]
    public void Attack_TownAllowedOnlyByWeakQuestion_TakesStarveRungAndAsksTwice()
    {
        var town = FortOf(_mordor, "town_ES2");

        float score = Score(town, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(22.5f, score, Tol, "10 x 2.25");
        Assert.AreEqual(2, _asked.Count);
        Assert.AreEqual(2000f, _asked[0], Tol);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[1], Tol);
    }

    [TestMethod]
    public void Attack_StrongholdTownUnderNormalOdds_ScoresZeroAndAsksOnce()
    {
        var town = FortOf(_mordor, "town_ES2");
        _forts.IsStronghold(town).Returns(true);

        float score = Score(town, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(0f, score);
        Assert.AreEqual(1, _asked.Count);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[0], Tol);
    }

    [TestMethod]
    public void Attack_CastleUnderNormalOdds_ScoresZeroAndAsksOnce()
    {
        var castle = FortOf(_mordor, "castle_ES1", castle: true);

        float score = Score(castle, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(0f, score);
        Assert.AreEqual(1, _asked.Count);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[0], Tol);
    }

    [TestMethod]
    public void Attack_TownAboveNormalOdds_ScoresSameAsBeforeOnNormalAnswer()
    {
        float score = Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 20f : 10f);

        Assert.AreEqual(45f, score, Tol, "10 x 4.5, not 20 x 4.5");
    }

    [TestMethod]
    public void Attack_TownWeakQuestionFails_EndsAfterOneEngineCall()
    {
        Assert.AreEqual(0f, Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 0f));
        CollectionAssert.AreEqual(new[] { 2000f }, _asked);
    }

    [TestMethod]
    public void Attack_StarveRuleOffWithAggressionTwo_KeepsRungOneAndSkipsStronghold()
    {
        _config.Ladder.StarveTownOdds = 1.5f;
        _service.GetStrengthMultiplier("empire_w").Returns(2f);
        var town = FortOf(_mordor, "town_ES2");

        float score = Score(town, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(10f, score, Tol, "10 x 1");
        Assert.AreEqual(2, _asked.Count);
        Assert.AreEqual(2000f, _asked[0], Tol);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[1], Tol);
        _forts.DidNotReceive().IsStronghold(Arg.Any<Settlement>());
    }

    [TestMethod]
    public void Attack_AggressionAboveStarveFactor_BelowStarveOdds_TakesRungOne()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2.5f);
        var town = FortOf(_mordor, "town_ES2");

        float score = Score(town, Army.ArmyTypes.Besieger, strength => strength >= 2500f ? 10f : 0f);

        Assert.AreEqual(10f, score, Tol, "10 x 1");
        CollectionAssert.AreEqual(new[] { 2500f, 2000f }, _asked);
    }

    [TestMethod]
    public void Attack_AggressionAboveStarveFactor_AboveStarveOdds_TakesStarveRung()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2.5f);
        var town = FortOf(_mordor, "town_ES2");

        float score = Score(town, Army.ArmyTypes.Besieger, strength => strength >= 2500f ? 20f : strength >= 2000f ? 10f : 0f);

        Assert.AreEqual(22.5f, score, Tol, "10 x 2.25 from the starve probe");
        Assert.AreEqual(3, _asked.Count);
        Assert.AreEqual(2500f, _asked[0], Tol);
        Assert.AreEqual(2000f, _asked[1], Tol);
        Assert.AreEqual(Ours * 2f / 1.5f, _asked[2], Tol);
    }

    [TestMethod]
    public void Attack_AggressionAboveStarveFactor_Hopeless_EndsAfterOneEngineCall()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2.5f);

        Assert.AreEqual(0f, Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 0f));
        CollectionAssert.AreEqual(new[] { 2500f }, _asked);
    }

    [TestMethod]
    public void Retake_TownUnderRetakeOdds_TakesStarveRungUnlessStronghold()
    {
        var osgiliath = FortOf(_mordor, "town_EW2");
        HomeIs("town_EW2", "empire_w", FortTier.Key);

        float score = Score(osgiliath, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f);
        Assert.AreEqual(56.25f, score, Tol, "10 x 2.25 starve x 2.5 key");
        Assert.AreEqual(2, _asked.Count);
        Assert.AreEqual(2000f, _asked[0], Tol);
        Assert.AreEqual(Ours * 2f / 1.2f, _asked[1], 0.01f);

        _asked.Clear();
        _forts.IsStronghold(osgiliath).Returns(true);
        Assert.AreEqual(0f, Score(osgiliath, Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 10f : 0f));
        Assert.AreEqual(1, _asked.Count);
        Assert.AreEqual(Ours * 2f / 1.2f, _asked[0], 0.01f);
    }

    [TestMethod]
    public void Siege_CastleAndAggressiveRetake_NeverAskIsStronghold()
    {
        Score(FortOf(_mordor, "castle_ES1", castle: true), Army.ArmyTypes.Besieger, _ => 10f);
        var osgiliath = FortOf(_mordor, "town_EW2");
        HomeIs("town_EW2", "empire_w");
        _service.GetStrengthMultiplier("empire_w").Returns(2f);
        Score(osgiliath, Army.ArmyTypes.Besieger, _ => 10f);

        _forts.DidNotReceive().IsStronghold(Arg.Any<Settlement>());
    }

    [TestMethod]
    public void Attack_AnAggressiveRealmWithTheRealOdds_TakesTheFullRungOnTheLowerAnswer()
    {
        _service.GetStrengthMultiplier("empire_w").Returns(2f);

        float score = Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, strength => strength >= 2000f ? 20f : 10f);

        Assert.AreEqual(45f, score, Tol, "10 x 4.5, not 20 x 4.5");
    }

    [TestMethod]
    public void Attack_ReadsTheExposureOfTheHolder_AndNoTier()
    {
        var town = FortOf(_mordor, "town_ES2");
        HomeIs("town_ES2", "empire_s", FortTier.Crown);
        _forts.ExposureInTownGaps(town, _mordor).Returns(1.5f);
        _forts.IsLastFort(Arg.Any<Settlement>(), Arg.Any<IFaction>()).Returns(true);

        Assert.AreEqual(90f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 4.5 x 2");
    }

    [TestMethod]
    public void Retake_OfALostHomeFort_ReadsTheAttackersSideAndTakesTheTier()
    {
        var osgiliath = FortOf(_mordor, "town_EW2");
        HomeIs("town_EW2", "empire_w", FortTier.Key);
        _forts.ExposureInTownGaps(osgiliath, _gondor).Returns(1.5f);

        Assert.AreEqual(125f, Score(osgiliath, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 2.5 rung x 2.5 key x 2 exposure");
        Assert.AreEqual(2000f, _asked[0], Tol);
        Assert.AreEqual(Ours * 2f / 1.2f, _asked[1], 0.01f);
    }

    [TestMethod]
    public void Retake_WithNoFortLeft_CountsAsTheCrown()
    {
        var castle = FortOf(_mordor, "castle_EW4", castle: true);
        HomeIs("castle_EW4", "empire_w");
        _forts.IsLastFort(castle, _gondor).Returns(true);

        Assert.AreEqual(180f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 2.25 x 8");
    }

    [TestMethod]
    public void Siege_TheGeographyFactorOfTheEngineIsDividedOut()
    {
        var town = FortOf(_mordor, "town_ES2");
        _forts.Geography(town, _gondor).Returns(8f);

        Assert.AreEqual(22.6565f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), 0.01f, "10 x 4.5 / 8^0.33 (1.98619)");
    }

    [TestMethod]
    public void Siege_TheCampStands_DoesNotStackTheRungOnTheEnginesFactorOfFour()
    {
        var town = FortOf(_mordor, "town_ES2");
        var siege = Besiege(town, _gondor);
        var camp = siege.BesiegerCamp;
        Set(camp, "SiegeEvent", siege);
        Set(_lord, "_besiegerCamp", camp);
        Assert.AreSame(siege, _lord.SiegeEvent, "the setup puts the lord in the camp");

        Assert.AreEqual(45f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "the engine gives its 4 only to the party's own target");

        Set(_lord, "_targetSettlement", town);

        Assert.AreEqual(14.625f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 4.5 x 1.3 / 4");
    }

    [TestMethod]
    public void Siege_StandingOwnCamp_DecidesRungFromCampOddsWithOneEngineCall()
    {
        var town = FortOf(_mordor, "town_ES2");
        var siege = Besiege(town, _gondor);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        Set(_lord, "_besiegerCamp", siege.BesiegerCamp);
        Set(_lord, "_targetSettlement", town);
        _sieges.TravelDays(_lord, town).Returns(0f);
        _sieges.GarrisonStrength(town).Returns(600f);
        _sieges.DefenceEstimate(town, 600f).Returns(1000f);

        _sieges.BesiegerStrength(town).Returns(1200f);
        float starveScore = Score(town, Army.ArmyTypes.Besieger, _ => 10f);
        float starveTravel = _sut.SiegeTravelTerm(town, _lord);
        Assert.AreEqual(10f, starveScore, Tol, "10 x max(1, 2.25 x 1.3 / 4)");
        Assert.AreEqual(1.25f * 1.125f, starveTravel, Tol, "travel 1.25 x hold (2.25 x 2.0 / 4) / 1");
        Assert.AreEqual(1.25f * 11.25f, starveScore * starveTravel, Tol);
        Assert.AreEqual(1, _asked.Count);

        _forts.IsStronghold(town).Returns(true);
        float strongholdScore = Score(town, Army.ArmyTypes.Besieger, _ => 10f);
        float strongholdTravel = _sut.SiegeTravelTerm(town, _lord);
        Assert.AreEqual(10f, strongholdScore, Tol, "10 x max(1, 1 x 1.3 / 4)");
        Assert.AreEqual(1.25f * 0.5f, strongholdTravel, Tol, "travel 1.25 x hold (1 x 2.0 / 4) / 1");
        Assert.AreEqual(1.25f * 5f, strongholdScore * strongholdTravel, Tol);
        Assert.AreEqual(2, _asked.Count);

        _sieges.BesiegerStrength(town).Returns(1500f);
        Assert.AreEqual(14.625f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "10 x 4.5 x 1.3 / 4");
        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(town, _lord), Tol, "normal standing camp keeps plain travel");
        Assert.AreEqual(3, _asked.Count);
    }

    [TestMethod]
    public void Siege_StandingOwnRetakeCamp_UsesRetakeOdds()
    {
        var osgiliath = FortOf(_mordor, "town_EW2");
        HomeIs("town_EW2", "empire_w");
        var siege = Besiege(osgiliath, _gondor);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        Set(_lord, "_besiegerCamp", siege.BesiegerCamp);
        Set(_lord, "_targetSettlement", osgiliath);
        _sieges.TravelDays(_lord, osgiliath).Returns(0f);
        _sieges.GarrisonStrength(osgiliath).Returns(600f);
        _sieges.DefenceEstimate(osgiliath, 600f).Returns(1000f);

        _sieges.BesiegerStrength(osgiliath).Returns(1100f);
        Assert.AreEqual(10f, Score(osgiliath, Army.ArmyTypes.Besieger, _ => 10f), Tol, "below RetakeOdds: 10 x max(1, 2.25 x 1.3 / 4)");
        Assert.AreEqual(1.25f * 1.125f, _sut.SiegeTravelTerm(osgiliath, _lord), Tol, "below RetakeOdds takes weak hold");

        _sieges.BesiegerStrength(osgiliath).Returns(1200f);
        Assert.AreEqual(10f, Score(osgiliath, Army.ArmyTypes.Besieger, _ => 10f), Tol, "at RetakeOdds: 10 x max(1, 2.5 x 1.3 / 4)");
        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(osgiliath, _lord), Tol, "at RetakeOdds keeps plain travel");
    }

    [TestMethod]
    public void Siege_JoiningOwnCamp_AddsPartyStrength_AndACastleKeepsItsNormalRung()
    {
        var town = FortOf(_mordor, "town_ES2");
        Besiege(town, _gondor);
        _sieges.GarrisonStrength(town).Returns(600f);
        _sieges.DefenceEstimate(town, 600f).Returns(1000f);
        _sieges.BesiegerStrength(town).Returns(400f);

        Assert.AreEqual(22.5f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "400 + 1000 < 1500: starve rung");
        Assert.AreEqual(1, _asked.Count);

        _sieges.BesiegerStrength(town).Returns(500f);
        Assert.AreEqual(45f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "500 + 1000 >= 1500: normal rung");

        var castle = FortOf(_mordor, "castle_ES1", castle: true);
        Besiege(castle, _gondor);
        _sieges.IsOwnAiSiegeOfOthers(castle, _lord).Returns(true);
        _sieges.BesiegerStrength(castle).Returns(1500f);
        _sieges.GarrisonStrength(castle).Returns(1000f);
        _sieges.DefenceEstimate(castle, 1000f).Returns(2000f);

        Assert.AreEqual(15f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f), Tol, "1500 + 1000 < 3000 still keeps AttackCastle: no weak class at a castle");
        _sieges.Received(1).BesiegerStrength(castle);
        _sieges.Received(1).GarrisonStrength(castle);
        _sieges.DidNotReceive().DefenceEstimate(castle, Arg.Any<float>());
    }

    [TestMethod]
    public void Siege_ACastleWithAFullOwnAiCamp_IsZeroWithoutAQuestion_AndCounts()
    {
        var castle = FortOf(_mordor, "castle_ES1", castle: true);
        _sieges.IsOwnAiSiegeOfOthers(castle, _lord).Returns(true);
        _sieges.BesiegerStrength(castle).Returns(2000f);
        _sieges.GarrisonStrength(castle).Returns(1000f);
        long full = Outcomes.Counter(TargetScorer.CampFullId).Passes;
        long sieges = Outcomes.Counter(TargetScorer.SiegeId).Passes;

        Assert.AreEqual(0f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f));
        Assert.AreEqual(0, _asked.Count);
        Assert.AreEqual(full + 1, Outcomes.Counter(TargetScorer.CampFullId).Passes);
        Assert.AreEqual(sieges, Outcomes.Counter(TargetScorer.SiegeId).Passes);
        _contexts.DidNotReceive().Create(Arg.Any<Settlement>(), Arg.Any<Army.ArmyTypes>(), Arg.Any<MobileParty>(), Arg.Any<float>(), Arg.Any<float>());
    }

    [TestMethod]
    public void Siege_ACastleWithACampUnderTheLimit_StillScores()
    {
        var castle = FortOf(_mordor, "castle_ES1", castle: true);
        _sieges.IsOwnAiSiegeOfOthers(castle, _lord).Returns(true);
        _sieges.BesiegerStrength(castle).Returns(1999f);
        _sieges.GarrisonStrength(castle).Returns(1000f);
        long full = Outcomes.Counter(TargetScorer.CampFullId).Passes;

        Assert.AreEqual(15f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f), Tol);
        Assert.AreEqual(1, _asked.Count);
        Assert.AreEqual(full, Outcomes.Counter(TargetScorer.CampFullId).Passes);
    }

    [TestMethod]
    public void Siege_ATownWithAFullOwnAiCamp_KeepsTheOldWay_AndAsksNothingOfTheSituation()
    {
        var town = FortOf(_mordor, "town_ES2");
        _sieges.IsOwnAiSiegeOfOthers(town, _lord).Returns(true);
        _sieges.BesiegerStrength(town).Returns(5000f);
        _sieges.GarrisonStrength(town).Returns(1000f);

        Assert.AreEqual(45f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol);
        _sieges.DidNotReceive().IsOwnAiSiegeOfOthers(town, _lord);
        _sieges.DidNotReceive().BesiegerStrength(town);
        _sieges.DidNotReceive().GarrisonStrength(town);
    }

    [TestMethod]
    public void Siege_OwnCampOrPlayersCamp_KeepsTheOldWay()
    {
        var castle = FortOf(_mordor, "castle_ES1", castle: true);
        _sieges.IsOwnAiSiegeOfOthers(castle, _lord).Returns(false);
        _sieges.BesiegerStrength(castle).Returns(5000f);
        _sieges.GarrisonStrength(castle).Returns(1000f);

        Assert.AreEqual(15f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f), Tol, "own camp or a player's camp");
        _sieges.DidNotReceive().BesiegerStrength(castle);
        _sieges.DidNotReceive().GarrisonStrength(castle);
    }

    [TestMethod]
    public void Siege_WithLadderOff_AsksNothingOfTheSituation()
    {
        _config.Ladder.Enabled = false;
        var castle = FortOf(_mordor, "castle_ES1", castle: true);

        Assert.AreEqual(10f, Score(castle, Army.ArmyTypes.Besieger, _ => 10f), Tol);
        _sieges.DidNotReceiveWithAnyArgs().IsOwnAiSiegeOfOthers(default!, default!);
        _sieges.DidNotReceiveWithAnyArgs().BesiegerStrength(default!);
        _sieges.DidNotReceiveWithAnyArgs().GarrisonStrength(default!);
    }

    private Settlement Besieged(string id, float besiegers, float friends = 0f, bool castle = false)
    {
        var fort = FortOf(_gondor, id, castle);
        _sieges.IsUnderHostileSiege(fort, _gondor).Returns(true);
        _sieges.BesiegerStrength(fort).Returns(besiegers);
        _sieges.ReliefOnTheWay(fort, _lord).Returns(friends);
        return fort;
    }

    [TestMethod]
    public void Relief_TakesTheDefendRungAndTheTier_AndTellsTheServiceSo()
    {
        HomeIs("town_EW1", "empire_w", FortTier.Crown);

        Assert.AreEqual(280f, Score(Besieged("town_EW1", 1000f), Army.ArmyTypes.Defender, _ => 10f), Tol, "10 x 3.5 x 8");
        _service.Received(1).ApplyTargetScoreModifiers(Arg.Is<TargetScoreContext>(c => c.HasLadderScore));
    }

    [TestMethod]
    public void Relief_TooWeakEvenWithTheFriends_IsZeroWithoutAQuestion()
    {
        Assert.AreEqual(0f, Score(Besieged("town_EW1", 3000f, friends: 400f), Army.ArmyTypes.Defender, _ => 10f));
        Assert.AreEqual(0, _asked.Count);
        Assert.AreEqual(35f, Score(Besieged("town_EW1", 3000f, friends: 500f), Army.ArmyTypes.Defender, _ => 10f), Tol, "1000 + 500 is half of 3000");
    }

    [TestMethod]
    public void Relief_ABigArmyCountsUpToTheCapAboveTheBesiegers()
    {
        Score(Besieged("town_EW1", 500f), Army.ArmyTypes.Defender, _ => 10f);

        Assert.AreEqual(550f, _asked[0], Tol, "1.1 x 500");
    }

    [TestMethod]
    public void Relief_FriendsWhoCanAttackTheCampAlone_DropTheTierAndTheScore()
    {
        HomeIs("town_EW1", "empire_w", FortTier.Crown);

        Assert.AreEqual(280f, Score(Besieged("town_EW1", 1000f, friends: 1249f), Army.ArmyTypes.Defender, _ => 10f), Tol, "they still need help: 10 x 3.5 x 8");
        Assert.AreEqual(1.4f, Score(Besieged("town_EW1", 1000f, friends: 1250f), Army.ArmyTypes.Defender, _ => 10f), Tol, "10 x 3.5 x 0.04");
    }

    [TestMethod]
    public void Relief_ANormalCastle_NeedsTheStrengthOfTheCamp()
    {
        Assert.AreEqual(0f, Score(Besieged("castle_EW4", 1500f, friends: 499f, castle: true), Army.ArmyTypes.Defender, _ => 10f), "1000 + 499 is under 1500");
        Assert.AreEqual(0, _asked.Count);
        Assert.AreEqual(25f, Score(Besieged("castle_EW4", 1500f, friends: 500f, castle: true), Army.ArmyTypes.Defender, _ => 10f), Tol, "10 x 2.5");
    }

    [TestMethod]
    public void Relief_AKeyCastle_KeepsTheLowLimit()
    {
        HomeIs("castle_V1", "empire_w", FortTier.Key);

        Assert.AreEqual(62.5f, Score(Besieged("castle_V1", 2000f, castle: true), Army.ArmyTypes.Defender, _ => 10f), Tol, "10 x 2.5 x 2.5");
    }

    [TestMethod]
    public void Relief_TheLastFort_CountsAsTheCrown()
    {
        var fort = Besieged("castle_EW4", 2000f, castle: true);
        _forts.IsLastFort(fort, _gondor).Returns(true);

        Assert.AreEqual(200f, Score(fort, Army.ArmyTypes.Defender, _ => 10f), Tol, "10 x 2.5 x 8");
    }

    [TestMethod]
    public void DefenceWithoutASiege_KeepsTheOldWayAndTakesTheOverallScale()
    {
        _config.Ladder.OverallScale = 0.25f;

        Assert.AreEqual(2.5f, Score(FortOf(_gondor, "town_EW1"), Army.ArmyTypes.Defender, _ => 10f), Tol);
        CollectionAssert.AreEqual(new[] { 777f }, _asked);
        _service.Received(1).ApplyTargetScoreModifiers(Arg.Is<TargetScoreContext>(c => !c.HasLadderScore));
    }

    [TestMethod]
    public void ScoredSiegeAndRelief_AreCountedForTheInGameCheck()
    {
        long sieges = Outcomes.Counter(TargetScorer.SiegeId).Passes;
        long reliefs = Outcomes.Counter(TargetScorer.ReliefId).Passes;

        Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 0f);
        Assert.AreEqual(sieges, Outcomes.Counter(TargetScorer.SiegeId).Passes, "a siege the engine refuses is no ladder score");

        Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 10f);
        Score(Besieged("town_EW1", 1000f), Army.ArmyTypes.Defender, _ => 10f);

        Assert.AreEqual(sieges + 1, Outcomes.Counter(TargetScorer.SiegeId).Passes);
        Assert.AreEqual(reliefs + 1, Outcomes.Counter(TargetScorer.ReliefId).Passes);
    }

    [TestMethod]
    public void VillageDefence_KeepsTheOldWayAndTakesItsOwnFactor()
    {
        _config.Ladder.OverallScale = 0.25f;
        _config.Ladder.VillageDefence = 0.5f;
        var village = Bare<Settlement>();
        Set(village, "Village", Bare<Village>());

        Assert.AreEqual(5f, Score(village, Army.ArmyTypes.Defender, _ => 10f), Tol);
        CollectionAssert.AreEqual(new[] { 777f }, _asked);
    }

    [DataTestMethod]
    [DataRow(Army.ArmyTypes.Raider, true, true)]
    [DataRow(Army.ArmyTypes.Patrolling, true, true)]
    [DataRow(Army.ArmyTypes.Besieger, false, true)]
    [DataRow(Army.ArmyTypes.Defender, false, true)]
    [DataRow(Army.ArmyTypes.Besieger, true, false)]
    [DataRow(Army.ArmyTypes.Defender, true, false)]
    public void NoLadder_KeepsTheOldWayUnchanged(Army.ArmyTypes mission, bool ladder, bool intelligence)
    {
        _config.Ladder.Enabled = ladder;
        _config.Ladder.OverallScale = 0.25f;
        _settings.EnableArmyStrategicIntelligence.Returns(intelligence);

        Assert.AreEqual(10f, Score(Besieged("town_EW1", 1000f), mission, _ => 10f), Tol);
        CollectionAssert.AreEqual(new[] { 777f }, _asked);
        _contexts.Received(1).Create(Arg.Any<Settlement>(), mission, _lord, Ours, 10f);
    }

    [DataTestMethod]
    [DataRow(Army.ArmyTypes.Raider, 0f)]
    [DataRow(Army.ArmyTypes.Raider, float.NaN)]
    [DataRow(Army.ArmyTypes.Defender, 0f)]
    [DataRow(Army.ArmyTypes.Defender, float.NaN)]
    public void TheEngineRefuses_NoContextIsBuilt(Army.ArmyTypes mission, float answer)
    {
        Assert.AreEqual(answer, Score(FortOf(_gondor, "town_EW1"), mission, _ => answer));

        _contexts.DidNotReceive().Create(Arg.Any<Settlement>(), Arg.Any<Army.ArmyTypes>(), Arg.Any<MobileParty>(), Arg.Any<float>(), Arg.Any<float>());
    }

    [TestMethod]
    public void EngineAnswersNaN_GivesItBackWithoutAFactor()
    {
        Assert.IsTrue(float.IsNaN(Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => float.NaN)));
        Assert.IsTrue(float.IsNaN(Score(Besieged("town_EW1", 1000f), Army.ArmyTypes.Defender, _ => float.NaN)));
    }

    [TestMethod]
    public void SiegeTravelTerm_FollowsTheTravelDays_AndIsOneWithoutTheLadder()
    {
        var town = FortOf(_mordor, "town_ES2");
        _sieges.TravelDays(_lord, town).Returns(0f);
        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(town, _lord), Tol);

        _config.Ladder.Enabled = false;
        Assert.AreEqual(1f, _sut.SiegeTravelTerm(town, _lord), Tol);
    }

    [TestMethod]
    public void SiegeTravelTerm_AppliesWeakCampHoldOnlyToPartysOwnWeakTownSiege()
    {
        var town = FortOf(_mordor, "town_ES2");
        var siege = Besiege(town, _gondor);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        _sieges.TravelDays(_lord, town).Returns(0f);
        _sieges.GarrisonStrength(town).Returns(600f);
        _sieges.DefenceEstimate(town, 600f).Returns(1000f);
        _sieges.BesiegerStrength(town).Returns(400f);

        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(town, _lord), Tol, "an army outside the camp takes plain travel");

        Set(_lord, "_besiegerCamp", siege.BesiegerCamp);
        Assert.AreEqual(1.25f * 1.125f, _sut.SiegeTravelTerm(town, _lord), Tol, "in the camp takes weak hold");

        _forts.IsStronghold(town).Returns(true);
        Assert.AreEqual(1.25f * 0.5f, _sut.SiegeTravelTerm(town, _lord), Tol, "stronghold camp takes rung-1 weak hold");
        _service.GetStrengthMultiplier("empire_w").Returns(6f);
        Assert.AreEqual(1.25f * 1.4625f, _sut.SiegeTravelTerm(town, _lord), Tol, "stronghold camp at aggression 6 takes parity hold");
        _service.GetStrengthMultiplier("empire_w").Returns(1f);

        _forts.IsStronghold(town).Returns(false);
        HomeIs("town_ES2", "empire_w");
        _service.GetStrengthMultiplier("empire_w").Returns(2f);
        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(town, _lord), Tol, "aggressive retake has no starve factor");

        var castle = FortOf(_mordor, "castle_ES1", castle: true);
        var castleSiege = Besiege(castle, _gondor);
        Set(castleSiege.BesiegerCamp, "SiegeEvent", castleSiege);
        Set(_lord, "_besiegerCamp", castleSiege.BesiegerCamp);
        _sieges.TravelDays(_lord, castle).Returns(0f);
        _sieges.GarrisonStrength(castle).Returns(600f);
        _sieges.DefenceEstimate(castle, 600f).Returns(1000f);
        _sieges.BesiegerStrength(castle).Returns(400f);
        Assert.AreEqual(1.25f, _sut.SiegeTravelTerm(castle, _lord), Tol, "a castle camp takes plain travel");
    }

    [TestMethod]
    public void Siege_WeakTownStartNearHomeSiege_DampsByDistanceAndCounts()
    {
        var town = FortOf(_mordor, "town_ES2");
        Func<float, float> weakOnly = strength => strength >= 2000f ? 10f : 0f;
        float calm = Score(town, Army.ArmyTypes.Besieger, weakOnly);
        long damped = Outcomes.Counter(TargetScorer.WeakHomeId).Passes;

        _contexts.NearestHomeSiegeDays(_lord).Returns(2f);
        Assert.AreEqual(calm * 0.35f, Score(town, Army.ArmyTypes.Besieger, weakOnly), Tol, "2 days takes full damper");
        Assert.AreEqual(damped + 1, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        _contexts.NearestHomeSiegeDays(_lord).Returns(3.75f);
        Assert.AreEqual(calm * 0.675f, Score(town, Army.ArmyTypes.Besieger, weakOnly), Tol, "3.75 days takes halfway damper");
        Assert.AreEqual(damped + 2, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        _contexts.NearestHomeSiegeDays(_lord).Returns(float.NaN);
        Assert.AreEqual(calm, Score(town, Army.ArmyTypes.Besieger, weakOnly), Tol, "NaN days is not damped");
        Assert.AreEqual(damped + 2, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);
    }

    [TestMethod]
    public void Siege_StandingWeakTownCampNearHomeSiege_DampsTravelTermNotScore()
    {
        var town = FortOf(_mordor, "town_ES2");
        var siege = Besiege(town, _gondor);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        Set(_lord, "_besiegerCamp", siege.BesiegerCamp);
        Set(_lord, "_targetSettlement", town);
        _sieges.TravelDays(_lord, town).Returns(0f);
        _sieges.IsAiLedSiege(town).Returns(true);
        _sieges.GarrisonStrength(town).Returns(600f);
        _sieges.DefenceEstimate(town, 600f).Returns(1000f);
        _sieges.BesiegerStrength(town).Returns(1200f);
        float calmScore = Score(town, Army.ArmyTypes.Besieger, _ => 10f);
        float calmTravel = _sut.SiegeTravelTerm(town, _lord);
        long damped = Outcomes.Counter(TargetScorer.WeakHomeId).Passes;

        _contexts.NearestHomeSiegeDays(_lord).Returns(2f);
        Assert.AreEqual(calmScore, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "own camp keeps full score for cohesion");
        Assert.AreEqual(damped, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);
        Assert.AreEqual(calmTravel * 0.35f, _sut.SiegeTravelTerm(town, _lord), Tol, "2 days takes full damper in travel term");
        Assert.AreEqual(damped + 1, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        _contexts.NearestHomeSiegeDays(_lord).Returns(3.75f);
        Assert.AreEqual(calmScore, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol);
        Assert.AreEqual(calmTravel * 0.675f, _sut.SiegeTravelTerm(town, _lord), Tol, "3.75 days takes halfway damper in travel term");
        Assert.AreEqual(damped + 2, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        _sieges.IsAiLedSiege(town).Returns(false);
        Assert.AreEqual(calmScore, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "member of a player-led camp keeps full score");
        Assert.AreEqual(calmTravel, _sut.SiegeTravelTerm(town, _lord), Tol, "member of a player-led camp keeps full travel term");
        Assert.AreEqual(damped + 2, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);
    }

    [TestMethod]
    public void Siege_NormalTownAndCastleAggressionNearHomeSiege_AreNotDamped()
    {
        _contexts.NearestHomeSiegeDays(_lord).Returns(2f);
        long damped = Outcomes.Counter(TargetScorer.WeakHomeId).Passes;

        Assert.AreEqual(45f, Score(FortOf(_mordor, "town_ES2"), Army.ArmyTypes.Besieger, _ => 10f), Tol, "normal town attack");

        _service.GetStrengthMultiplier("empire_w").Returns(2f);
        Assert.AreEqual(10f, Score(FortOf(_mordor, "castle_ES1", castle: true), Army.ArmyTypes.Besieger, s => s >= 2000f ? 10f : 0f), Tol, "castle aggression");
        Assert.AreEqual(damped, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);
    }

    [TestMethod]
    public void Siege_WeakTownAssaultAndPlayerLedJoinNearHomeSiege_AreNotDamped()
    {
        var town = FortOf(_mordor, "town_ES2");
        var siege = Besiege(town, _gondor);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        Set(_lord, "_besiegerCamp", siege.BesiegerCamp);
        Set(_lord, "_targetSettlement", town);
        _sieges.TravelDays(_lord, town).Returns(0f);
        _sieges.IsAiLedSiege(town).Returns(true);
        _sieges.GarrisonStrength(town).Returns(600f);
        _sieges.DefenceEstimate(town, 600f).Returns(1000f);
        _sieges.BesiegerStrength(town).Returns(1200f);
        PutInBattle(_lord, town, MapEvent.BattleTypes.Siege);
        _contexts.NearestHomeSiegeDays(_lord).Returns(2f);
        long damped = Outcomes.Counter(TargetScorer.WeakHomeId).Passes;

        Assert.AreEqual(10f, Score(town, Army.ArmyTypes.Besieger, _ => 10f), Tol, "party in an assault at that target");
        Assert.AreEqual(1.25f * 1.125f, _sut.SiegeTravelTerm(town, _lord), Tol, "assaulting member keeps full travel term");
        Assert.AreEqual(damped, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        var joinTown = FortOf(_mordor, "town_ES3");
        Besiege(joinTown, _gondor);
        var joiner = Lord(ClanOf(_gondor));
        _sieges.GarrisonStrength(joinTown).Returns(600f);
        _sieges.DefenceEstimate(joinTown, 600f).Returns(1000f);
        _sieges.BesiegerStrength(joinTown).Returns(400f);
        _contexts.NearestHomeSiegeDays(joiner).Returns(2f);
        _sieges.IsAiLedSiege(joinTown).Returns(false);
        Assert.AreEqual(22.5f, _sut.Score(Engine(_ => 10f), joinTown, Army.ArmyTypes.Besieger, joiner, Ours), Tol, "joiner of a player-led siege");
        Assert.AreEqual(damped, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);

        _sieges.IsAiLedSiege(joinTown).Returns(true);
        Assert.AreEqual(22.5f * 0.35f, _sut.Score(Engine(_ => 10f), joinTown, Army.ArmyTypes.Besieger, joiner, Ours), Tol, "joiner of an AI-led siege");
        Assert.AreEqual(damped + 1, Outcomes.Counter(TargetScorer.WeakHomeId).Passes);
    }

    [TestMethod]
    public void Model_HandsTheScorerTheEnginesOwnScore_NotItself()
    {
        var scorer = Substitute.For<ITargetScorer>();
        VanillaTargetScore? vanilla = null;
        scorer.Score(Arg.Do<VanillaTargetScore>(v => vanilla = v), Arg.Any<Settlement>(), Arg.Any<Army.ArmyTypes>(), Arg.Any<MobileParty>(), Arg.Any<float>())
            .Returns(12f);
        var model = new TaomTargetScoreModel(scorer);
        var town = FortOf(_mordor, "town_ES2");

        Assert.AreEqual(12f, model.GetTargetScoreForFaction(town, Army.ArmyTypes.Besieger, _lord, Ours));
        scorer.Received(1).Score(vanilla!, town, Army.ArmyTypes.Besieger, _lord, Ours);

        Assert.ThrowsException<NullReferenceException>(() => vanilla!(town, Army.ArmyTypes.Besieger, null!, Ours), "the engine's body reads the party");
        Assert.AreEqual(1, System.Linq.Enumerable.Count(scorer.ReceivedCalls()), "the delegate never comes back to the scorer");
    }
}
