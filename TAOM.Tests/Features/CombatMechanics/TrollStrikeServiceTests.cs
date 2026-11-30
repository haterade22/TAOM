using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Domain;

namespace TAOM.Tests.Features.CombatMechanics;

// Troll Strikes (2026-11-23): a cave or hill troll's weapon blows cannot be blocked, sweep through up to five enemies and
// throw them. The expected numbers are worked by hand from the shipped defaults: carry 0.9, cap 5, shield crush 0.5, weapon
// crush 1, knockdown from 10 damage.
[TestClass]
public class TrollStrikeServiceTests
{
    private ICombatMechanicsConfigProvider _configProvider = null!;
    private ICombatMechanicsSettingsProvider _settings = null!;
    private IRaceCombatModifiersResolver _resolver = null!;
    private CombatMechanicsConfig _config = null!;
    private TrollStrikeService _sut = null!;

    [TestInitialize]
    public void SetUp()
    {
        _configProvider = Substitute.For<ICombatMechanicsConfigProvider>();
        _settings = Substitute.For<ICombatMechanicsSettingsProvider>();
        _resolver = Substitute.For<IRaceCombatModifiersResolver>();
        _config = new CombatMechanicsConfig();
        _configProvider.GetConfig().Returns(_config);
        _settings.TrollStrikesEnabled.Returns(true);
        _resolver.Resolve(Arg.Any<int?>()).Returns(RaceCombatModifiers.Neutral);
        _resolver.IncomingDamageMultiplier(Arg.Any<int?>()).Returns(1f);
        _sut = CreateSut();
    }

    // A strike on a body the engine computed 8 for; the roll is the caller's.
    private static TrollStrikeDamageContext Damage(object? attacker = null, object? victim = null, string? monster = "hill_troll",
        float roll = 0.5f, float difficulty = 1f, float now = 0f)
        => new TrollStrikeDamageContext(attacker ?? new object(), victim ?? new object(), monster, roll, difficulty, now);

    private static TrollStrikeMomentumContext CrushOn(object troll, object victim, bool shield, float now = 0f)
        => new TrollStrikeMomentumContext(troll, "hill_troll", isCrushThrough: true, defendItemIsShield: shield, isColliderAgent: true,
            isAlternativeAttack: false, blockedByShield: shield, inflictedDamage: 0, victimIdentity: victim, now: now);

    private static TrollStrikeMomentumContext HitOn(object troll, object victim, int inflicted = 60, bool blockedByShield = false, float now = 0f)
        => new TrollStrikeMomentumContext(troll, "hill_troll", isCrushThrough: false, defendItemIsShield: false, isColliderAgent: true,
            isAlternativeAttack: false, blockedByShield: blockedByShield, inflictedDamage: inflicted, victimIdentity: victim, now: now);

    private List<TrollFollowThrough> Due(float now)
    {
        var due = new List<TrollFollowThrough>();
        _sut.TakeDueFollowThroughs(now, due);
        return due;
    }

    // The config is cached at construction; a test that changes _config builds a fresh SUT.
    private TrollStrikeService CreateSut() => new TrollStrikeService(_configProvider, _settings, _resolver);

    // Defaults: a hill troll's swing that hit a collider for 40.
    private static TrollStrikeMomentumContext Hit(
        object key,
        string? monster = "hill_troll",
        bool isCollider = true,
        bool isAlternative = false,
        bool blockedByShield = false,
        int inflicted = 40)
        => new TrollStrikeMomentumContext(key, monster, isCrushThrough: false, defendItemIsShield: false, isCollider, isAlternative,
            blockedByShield, inflicted);

    // The engine's crush-through call: a default Blow, so no damage yet.
    private static TrollStrikeMomentumContext Crush(object key, bool shield, string? monster = "hill_troll")
        => new TrollStrikeMomentumContext(key, monster, isCrushThrough: true, defendItemIsShield: shield, isColliderAgent: false,
            isAlternativeAttack: false, blockedByShield: false, inflictedDamage: 0);

    // Defaults: a hill troll's weapon blow for 40 on a man on foot who neither shrugged it off nor blocked.
    private static TrollStrikeBlowContext Blow(
        string? attacker = "hill_troll",
        string? victim = "human",
        int? victimRace = 1,
        bool isMissile = false,
        bool isHorseCharge = false,
        bool isAlternative = false,
        bool shruggedOff = false,
        bool isCrushThrough = false,
        bool victimWieldsShield = false,
        int inflicted = 40,
        bool survives = true)
        => new TrollStrikeBlowContext(attacker, victim, victimRace, isMissile, isHorseCharge, isAlternative, shruggedOff,
            isCrushThrough, victimWieldsShield, inflicted, survives);

    // ---- who it applies to ----

    [DataTestMethod]
    [DataRow("hill_troll")]
    [DataRow("cave_troll")]
    [DataRow("cave_troll_settlement")]
    [DataRow("hill_troll_settlement_fast")]
    [DataRow("hill_troll_settlement_slow")]
    public void Applies_ToBothBattleTrollsAndTheirSettlementVariants(string monster)
    {
        Assert.IsTrue(_sut.Applies(monster));
        Assert.IsTrue(_sut.CrushesEveryBlock(monster));
    }

    // The other creatures of the monster crush-through and cleave lists keep the rules they had.
    [DataTestMethod]
    [DataRow("taom_war_elephant")]
    [DataRow("taom_mumakil")]
    [DataRow("spider")]
    [DataRow("sauron")]
    [DataRow("human")]
    [DataRow("")]
    [DataRow(null)]
    public void Applies_NeverToAnyOtherMonster(string? monster)
    {
        Assert.IsFalse(_sut.Applies(monster));
        Assert.IsFalse(_sut.CrushesEveryBlock(monster));
        Assert.IsNull(_sut.CalculateMomentum(Hit(new object(), monster), 1f));
        Assert.IsNull(_sut.CalculateMomentum(Crush(new object(), shield: true, monster), 1f));
        Assert.IsFalse(_sut.ShouldSliceThrough(monster, 0.9f, true, false, 40));
        Assert.IsNull(_sut.DecideKnockBack(Blow(attacker: monster)));
        Assert.IsNull(_sut.DecideKnockDown(Blow(attacker: monster)));
        Assert.IsNull(_sut.DecideDismount(Blow(attacker: monster)));
    }

