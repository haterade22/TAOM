using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// Troop roles' in-game check lines (#1649, docs/features/ingame-verdicts.md): each takes plain numbers, so every pass,
// fail and skip shape is pinned here with a fake outcome log. The manifest regexes the main session writes read these
// exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleChecksTests
{
    private const string Key = "m3";

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Busy() => new TroopRoleSnapshot
    {
        Calls = 40,
        Seconds = 12.34,
        Scaled = 10,
        Charge = 4,
        Bonus = 5,
        Weak = 1,
        Might = 3,
        Resist = 2,
        Dynamic = 1,
        Bane = 6,
        Ram = 8,
        MountWeak = 9,
        EffectsOn = true,
        EffectHits = 51,
        EffectSlowestMs = 0.012,
        EffectTotalMs = 1.5,
        BleedVictims = 20,
        BleedTicks = 70,
        BleedHealth = 140.5,
        BleedMax = 4f,
        Punctures = 14,
        PunctureBolts = 6,
        SunderVictims = 9,
        Sundered = 33,
        SunderMax = 15f,
        SunderBolts = 4,
        StunRolls = 60,
        StunsWon = 4,
        Stuns = 3,
        MoraleVictims = 30,
        MoraleTicks = 90,
        MoraleTaken = 81.5,
        MoraleMax = 3f,
        SuppressArrows = 44,
        SuppressShields = 21,
        MoraleWalled = 11,
        WallOpen = 5,
        WallDetached = 2,
        WallNoShield = 1,
        WallMounted = 3,
        CareerHeroes = 1,
        CareerTroops = 40,
        SlowVictims = 6,
        SlowRefreshes = 15,
        SlowMax = 30f,
        ChargedRolls = 20,
        ChargedWon = 5,
        ChargedShaken = 4,
        ChargedMorale = 14.5,
        ChargedWeaker = 9,
        CareerHits = 12,
        WheelCarts = 3,
        WheelRolls = 18,
        WheelFloored = 7,
        WheelResisted = 11,
        PoisonHits = 41,
        PoisonBlades = 19,
        PoisonVictims = 33,
        PoisonTicks = 120,
        PoisonHealth = 355.25,
        PoisonMax = 1.5f,
        SetBlows = 12,
        RearRolls = 40,
        Rears = 9,
        ReachThrusts = 25,
        ReachAsks = 22,
        ReachKnockbacks = 31,
        NonTipBlows = 7,
        NerveHeld = 9,
        KnockResisted = 11,
        StaggerResisted = 4,
        FearResisted = 7,
        SwayConfigured = true,
        SwayDeaths = 31,
        TerrorDeaths = 4,
        RecklessKills = 12,
        RecklessRolls = 8,
        RecklessStarted = 3,
        RecklessExtended = 2,
        RecklessEnded = 2,
        RecklessKeptOrders = 1,
        RecklessBlows = 9,
        RageUnlanded = 6,
        RageBlocked = 2,
        RageOther = 1,
        CareerNoLeader = 120,
        CareerNoCareer = 2,
        CareerNoTheme = 3,
        CareerNoRows = 4,
        CareerFault = 5,
        DriftVisits = 240,
        DriftSum = -12.46,
        LeaderPasses = 1,
        Shaken = 87,
        RageBlows = 19,
        DriftSlowestMs = 0.1234,
        DriftTotalMs = 4.56,
        BoardTicks = 240,
        BoardTeams = 2,
        BoardMaxRatio = 2.456,
        LeaderDeaths = 1,
        WardRolls = 10,
        Warded = 3,
        KnockdownRolls = 8,
        Knockdowns = 2,
        Pierced = 6,
        ShieldBreaks = 5,
        ChargesHeld = 3,
        BlocksHeld = 4,
        FrenzySwings = 2,
        Crushes = 20,
        HoldNoWall = 1,
        HoldDetached = 2,
        HoldMounted = 3,
        HoldBeast = 5,
        MarksmanPasses = 52,
        RangeProbed = true,
        RangeBefore = 101.1f,
        RangeAfter = 113.2f,
        RangePercent = 12f,
        RangeSpread = 0.01607f,
        RangeSpeed = 79f,
        RallySources = 2,
        RallyPulses = 14,
        RallyAllies = 30,
        RallyMorale = 45.46,
        RallySlowestMs = 0.4567,
        RallyFirstMs = 3.4567,
        RallyNearby = 420,
        RallySlowestAt = 33.26,
        RallyTotalMs = 12.34,
        AuraSources = 3,
        AuraBearers = 1,
        AuraPulses = 120,
        AuraMorale = 30.46,
        AuraMeleeBlows = 12,
        AuraChargeBlows = 3,
        AuraStaminaBoosts = 40,
        AuraMaxStrength = 8.04,
        AuraSlowestMs = 0.1234,
        AuraTotalMs = 4.56,
        Placed = 7,
        Slots = new long[] { 4, 3 },
        RoutedBack = 2,
        FormationGate = PlayerFormationGate.Open,
        Commanders = 2,
        HeartenSources = 4,
        HeartenRolls = 12,
        HeartenWins = 2,
        HeartenCleansed = 5,
        HeartenEffectsRemoved = 8,
    };

    [TestMethod]
    public void EveryId_IsAValidOutcomeId()
    {
        foreach (var id in new[]
        {
            TroopRoleChecks.ArmedId, TroopRoleChecks.DamageId, TroopRoleChecks.WardId, TroopRoleChecks.KnockdownId,
            TroopRoleChecks.PierceId, TroopRoleChecks.ShieldId, TroopRoleChecks.MarksmanId, TroopRoleChecks.RangeId, TroopRoleChecks.RallyId, TroopRoleChecks.FormationsId, TroopRoleChecks.GeneralId,
            TroopRoleChecks.WallsId, TroopRoleChecks.HoldsId, TroopRoleChecks.RageId, TroopRoleChecks.CareerLeadId, TroopRoleChecks.HeartenId,
        })
            Assert.IsTrue(OutcomeLog.IsValidId(id), id + " would be counted as an error and write no line");
    }

    [TestMethod]
    public void Armed_Live_PassesWithTheRowCountAndTheMissionsConditions()
    {
        var conditions = new MissionConditions(LightCondition.Night, WeatherCondition.Rain, GroundCondition.Forest, siege: true);

        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: true, missionEligible: true, profiles: 12, conditions);

        _log.Received(1).Pass(TroopRoleChecks.ArmedId, Key, "armed=true profiles=12 light=night weather=rain ground=forest siege=true");
    }

    [TestMethod]
    public void Armed_Live_AMissionThatReadNothing_SaysNoneOnEveryAxisAndSiegeFalse()
    {
        var conditions = new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.None, siege: false);

        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: true, missionEligible: true, profiles: 12, conditions);

        _log.Received(1).Pass(TroopRoleChecks.ArmedId, Key, "armed=true profiles=12 light=none weather=none ground=none siege=false");
    }

    [DataTestMethod]
    [DataRow(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false, "light=day weather=clear ground=plain siege=false")]
    [DataRow(LightCondition.Night, WeatherCondition.Snow, GroundCondition.Mountain, true, "light=night weather=snow ground=mountain siege=true")]
    [DataRow(LightCondition.Day, WeatherCondition.Fog, GroundCondition.Swamp, false, "light=day weather=fog ground=swamp siege=false")]
    [DataRow(LightCondition.None, WeatherCondition.Clear, GroundCondition.Steppe, false, "light=none weather=clear ground=steppe siege=false")]
    [DataRow(LightCondition.None, WeatherCondition.None, GroundCondition.Desert, false, "light=none weather=none ground=desert siege=false")]
    [DataRow(LightCondition.None, WeatherCondition.None, GroundCondition.Snow, false, "light=none weather=none ground=snow siege=false")]
    public void Armed_Live_TheConditionsAreTheNamesTheDataFilesUse(LightCondition light, WeatherCondition weather, GroundCondition ground, bool siege, string tail)
    {
        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: true, missionEligible: true, profiles: 3, new MissionConditions(light, weather, ground, siege));

        _log.Received(1).Pass(TroopRoleChecks.ArmedId, Key, "armed=true profiles=3 " + tail);
    }

    [TestMethod]
    public void Armed_SkipsCarryNoConditions()
    {
        var conditions = new MissionConditions(LightCondition.Night, WeatherCondition.Rain, GroundCondition.Forest, siege: true);

        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: true, missionEligible: false, profiles: 12, conditions);

        _log.Received(1).Skip(TroopRoleChecks.ArmedId, Key, "reason=gate-closed");
    }

    [TestMethod]
    public void Armed_ToggleOff_SkipsWhatEverElseIsTrue()
    {
        TroopRoleChecks.Armed(_log, Key, enabled: false, hasRows: false, missionEligible: false, profiles: 0);

        _log.Received(1).Skip(TroopRoleChecks.ArmedId, Key, "reason=toggle-off");
    }

    [TestMethod]
    public void Armed_NoRows_Skips()
    {
        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: false, missionEligible: false, profiles: 0);

        _log.Received(1).Skip(TroopRoleChecks.ArmedId, Key, "reason=no-rows");
    }

    [TestMethod]
    public void Armed_MissionNotEligible_SkipsGateClosed()
    {
        TroopRoleChecks.Armed(_log, Key, enabled: true, hasRows: true, missionEligible: false, profiles: 12);

        _log.Received(1).Skip(TroopRoleChecks.ArmedId, Key, "reason=gate-closed");
    }

    [TestMethod]
    public void Damage_WithCalls_PassesWithEveryCount_InOneDecimalForTheSeconds()
    {
        var s = Busy();

        TroopRoleChecks.Damage(_log, Key, s);

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, "calls=40 seconds=12.3 scaled=10 charge=4 bonus=5 weak=1 might=3 resist=2 dynamic=1 bane=6 ram=8 mountweak=9");
    }

    [TestMethod]
    public void Damage_NumbersAreInvariant_UnderAnotherCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            TroopRoleChecks.Damage(_log, Key, Busy());
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, "calls=40 seconds=12.3 scaled=10 charge=4 bonus=5 weak=1 might=3 resist=2 dynamic=1 bane=6 ram=8 mountweak=9");
    }

    [TestMethod]
    public void Damage_NoCalls_SkipsNoBlows()
    {
        TroopRoleChecks.Damage(_log, Key, new TroopRoleSnapshot());

        _log.Received(1).Skip(TroopRoleChecks.DamageId, Key, "reason=no-blows");
    }

    [TestMethod]
    public void Ward_SomeWarded_Passes()
    {
        TroopRoleChecks.Ward(_log, Key, rolls: 10, warded: 3);

        _log.Received(1).Pass(TroopRoleChecks.WardId, Key, "rolls=10 warded=3");
    }

    [TestMethod]
    public void Ward_AllWarded_StillPasses()
    {
        TroopRoleChecks.Ward(_log, Key, rolls: 4, warded: 4);

        _log.Received(1).Pass(TroopRoleChecks.WardId, Key, "rolls=4 warded=4");
    }

    [TestMethod]
    public void Ward_MoreWardedThanRolls_Fails_EvenWithNoRolls()
    {
        TroopRoleChecks.Ward(_log, Key, rolls: 2, warded: 3);
        TroopRoleChecks.Ward(_log, "m4", rolls: 0, warded: 1);

        _log.Received(1).Fail(TroopRoleChecks.WardId, Key, "rolls=2 warded=3");
        _log.Received(1).Fail(TroopRoleChecks.WardId, "m4", "rolls=0 warded=1");
    }

    [TestMethod]
    public void Ward_NoRolls_Skips()
    {
        TroopRoleChecks.Ward(_log, Key, rolls: 0, warded: 0);

        _log.Received(1).Skip(TroopRoleChecks.WardId, Key, "reason=no-rolls");
    }

    [TestMethod]
    public void Ward_RollsButNoneWarded_Skips()
    {
        TroopRoleChecks.Ward(_log, Key, rolls: 5, warded: 0);

        _log.Received(1).Skip(TroopRoleChecks.WardId, Key, "reason=none-warded");
    }

    [TestMethod]
    public void Knockdown_SomeKnockedDown_Passes()
    {
        TroopRoleChecks.Knockdown(_log, Key, rolls: 8, knockdowns: 2);

        _log.Received(1).Pass(TroopRoleChecks.KnockdownId, Key, "rolls=8 knockdowns=2");
    }

    [TestMethod]
    public void Knockdown_MoreKnockedDownThanRolled_Fails()
    {
        TroopRoleChecks.Knockdown(_log, Key, rolls: 3, knockdowns: 4);

        _log.Received(1).Fail(TroopRoleChecks.KnockdownId, Key, "rolls=3 knockdowns=4");
        _log.DidNotReceive().Pass(TroopRoleChecks.KnockdownId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Knockdown_NoRolls_SkipsNoRolls()
    {
        TroopRoleChecks.Knockdown(_log, Key, rolls: 0, knockdowns: 0);

        _log.Received(1).Skip(TroopRoleChecks.KnockdownId, Key, "reason=no-rolls");
    }

    [TestMethod]
    public void Knockdown_RollsButNoneKnockedDown_SkipsNone()
    {
        TroopRoleChecks.Knockdown(_log, Key, rolls: 9, knockdowns: 0);

        _log.Received(1).Skip(TroopRoleChecks.KnockdownId, Key, "reason=none");
    }

    [TestMethod]
    public void Shield_SomeBlows_Passes_None_Skips()
    {
        TroopRoleChecks.Shield(_log, Key, blows: 5, chargesHeld: 3, blocksHeld: 4, frenzySwings: 2);
        TroopRoleChecks.Shield(_log, "m4", blows: 0, chargesHeld: 0, blocksHeld: 0, frenzySwings: 0);
        TroopRoleChecks.Shield(_log, "m5", blows: 0, chargesHeld: 4, blocksHeld: 1, frenzySwings: 2);

        _log.Received(1).Pass(TroopRoleChecks.ShieldId, Key, "blows=5 charges_held=3 blocks_held=4 frenzy_swings=2");
        _log.Received(1).Skip(TroopRoleChecks.ShieldId, "m4", "reason=none charges_held=0 blocks_held=0 frenzy_swings=0");
        _log.Received(1).Skip(TroopRoleChecks.ShieldId, "m5", "reason=none charges_held=4 blocks_held=1 frenzy_swings=2");
    }

    // ---- the longbowman's range (#1680): one soldier's native range, read before and after the stat update at the gate ----

    private static TroopRoleSnapshot Probe(float before, float after, float percent = 12f, float spread = 0.01607f, float speed = 79f) =>
        new TroopRoleSnapshot { RangeProbed = true, RangeBefore = before, RangeAfter = after, RangePercent = percent, RangeSpread = spread, RangeSpeed = speed };

    [TestMethod]
    public void Range_NoLongbowmanWasProbed_SkipsNone()
    {
        TroopRoleChecks.Range(_log, Key, new TroopRoleSnapshot());

        _log.Received(1).Skip(TroopRoleChecks.RangeId, Key, "reason=none");
    }

    [TestMethod]
    public void Range_TheProbeStoodDownAfterAThrow_Fails_EvenWithAReading()
    {
        var read = Probe(199.8f, 199.8f, spread: 0.00759f, speed: 108f);
        read.RangeStoodDown = true;

        TroopRoleChecks.Range(_log, Key, new TroopRoleSnapshot { RangeStoodDown = true });
        TroopRoleChecks.Range(_log, "m4", read);

        _log.Received(1).Fail(TroopRoleChecks.RangeId, Key, "reason=stood-down");
        _log.Received(1).Fail(TroopRoleChecks.RangeId, "m4", "reason=stood-down");
        Assert.AreEqual(2, _log.ReceivedCalls().Count());
    }

    [DataTestMethod]
    [DataRow(0f, 113.2f, 0.01607f, 79f, DisplayName = "no range before")]
    [DataRow(101.1f, 0f, 0.01607f, 79f, DisplayName = "no range after")]
    [DataRow(float.NaN, 113.2f, 0.01607f, 79f, DisplayName = "a range before that is no number")]
    [DataRow(101.1f, float.NaN, 0.01607f, 79f, DisplayName = "a range after that is no number")]
    [DataRow(101.1f, float.PositiveInfinity, 0.01607f, 79f, DisplayName = "an endless range")]
    [DataRow(101.1f, 113.2f, float.NaN, 79f, DisplayName = "a spread that is no number")]
    [DataRow(101.1f, 113.2f, 0.01607f, 0f, DisplayName = "no missile speed")]
    [DataRow(101.1f, 113.2f, 0.01607f, float.NaN, DisplayName = "a missile speed that is no number")]
    public void Range_AReadingThatIsNoUsableNumber_SkipsNoRange_AndNeverPassesOrFails(float before, float after, float spread, float speed)
    {
        TroopRoleChecks.Range(_log, Key, Probe(before, after, spread: spread, speed: speed));

        _log.Received(1).Skip(TroopRoleChecks.RangeId, Key, "reason=no-range");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Range_TheRangeGrew_PassesWithThePercentTheTwoRangesTheGainAndWhatTheEnginesRuleExpects()
    {
        TroopRoleChecks.Range(_log, Key, Probe(101.1f, 113.2f));

        _log.Received(1).Pass(TroopRoleChecks.RangeId, Key, "percent=12.0 before=101.1 after=113.2 gain=12.0 expected=12.0 speed=79 spread=0.01607");
    }

    [TestMethod]
    public void Range_APartGain_Passes_BecauseTheBowsSpeedFloorStoppedItShortOfThePercent()
    {
        TroopRoleChecks.Range(_log, Key, Probe(179.6f, 183.1f, percent: 10.4f, spread: 0.00932f, speed: 99f));

        _log.Received(1).Pass(TroopRoleChecks.RangeId, Key, "percent=10.4 before=179.6 after=183.1 gain=1.9 expected=1.9 speed=99 spread=0.00932");
    }

    [TestMethod]
    public void Range_NoGain_WithTheSpreadBeforeTheTraitUnderTheSpeedFloor_SkipsSpeedCap_WithTheNumbers()
    {
        TroopRoleChecks.Range(_log, Key, Probe(199.8f, 199.8f, spread: 0.00759f, speed: 108f));

        _log.Received(1).Skip(TroopRoleChecks.RangeId, Key, "reason=speed-cap percent=12.0 before=199.8 after=199.8 gain=0.0 expected=0.0 speed=108 spread=0.00759");
    }

    [TestMethod]
    public void Range_NoGain_WithTheSpreadBeforeTheTraitAboveTheSpeedFloor_Fails_WithTheNumbers()
    {
        TroopRoleChecks.Range(_log, Key, Probe(101.1f, 101.1f));

        _log.Received(1).Fail(TroopRoleChecks.RangeId, Key, "percent=12.0 before=101.1 after=101.1 gain=0.0 expected=12.0 speed=79 spread=0.01607");
    }

    [TestMethod]
    public void Range_AShorterRangeAfter_WithAGainExpected_Fails()
    {
        TroopRoleChecks.Range(_log, Key, Probe(113.2f, 101.1f));

        _log.Received(1).Fail(TroopRoleChecks.RangeId, Key, "percent=12.0 before=113.2 after=101.1 gain=-10.7 expected=12.0 speed=79 spread=0.01607");
    }

    [TestMethod]
    public void Range_NumbersAreInvariant_UnderAnotherCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            TroopRoleChecks.Range(_log, Key, Probe(101.1f, 113.2f));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.RangeId, Key, "percent=12.0 before=101.1 after=113.2 gain=12.0 expected=12.0 speed=79 spread=0.01607");
    }

    [TestMethod]
    public void Pierce_SomePierced_Passes_NonePierced_Skips()
    {
        TroopRoleChecks.Pierce(_log, Key, pierced: 6);
        TroopRoleChecks.Pierce(_log, "m4", pierced: 0);

        _log.Received(1).Pass(TroopRoleChecks.PierceId, Key, "pierced=6");
        _log.Received(1).Skip(TroopRoleChecks.PierceId, "m4", "reason=none");
    }

    [TestMethod]
    public void Rally_AlliesRallied_PassesWithMoraleInOneDecimal()
    {
        TroopRoleChecks.Rally(_log, Key, sources: 2, pulses: 14, allies: 30, morale: 45.46, slowestMs: 0.4567, slowestAt: 33.26, totalMs: 12.34, stoodDown: false, firstMs: 0, nearby: 0);

        _log.Received(1).Pass(TroopRoleChecks.RallyId, Key, "sources=2 pulses=14 allies=30 morale=45.5 slowest_ms=0.457 slowest_at=33.3 total_ms=12.3 first_ms=0.000 nearby=0");
    }

    [TestMethod]
    public void Rally_TheTimingFieldsAreInvariantCulture_AtTheEndOfThePassLine()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            TroopRoleChecks.Rally(_log, Key, sources: 1, pulses: 2, allies: 3, morale: 1.0, slowestMs: 2.0006, slowestAt: 4.04, totalMs: 7.26, stoodDown: false, firstMs: 0, nearby: 0);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.RallyId, Key, "sources=1 pulses=2 allies=3 morale=1.0 slowest_ms=2.001 slowest_at=4.0 total_ms=7.3 first_ms=0.000 nearby=0");
    }

    [TestMethod]
    public void Rally_StoodDownAfterAThrow_Fails_EvenWithAlliesRallied()
    {
        TroopRoleChecks.Rally(_log, Key, sources: 2, pulses: 1, allies: 0, morale: 0, slowestMs: 0, slowestAt: 0, totalMs: 0, stoodDown: true, firstMs: 0, nearby: 0);
        TroopRoleChecks.Rally(_log, "m4", sources: 2, pulses: 9, allies: 5, morale: 12, slowestMs: 0, slowestAt: 0, totalMs: 0, stoodDown: true, firstMs: 0, nearby: 0);

        _log.Received(1).Fail(TroopRoleChecks.RallyId, Key, "sources=2 pulses=1 allies=0 morale=0.0");
        _log.Received(1).Fail(TroopRoleChecks.RallyId, "m4", "sources=2 pulses=9 allies=5 morale=12.0");
    }

    [TestMethod]
    public void Rally_NoSources_Skips()
    {
        TroopRoleChecks.Rally(_log, Key, sources: 0, pulses: 0, allies: 0, morale: 0, slowestMs: 0, slowestAt: 0, totalMs: 0, stoodDown: false, firstMs: 0, nearby: 0);

        _log.Received(1).Skip(TroopRoleChecks.RallyId, Key, "reason=no-sources");
    }

    [TestMethod]
    public void Rally_SourcesButNobodyRallied_Skips()
    {
        TroopRoleChecks.Rally(_log, Key, sources: 3, pulses: 11, allies: 0, morale: 0, slowestMs: 0, slowestAt: 0, totalMs: 0, stoodDown: false, firstMs: 0, nearby: 0);

        _log.Received(1).Skip(TroopRoleChecks.RallyId, Key, "reason=none-rallied");
    }

    [TestMethod]
    public void Formations_PlacedByRole_PassesWithTheSlotsAndTheRoutesRestored()
    {
        TroopRoleChecks.Formations(_log, Key, PlayerFormationGate.Open, placed: 7, slots: "Infantry:4,Ranged:3", routedBack: 2);

        _log.Received(1).Pass(TroopRoleChecks.FormationsId, Key, "placed=7 slots=Infantry:4,Ranged:3 routed_back=2");
    }

    [TestMethod]
    public void Formations_PlacedUnderAnyLastGate_StillPasses()
    {
        TroopRoleChecks.Formations(_log, Key, PlayerFormationGate.NotGeneral, placed: 1, slots: "Infantry:1", routedBack: 0);

        _log.Received(1).Pass(TroopRoleChecks.FormationsId, Key, "placed=1 slots=Infantry:1 routed_back=0");
    }

    [DataTestMethod]
    [DataRow(PlayerFormationGate.ToggleOff, "reason=toggle-off")]
    [DataRow(PlayerFormationGate.NotGeneral, "reason=not-general")]
    [DataRow(PlayerFormationGate.NotBattle, "reason=not-battle")]
    [DataRow(PlayerFormationGate.NotSinglePlayer, "reason=not-single-player")]
    public void Formations_GateClosed_SkipsWithItsReason(PlayerFormationGate gate, string reason)
    {
        TroopRoleChecks.Formations(_log, Key, gate, placed: 0, slots: "", routedBack: 0);

        _log.Received(1).Skip(TroopRoleChecks.FormationsId, Key, reason);
    }

    [DataTestMethod]
    [DataRow(PlayerFormationGate.Open)]
    [DataRow(PlayerFormationGate.Unknown)]
    public void Formations_OpenButNobodyHadARole_SkipsNoneWithRole_AndKeepsTheRoutes(PlayerFormationGate gate)
    {
        TroopRoleChecks.Formations(_log, Key, gate, placed: 0, slots: "", routedBack: 4);

        _log.Received(1).Skip(TroopRoleChecks.FormationsId, Key, "reason=none-with-role routed_back=4");
    }

    [TestMethod]
    public void FormatSlots_ListsTheUsedSlotsInOrder_ByTheNameTheCallerGives()
    {
        var text = TroopRoleChecks.FormatSlots(new long[] { 4, 0, 3, 0, 0 }, i => "S" + i);

        Assert.AreEqual("S0:4,S2:3", text);
        Assert.AreEqual("", TroopRoleChecks.FormatSlots(new long[3], i => "S" + i));
    }

    [TestMethod]
    public void General_SomeCommanders_Passes_NoneSkips()
    {
        TroopRoleChecks.General(_log, Key, commanders: 2);
        TroopRoleChecks.General(_log, "m4", commanders: 0);

        _log.Received(1).Pass(TroopRoleChecks.GeneralId, Key, "commanders=2");
        _log.Received(1).Skip(TroopRoleChecks.GeneralId, "m4", "reason=none");
    }

    [TestMethod]
    public void Damage_TheDynamicCountIsTheLastField()
    {
        TroopRoleChecks.Damage(_log, Key, new TroopRoleSnapshot { Calls = 5, Seconds = 1, Dynamic = 12 });

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, "calls=5 seconds=1.0 scaled=0 charge=0 bonus=0 weak=0 might=0 resist=0 dynamic=12 bane=0 ram=0 mountweak=0");
    }

    [TestMethod]
    public void Damage_TheRamAndMountWeaknessCounts_EndTheLine_AndNeverJoinTheCharge()
    {
        TroopRoleChecks.Damage(_log, Key, new TroopRoleSnapshot { Calls = 7, Seconds = 2, Ram = 3, MountWeak = 4 });

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, "calls=7 seconds=2.0 scaled=0 charge=0 bonus=0 weak=0 might=0 resist=0 dynamic=0 bane=0 ram=3 mountweak=4");
    }

    [TestMethod]
    public void Rally_SlowestAtIsOneDecimal_BetweenSlowestMsAndTotalMs_InvariantCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            TroopRoleChecks.Rally(_log, Key, sources: 1, pulses: 2, allies: 3, morale: 1.0, slowestMs: 1.5, slowestAt: 61.04, totalMs: 7.26, stoodDown: false, firstMs: 0, nearby: 0);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.RallyId, Key, "sources=1 pulses=2 allies=3 morale=1.0 slowest_ms=1.500 slowest_at=61.0 total_ms=7.3 first_ms=0.000 nearby=0");
    }

    [TestMethod]
    public void Board_WithTicks_PassesWithTheFourFacts()
    {
        TroopRoleChecks.Board(_log, Key, ticks: 237, teams: 3, maxRatio: 3.456, leaderDeaths: 2);

        _log.Received(1).Pass(TroopRoleChecks.BoardId, Key, "ticks=237 teams=3 max_ratio=3.46 leader_deaths=2");
    }

    [TestMethod]
    public void Board_MaxRatioIsInvariantCulture_AndZeroWhenNoRatioWasSeen()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            TroopRoleChecks.Board(_log, Key, ticks: 4, teams: 2, maxRatio: 0, leaderDeaths: 0);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        _log.Received(1).Pass(TroopRoleChecks.BoardId, Key, "ticks=4 teams=2 max_ratio=0.00 leader_deaths=0");
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-3)]
    public void Board_NoTicks_Skips(int ticks)
    {
        TroopRoleChecks.Board(_log, Key, ticks: ticks, teams: 2, maxRatio: 2.0, leaderDeaths: 0);

        _log.Received(1).Skip(TroopRoleChecks.BoardId, Key, "reason=no-ticks");
        _log.DidNotReceive().Pass(TroopRoleChecks.BoardId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Nerve_HeldSomeTimes_PassesWithTheCount_NoneSkips()
    {
        TroopRoleChecks.Nerve(_log, Key, held: 1250);
        TroopRoleChecks.Nerve(_log, "m4", held: 0);

        _log.Received(1).Pass(TroopRoleChecks.NerveId, Key, "held=1250");
        _log.Received(1).Skip(TroopRoleChecks.NerveId, "m4", "reason=none");
    }

    [TestMethod]
    public void Resist_AnyCountAboveZero_PassesWithAllThree_NoneSkips()
    {
        TroopRoleChecks.Resist(_log, Key, knock: 12, stagger: 0, fear: 0);
        TroopRoleChecks.Resist(_log, "m4", knock: 0, stagger: 3, fear: 0);
        TroopRoleChecks.Resist(_log, "m5", knock: 0, stagger: 0, fear: 1);
        TroopRoleChecks.Resist(_log, "m6", knock: 0, stagger: 0, fear: 0);

        _log.Received(1).Pass(TroopRoleChecks.ResistId, Key, "knock=12 stagger=0 fear=0");
        _log.Received(1).Pass(TroopRoleChecks.ResistId, "m4", "knock=0 stagger=3 fear=0");
        _log.Received(1).Pass(TroopRoleChecks.ResistId, "m5", "knock=0 stagger=0 fear=1");
        _log.Received(1).Skip(TroopRoleChecks.ResistId, "m6", "reason=none");
    }

    [TestMethod]
    public void Resist_ACountBelowZero_IsNotACount_AndSkips()
    {
        TroopRoleChecks.Resist(_log, Key, knock: -1, stagger: -5, fear: -2);

        _log.Received(1).Skip(TroopRoleChecks.ResistId, Key, "reason=none");
        _log.DidNotReceive().Pass(TroopRoleChecks.ResistId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Walls_MissilesOnMenOutsideAWall_SkipsAndSaysWhere()
    {
        TroopRoleChecks.Walls(_log, Key, new TroopRoleSnapshot { WallOpen = 3, WallDetached = 1, WallNoShield = 2, WallMounted = 4 });

        _log.Received(1).Skip(TroopRoleChecks.WallsId, Key, "reason=none-walled walled=0 open=3 detached=1 no_shield=2 mounted=4");
    }

    [TestMethod]
    public void Holds_CrushesWithNoHeldBlock_SkipsAndSaysWhy()
    {
        TroopRoleChecks.Holds(_log, Key, new TroopRoleSnapshot { Crushes = 5, HoldNoWall = 2, HoldMounted = 1 });

        _log.Received(1).Skip(TroopRoleChecks.HoldsId, Key, "reason=none-held crushes=5 held=0 no_wall=2 detached=0 mounted=1 beast=0");
    }

    [TestMethod]
    public void Rage_RagingCallsWithNoLandedStrike_SkipsAndSaysWhy()
    {
        TroopRoleChecks.Rage(_log, Key, new TroopRoleSnapshot { RageUnlanded = 4, RageOther = 1 });

        _log.Received(1).Skip(TroopRoleChecks.RageId, Key, "reason=none-landed landed=0 unlanded=4 blocked=0 other=1");
    }

    [TestMethod]
    public void CareerLead_ACustomBattle_SkipsAndNamesEveryManNoLeader()
    {
        TroopRoleChecks.CareerLead(_log, Key, new TroopRoleSnapshot { EffectsOn = true, CareerNoLeader = 180, CareerNoCareer = 1 });

        _log.Received(1).Skip(TroopRoleChecks.CareerLeadId, Key, "reason=none-led heroes=0 troops=0 no_leader=180 no_career=1 no_theme=0 no_rows=0 fault=0");
    }

    [TestMethod]
    public void CareerLead_EffectsOff_SkipsWithEffectsOff_AsTheCareerLineDoes()
    {
        TroopRoleChecks.CareerLead(_log, Key, new TroopRoleSnapshot { CareerHeroes = 1, CareerTroops = 40 });
        TroopRoleChecks.Career(_log, Key, new TroopRoleSnapshot { CareerHeroes = 1, CareerTroops = 40 });

        _log.Received(1).Skip(TroopRoleChecks.CareerLeadId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=effects-off");
        _log.DidNotReceive().Pass(TroopRoleChecks.CareerLeadId, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Ids_OfTheNewLines_AreTheOnesTheManifestWillRead()
    {
        Assert.AreEqual("taom.troop-roles.board", TroopRoleChecks.BoardId);
        Assert.AreEqual("taom.troop-roles.nerve", TroopRoleChecks.NerveId);
        Assert.AreEqual("taom.troop-roles.resist", TroopRoleChecks.ResistId);
        Assert.AreEqual("taom.troop-roles.walls", TroopRoleChecks.WallsId);
        Assert.AreEqual("taom.troop-roles.holds", TroopRoleChecks.HoldsId);
        Assert.AreEqual("taom.troop-roles.rage", TroopRoleChecks.RageId);
        Assert.AreEqual("taom.troop-roles.career-lead", TroopRoleChecks.CareerLeadId);
        Assert.AreEqual("taom.troop-roles.hearten", TroopRoleChecks.HeartenId);
    }

    [TestMethod]
    public void AtMissionEnd_Live_WritesEachOfTheThirtyThreeLinesOnce()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, Busy(), i => "S" + i);

        _log.Received(1).Pass(TroopRoleChecks.DamageId, Key, Arg.Any<string>());
        _log.Received(1).Pass(TroopRoleChecks.WardId, Key, "rolls=10 warded=3");
        _log.Received(1).Pass(TroopRoleChecks.KnockdownId, Key, "rolls=8 knockdowns=2");
        _log.Received(1).Pass(TroopRoleChecks.PierceId, Key, "pierced=6");
        _log.Received(1).Pass(TroopRoleChecks.ShieldId, Key, "blows=5 charges_held=3 blocks_held=4 frenzy_swings=2");
        _log.Received(1).Pass(TroopRoleChecks.MarksmanId, Key, "passes=52");
        _log.Received(1).Pass(TroopRoleChecks.RangeId, Key, "percent=12.0 before=101.1 after=113.2 gain=12.0 expected=12.0 speed=79 spread=0.01607");
        _log.Received(1).Pass(TroopRoleChecks.RallyId, Key, "sources=2 pulses=14 allies=30 morale=45.5 slowest_ms=0.457 slowest_at=33.3 total_ms=12.3 first_ms=3.457 nearby=420");
        _log.Received(1).Pass(TroopRoleChecks.FormationsId, Key, "placed=7 slots=S0:4,S1:3 routed_back=2");
        _log.Received(1).Pass(TroopRoleChecks.GeneralId, Key, "commanders=2");
        _log.Received(1).Pass(TroopRoleChecks.BoardId, Key, "ticks=240 teams=2 max_ratio=2.46 leader_deaths=1");
        _log.Received(1).Pass(TroopRoleChecks.NerveId, Key, "held=9");
        _log.Received(1).Pass(TroopRoleChecks.ResistId, Key, "knock=11 stagger=4 fear=7");
        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, "deaths=31 drift_visits=240 drift_sum=-12.5 leader_passes=1 shaken=87 rage_blows=19 drift_slowest_ms=0.123 drift_total_ms=4.6");
        _log.Received(1).Pass(TroopRoleChecks.AuraId, Key, "sources=3 bearers=1 pulses=120 morale=30.5 melee_blows=12 charge_blows=3 stamina_boosts=40 max_strength=8.0 slowest_ms=0.123 total_ms=4.6 rows_dropped=0");
        _log.Received(1).Pass(TroopRoleChecks.PoisonId, Key, "hits=41 blades=19 victims=33 ticks=120 health=355.3 max=1.5");
        _log.Received(1).Pass(TroopRoleChecks.SpearId, Key, "set_blows=12 rear_rolls=40 rears=9 reach_thrusts=25 reach_asks=22 reach_knockbacks=31 nontip_blows=7 ai_braces=0 ai_screens=0");
        _log.Received(1).Pass(TroopRoleChecks.EffectsId, Key, "hits=51 dropped=0 slowest_ms=0.012 total_ms=1.5");
        _log.Received(1).Pass(TroopRoleChecks.BleedId, Key, "victims=20 ticks=70 health=140.5 strongest=4.0 punctures=14 bolts=6");
        _log.Received(1).Pass(TroopRoleChecks.SunderId, Key, "victims=9 blows=33 strongest=15.0 bolts=4");
        _log.Received(1).Pass(TroopRoleChecks.StunId, Key, "rolls=60 won=4 stuns=3");
        _log.Received(1).Pass(TroopRoleChecks.MoraleId, Key, "victims=30 ticks=90 morale=81.5 strongest=3.0 missiles=44 shields=21 walled=11");
        _log.Received(1).Pass(TroopRoleChecks.CareerId, Key, "heroes=1 troops=40 hits=12");
        _log.Received(1).Pass(TroopRoleChecks.SlowId, Key, "victims=6 refreshes=15 strongest=30.0");
        _log.Received(1).Pass(TroopRoleChecks.WheelsId, Key, "carts=3 rolls=18 floored=7 resisted=11");
        _log.Received(1).Pass(TroopRoleChecks.ChargedId, Key, "rolls=20 won=5 shaken=4 morale=14.5 weaker=9");
        _log.Received(1).Pass(TroopRoleChecks.TerrorId, Key, "deaths=4");
        _log.Received(1).Pass(TroopRoleChecks.RecklessId, Key, "kills=12 rolls=8 started=3 extended=2 ended=2 kept_orders=1 landed=9");
        _log.Received(1).Pass(TroopRoleChecks.WallsId, Key, "walled=11 open=5 detached=2 no_shield=1 mounted=3");
        _log.Received(1).Pass(TroopRoleChecks.HoldsId, Key, "crushes=20 held=4 no_wall=1 detached=2 mounted=3 beast=5");
        _log.Received(1).Pass(TroopRoleChecks.RageId, Key, "landed=9 unlanded=6 blocked=2 other=1");
        _log.Received(1).Pass(TroopRoleChecks.CareerLeadId, Key, "heroes=1 troops=40 no_leader=120 no_career=2 no_theme=3 no_rows=4 fault=5");
        _log.Received(1).Pass(TroopRoleChecks.HeartenId, Key, "sources=4 rolls=12 wins=2 cleansed=5 effects=8");
        Assert.AreEqual(33, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void AtMissionEnd_LiveWithNothingHappening_WritesThirtyThreeSkips()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, new TroopRoleSnapshot(), i => "S" + i);

        _log.Received(1).Skip(TroopRoleChecks.DamageId, Key, "reason=no-blows");
        _log.Received(1).Skip(TroopRoleChecks.WardId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.KnockdownId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.PierceId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.ShieldId, Key, "reason=none charges_held=0 blocks_held=0 frenzy_swings=0");
        _log.Received(1).Skip(TroopRoleChecks.MarksmanId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.RangeId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.RallyId, Key, "reason=no-sources");
        _log.Received(1).Skip(TroopRoleChecks.FormationsId, Key, "reason=none-with-role routed_back=0");
        _log.Received(1).Skip(TroopRoleChecks.GeneralId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.BoardId, Key, "reason=no-ticks");
        _log.Received(1).Skip(TroopRoleChecks.NerveId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.ResistId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.SwayId, Key, "reason=no-sway");
        _log.Received(1).Skip(TroopRoleChecks.AuraId, Key, "reason=no-sources");
        _log.Received(1).Skip(TroopRoleChecks.PoisonId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.SpearId, Key, "reason=no-spear-blows set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=0 ai_screens=0");
        _log.Received(1).Skip(TroopRoleChecks.EffectsId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.BleedId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.SunderId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.StunId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.MoraleId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.SlowId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.WheelsId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.ChargedId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.TerrorId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.RecklessId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.WallsId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.HoldsId, Key, "reason=no-crushes");
        _log.Received(1).Skip(TroopRoleChecks.RageId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.CareerLeadId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.HeartenId, Key, "reason=effects-off");
        Assert.AreEqual(33, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void MissionWithTheToggleOff_WritesOnlyTheArmedSkip()
    {
        TroopRoleChecks.Armed(_log, Key, enabled: false, hasRows: true, missionEligible: true, profiles: 12);
        TroopRoleChecks.AtMissionEnd(_log, Key, live: false, Busy(), i => "S" + i);

        var calls = _log.ReceivedCalls().ToList();
        Assert.AreEqual(1, calls.Count);
        _log.Received(1).Skip(TroopRoleChecks.ArmedId, Key, "reason=toggle-off");
    }
}
