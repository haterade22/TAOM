using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
public class TargetLadderServiceTests
{
    private const float Tol = 0.0002f;

    private IArmyTargetingConfigProvider _configProvider = null!;
    private IFortValueProvider _forts = null!;
    private ArmyTargetingConfig _config = null!;
    private Dictionary<string, FortValue> _fortTable = null!;
    private TargetLadderService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _config = new ArmyTargetingConfig();
        _configProvider = Substitute.For<IArmyTargetingConfigProvider>();
        _configProvider.GetConfig().Returns(_ => _config);
        _fortTable = new Dictionary<string, FortValue>
        {
            ["std_p1"] = new FortValue("home", FortTier.Standard, 1f),
            ["crown_p1"] = new FortValue("home", FortTier.Crown, 1f),
            ["key_p1"] = new FortValue("home", FortTier.Key, 1f),
            ["std_p10"] = new FortValue("home", FortTier.Standard, 10f),
            ["foe_crown"] = new FortValue("foe", FortTier.Crown, 1f),
        };
        _forts = Substitute.For<IFortValueProvider>();
        _forts.Get(Arg.Any<string?>()).Returns(ci =>
        {
            var id = ci.Arg<string?>();
            return id != null && _fortTable.TryGetValue(id, out var v) ? v : FortValue.Unknown;
        });
        _sut = new TargetLadderService(_configProvider, _forts);
    }

    [TestMethod]
    public void EnabledAndOverallScale_ReadTheConfigOnce()
    {
        _config.Ladder.Enabled = true;
        _config.Ladder.OverallScale = 0.4f;

        Assert.IsTrue(_sut.Enabled);
        Assert.AreEqual(0.4f, _sut.OverallScale, Tol);
        _configProvider.Received(1).GetConfig();
    }

    [DataTestMethod]
    [DataRow("home", "std_p1", LadderMove.Retake)]
    [DataRow("foe", "std_p1", LadderMove.Attack)]
    [DataRow("home", "unknown", LadderMove.Attack)]
    [DataRow(null, "unknown", LadderMove.Attack)]
    [DataRow("", "std_p1", LadderMove.Attack)]
    public void BesiegeMove_HomeComparison_ClassifiesAttackOrRetake(string? attackerId, string? fortId, LadderMove expected)
    {
        Assert.AreEqual(expected, _sut.BesiegeMove(attackerId, fortId));
    }

    [DataTestMethod]
    [DataRow(LadderMove.Attack, 1500f, 2.0f, 2000f, "1500 * 2 / 1.5 = 2000 (ignores aggression)")]
    [DataRow(LadderMove.Attack, 900f, 1.0f, 1200f, "900 * 2 / 1.5 = 1200")]
    [DataRow(LadderMove.Retake, 1200f, 1.0f, 2000f, "1200 * max(1, 2 / 1.2) = 2000")]
    [DataRow(LadderMove.Retake, 1200f, 2.0f, 2400f, "1200 * max(2, 2 / 1.2) = 2400")]
    [DataRow(LadderMove.Retake, 1200f, float.NaN, 2000f, "NaN aggression -> 1, 1200 * 5/3 = 2000")]
    [DataRow(LadderMove.Retake, 1200f, float.PositiveInfinity, 2000f, "+Inf aggression -> 1, 1200 * 5/3 = 2000")]
    [DataRow(LadderMove.Retake, 1200f, 0f, 2000f, "0 aggression -> 1, 1200 * 5/3 = 2000")]
    [DataRow(LadderMove.Retake, 1200f, -3f, 2000f, "-3 aggression -> 1, 1200 * 5/3 = 2000")]
    [DataRow(LadderMove.Defend, 1200f, 2.0f, 1200f, "a defender keeps his strength")]
    [DataRow(LadderMove.Attack, 0f, 1.0f, 0f, "0 strength -> 0")]
    [DataRow(LadderMove.Attack, -5f, 1.0f, 0f, "negative strength -> 0")]
    [DataRow(LadderMove.Attack, float.NaN, 1.0f, 0f, "NaN strength -> 0")]
    [DataRow(LadderMove.Retake, float.PositiveInfinity, 1.0f, 0f, "+Inf strength -> 0")]
    public void BesiegerStrength_DefaultOdds_MatchesHandArithmetic(LadderMove move, float ours, float aggression, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.BesiegerStrength(move, ours, aggression), Tol, note);
    }

    [TestMethod]
    public void BesiegerStrength_CustomOdds_UsesConfiguredAttackAndRetakeOdds()
    {
        _config.Ladder.AttackOdds = 2.0f;
        _config.Ladder.RetakeOdds = 2.0f;

        Assert.AreEqual(1000f, _sut.BesiegerStrength(LadderMove.Attack, 1000f, 2.5f), Tol);
        Assert.AreEqual(1500f, _sut.BesiegerStrength(LadderMove.Retake, 1000f, 1.5f), Tol);
        Assert.AreEqual(1000f, _sut.BesiegerStrength(LadderMove.Retake, 1000f, -1f), Tol);
    }

    [DataTestMethod]
    [DataRow(LadderMove.Attack, 1.5f, false, 1.5f, "1.5 > 2 / 1.5 (1.3333)")]
    [DataRow(LadderMove.Attack, 2.0f, false, 2.0f, "2.0 > 2 / 1.5 (1.3333)")]
    [DataRow(LadderMove.Attack, 1.33f, false, 0f, "1.33 < 2 / 1.5 (1.3333)")]
    [DataRow(LadderMove.Attack, 1.0f, false, 0f, "1.0 < 1.3333")]
    [DataRow(LadderMove.Attack, float.NaN, false, 0f, "NaN rejected")]
    [DataRow(LadderMove.Attack, float.PositiveInfinity, false, 0f, "+Inf rejected")]
    [DataRow(LadderMove.Attack, 0f, false, 0f, "0 rejected")]
    [DataRow(LadderMove.Attack, -2f, false, 0f, "negative rejected")]
    [DataRow(LadderMove.Retake, 2.0f, false, 0f, "retake without starve has no weak factor")]
    [DataRow(LadderMove.Defend, 2.0f, false, 0f, "defend never has weak factor")]
    [DataRow(LadderMove.Attack, 1.0f, true, 2.0f, "town without aggression gives 2")]
    [DataRow(LadderMove.Attack, 2.0f, true, 2.0f, "Mordor (2.0) at a town gives 2")]
    [DataRow(LadderMove.Attack, 2.5f, true, 2.5f, "aggression 2.5 at a town gives 2.5")]
    [DataRow(LadderMove.Attack, float.NaN, true, 2.0f, "NaN aggression counts as 1, starve gives 2")]
    [DataRow(LadderMove.Attack, float.PositiveInfinity, true, 2.0f, "+Inf aggression counts as 1, starve gives 2")]
    [DataRow(LadderMove.Attack, 0f, true, 2.0f, "0 aggression counts as 1, starve gives 2")]
    [DataRow(LadderMove.Attack, -2f, true, 2.0f, "negative aggression counts as 1, starve gives 2")]
    [DataRow(LadderMove.Retake, 1.0f, true, 2.0f, "retake of a town gives 2")]
    [DataRow(LadderMove.Retake, 1.5f, true, 2.0f, "retake of a town under 2 gives 2")]
    [DataRow(LadderMove.Retake, 2.0f, true, 0f, "retake of a town with aggression 2 gives 0")]
    [DataRow(LadderMove.Retake, 2.5f, true, 0f, "retake of a town with aggression above 2 gives 0")]
    [DataRow(LadderMove.Retake, float.NaN, true, 2.0f, "retake with NaN aggression gives 2")]
    [DataRow(LadderMove.Retake, float.PositiveInfinity, true, 2.0f, "retake with +Inf aggression gives 2")]
    [DataRow(LadderMove.Retake, 0f, true, 2.0f, "retake with 0 aggression gives 2")]
    [DataRow(LadderMove.Retake, -2f, true, 2.0f, "retake with negative aggression gives 2")]
    [DataRow(LadderMove.Defend, 1.0f, true, 0f, "defend gives 0 even when canStarve is true")]
    [DataRow(LadderMove.Defend, 2.0f, true, 0f, "defend gives 0 with aggression and canStarve")]
    public void WeakFactor_DefaultOdds_MatchesGate(LadderMove move, float aggression, bool canStarve, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.WeakFactor(move, aggression, canStarve), Tol, note);
    }

    [TestMethod]
    public void WeakFactor_ExactBoundary_IsStrictlyAbove()
    {
        _config.Ladder.AttackOdds = 1.0f;

        Assert.AreEqual(0f, _sut.WeakFactor(LadderMove.Attack, 2.0f, false), Tol);
        Assert.AreEqual(2.01f, _sut.WeakFactor(LadderMove.Attack, 2.01f, false), Tol);
    }

    [TestMethod]
    public void WeakFactor_StarveTownOddsAtNormalOdds_TurnsRuleOffForNeutralAttack()
    {
        _config.Ladder.StarveTownOdds = 1.5f;

        Assert.AreEqual(0f, _sut.WeakFactor(LadderMove.Attack, 1.0f, true), Tol);
        Assert.AreEqual(0f, _sut.WeakFactor(LadderMove.Retake, 1.0f, true), Tol);
        Assert.AreEqual(2.0f, _sut.WeakFactor(LadderMove.Attack, 2.0f, true), Tol);
    }

    [DataTestMethod]
    [DataRow(LadderMove.Attack, 1.0f, 2.0f, "attack starve factor is 2 / StarveTownOdds")]
    [DataRow(LadderMove.Attack, 2.5f, 2.0f, "attack starve factor stays 2 even above aggression")]
    [DataRow(LadderMove.Retake, 1.0f, 2.0f, "retake starve factor above normal retake factor")]
    [DataRow(LadderMove.Retake, 1.5f, 2.0f, "retake starve factor under 2 aggression")]
    [DataRow(LadderMove.Retake, 2.0f, 0f, "retake with aggression 2 turns starve off")]
    [DataRow(LadderMove.Retake, 2.5f, 0f, "retake with aggression above 2 turns starve off")]
    [DataRow(LadderMove.Defend, 1.0f, 0f, "defend never has starve factor")]
    public void StarveFactor_DefaultOdds_MatchesGate(LadderMove move, float aggression, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.StarveFactor(move, aggression), Tol, note);
    }

    [TestMethod]
    public void StarveFactor_StarveTownOddsAtOrAboveNormalOdds_ReturnsZero()
    {
        _config.Ladder.StarveTownOdds = 1.5f;
        Assert.AreEqual(0f, _sut.StarveFactor(LadderMove.Attack, 1.0f), Tol);
        Assert.AreEqual(0f, _sut.StarveFactor(LadderMove.Attack, 2.0f), Tol);
        Assert.AreEqual(0f, _sut.StarveFactor(LadderMove.Retake, 1.0f), Tol);

        _config.Ladder.StarveTownOdds = 1.2f;
        Assert.AreEqual(2f / 1.2f, _sut.StarveFactor(LadderMove.Attack, 1.0f), Tol);
        Assert.AreEqual(0f, _sut.StarveFactor(LadderMove.Retake, 1.0f), Tol);
    }

    [DataTestMethod]
    [DataRow(LadderMove.Attack, 1500f, 1000f, true, "at AttackOdds")]
    [DataRow(LadderMove.Attack, 1499f, 1000f, false, "below AttackOdds")]
    [DataRow(LadderMove.Retake, 1200f, 1000f, true, "at RetakeOdds")]
    [DataRow(LadderMove.Retake, 1199f, 1000f, false, "below RetakeOdds")]
    [DataRow(LadderMove.Attack, 0f, 0f, true, "zero estimate")]
    [DataRow(LadderMove.Attack, float.NaN, 1000f, true, "NaN total stays normal")]
    [DataRow(LadderMove.Attack, 1000f, float.NaN, true, "NaN estimate stays normal")]
    public void MeetsNormalOdds_ComparesTotalAgainstMoveOddsTimesEstimate(LadderMove move, float total, float estimate, bool expected, string note)
    {
        Assert.AreEqual(expected, _sut.MeetsNormalOdds(move, total, estimate), note);
    }

    [DataTestMethod]
    [DataRow(499f, 0f, 1000f, 0f, "499 < 0.5 * 1000 = 500 -> 0")]
    [DataRow(500f, 0f, 1000f, 500f, "500 >= 500 -> min(500, 1100) = 500")]
    [DataRow(500f, 1000f, 3000f, 500f, "500 + 1000 = 1500 >= 0.5 * 3000 -> min(500, 3300) = 500")]
    [DataRow(500f, 999f, 3000f, 0f, "500 + 999 = 1499 < 1500 -> 0")]
    [DataRow(2000f, 0f, 1000f, 1100f, "capped at 1.1 * 1000 = 1100")]
    [DataRow(1234f, 0f, 0f, 1234f, "0 besiegers -> ours unchanged")]
    [DataRow(1234f, 0f, -500f, 1234f, "negative besiegers -> ours unchanged")]
    [DataRow(1234f, 0f, float.NaN, 1234f, "NaN besiegers -> ours unchanged")]
    [DataRow(1234f, 0f, float.PositiveInfinity, 1234f, "+Inf besiegers -> ours unchanged")]
    [DataRow(float.NaN, 5000f, 1000f, 0f, "NaN ours -> no relief")]
    [DataRow(float.PositiveInfinity, 5000f, 1000f, 0f, "+Inf ours -> no relief")]
    [DataRow(0f, 5000f, 1000f, 0f, "0 ours -> no relief")]
    [DataRow(499f, float.NaN, 1000f, 0f, "NaN friends count as none")]
    [DataRow(499f, float.PositiveInfinity, 1000f, 0f, "+Inf friends count as none")]
    [DataRow(499f, -5000f, 1000f, 0f, "negative friends count as none")]
    [DataRow(500f, -5000f, 1000f, 500f, "negative friends take nothing away")]
    public void DefenderStrength_DefaultConfig_MatchesHandArithmetic(float ours, float friends, float besiegers, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.DefenderStrength(ours, friends, besiegers, _config.Ladder.ReliefMinOdds), Tol, note);
    }

    [TestMethod]
    public void DefenderStrength_OtherOddsAndCap_UsesThem()
    {
        _config.Ladder.DefenderOddsCap = 1.5f;

        Assert.AreEqual(0f, _sut.DefenderStrength(749f, 0f, 1000f, 0.75f), Tol);
        Assert.AreEqual(750f, _sut.DefenderStrength(750f, 0f, 1000f, 0.75f), Tol);
        Assert.AreEqual(1500f, _sut.DefenderStrength(2000f, 0f, 1000f, 0.75f), Tol);
    }

    [DataTestMethod]
    [DataRow("std_p1", "home", true, false, 1.0f, "a normal castle")]
    [DataRow("unknown", "home", true, false, 1.0f, "a castle without a tier")]
    [DataRow("key_p1", "foe", true, false, 1.0f, "a key castle in the hands of another realm is a normal castle")]
    [DataRow("std_p1", "home", false, false, 0.5f, "a town")]
    [DataRow("std_p1", "home", true, true, 0.5f, "the last fort")]
    [DataRow("key_p1", "home", true, false, 0.5f, "a key castle")]
    [DataRow("crown_p1", "home", true, false, 0.5f, "a crown castle")]
    public void ReliefMinOdds_OnlyANormalCastleAsksForMore(string fort, string holder, bool castle, bool last, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.ReliefMinOdds(fort, holder, castle, last), Tol, note);
    }

    [TestMethod]
    public void ReliefMinOdds_OtherValues_UsesThem()
    {
        _config.Ladder.ReliefMinOdds = 0.3f;
        _config.Ladder.CastleReliefMinOdds = 0.9f;

        Assert.AreEqual(0.3f, _sut.ReliefMinOdds("std_p1", "home", false, false), Tol);
        Assert.AreEqual(0.9f, _sut.ReliefMinOdds("std_p1", "home", true, false), Tol);
    }

    [DataTestMethod]
    [DataRow(1250f, 1000f, true, "1250 >= 1.25 * 1000")]
    [DataRow(1249f, 1000f, false, "1249 < 1250")]
    [DataRow(0f, 1000f, false, "nobody goes")]
    [DataRow(0f, 0f, false, "nobody goes to an unknown camp")]
    [DataRow(10f, 0f, true, "a friend and no camp strength")]
    [DataRow(float.NaN, 1000f, false, "NaN friends count as none")]
    [DataRow(float.PositiveInfinity, 1000f, false, "+Inf friends count as none")]
    [DataRow(5000f, float.NaN, false, "NaN camp")]
    [DataRow(5000f, float.PositiveInfinity, false, "+Inf camp")]
    [DataRow(5000f, float.NegativeInfinity, false, "-Inf camp")]
    [DataRow(5000f, -1f, false, "a camp below nothing")]
    public void IsCovered_DefaultConfig_FromOneAndAQuarterTimesTheCamp(float friends, float besiegers, bool expected, string note)
    {
        Assert.AreEqual(expected, _sut.IsCovered(friends, besiegers), note);
    }

    [TestMethod]
    public void IsCovered_OtherOdds_UsesThem()
    {
        _config.Ladder.CoverOdds = 2f;

        Assert.IsFalse(_sut.IsCovered(1999f, 1000f));
        Assert.IsTrue(_sut.IsCovered(2000f, 1000f));
    }

    [DataTestMethod]
    [DataRow(1990f, 1000f, false, "1.99x is below 2x")]
    [DataRow(2000f, 1000f, true, "2x is enough")]
    [DataRow(3000f, 1000f, true, "3x is enough")]
    [DataRow(10f, 0f, true, "nobody left inside")]
    [DataRow(0f, 0f, false, "no camp strength")]
    [DataRow(0f, 1000f, false, "zero camp")]
    [DataRow(-1f, 1000f, false, "negative camp")]
    [DataRow(float.NaN, 1000f, false, "NaN camp")]
    [DataRow(float.PositiveInfinity, 1000f, false, "+Inf camp")]
    [DataRow(float.NegativeInfinity, 1000f, false, "-Inf camp")]
    [DataRow(5000f, -1f, false, "negative inside")]
    [DataRow(5000f, float.NaN, false, "NaN inside")]
    [DataRow(5000f, float.PositiveInfinity, false, "+Inf inside")]
    [DataRow(5000f, float.NegativeInfinity, false, "-Inf inside")]
    public void HasEnoughBesiegers_DefaultConfig_FromTwiceTheInsideStrength(float camp, float inside, bool expected, string note)
    {
        Assert.AreEqual(expected, _sut.HasEnoughBesiegers(camp, inside), note);
    }

    [TestMethod]
    public void HasEnoughBesiegers_CastleJoinOddsSix_AllowsUpToSixTimes()
    {
        _config.Ladder.CastleJoinOdds = 6f;

        Assert.IsFalse(_sut.HasEnoughBesiegers(5999f, 1000f));
        Assert.IsTrue(_sut.HasEnoughBesiegers(6000f, 1000f));
    }

    [DataTestMethod]
    [DataRow(0f, 1.25f, "0.1 + 1.15 = 1.25")]
    [DataRow(4.015f, 0.675f, "half of 8.03 days: 0.1 + 1.15 / 2")]
    [DataRow(8.01f, 0.1028643f, "0.1 + 1.15 * (1 - 8.01 / 8.03)")]
    [DataRow(8.02f, 0.1f, "the cut")]
    [DataRow(30f, 0.1f, "far")]
    [DataRow(-0.5f, 0.1f, "negative")]
    [DataRow(float.NaN, 0.1f, "NaN")]
    [DataRow(float.PositiveInfinity, 0.1f, "+Inf")]
    [DataRow(float.NegativeInfinity, 0.1f, "-Inf")]
    public void TravelTerm_MatchesHandArithmetic(float days, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.TravelTerm(days), Tol, note);
    }

    [DataTestMethod]
    [DataRow(0f, 3.0f, "1 + 2 * (1 - 0/3) = 3")]
    [DataRow(1.5f, 2.0f, "1 + 2 * (1 - 1.5/3) = 2")]
    [DataRow(3.0f, 1.0f, "1 + 2 * 0 = 1")]
    [DataRow(6.0f, 1.0f, "beyond range -> 1")]
    [DataRow(-0.5f, 1.0f, "negative -> 1")]
    [DataRow(float.NaN, 1.0f, "NaN -> 1")]
    [DataRow(float.PositiveInfinity, 1.0f, "+Inf -> 1")]
    [DataRow(float.NegativeInfinity, 1.0f, "-Inf -> 1")]
    public void StrategicTerm_DefaultConfig_MatchesHandArithmetic(float gaps, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.StrategicTerm(gaps), Tol, note);
    }

    [TestMethod]
    public void StrategicTerm_CustomWeightAndRange_UsesConfiguredValues()
    {
        _config.Ladder.ExposureWeight = 4.0f;
        _config.Ladder.ExposureRangeInTownGaps = 2.0f;

        Assert.AreEqual(3.0f, _sut.StrategicTerm(1.0f), Tol);
    }

    [DataTestMethod]
    [DataRow("crown_p1", "home", false, 8.0f, "own crown -> 8")]
    [DataRow("key_p1", "home", false, 2.5f, "own key -> 2.5")]
    [DataRow("std_p1", "home", false, 1.0f, "own standard -> 1")]
    [DataRow("crown_p1", "foe", false, 1.0f, "enemy holding our crown -> 1")]
    [DataRow("key_p1", "foe", false, 1.0f, "enemy holding our key -> 1")]
    [DataRow("std_p1", "home", true, 8.0f, "last fort of holder -> crown 8")]
    [DataRow("foe_crown", "home", true, 8.0f, "foreign crown as holder's last fort -> crown 8")]
    [DataRow("unknown", "home", true, 8.0f, "unknown fort as holder's last fort -> crown 8")]
    [DataRow("unknown", "home", false, 1.0f, "unknown fort not last -> 1")]
    [DataRow("key_p1", "home", true, 8.0f, "own key as holder's last fort -> crown 8")]
    public void TierMultiplier_MatchesWorldTier(string? fortId, string? viewerId, bool isLast, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.TierMultiplier(fortId, viewerId, isLast), Tol, note);
    }

    [DataTestMethod]
    [DataRow("crown_p1", "home", FortTier.Crown, "own crown")]
    [DataRow("key_p1", "home", FortTier.Key, "own key")]
    [DataRow("std_p1", "home", FortTier.Standard, "own standard")]
    [DataRow("crown_p1", "foe", FortTier.Standard, "a captured crown is standard for the holder")]
    [DataRow("key_p1", "foe", FortTier.Standard, "a captured key fort is standard for the holder")]
    [DataRow("crown_p1", null, FortTier.Standard, "no viewer")]
    [DataRow("crown_p1", "", FortTier.Standard, "empty viewer")]
    [DataRow("unknown", "home", FortTier.Standard, "unknown fort")]
    [DataRow(null, "home", FortTier.Standard, "no fort id")]
    public void TierOf_ReturnsTheRankTheMultiplierIsBuiltOn(string? fortId, string? viewerId, FortTier expected, string note)
    {
        Assert.AreEqual(expected, _sut.TierOf(fortId, viewerId), note);
    }

    [DataTestMethod]
    [DataRow(FortTier.Crown, 8.0f)]
    [DataRow(FortTier.Key, 2.5f)]
    [DataRow(FortTier.Standard, 1.0f)]
    public void TierMultiplier_IsTheConfigWeightOfTierOf(FortTier tier, float expected)
    {
        var fortId = tier == FortTier.Crown ? "crown_p1" : tier == FortTier.Key ? "key_p1" : "std_p1";

        Assert.AreEqual(tier, _sut.TierOf(fortId, "home"));
        Assert.AreEqual(expected, _sut.TierMultiplier(fortId, "home", false), Tol);
    }

    [DataTestMethod]
    [DataRow(LadderMove.Attack, false, 10f, "std_p1", "home", false, 1f, float.NaN, false, false, false, 11.25f,
        "AttackTown plain: 10 * 4.5 * 0.25 = 11.25")]
    [DataRow(LadderMove.Attack, false, 10f, "crown_p1", "home", true, 1f, float.NaN, false, false, false, 11.25f,
        "AttackTown drops tier even on crown last fort: 10 * 1 * 4.5 * 0.25 = 11.25")]
    [DataRow(LadderMove.Attack, false, 10f, "std_p1", "home", false, 1f, float.NaN, true, false, false, 3.65625f,
        "AttackTown running siege: 10 * (4.5 * 1.3 / 4 = 1.4625) * 0.25 = 3.65625")]
    [DataRow(LadderMove.Attack, false, 10f, "std_p1", "home", false, 1f, float.NaN, false, true, false, 2.5f,
        "AttackTown aggression attempt: 10 * 1 * 0.25 = 2.5")]
    [DataRow(LadderMove.Attack, false, 10f, "std_p1", "home", false, 1f, float.NaN, true, true, false, 2.5f,
        "AttackTown aggression + running siege: 10 * max(1, 1 * 1.3 / 4 = 0.325) * 0.25 = 2.5")]
    [DataRow(LadderMove.Attack, false, 10f, "std_p1", "home", false, 8f, float.NaN, false, false, false, 5.664125f,
        "AttackTown geography 8: 10 / 8^0.33 (1.986185) * 4.5 * 0.25 = 5.664125")]
    [DataRow(LadderMove.Attack, true, 10f, "std_p10", "home", false, 1f, float.NaN, false, false, false, 7.482234f,
        "AttackCastle prod 10: 10 * 10^0.3 (1.995262) * 1.5 * 0.25 = 7.482234")]
    [DataRow(LadderMove.Attack, true, 10f, "std_p1", "home", false, 1f, float.NaN, true, false, false, 2.5f,
        "AttackCastle running siege floor 1: 10 * max(1, 1.5 * 1.3 / 4 = 0.4875) * 0.25 = 2.5")]
    [DataRow(LadderMove.Retake, false, 10f, "crown_p1", "home", false, 1f, 1.5f, false, false, false, 100f,
        "RetakeTown crown + exposure 1.5 (strat 2): 10 * 2 * 8 * 2.5 * 0.25 = 100")]
    [DataRow(LadderMove.Retake, true, 10f, "key_p1", "home", false, 1f, float.NaN, false, false, false, 14.0625f,
        "RetakeCastle key: 10 * 2.5 * 2.25 * 0.25 = 14.0625")]
    [DataRow(LadderMove.Defend, false, 10f, "std_p1", "home", false, 1f, 0f, false, false, false, 26.25f,
        "DefendTown exposure 0 (strat 3): 10 * 3 * 3.5 * 0.25 = 26.25")]
    [DataRow(LadderMove.Defend, false, 10f, "crown_p1", "home", false, 1f, float.NaN, false, false, false, 70f,
        "DefendTown crown uncovered: 10 * 8 * 3.5 * 0.25 = 70")]
    [DataRow(LadderMove.Defend, false, 10f, "crown_p1", "home", false, 1f, float.NaN, false, false, true, 0.35f,
        "DefendTown crown covered drops tier: 10 * 1 * 3.5 * 0.04 * 0.25 = 0.35")]
    [DataRow(LadderMove.Defend, true, 10f, "std_p1", "home", true, 1f, float.NaN, false, false, false, 50f,
        "DefendCastle last fort gets crown: 10 * 8 * 2.5 * 0.25 = 50")]
    public void Score_AllSixMovesAndFactors_MatchesHandArithmetic(
        LadderMove move,
        bool isCastle,
        float baseScore,
        string fortId,
        string viewerId,
        bool isLast,
        float geography,
        float exposure,
        bool isRunningSiege,
        bool isAggressionAttempt,
        bool isCovered,
        float expected,
        string arithmetic)
    {
        var facts = new LadderFacts
        {
            BaseScore = baseScore,
            Move = move,
            IsCastle = isCastle,
            FortId = fortId,
            ViewerId = viewerId,
            IsLastFort = isLast,
            Geography = geography,
            ExposureInTownGaps = exposure,
            IsRunningSiege = isRunningSiege,
            IsAggressionAttempt = isAggressionAttempt,
            IsCovered = isCovered,
        };

        Assert.AreEqual(expected, _sut.Score(in facts), Tol, arithmetic);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-5f)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Score_NonPositiveOrInfiniteBaseScore_ReturnsUnchanged(float badBase)
    {
        var facts = new LadderFacts
        {
            BaseScore = badBase,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
        };

        Assert.AreEqual(badBase, _sut.Score(in facts));
    }

    [TestMethod]
    public void Score_NaNBaseScore_ReturnsNaNUnchanged()
    {
        var facts = new LadderFacts
        {
            BaseScore = float.NaN,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
        };

        Assert.IsTrue(float.IsNaN(_sut.Score(in facts)));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-2f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Score_InvalidGeography_CountsAsOne(float badGeography)
    {
        var facts = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
            Geography = badGeography,
        };

        Assert.AreEqual(11.25f, _sut.Score(in facts), Tol);
    }

    [TestMethod]
    public void Score_RetakeWithCoveredFlag_KeepsTierAndDoesNotDamp()
    {
        var facts = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Retake,
            FortId = "crown_p1",
            ViewerId = "home",
            IsCovered = true,
        };

        Assert.AreEqual(50f, _sut.Score(in facts), Tol);
    }

    [TestMethod]
    public void Score_HugeFiniteBaseScore_ClampsToFiniteFloatMax()
    {
        var facts = new LadderFacts
        {
            BaseScore = float.MaxValue,
            Move = LadderMove.Defend,
            FortId = "crown_p1",
            ViewerId = "home",
            ExposureInTownGaps = 0f,
        };

        float result = _sut.Score(in facts);

        Assert.IsFalse(float.IsNaN(result));
        Assert.IsFalse(float.IsInfinity(result));
        Assert.IsTrue(result > 0f);
    }

    [TestMethod]
    public void Score_StarveAttempt_UsesStarveTownRungRelativeToAttackTown()
    {
        var normal = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
        };
        var starve = normal with { IsStarveAttempt = true };

        float normalScore = _sut.Score(in normal);
        float starveScore = _sut.Score(in starve);

        Assert.AreEqual(normalScore * (_config.Ladder.StarveTown / _config.Ladder.AttackTown), starveScore, Tol);
    }

    [TestMethod]
    public void Score_RunningSiegeStarveAttempt_UsesNormalRunningRung()
    {
        var facts = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
            IsRunningSiege = true,
            IsStarveAttempt = true,
        };
        Assert.AreEqual(2.5f, _sut.Score(in facts), Tol, "10 * max(1, 2.25 * 1.3 / 4 = 0.73125) * 0.25 = 2.5");

        _config.Ladder.StarveTown = 4.0f;
        Assert.AreEqual(3.25f, _sut.Score(in facts), Tol, "10 * max(1, 4.0 * 1.3 / 4 = 1.3) * 0.25 = 3.25");

        _config.Ladder.WeakCampFactor = 1.0f;
        Assert.AreEqual(3.25f, _sut.Score(in facts), Tol, "WeakCampFactor leaves Score unchanged");
    }

    [TestMethod]
    public void WeakCampHoldTerm_DividesWeakHoldByNormalRunningRung()
    {
        var facts = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
            IsRunningSiege = true,
            IsStarveAttempt = true,
        };
        _config.Ladder.WeakCampFactor = 2.0f;
        Assert.AreEqual(1.125f, _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol, "(2.25 * 2.0 / 4) / max(1, 2.25 * 1.3 / 4)");
        Assert.AreEqual(0.5f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, 1f), Tol, "(1.0 * 2.0 / 4) / max(1, 1.0 * 1.3 / 4)");
        Assert.AreEqual(2.8125f, _sut.Score(in facts) * _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol);

        _config.Ladder.StarveTown = 4.0f;
        Assert.AreEqual(2f / 1.3f, _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol, "(4.0 * 2.0 / 4 = 2.0) / 1.3");
        Assert.AreEqual(5f, _sut.Score(in facts) * _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol);

        _config.Ladder.WeakCampFactor = 0.65f;
        Assert.AreEqual(1.5f, _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol, "parity floor: 1.3 * 4.0 * 2.0 / (4/3) / 4 / 1.3 = 1.5");
        Assert.AreEqual(0.24375f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, 1f), Tol, "parity floor: 1.3 * 1.0 * 1.0 / (4/3) / 4 / 1.0 = 0.24375");
        Assert.AreEqual(4.875f, _sut.Score(in facts) * _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1f), Tol);

        _config.Ladder.WeakCampFactor = 1.0f;
        Assert.AreEqual(0.25f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, 1f), Tol, "(1.0 * 1.0 / 4) / 1.0 = 0.25");
    }

    [DataTestMethod]
    [DataRow(true, 1.0f)]
    [DataRow(false, 2.0f)]
    [DataRow(false, 3.0f)]
    [DataRow(false, 6.0f)]
    [DataRow(true, 6.0f)]
    public void WeakCampHoldTerm_DefaultConfig_StandingWeakCampHoldsTheScoreThatStartedIt(bool isStarveAttempt, float aggression)
    {
        var start = new LadderFacts
        {
            BaseScore = 10f,
            Move = LadderMove.Attack,
            FortId = "std_p1",
            ViewerId = "home",
            IsStarveAttempt = isStarveAttempt,
            IsAggressionAttempt = !isStarveAttempt,
        };
        var stay = start with { IsRunningSiege = true };
        float startFactor = isStarveAttempt ? _sut.StarveFactor(LadderMove.Attack, aggression) : aggression;
        float normalFactor = _sut.BesiegerStrength(LadderMove.Attack, 1f, aggression);

        float startTotal = _sut.Score(in start) * 1.3f;
        float stayTotal = _sut.Score(in stay) * 4f * _sut.WeakCampHoldTerm(isStarveAttempt, LadderMove.Attack, aggression) * normalFactor / startFactor;

        Assert.IsTrue(stayTotal >= startTotal,
            $"The engine gives the start 1.3 for its own target on a strength of {startFactor} times the army, and the stay 4 for its own siege on a strength "
            + $"of {normalFactor} times the camp. A stay of {stayTotal} under the start of {startTotal} makes the camp leave for an option between them "
            + "and start the siege again at once (campaign B3, 2026-12-04).");
    }

    [TestMethod]
    public void WeakCampHoldTerm_ConfiguredWinsAtDefaults_ParityWinsAtAggressionSix()
    {
        Assert.AreEqual(1.125f, _sut.WeakCampHoldTerm(true, LadderMove.Attack, 1.0f), Tol, "starve default uses configured 1.125 over parity 1.096875");
        Assert.AreEqual(0.5f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, 2.0f), Tol, "rung 1 at aggression 2 uses configured 0.5 over parity 0.4875");
        Assert.AreEqual(1.4625f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, 6.0f), Tol, "rung 1 at aggression 6 uses parity 1.3 * 6 / (4/3) / 4 = 1.4625");
        Assert.AreEqual(1.125f, _sut.WeakCampHoldTerm(true, LadderMove.Attack, 6.0f), Tol, "starve start factor stays 2.0 at aggression 6 so configured 1.125 wins");
        Assert.AreEqual(0.5f, _sut.WeakCampHoldTerm(false, LadderMove.Attack, float.NaN), Tol, "NaN aggression falls back to 1.0");
    }

    [DataTestMethod]
    [DataRow(0f, 0.35f, "at 0 days")]
    [DataRow(2.5f, 0.35f, "at full days")]
    [DataRow(3.75f, 0.675f, "halfway between 2.5 and 5")]
    [DataRow(5f, 1f, "at fade days")]
    [DataRow(7f, 1f, "beyond fade days")]
    [DataRow(float.PositiveInfinity, 1f, "no home siege")]
    [DataRow(float.NegativeInfinity, 1f, "-Inf")]
    [DataRow(float.NaN, 1f, "NaN")]
    [DataRow(-1f, 1f, "negative days")]
    public void HomeSiegeWeakTerm_DefaultConfig_MatchesHandArithmetic(float days, float expected, string note)
    {
        Assert.AreEqual(expected, _sut.HomeSiegeWeakTerm(days), Tol, note);
    }

    [TestMethod]
    public void HomeSiegeWeakTerm_ScaleAtOne_ReturnsOneForEveryDistance()
    {
        _config.Ladder.HomeSiegeWeakScale = 1.0f;

        foreach (float days in new[] { 0f, 2.5f, 3.75f, 5f, 7f, float.PositiveInfinity, float.NaN, -1f })
            Assert.AreEqual(1f, _sut.HomeSiegeWeakTerm(days), Tol, $"days={days}");
    }
}
