using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;

// The check lines of the role effects (#1690), the counts behind them and the service's rules. tools/ingame_checks/1690.toml reads these exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RoleEffectChecksTests
{
    private const string Key = "m6";
    private const float Delta = 0.0001f;

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Fought() => new TroopRoleSnapshot
    {
        EffectsOn = true,
        EffectHits = 41,
        EffectsDropped = 2,
        EffectSlowestMs = 0.0214,
        EffectTotalMs = 3.26,
        BleedVictims = 33,
        BleedTicks = 120,
        BleedHealth = 355.25,
        BleedMax = 5f,
        Punctures = 17,
        PunctureBolts = 9,
        SunderVictims = 12,
        Sundered = 88,
        SunderMax = 25f,
        SunderBolts = 5,
        StunRolls = 40,
        StunsWon = 3,
        Stuns = 2,
        MoraleVictims = 71,
        MoraleTicks = 260,
        MoraleTaken = 301.75,
        MoraleMax = 4.5f,
        SuppressArrows = 190,
        SuppressShields = 120,
        MoraleWalled = 23,
        CareerHeroes = 1,
        CareerTroops = 38,
        CareerHits = 77,
        SlowVictims = 14,
        SlowRefreshes = 37,
        SlowMax = 45f,
        ChargedRolls = 30,
        ChargedWon = 8,
        ChargedShaken = 6,
        ChargedMorale = 22.4,
        ChargedWeaker = 11,
        RecklessKills = 10,
        RecklessRolls = 6,
        RecklessStarted = 2,
        RecklessExtended = 1,
        RecklessEnded = 1,
        RecklessKeptOrders = 0,
        RecklessBlows = 7,
    };

    [TestMethod]
    public void Ids_AreValidOutcomeIds()
    {
        foreach (var id in new[] { TroopRoleChecks.EffectsId, TroopRoleChecks.BleedId, TroopRoleChecks.SunderId, TroopRoleChecks.StunId, TroopRoleChecks.MoraleId, TroopRoleChecks.CareerId, TroopRoleChecks.SlowId, TroopRoleChecks.ChargedId, TroopRoleChecks.RecklessId })
            Assert.IsTrue(OutcomeLog.IsValidId(id), id + " is counted as an error and writes no line");
    }

    [TestMethod]
    public void AtMissionEnd_WritesEachEffectLineOnce()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, Fought(), slot => slot.ToString(CultureInfo.InvariantCulture));

        _log.Received(1).Pass(TroopRoleChecks.EffectsId, Key, "hits=41 dropped=2 slowest_ms=0.021 total_ms=3.3");
        _log.Received(1).Pass(TroopRoleChecks.BleedId, Key, "victims=33 ticks=120 health=355.3 strongest=5.0 punctures=17 bolts=9");
        _log.Received(1).Pass(TroopRoleChecks.SunderId, Key, "victims=12 blows=88 strongest=25.0 bolts=5");
        _log.Received(1).Pass(TroopRoleChecks.StunId, Key, "rolls=40 won=3 stuns=2");
        _log.Received(1).Pass(TroopRoleChecks.MoraleId, Key, "victims=71 ticks=260 morale=301.8 strongest=4.5 missiles=190 shields=120 walled=23");
        _log.Received(1).Pass(TroopRoleChecks.CareerId, Key, "heroes=1 troops=38 hits=77");
        _log.Received(1).Pass(TroopRoleChecks.SlowId, Key, "victims=14 refreshes=37 strongest=45.0");
        _log.Received(1).Pass(TroopRoleChecks.ChargedId, Key, "rolls=30 won=8 shaken=6 morale=22.4 weaker=11");
        _log.Received(1).Pass(TroopRoleChecks.RecklessId, Key, "kills=10 rolls=6 started=2 extended=1 ended=1 kept_orders=0 landed=7");
    }

    [TestMethod]
    public void Career_WithTheEffectsOff_SkipsWhateverWasLed()
    {
        TroopRoleChecks.Career(_log, Key, new TroopRoleSnapshot { CareerHeroes = 1, CareerTroops = 5, CareerHits = 9 });

        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=effects-off");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Career_WithNobodyLed_SkipsWithNoCareer()
    {
        TroopRoleChecks.Career(_log, Key, new TroopRoleSnapshot { EffectsOn = true });

        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=no-career");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Career_WithMenLedAndNoHit_SkipsAndNamesThem()
    {
        TroopRoleChecks.Career(_log, Key, new TroopRoleSnapshot { EffectsOn = true, CareerHeroes = 1, CareerTroops = 30 });
        TroopRoleChecks.Career(_log, Key, new TroopRoleSnapshot { EffectsOn = true, CareerTroops = 2 });

        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=no-hits heroes=1 troops=30");
        _log.Received(1).Skip(TroopRoleChecks.CareerId, Key, "reason=no-hits heroes=0 troops=2");
    }

    [TestMethod]
    public void Effects_AThrowInTheTick_Fails_EvenThoughTheStandDownTurnedTheFlagOff()
    {
        TroopRoleChecks.Effects(_log, Key, new TroopRoleSnapshot { EffectsStoodDown = true, EffectHits = 9 });

        _log.Received(1).Fail(TroopRoleChecks.EffectsId, Key, "reason=stood-down hits=9");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Effects_OffOrWithNoHit_SkipsWithTheReason()
    {
        TroopRoleChecks.Effects(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Effects(_log, Key, new TroopRoleSnapshot { EffectsOn = true });

        _log.Received(1).Skip(TroopRoleChecks.EffectsId, Key, "reason=effects-off");
        _log.Received(1).Skip(TroopRoleChecks.EffectsId, Key, "reason=no-hits");
        Assert.AreEqual(2, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void BleedAndSunder_WithAVictimAndNoUse_SkipAndNameTheVictims()
    {
        TroopRoleChecks.Bleed(_log, Key, new TroopRoleSnapshot { BleedVictims = 2 });
        TroopRoleChecks.Sunder(_log, Key, new TroopRoleSnapshot { SunderVictims = 3 });
        TroopRoleChecks.Morale(_log, Key, new TroopRoleSnapshot { MoraleVictims = 4 });
        TroopRoleChecks.Slow(_log, Key, new TroopRoleSnapshot { SlowVictims = 1 });

        _log.Received(1).Skip(TroopRoleChecks.BleedId, Key, "reason=none-paid victims=2");
        _log.Received(1).Skip(TroopRoleChecks.SunderId, Key, "reason=none-used victims=3");
        _log.Received(1).Skip(TroopRoleChecks.MoraleId, Key, "reason=none-paid victims=4 walled=0");
        _log.Received(1).Skip(TroopRoleChecks.SlowId, Key, "reason=none-built victims=1");
    }

    [TestMethod]
    public void BleedAndSunder_WithNoVictim_SkipWithReasonNone()
    {
        TroopRoleChecks.Bleed(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Sunder(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Morale(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Slow(_log, Key, new TroopRoleSnapshot());

        _log.Received(1).Skip(TroopRoleChecks.BleedId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.SunderId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.MoraleId, Key, "reason=none");
        _log.Received(1).Skip(TroopRoleChecks.SlowId, Key, "reason=none");
    }

    [TestMethod]
    public void Morale_WithNoDrainAndNoShakenMan_SkipsWithReasonWalled()
    {
        TroopRoleChecks.Morale(_log, Key, new TroopRoleSnapshot { MoraleWalled = 5 });
        TroopRoleChecks.Morale(_log, "m7", new TroopRoleSnapshot { MoraleVictims = 2, MoraleWalled = 5 });

        _log.Received(1).Skip(TroopRoleChecks.MoraleId, Key, "reason=walled walled=5");
        _log.Received(1).Skip(TroopRoleChecks.MoraleId, "m7", "reason=none-paid victims=2 walled=5");
    }

    [DataTestMethod]
    [DataRow(3L, 4L, 0L)]
    [DataRow(3L, 2L, 3L)]
    public void Stun_ACountThatCannotBeTrue_Fails(long rolls, long won, long stuns)
    {
        TroopRoleChecks.Stun(_log, Key, new TroopRoleSnapshot { StunRolls = rolls, StunsWon = won, Stuns = stuns });

        _log.Received(1).Fail(TroopRoleChecks.StunId, Key, $"rolls={rolls} won={won} stuns={stuns}");
    }

    [TestMethod]
    public void Stun_NoRollOrNoStun_SkipsWithTheReason()
    {
        TroopRoleChecks.Stun(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Stun(_log, Key, new TroopRoleSnapshot { StunRolls = 9, StunsWon = 1 });

        _log.Received(1).Skip(TroopRoleChecks.StunId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.StunId, Key, "reason=none-stunned rolls=9 won=1 stuns=0");
    }

    [DataTestMethod]
    [DataRow(3L, 4L, 0L)]
    [DataRow(3L, 2L, 3L)]
    public void Charged_ACountThatCannotBeTrue_Fails(long rolls, long won, long shaken)
    {
        TroopRoleChecks.Charged(_log, Key, new TroopRoleSnapshot { ChargedRolls = rolls, ChargedWon = won, ChargedShaken = shaken });

        _log.Received(1).Fail(TroopRoleChecks.ChargedId, Key, $"rolls={rolls} won={won} shaken={shaken} morale=0.0 weaker=0");
    }

    [TestMethod]
    public void Charged_NoRollOrNoneShaken_SkipsWithTheReason()
    {
        TroopRoleChecks.Charged(_log, Key, new TroopRoleSnapshot());
        TroopRoleChecks.Charged(_log, Key, new TroopRoleSnapshot { ChargedRolls = 9, ChargedWon = 1 });

        _log.Received(1).Skip(TroopRoleChecks.ChargedId, Key, "reason=no-rolls");
        _log.Received(1).Skip(TroopRoleChecks.ChargedId, Key, "reason=none-shaken rolls=9 won=1 shaken=0 morale=0.0 weaker=0");
    }

    [TestMethod]
    public void EveryLine_InACultureThatIsNotEnglish_StillWritesAPointNotAComma()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            AtMissionEnd_WritesEachEffectLineOnce();
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    // ---- the counts ----

    [TestMethod]
    public void Telemetry_CountsTheRollsAndTheFrames_AndResetClearsThem()
    {
        var telemetry = new TroopRoleTelemetry();
        telemetry.CountStunRoll(won: false, stunned: false);
        telemetry.CountStunRoll(won: true, stunned: false);
        telemetry.CountStunRoll(won: true, stunned: true);
        telemetry.CountSundered();
        telemetry.CountSunderBolt();
        telemetry.CountSuppressed(onShield: false);
        telemetry.CountSuppressed(onShield: true);
        telemetry.CountPuncture(missile: false);
        telemetry.CountPuncture(missile: true);
        telemetry.CountCareerHit();
        telemetry.CountCareerHit();
        telemetry.CountChargedRoll(won: false);
        telemetry.CountChargedRoll(won: true);
        telemetry.CountChargedWeaker();
        telemetry.NoteEffectFrame(System.Diagnostics.Stopwatch.Frequency / 1000);
        telemetry.NoteEffectFrame(System.Diagnostics.Stopwatch.Frequency / 500);
        telemetry.NoteEffectFrame(-5);

        var counts = telemetry.Snapshot();
        Assert.AreEqual((3L, 2L, 1L, 1L, 1L), (counts.StunRolls, counts.StunsWon, counts.Stuns, counts.Sundered, counts.SunderBolts));
        Assert.AreEqual((2L, 1L), (counts.SuppressArrows, counts.SuppressShields));
        Assert.AreEqual((2L, 1L), (counts.Punctures, counts.PunctureBolts));
        Assert.AreEqual(2L, counts.CareerHits);
        Assert.AreEqual((2L, 1L, 1L), (counts.ChargedRolls, counts.ChargedWon, counts.ChargedWeaker));
        Assert.AreEqual(2.0, counts.EffectSlowestMs, 0.001);
        Assert.AreEqual(3.0, counts.EffectTotalMs, 0.001);

        telemetry.Reset();
        counts = telemetry.Snapshot();
        Assert.AreEqual((0L, 0L, 0L, 0L, 0L), (counts.StunRolls, counts.StunsWon, counts.Stuns, counts.Sundered, counts.SunderBolts));
        Assert.AreEqual((0L, 0L), (counts.SuppressArrows, counts.SuppressShields));
        Assert.AreEqual((0L, 0L), (counts.Punctures, counts.PunctureBolts));
        Assert.AreEqual(0L, counts.CareerHits);
        Assert.AreEqual((0L, 0L, 0L), (counts.ChargedRolls, counts.ChargedWon, counts.ChargedWeaker));
        Assert.AreEqual(0.0, counts.EffectSlowestMs + counts.EffectTotalMs);
    }

    // ---- the service's rules ----

    [DataTestMethod]
    [DataRow(10f, 30f, 7f)]
    [DataRow(10f, 50f, 5f)]
    [DataRow(10f, 80f, 5f)]
    [DataRow(10f, 0f, 10f)]
    [DataRow(10f, -5f, 10f)]
    [DataRow(10f, float.NaN, 10f)]
    public void SlowedSpeed_TakesThePercent_NeverMoreThanHalf(float speed, float lost, float expected) =>
        Assert.AreEqual(expected, new TroopRoleService().SlowedSpeed(speed, lost), Delta);

    [DataTestMethod]
    [DataRow(40f, 25f, 30f)]
    [DataRow(40f, 5f, 38f)]
    [DataRow(40f, 80f, 20f)]
    [DataRow(40f, 0f, 40f)]
    [DataRow(40f, -5f, 40f)]
    [DataRow(40f, float.NaN, 40f)]
    [DataRow(0f, 25f, 0f)]
    public void SunderArmor_TakesThePercent_NeverMoreThanHalf(float armor, float lost, float expected) =>
        Assert.AreEqual(expected, new TroopRoleService().SunderArmor(armor, lost), Delta);

    [DataTestMethod]
    [DataRow(12.5f, 100f, 0.5f, true)]
    [DataRow(12f, 100f, 0.5f, false)]
    [DataRow(49f, 100f, 2f, false)]
    [DataRow(50f, 100f, 2f, true)]
    [DataRow(1f, 100f, -3f, true)]
    [DataRow(60f, 600f, 0.5f, false)]
    [DataRow(float.NaN, 100f, 0.5f, false)]
    [DataRow(50f, 100f, float.NaN, false)]
    [DataRow(50f, float.NaN, 0.5f, false)]
    public void StunLands_AsksForAQuarterOfTheEnginesOwnKnockdownDamage(float damage, float healthLimit, float resistance, bool expected) =>
        Assert.AreEqual(expected, new TroopRoleService().StunLands(damage, healthLimit, resistance));

    [DataTestMethod]
    [DataRow(2.5f, 3, 1f)]
    [DataRow(6.75f, 10, 1f)]
    [DataRow(1f, 0, 1f)]
    [DataRow(1f, 3, 0.4f)]
    [DataRow(1f, 6, 0.25f)]
    [DataRow(1f, 10, 1f / 6f)]
    [DataRow(1f, -1, 1f)]
    public void RankFactor_DividesByTheCampaignsRule_OnlyWhereTheEngineDividedByNothing(float engineResistance, int tier, float expected) =>
        Assert.AreEqual(expected, new TroopRoleService().RankFactor(engineResistance, tier), Delta);

    [DataTestMethod]
    [DataRow(25f, 1.25f)]
    [DataRow(50f, 1.5f)]
    [DataRow(80f, 1.5f)]
    [DataRow(0f, 1f)]
    [DataRow(-5f, 1f)]
    [DataRow(float.NaN, 1f)]
    public void UnsteadyFearFactor_RaisesFear_NeverPastLimit(float percent, float expected) =>
        Assert.AreEqual(expected, new TroopRoleService().UnsteadyFearFactor(percent), Delta);

    [DataTestMethod]
    [DataRow(100f, 10f, 90f)]
    [DataRow(100f, 20f, 80f)]
    [DataRow(100f, 40f, 80f)]
    [DataRow(100f, 0f, 100f)]
    [DataRow(100f, -5f, 100f)]
    [DataRow(100f, float.NaN, 100f)]
    [DataRow(0f, 10f, 0f)]
    public void UnsteadyMeleeDamage_LowersMeleeDamage_NeverPastLimit(float damage, float percent, float expected) =>
        Assert.AreEqual(expected, new TroopRoleService().UnsteadyMeleeDamage(damage, percent), Delta);
}