    [TestMethod]
    public void SettingOff_EveryAnswerDeclines()
    {
        _settings.TrollStrikesEnabled.Returns(false);

        Assert.IsFalse(_sut.Applies("hill_troll"));
        Assert.IsFalse(_sut.CrushesEveryBlock("hill_troll"));
        Assert.IsNull(_sut.CalculateMomentum(Hit(new object()), 1f));
        Assert.IsNull(_sut.CalculateMomentum(Crush(new object(), shield: true), 1f));
        Assert.IsFalse(_sut.ShouldSliceThrough("hill_troll", 0.9f, true, false, 40));
        Assert.IsNull(_sut.DecideKnockBack(Blow()));
        Assert.IsNull(_sut.DecideKnockDown(Blow()));
        Assert.IsNull(_sut.DecideDismount(Blow()));
    }

    [TestMethod]
    public void SettingReadPerCall_SoAnMcmToggleAppliesMidMission()
    {
        Assert.IsTrue(_sut.Applies("hill_troll"));
        _settings.TrollStrikesEnabled.Returns(false);
        Assert.IsFalse(_sut.Applies("hill_troll"));
    }

    // ---- unblockable ----

    [TestMethod]
    public void UnblockableOff_NoBlockIsCrushedByThisRule_ButTheRestStays()
    {
        _config.TrollStrikes.Unblockable = false;
        _sut = CreateSut();

        Assert.IsFalse(_sut.CrushesEveryBlock("hill_troll"));
        Assert.IsTrue(_sut.Applies("hill_troll"));
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow()));
    }

    // ---- the crush-through call ----

    [TestMethod]
    public void CrushedShieldBlock_LeavesHalfTheMomentum()
    {
        Assert.AreEqual(0.5f, _sut.CalculateMomentum(Crush(new object(), shield: true), 1f)!.Value, 0.0001f);
    }

    [TestMethod]
    public void CrushedWeaponBlock_KeepsTheWholeMomentum()
    {
        // Vanilla and the creature cleave both leave 0.3 here; a troll's blow through a parry lands whole.
        Assert.AreEqual(1f, _sut.CalculateMomentum(Crush(new object(), shield: false), 1f)!.Value, 0.0001f);
    }

    [TestMethod]
    public void CrushedShieldBlock_UsesTheConfiguredMultiplier()
    {
        _config.TrollStrikes.ShieldCrushDamageMultiplier = 0.6f;
        _config.TrollStrikes.WeaponCrushDamageMultiplier = 0.8f;
        _sut = CreateSut();

        Assert.AreEqual(0.6f, _sut.CalculateMomentum(Crush(new object(), shield: true), 1f)!.Value, 0.0001f);
        Assert.AreEqual(0.8f, _sut.CalculateMomentum(Crush(new object(), shield: false), 1f)!.Value, 0.0001f);
    }

    [TestMethod]
    public void CrushCall_AppliesWithTheSweepOff()
    {
        _config.TrollStrikes.SweepEnabled = false;
        _sut = CreateSut();

        Assert.AreEqual(0.5f, _sut.CalculateMomentum(Crush(new object(), shield: true), 1f)!.Value, 0.0001f);
    }

    // ---- the sweep ----

    [TestMethod]
    public void AHit_HandsOnTheCarryFactor()
    {
        Assert.AreEqual(0.9f, _sut.CalculateMomentum(Hit(new object()), 1f)!.Value, 0.0001f);
    }

    [TestMethod]
    public void OneSwing_StrikesFiveEnemies_ThenStops()
    {
        var troll = new object();
        float momentum = 1f;
        var seen = new float[5];

        for (int i = 0; i < 5; i++)
        {
            seen[i] = momentum;
            momentum = _sut.CalculateMomentum(Hit(troll), momentum)!.Value;
        }

        // What each of the five is hit with, then nothing for a sixth.
        Assert.AreEqual(1f, seen[0], 0.0001f);
        Assert.AreEqual(0.9f, seen[1], 0.0001f);
        Assert.AreEqual(0.81f, seen[2], 0.0001f);
        Assert.AreEqual(0.729f, seen[3], 0.0001f);
        Assert.AreEqual(0.6561f, seen[4], 0.0001f);
        Assert.AreEqual(0f, momentum);
    }

    [TestMethod]
    public void TheCap_IsTheConfiguredOne()
    {
        _config.TrollStrikes.MaxTargetsPerSwing = 2;
        _sut = CreateSut();
        var troll = new object();

        float afterFirst = _sut.CalculateMomentum(Hit(troll), 1f)!.Value;
        float afterSecond = _sut.CalculateMomentum(Hit(troll), afterFirst)!.Value;

        Assert.AreEqual(0.9f, afterFirst, 0.0001f);
        Assert.AreEqual(0f, afterSecond);
    }

    [TestMethod]
    public void ACapOfOne_StopsAtTheFirstEnemy()
    {
        _config.TrollStrikes.MaxTargetsPerSwing = 1;
        _sut = CreateSut();

        Assert.AreEqual(0f, _sut.CalculateMomentum(Hit(new object()), 1f)!.Value);
    }

    [TestMethod]
    public void ANewSwing_StartsTheCountAgain()
    {
        var troll = new object();
        float momentum = 1f;
        for (int i = 0; i < 3; i++)
            momentum = _sut.CalculateMomentum(Hit(troll), momentum)!.Value;

        // The next swing arrives at full momentum, which no carried value equals.
        float afterFirstOfNext = _sut.CalculateMomentum(Hit(troll), 1f)!.Value;
        float afterSecondOfNext = _sut.CalculateMomentum(Hit(troll), afterFirstOfNext)!.Value;

        Assert.AreEqual(0.9f, afterFirstOfNext, 0.0001f);
        Assert.AreEqual(0.81f, afterSecondOfNext, 0.0001f);
    }

    [TestMethod]
    public void TwoTrolls_KeepSeparateCounts()
    {
        var first = new object();
        var second = new object();

        float a = _sut.CalculateMomentum(Hit(first), 1f)!.Value;
        float b = _sut.CalculateMomentum(Hit(second), 1f)!.Value;
        float a2 = _sut.CalculateMomentum(Hit(first), a)!.Value;

        Assert.AreEqual(0.9f, b, 0.0001f);
        Assert.AreEqual(0.81f, a2, 0.0001f);
    }

    // The fallback when native does not hand the momentum back unchanged, so no hit is ever recognised as the next of a swing:
    // the momentum alone ends the swing once it has fallen below what the fifth enemy is hit with.
    [TestMethod]
    public void MomentumBelowWhatTheLastTargetIsHitWith_EndsTheSwing_EvenWhenTheCountNeverAdvances()
    {
        // 0.7 x 0.9 = 0.63, under 0.9^4 = 0.6561.
        Assert.AreEqual(0f, _sut.CalculateMomentum(Hit(new object()), 0.7f)!.Value);
        // 0.73 x 0.9 = 0.657, still above it.
        Assert.AreEqual(0.657f, _sut.CalculateMomentum(Hit(new object()), 0.73f)!.Value, 0.0001f);
    }

    [TestMethod]
    public void SweepOff_AHitIsLeftToTheOlderRules()
    {
        _config.TrollStrikes.SweepEnabled = false;
        _sut = CreateSut();

        Assert.IsNull(_sut.CalculateMomentum(Hit(new object()), 1f));
        Assert.IsFalse(_sut.ShouldSliceThrough("hill_troll", 0.9f, true, false, 40));
    }

    [DataTestMethod]
    [DataRow(false, false, false, 40, DisplayName = "not an agent")]
    [DataRow(true, true, false, 40, DisplayName = "a bash or kick")]
    [DataRow(true, false, true, 40, DisplayName = "a shield block that held")]
    [DataRow(true, false, false, 0, DisplayName = "no damage (a friend, a parry that held)")]
    [DataRow(true, false, false, -1, DisplayName = "negative damage")]
    public void AHitThatIsNotADamagingWeaponBlowOnAnAgent_IsLeftToTheOlderRules(bool isCollider, bool isAlternative, bool blockedByShield, int inflicted)
    {
        Assert.IsNull(_sut.CalculateMomentum(Hit(new object(), isCollider: isCollider, isAlternative: isAlternative,
            blockedByShield: blockedByShield, inflicted: inflicted), 1f));
    }

    [TestMethod]
    public void ADeclinedHit_DoesNotAdvanceTheCount()
    {
        var troll = new object();
        float momentum = _sut.CalculateMomentum(Hit(troll), 1f)!.Value;

        Assert.IsNull(_sut.CalculateMomentum(Hit(troll, inflicted: 0), momentum));
        float next = _sut.CalculateMomentum(Hit(troll), momentum)!.Value;

        Assert.AreEqual(0.81f, next, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void AMomentumThatIsNotPositiveAndFinite_IsDeclined(float momentum)
    {
        Assert.IsNull(_sut.CalculateMomentum(Hit(new object()), momentum));
        Assert.IsNull(_sut.CalculateMomentum(Crush(new object(), shield: true), momentum));
    }

    [TestMethod]
    public void NoAttackerObject_IsDeclined()
    {
        Assert.IsNull(_sut.CalculateMomentum(Hit(null!), 1f));
        Assert.IsNull(_sut.CalculateMomentum(Crush(null!, shield: true), 1f));
    }

    // ---- the shield's half is the shield bearer's alone ----

    [TestMethod]
    public void AfterACrushedShield_TheNextEnemyIsHitWithTheSwingsOwnMomentum()
    {
        var troll = new object();

        float afterFirst = _sut.CalculateMomentum(Hit(troll), 1f)!.Value;              // 0.9
        float crushed = _sut.CalculateMomentum(Crush(troll, shield: true), afterFirst)!.Value;
        float afterBearer = _sut.CalculateMomentum(Hit(troll), crushed)!.Value;

        Assert.AreEqual(0.45f, crushed, 0.0001f, "the shield bearer is hit with half of 0.9");
        Assert.AreEqual(0.81f, afterBearer, 0.0001f, "the third enemy is hit with 0.9 x 0.9, not with the halved value");
    }

    [TestMethod]
    public void ACrushedShieldOnTheFirstEnemy_CountsHimOnce()
    {
        var troll = new object();

        float crushed = _sut.CalculateMomentum(Crush(troll, shield: true), 1f)!.Value;
        float momentum = _sut.CalculateMomentum(Hit(troll), crushed)!.Value;
        int struck = 1;
        while (momentum > 0f && struck < 10)
        {
            momentum = _sut.CalculateMomentum(Hit(troll), momentum)!.Value;
            struck++;
        }

        Assert.AreEqual(0.5f, crushed, 0.0001f);
        Assert.AreEqual(5, struck, "the crush-through call is no target of its own");
    }

    [TestMethod]
    public void ACrushedWeaponBlock_CostsTheSwingNothing()
    {
        var troll = new object();

        float crushed = _sut.CalculateMomentum(Crush(troll, shield: false), 1f)!.Value;
        float afterHim = _sut.CalculateMomentum(Hit(troll), crushed)!.Value;

        Assert.AreEqual(1f, crushed, 0.0001f);
        Assert.AreEqual(0.9f, afterHim, 0.0001f);
    }

    [TestMethod]
    public void TwoCrushedShieldsWithNoBlowBetween_RestoreTheMomentumFromBeforeTheFirst()
    {
        var troll = new object();

        float first = _sut.CalculateMomentum(Crush(troll, shield: true), 1f)!.Value;       // 0.5
        float second = _sut.CalculateMomentum(Crush(troll, shield: true), first)!.Value;   // 0.25
        float afterBearer = _sut.CalculateMomentum(Hit(troll), second)!.Value;

        Assert.AreEqual(0.25f, second, 0.0001f);
        Assert.AreEqual(0.9f, afterBearer, 0.0001f);
    }

    // ---- the reaction ----

    [TestMethod]
    public void ADamagingHitThatLeftMomentum_SlicesThrough()
    {
        Assert.IsTrue(_sut.ShouldSliceThrough("hill_troll", 0.9f, true, false, 40));
    }

    [DataTestMethod]
    [DataRow(0f, true, false, 40, DisplayName = "the cap or the floor ended the swing")]
    [DataRow(float.NaN, true, false, 40, DisplayName = "NaN momentum")]
    [DataRow(0.9f, false, false, 40, DisplayName = "not an agent")]
    [DataRow(0.9f, true, true, 40, DisplayName = "a shield block that held")]
    [DataRow(0.9f, true, false, 0, DisplayName = "no damage")]
    public void OtherwiseTheReaction_IsLeftAlone(float momentum, bool isCollider, bool blockedByShield, int inflicted)
    {
        Assert.IsFalse(_sut.ShouldSliceThrough("hill_troll", momentum, isCollider, blockedByShield, inflicted));
    }

    // ---- send them flying ----

    [TestMethod]
    public void AHardHit_ThrowsTheVictimBackAndFloorsHim()
    {
        Assert.AreEqual(true, _sut.DecideKnockBack(Blow()));
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow()));
    }

    [DataTestMethod]
    [DataRow(10, true, DisplayName = "at the threshold: down")]
    [DataRow(9, false, DisplayName = "one under: back only")]
    [DataRow(1, false, DisplayName = "a graze: back only")]
    public void ALightHit_ThrowsBackButDoesNotFloor(int inflicted, bool down)
    {
        Assert.AreEqual(true, _sut.DecideKnockBack(Blow(inflicted: inflicted)));
        Assert.AreEqual(down ? true : (bool?)null, _sut.DecideKnockDown(Blow(inflicted: inflicted)));
    }

    [TestMethod]
    public void AVictimRaceThatResistsKnockdown_NeedsAHarderHit()
    {
        // A dwarf's 2.5: the threshold is 25.
        _resolver.Resolve(3).Returns(new RaceCombatModifiers { KnockdownResistanceMultiplier = 2.5f });

        Assert.IsNull(_sut.DecideKnockDown(Blow(victimRace: 3, inflicted: 24)));
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(victimRace: 3, inflicted: 25)));
        Assert.AreEqual(true, _sut.DecideKnockBack(Blow(victimRace: 3, inflicted: 24)), "he is still thrown back");
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-1f)]
    public void ARaceResistanceThatIsNotFiniteAndNonNegative_CountsAsNone(float resistance)
    {
        _resolver.Resolve(3).Returns(new RaceCombatModifiers { KnockdownResistanceMultiplier = resistance });

        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(victimRace: 3, inflicted: 10)));
        Assert.IsNull(_sut.DecideKnockDown(Blow(victimRace: 3, inflicted: 9)));
    }

    [DataTestMethod]
    [DataRow(true, false, false, false, DisplayName = "a thrown rock")]
    [DataRow(false, true, false, false, DisplayName = "a charge")]
    [DataRow(false, false, true, false, DisplayName = "a bash or kick")]
    [DataRow(false, false, false, true, DisplayName = "the victim shrugged it off")]
    public void ABlowThatIsNoStrike_OrThatTheVictimShrugsOff_ThrowsNobody(bool isMissile, bool isHorseCharge, bool isAlternative, bool shruggedOff)
    {
        var blow = Blow(isMissile: isMissile, isHorseCharge: isHorseCharge, isAlternative: isAlternative, shruggedOff: shruggedOff);

        Assert.IsNull(_sut.DecideKnockBack(blow));
        Assert.IsNull(_sut.DecideKnockDown(blow));
        Assert.IsNull(_sut.DecideDismount(blow));
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-5)]
    public void ABlowWithoutDamage_ThrowsNobody(int inflicted)
    {
        Assert.IsNull(_sut.DecideKnockBack(Blow(inflicted: inflicted)));
        Assert.IsNull(_sut.DecideKnockDown(Blow(inflicted: inflicted)));
        Assert.IsNull(_sut.DecideDismount(Blow(inflicted: inflicted)));
    }

    [DataTestMethod]
    [DataRow("cave_troll")]
    [DataRow("hill_troll")]
    [DataRow("hill_troll_settlement")]
    [DataRow("taom_war_elephant")]
    [DataRow("taom_mumakil")]
    [DataRow("spider")]
    [DataRow("sauron")]
    public void ABigCreature_IsNeverThrown(string victim)
    {
        Assert.IsNull(_sut.DecideKnockBack(Blow(victim: victim)));
        Assert.IsNull(_sut.DecideKnockDown(Blow(victim: victim)));
        Assert.IsNull(_sut.DecideDismount(Blow(victim: victim)));
    }

    [TestMethod]
    public void AVictimWithNoMonster_IsThrownLikeAnyMan()
    {
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(victim: null)));
    }

    [TestMethod]
    public void TheManWhoseShieldWasCrushed_IsThrownBackButKeepsHisFeet()
    {
        var blow = Blow(isCrushThrough: true, victimWieldsShield: true);

        Assert.AreEqual(true, _sut.DecideKnockBack(blow));
        Assert.IsNull(_sut.DecideKnockDown(blow));
    }

    [TestMethod]
    public void TheManWhoseWeaponBlockWasCrushed_GoesDown()
    {
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(isCrushThrough: true, victimWieldsShield: false)));
    }

    [TestMethod]
    public void AShieldBearerHitWhereHeDidNotBlock_GoesDown()
    {
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(isCrushThrough: false, victimWieldsShield: true)));
    }

    [TestMethod]
    public void ShieldBlockerKnockedDownOn_TheShieldBearerGoesDownToo()
    {
        _config.TrollStrikes.ShieldBlockerKnockedDown = true;
        _sut = CreateSut();

        Assert.AreEqual(true, _sut.DecideKnockDown(Blow(isCrushThrough: true, victimWieldsShield: true)));
    }

    [TestMethod]
    public void KnockdownOff_NobodyIsThrownOrUnhorsed_ButTheSweepStays()
    {
        _config.TrollStrikes.KnockdownEnabled = false;
        _sut = CreateSut();

        Assert.IsNull(_sut.DecideKnockBack(Blow()));
        Assert.IsNull(_sut.DecideKnockDown(Blow()));
        Assert.IsNull(_sut.DecideDismount(Blow()));
        Assert.AreEqual(0.9f, _sut.CalculateMomentum(Hit(new object()), 1f)!.Value, 0.0001f);
    }

    // ---- riders ----

    [TestMethod]
    public void AHardHitOnARider_UnhorsesHim()
    {
        Assert.AreEqual(true, _sut.DecideDismount(Blow()));
    }

    [DataTestMethod]
    [DataRow(9, true, false, false, DisplayName = "a light hit")]
    [DataRow(40, false, false, false, DisplayName = "a hit that kills (the engine's own precondition)")]
    [DataRow(40, true, true, true, DisplayName = "his shield block was crushed")]
    public void OtherwiseTheRider_KeepsHisSeat(int inflicted, bool survives, bool isCrushThrough, bool victimWieldsShield)
    {
        Assert.IsNull(_sut.DecideDismount(Blow(inflicted: inflicted, survives: survives, isCrushThrough: isCrushThrough,
            victimWieldsShield: victimWieldsShield)));
    }

    [TestMethod]
    public void DismountRidersOff_TheRiderKeepsHisSeat()
    {
        _config.TrollStrikes.DismountRiders = false;
        _sut = CreateSut();

        Assert.IsNull(_sut.DecideDismount(Blow()));
        Assert.AreEqual(true, _sut.DecideKnockDown(Blow()), "men on foot still go down");
    }

    // ---- the fixed damage (the user's numbers, 2026-11-23: 50 to 70 to anyone, 25 behind a shield) ----

    [DataTestMethod]
    [DataRow(0f, 50f)]
    [DataRow(0.5f, 60f)]
    [DataRow(1f, 70f)]
    [DataRow(-3f, 50f, DisplayName = "a roll below 0 reads as 0")]
    [DataRow(9f, 70f, DisplayName = "a roll above 1 reads as 1")]
    [DataRow(float.NaN, 60f, DisplayName = "an unusable roll reads as the middle")]
    public void AStrikeOnABody_DealsTheRolledDamage_WhateverTheEngineComputed(float roll, float expected)
    {
        Assert.AreEqual(expected, _sut.StrikeDamage(Damage(roll: roll), 8f), 0.0001f);
        Assert.AreEqual(expected, _sut.StrikeDamage(Damage(roll: roll), 400f), 0.0001f);
    }

    [TestMethod]
    public void TheFixedDamage_KeepsTheEnginesDifficultyFactor()
    {
        Assert.AreEqual(30f, _sut.StrikeDamage(Damage(difficulty: 0.5f), 8f), 0.0001f);
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(difficulty: 0f), 8f), 0.0001f, "an unusable factor reads as 1");
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(difficulty: float.NaN), 8f), 0.0001f);
    }

    [DataTestMethod]
    [DataRow("human")]
    [DataRow("taom_mumakil")]
    [DataRow(null)]
    public void AnyOtherAttacker_KeepsTheEnginesDamage(string? monster)
    {
        Assert.AreEqual(8f, _sut.StrikeDamage(Damage(monster: monster), 8f));
    }

    [TestMethod]
    public void TheFixedDamage_IsOffWithTheSetting_AndWithBothBoundsAtZero_AndForAHitWithoutDamage()
    {
        Assert.AreEqual(0f, _sut.StrikeDamage(Damage(), 0f), "the engine cancelled the blow");

        _settings.TrollStrikesEnabled.Returns(false);
        Assert.AreEqual(8f, _sut.StrikeDamage(Damage(), 8f));
        _settings.TrollStrikesEnabled.Returns(true);

        _config.TrollStrikes.MinDamage = 0;
        _config.TrollStrikes.MaxDamage = 0;
        _sut = CreateSut();
        Assert.AreEqual(8f, _sut.StrikeDamage(Damage(), 8f));
    }

    [TestMethod]
    public void TheManBehindACrushedShield_TakesHalfTheRolledDamage_AndTheNextManAllOfIt()
    {
        var troll = new object();
        var bearer = new object();
        var other = new object();
        _sut.CalculateMomentum(CrushOn(troll, bearer, shield: true), 1f);

        Assert.AreEqual(25f, _sut.StrikeDamage(Damage(troll, bearer, roll: 0f), 8f), 0.0001f, "half of 50");
        Assert.AreEqual(30f, _sut.StrikeDamage(Damage(troll, bearer), 8f), 0.0001f, "half of 60");
        Assert.AreEqual(35f, _sut.StrikeDamage(Damage(troll, bearer, roll: 1f), 8f), 0.0001f, "half of 70");
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(troll, other), 8f), 0.0001f);
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(new object(), bearer), 8f), 0.0001f, "another troll's blow on the same man");
    }

    [TestMethod]
    public void TheManBehindACrushedWeaponBlock_TakesTheRolledDamage()
    {
        var troll = new object();
        var blocker = new object();
        _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false), 1f);

        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(troll, blocker), 8f), 0.0001f);
    }

    // ---- the shield's own damage: at least 30% of its full hit points, so the fourth strike breaks it ----

    [DataTestMethod]
    [DataRow(12f, 200, 60f, DisplayName = "the engine's number is under the share")]
    [DataRow(90f, 200, 90f, DisplayName = "the engine's number is above it")]
    [DataRow(12f, 101, 31f, DisplayName = "rounded up")]
    [DataRow(float.NaN, 200, 60f, DisplayName = "an unusable engine number takes the share")]
    public void AShieldThatMeetsAStrike_LosesAtLeastTheShare(float engine, int maxHitPoints, float expected)
    {
        Assert.AreEqual(expected, _sut.ShieldDamage("hill_troll", engine, maxHitPoints), 0.0001f);
    }

    [TestMethod]
    public void TheShieldsShare_IsOffForAnyOtherAttacker_AShieldWithoutHitPoints_AndAShareOfZero()
    {
        Assert.AreEqual(12f, _sut.ShieldDamage("human", 12f, 200));
        Assert.AreEqual(12f, _sut.ShieldDamage("hill_troll", 12f, 0));

        _config.TrollStrikes.ShieldDamageShare = 0f;
        _sut = CreateSut();
        Assert.AreEqual(12f, _sut.ShieldDamage("hill_troll", 12f, 200));
    }

    // ---- a crushed block never saves the blocker: the follow-through ----

    [TestMethod]
    public void ACrushedBlockTheEnginesBlowNeverFollows_IsDueAfterTheDelay_Once()
    {
        var troll = new object();
        var blocker = new object();
        _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false, now: 10f), 1f);

        Assert.AreEqual(0, Due(10.05f).Count, "inside the delay the engine's own blow may still land");
        var due = Due(10.1f);
        Assert.AreEqual(1, due.Count);
        Assert.AreSame(troll, due[0].Attacker);
        Assert.AreSame(blocker, due[0].Victim);
        Assert.IsFalse(due[0].Shield);
        Assert.AreEqual(0, Due(10.2f).Count, "one swing strikes a man once");
    }

    [TestMethod]
    public void ACrushedShieldBlock_IsDueAsAShieldFollowThrough()
    {
        var troll = new object();
        _sut.CalculateMomentum(CrushOn(troll, new object(), shield: true, now: 10f), 1f);

        Assert.IsTrue(Due(10.2f)[0].Shield);
    }

    [TestMethod]
    public void TheEnginesOwnBlowOnTheBlocker_CancelsTheFollowThrough()
    {
        var troll = new object();
        var blocker = new object();
        float crushed = _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false, now: 10f), 1f)!.Value;
        _sut.CalculateMomentum(HitOn(troll, blocker, now: 10.03f), crushed);

        Assert.AreEqual(0, Due(10.5f).Count);
    }

    [TestMethod]
    public void TheEnginesBlowOnAnotherMan_DoesNotCancelTheBlockersFollowThrough()
    {
        var troll = new object();
        var blocker = new object();
        float crushed = _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false, now: 10f), 1f)!.Value;
        _sut.CalculateMomentum(HitOn(troll, new object(), now: 10.03f), crushed);

        Assert.AreEqual(1, Due(10.5f).Count);
    }

    // Native's blow can still arrive after ours: the man the follow-through struck takes nothing from the same swing.
    [TestMethod]
    public void AfterTheFollowThrough_ALateEngineBlowOnTheSameMan_DealsNothing_ForOneSwing()
    {
        var troll = new object();
        var blocker = new object();
        _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false, now: 10f), 1f);
        Due(10.1f);

        Assert.AreEqual(0f, _sut.StrikeDamage(Damage(troll, blocker, now: 10.3f), 8f));
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(troll, blocker, now: 11.2f), 8f), 0.0001f, "the next swing hurts him again");
    }

    [TestMethod]
    public void ABlockNobodyFollowed_IsForgottenAfterASecond()
    {
        _config.TrollStrikes.BlockFollowThrough = false;
        _sut = CreateSut();
        var troll = new object();
        var bearer = new object();
        _sut.CalculateMomentum(CrushOn(troll, bearer, shield: true, now: 10f), 1f);

        Assert.AreEqual(0, Due(10.5f).Count, "the follow-through is off");
        Assert.AreEqual(30f, _sut.StrikeDamage(Damage(troll, bearer, now: 10.5f), 8f), 0.0001f, "the shield is still remembered");
        Assert.AreEqual(60f, _sut.StrikeDamage(Damage(troll, bearer, now: 11.5f), 8f), 0.0001f, "and forgotten a second later");
    }

    [TestMethod]
    public void TheFollowThrough_IsOffWithTheSetting_WithTheFixedDamageOff_AndAfterAReset()
    {
        var troll = new object();
        _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), 1f);
        _settings.TrollStrikesEnabled.Returns(false);
        Assert.AreEqual(0, Due(10.2f).Count);
        _settings.TrollStrikesEnabled.Returns(true);

        _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 20f), 1f);
        _sut.Reset();
        Assert.AreEqual(0, Due(20.2f).Count);

        _config.TrollStrikes.MinDamage = 0;
        _config.TrollStrikes.MaxDamage = 0;
        _sut = CreateSut();
        _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 30f), 1f);
        Assert.AreEqual(0, Due(30.2f).Count, "without a fixed damage there is no number to follow through with");
    }

    [TestMethod]
    public void AClockThatRanBackwards_DropsWhatWasRemembered()
    {
        _sut.CalculateMomentum(CrushOn(new object(), new object(), shield: false, now: 500f), 1f);

        Assert.AreEqual(0, Due(3f).Count, "a new mission starts its clock again");
    }

    [DataTestMethod]
    [DataRow(false, 0.5f, 60, DisplayName = "a weapon blocker: the rolled damage")]
    [DataRow(true, 0.5f, 30, DisplayName = "a shield bearer: half of it")]
    [DataRow(true, 0f, 25, DisplayName = "a shield bearer: half of the lowest roll")]
    [DataRow(true, 1f, 35, DisplayName = "a shield bearer: half of the highest roll")]
    public void TheFollowThroughDamage_IsTheStrikes(bool shield, float roll, int expected)
    {
        Assert.AreEqual(expected, _sut.FollowThroughDamage(shield, roll, victimRaceId: 1));
    }

    [TestMethod]
    public void TheFollowThroughDamage_KeepsTheVictimRacesDamageTakenRow()
    {
        _resolver.IncomingDamageMultiplier(8).Returns(0.5f);

        Assert.AreEqual(30, _sut.FollowThroughDamage(false, 0.5f, victimRaceId: 8), "a troll that parried a troll");
    }

    [TestMethod]
    public void TheFollowThrough_FloorsAWeaponBlocker_NotAShieldBearer_NorAnImmuneMonster()
    {
        Assert.IsTrue(_sut.FollowThroughFloors(shield: false, "human", 60, 1));
        Assert.IsFalse(_sut.FollowThroughFloors(shield: true, "human", 30, 1));
        Assert.IsFalse(_sut.FollowThroughFloors(shield: false, "cave_troll", 60, 7));
        Assert.IsTrue(_sut.IsThrowImmune("hill_troll_settlement"));
        Assert.IsFalse(_sut.IsThrowImmune("human"));
        Assert.IsFalse(_sut.IsThrowImmune(null));
    }

    // ---- the swing lives on through the block it crushed ----

    // Mission.MeleeHitCallback asks for the momentum again after the blocked collision itself (Mission.cs:5420) when native
    // reports the crush with the agent collision. Left to the older rules that call cost the swing 70% or all of it.
    [TestMethod]
    public void TheBlockedCollisionOfACrushedBlock_HandsTheMomentumOnUnchanged()
    {
        var troll = new object();
        var blocker = new object();
        float crushed = _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false), 1f)!.Value;

        Assert.AreEqual(crushed, _sut.CalculateMomentum(HitOn(troll, blocker, inflicted: 0), crushed));
        Assert.AreEqual(0.9f, _sut.CalculateMomentum(HitOn(troll, blocker), crushed)!.Value, 0.0001f, "his body blow still counts as the first hit");
    }

    [TestMethod]
    public void TheBlockedCollisionOfACrushedShield_HandsTheMomentumOnUnchanged()
    {
        var troll = new object();
        var bearer = new object();
        float crushed = _sut.CalculateMomentum(CrushOn(troll, bearer, shield: true), 1f)!.Value;

        Assert.AreEqual(crushed, _sut.CalculateMomentum(HitOn(troll, bearer, inflicted: 30, blockedByShield: true), crushed));
    }

    [TestMethod]
    public void ACrushedBlock_LetsTheWeaponPassTheBlockedCollision()
    {
        Assert.IsTrue(_sut.ShouldSliceThrough("hill_troll", 1f, true, blockedByShield: true, inflictedDamage: 30, crushedBlock: true));
        Assert.IsTrue(_sut.ShouldSliceThrough("hill_troll", 1f, true, blockedByShield: false, inflictedDamage: 0, crushedBlock: true));
        Assert.IsFalse(_sut.ShouldSliceThrough("hill_troll", 0f, true, false, 0, crushedBlock: true), "the cap ended the swing");
        Assert.IsFalse(_sut.ShouldSliceThrough("human", 1f, true, false, 0, crushedBlock: true));

        _config.TrollStrikes.Unblockable = false;
        _sut = CreateSut();
        Assert.IsFalse(_sut.ShouldSliceThrough("hill_troll", 1f, true, false, 0, crushedBlock: true));
    }

    // With both agents known the service's own record decides who the shield bearer is: the engine's CrushThrough flag marks
    // every later blow of the swing too.
    [TestMethod]
    public void OnlyTheManWhoseShieldWasCrushed_KeepsHisFeet()
    {
        var troll = new object();
        var bearer = new object();
        var next = new object();
        _sut.CalculateMomentum(CrushOn(troll, bearer, shield: true), 1f);

        var onBearer = new TrollStrikeBlowContext("hill_troll", "human", 1, false, false, false, false, isCrushThrough: true,
            victimWieldsShield: true, inflictedDamage: 30, victimSurvives: true, attackerIdentity: troll, victimIdentity: bearer);
        var onNext = new TrollStrikeBlowContext("hill_troll", "human", 1, false, false, false, false, isCrushThrough: true,
            victimWieldsShield: true, inflictedDamage: 60, victimSurvives: true, attackerIdentity: troll, victimIdentity: next);

        Assert.AreEqual(true, _sut.DecideKnockBack(onBearer));
        Assert.IsNull(_sut.DecideKnockDown(onBearer));
        Assert.AreEqual(true, _sut.DecideKnockDown(onNext), "he only carries a shield; his block was not the crushed one");
    }

    // ---- a crushed blocker is one of the swing's five (in-game test 2026-11-23: one swing struck eight blockers) ----

    [TestMethod]
    public void BlockersCountAsTargets_TheFifthLeavesNoMomentum_AndASixthIsOwedNothing()
    {
        var troll = new object();
        float momentum = 1f;
        for (int i = 0; i < 4; i++)
            momentum = _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), momentum)!.Value;

        Assert.AreEqual(1f, momentum, 0.0001f, "four parries crushed, the swing goes on");
        Assert.AreEqual(0f, _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), momentum)!.Value, "the fifth man is the last");
        Assert.IsNull(_sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), 0f), "nothing is left for a sixth");
        Assert.AreEqual(5, Due(10.2f).Count);
    }

    [TestMethod]
    public void HitsAndBlockers_ShareTheCap()
    {
        var troll = new object();
        float momentum = _sut.CalculateMomentum(HitOn(troll, new object(), now: 10f), 1f)!.Value;      // 1 struck
        momentum = _sut.CalculateMomentum(HitOn(troll, new object(), now: 10f), momentum)!.Value;       // 2
        momentum = _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), momentum)!.Value;   // 3, a blocker
        momentum = _sut.CalculateMomentum(HitOn(troll, new object(), now: 10f), momentum)!.Value;       // 4

        Assert.IsTrue(momentum > 0f);
        Assert.AreEqual(0f, _sut.CalculateMomentum(HitOn(troll, new object(), now: 10f), momentum)!.Value, "the fifth");
        Assert.AreEqual(1, Due(10.2f).Count, "only the blocker is owed a follow-through");
    }

    [TestMethod]
    public void TheBlockersOwnBodyBlow_IsNotCountedTwice()
    {
        var troll = new object();
        var blocker = new object();
        float momentum = _sut.CalculateMomentum(CrushOn(troll, blocker, shield: false, now: 10f), 1f)!.Value;
        momentum = _sut.CalculateMomentum(HitOn(troll, blocker, now: 10f), momentum)!.Value;
        int struck = 1;
        while (momentum > 0f && struck < 10)
        {
            momentum = _sut.CalculateMomentum(HitOn(troll, new object(), now: 10f), momentum)!.Value;
            struck++;
        }

        Assert.AreEqual(5, struck);
    }

    // A crushed weapon block hands on momentum 1, which the next swing also starts with: the clock tells the swings apart.
    [TestMethod]
    public void ASwingLaterThanASecond_StartsTheCountAgain_EvenAtTheSameMomentum()
    {
        var troll = new object();
        for (int i = 0; i < 3; i++)
            _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), 1f);

        float momentum = 1f;
        for (int i = 0; i < 4; i++)
            momentum = _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 13f), momentum)!.Value;

        Assert.AreEqual(1f, momentum, 0.0001f, "four blockers of the new swing, not seven of one");
    }

    [TestMethod]
    public void WithTheSweepOff_BlockersAreNotCounted()
    {
        _config.TrollStrikes.SweepEnabled = false;
        _sut = CreateSut();
        var troll = new object();
        float momentum = 1f;
        for (int i = 0; i < 7; i++)
            momentum = _sut.CalculateMomentum(CrushOn(troll, new object(), shield: false, now: 10f), momentum)!.Value;

        Assert.AreEqual(1f, momentum, 0.0001f);
    }

    // ---- the throw the mission side plays ----

    private static TrollStrikeBlowContext BlowOn(object troll, object victim, int inflicted = 60, float swingX = 0f, float swingY = 0f, bool stoppedByShield = false)
        => new TrollStrikeBlowContext("hill_troll", "human", 1, false, false, false, false, isCrushThrough: false, victimWieldsShield: false,
            inflictedDamage: inflicted, victimSurvives: true, attackerIdentity: troll, victimIdentity: victim, swingX: swingX, swingY: swingY,
            stoppedByShield: stoppedByShield);

    private List<TrollThrowRequest> Throws()
    {
        var taken = new List<TrollThrowRequest>();
        _sut.TakeThrows(taken);
        return taken;
    }

    [TestMethod]
    public void AThrownMan_IsHandedToTheMissionSide_Once_AsAFall_WithTheSwingsTravel()
    {
        var troll = new object();
        var victim = new object();
        var blow = BlowOn(troll, victim, swingX: -1f, swingY: 0.2f);

        _sut.DecideKnockBack(blow);
        _sut.DecideKnockDown(blow);
        var taken = Throws();

        Assert.AreEqual(1, taken.Count);
        Assert.AreSame(troll, taken[0].Attacker);
        Assert.AreSame(victim, taken[0].Victim);
        Assert.IsTrue(taken[0].Floored);
        Assert.AreEqual(-1f, taken[0].SwingX);
        Assert.AreEqual(0.2f, taken[0].SwingY);
        Assert.AreEqual(0, Throws().Count, "taken once");
    }

    [TestMethod]
    public void AManWhoKeepsHisFeet_IsHandedOnAsAKnockBack()
    {
        var troll = new object();
        var bearer = new object();
        _sut.CalculateMomentum(CrushOn(troll, bearer, shield: true), 1f);
        var blow = BlowOn(troll, bearer, inflicted: 30);

        _sut.DecideKnockBack(blow);
        _sut.DecideKnockDown(blow);

        Assert.IsFalse(Throws()[0].Floored);
    }

    [TestMethod]
    public void NoThrowIsHandedOn_ForAHitAShieldStopped_ForAnUnknownAgent_OrWithTheSwitchOff()
    {
        var troll = new object();
        Assert.IsNull(_sut.DecideKnockBack(BlowOn(troll, new object(), stoppedByShield: true)), "the shield took the damage; no body was struck");
        Assert.AreEqual(true, _sut.DecideKnockBack(Blow()), "the verdict stands without the agents");
        Assert.AreEqual(0, Throws().Count);

        _config.TrollStrikes.ThrowAnimation = false;
        _sut = CreateSut();
        Assert.IsFalse(_sut.PlaysThrowAnimation);
        Assert.AreEqual(true, _sut.DecideKnockDown(BlowOn(troll, new object())));
        Assert.AreEqual(0, Throws().Count);
    }

    [TestMethod]
    public void AReset_DropsTheThrows()
    {
        _sut.DecideKnockBack(BlowOn(new object(), new object()));
        _sut.Reset();

        Assert.AreEqual(0, Throws().Count);
    }

    // ---- the rule only adds ----

    [TestMethod]
    public void NoAnswerIsEverFalse()
    {
        foreach (var blow in new[]
                 {
                     Blow(), Blow(inflicted: 1), Blow(shruggedOff: true), Blow(victim: "cave_troll"), Blow(attacker: "human"),
                     Blow(isCrushThrough: true, victimWieldsShield: true), Blow(survives: false),
                 })
        {
            Assert.AreNotEqual(false, _sut.DecideKnockBack(blow));
            Assert.AreNotEqual(false, _sut.DecideKnockDown(blow));
            Assert.AreNotEqual(false, _sut.DecideDismount(blow));
        }
    }
}
