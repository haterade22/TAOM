using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Combat rules: weapons, strike-backs, flank, charge, set spears, parting strikes, pressed shooters, shield break, effects and losses.</summary>
[TestClass]
public class BoardMatchFightTests
{
    [TestMethod]
    public void Attack_LightWeapon_StrikesOncePerActionPointLeft()
    {
        var fullAp = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Move = 4, Melee = BoardTestData.LightMelee(1) });
        var halfMove = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 5), BoardTestData.Stats() with { Figures = 1, Attack = 40, Move = 4, Melee = BoardTestData.LightMelee(1) });
        var fullMove = BoardTestData.Piece(3, BoardSide.West, new Hex(1, 7), BoardTestData.Stats() with { Figures = 1, Attack = 40, Move = 4, Melee = BoardTestData.LightMelee(1) });
        var dummy1 = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, StrikeBacks = 0 });
        var dummy2 = BoardTestData.Piece(5, BoardSide.East, new Hex(5, 5), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, StrikeBacks = 0 });
        var dummy3 = BoardTestData.Piece(6, BoardSide.East, new Hex(5, 7), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { fullAp, halfMove, fullMove, dummy1, dummy2, dummy3 }, seed: BoardTestData.SeedWithoutExtremes(10));

        var threeEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 4));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 2, new Hex(4, 5)));
        var twoEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 5));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 3, new Hex(4, 7)));
        var oneEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 3, 6));

        Assert.AreEqual(3, threeEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Attack));
        Assert.AreEqual(2, twoEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Attack));
        Assert.AreEqual(1, oneEvents.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Attack));
    }

    [TestMethod]
    public void Attack_HeavyWeapon_StrikesOnceWithThreeActionPoints()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(9) });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 0 });
        var match = BoardTestData.Match(new[] { attacker, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var strikes = events.OfType<StrikeRolled>().Where(s => s.Kind == StrikeKind.Attack).ToList();
        Assert.AreEqual(1, strikes.Count);
        Assert.AreEqual(9, strikes[0].Damage);
    }

    [TestMethod]
    public void Attack_Crossbow_RequiresTwoActionPointsAndStrikesOnce()
    {
        var crossbowStats = BoardTestData.ArcherStats() with { Figures = 1, Attack = 40, Move = 4, Missile = BoardTestData.Crossbow(range: 6, damage: 8) };
        var halfMover = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), crossbowStats);
        var fullMover = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 5), crossbowStats);
        var target = BoardTestData.Piece(3, BoardSide.East, new Hex(6, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50 });
        var match = BoardTestData.Match(new[] { halfMover, fullMover, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)));
        var shotEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 3));
        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 2, new Hex(4, 5)));
        BoardTestData.Apply(match, BoardCommand.Attack(BoardSide.West, 2, 3), out var refusal);

        Assert.AreEqual(1, shotEvents.OfType<StrikeRolled>().Count());
        Assert.AreEqual(BoardRefusal.NotEnoughActions, refusal);
    }

    [TestMethod]
    public void Attack_StrikeBack_AnswersEachStrikeUpToSquadLimit()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, Melee = BoardTestData.LightMelee(1) });
        var attacker2 = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 5), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, Melee = BoardTestData.LightMelee(1) });
        var attacker3 = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 7), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, Attack = 40, Melee = BoardTestData.LightMelee(1) });
        var oneBack = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, StrikeBacks = 1 });
        var twoBack = BoardTestData.Piece(5, BoardSide.East, new Hex(5, 5), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 100, StrikeBacks = 2 });
        var shooter = BoardTestData.Piece(6, BoardSide.East, new Hex(5, 7), BoardTestData.ArcherStats() with { Figures = 1, HpPerFigure = 100 });
        var match = BoardTestData.Match(new[] { attacker, attacker2, attacker3, oneBack, twoBack, shooter }, seed: BoardTestData.SeedWithoutExtremes(20));

        var ev1 = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 4));
        var ev2 = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 5));
        var ev3 = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 3, 6));

        Assert.AreEqual(1, ev1.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
        Assert.AreEqual(2, ev2.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
        Assert.AreEqual(0, ev3.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
    }

    [TestMethod]
    public void Attack_StrikeBackOnSideFrontHex_TurnsDefenderToFaceWhereItStruck()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 1), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Attack = 40, Melee = BoardTestData.HeavyMelee(1) });
        var defender = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { attacker, defender }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(defender.Hex.DirectionTo(attacker.Hex), defender.Facing);
    }

    [TestMethod]
    public void Attack_Flank_AddsThreeAttackGetsNoAnswerAndTurnsTargetWithStrikeBacks()
    {
        var flanker = BoardTestData.Piece(1, BoardSide.West, new Hex(6, 2), BoardTestData.Stats() with { Figures = 1, Attack = 7, Melee = BoardTestData.HeavyMelee(3) });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { flanker, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var strike = events.OfType<StrikeRolled>().Single();
        Assert.IsTrue(strike.Flank);
        Assert.AreEqual(10, strike.Bonus);
        Assert.AreEqual(0, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
        Assert.AreEqual(0, target.Facing);
    }

    [TestMethod]
    public void Attack_FlankAgainstTargetUnableToStrikeBack_DoesNotTurnTarget()
    {
        var flanker = BoardTestData.Piece(1, BoardSide.West, new Hex(6, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, Melee = BoardTestData.HeavyMelee(1) });
        var shooter = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.ArcherStats() with { Figures = 1, HpPerFigure = 50 });
        var match = BoardTestData.Match(new[] { flanker, shooter }, seed: BoardTestData.SeedWithoutExtremes(2));

        BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(3, shooter.Facing);
    }

    [TestMethod]
    public void Attack_ChargeFromThreeHexes_AppliesChargePercentStaggersAndGetsNoAnswer()
    {
        var charger = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            Attack = 40,
            Move = 6,
            Melee = BoardTestData.HeavyMelee(10),
            ChargePercent = 50,
            ChargeStaggerPercent = 100,
        });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { charger, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(4, 2)));
        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var strike = events.OfType<StrikeRolled>().Single();
        Assert.IsTrue(strike.Charged);
        Assert.AreEqual(15, strike.Damage);
        Assert.IsTrue(target.Staggered);
        Assert.AreEqual(0, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
    }

    [TestMethod]
    public void Attack_MoveOfTwoHexes_DoesNotCountAsCharge()
    {
        var charger = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Move = 6,
            Melee = BoardTestData.HeavyMelee(10),
            ChargePercent = 50,
            ChargeStaggerPercent = 100,
        });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { charger, target }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(4, 2)));
        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var attack = events.OfType<StrikeRolled>().First(s => s.Kind == StrikeKind.Attack);
        Assert.IsFalse(attack.Charged);
        Assert.AreEqual(10, attack.Damage);
        Assert.IsFalse(target.Staggered);
        Assert.AreEqual(1, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.StrikeBack));
    }

    [TestMethod]
    public void Attack_SetSpearAgainstCharge_StrikesFirstSpendsStrikeBackAndRemovesChargeWeight()
    {
        var charger = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Move = 6,
            Melee = BoardTestData.HeavyMelee(10),
            ChargePercent = 50,
            ChargeStaggerPercent = 100,
        });
        var spears = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Melee = BoardTestData.LightMelee(6, DamageKind.Pierce, WeaponFamily.Polearm),
            SetsSpear = true,
            SetSpearPercent = 50,
            SetSpearRearPercent = 0,
            StrikeBacks = 1,
        });
        var match = BoardTestData.Match(new[] { charger, spears }, seed: BoardTestData.SeedWithoutExtremes(4));

        BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(4, 2)));
        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var strikes = events.OfType<StrikeRolled>().ToList();
        Assert.AreEqual(2, strikes.Count);
        Assert.AreEqual(StrikeKind.SetSpear, strikes[0].Kind);
        Assert.AreEqual(9, strikes[0].Damage);
        Assert.AreEqual(StrikeKind.Attack, strikes[1].Kind);
        Assert.IsFalse(strikes[1].Charged);
        Assert.AreEqual(10, strikes[1].Damage);
        Assert.AreEqual(0, spears.StrikeBacks);
        Assert.IsFalse(spears.Staggered);
    }

    [TestMethod]
    public void Attack_SetSpearHitsHorseman_RearsAndEndsAttack()
    {
        var horseman = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Mounted = true,
        });
        var spears = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            SetsSpear = true,
            SetSpearRearPercent = 100,
            StrikeBacks = 1,
        });
        var match = BoardTestData.Match(new[] { horseman, spears }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(1, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.SetSpear));
        Assert.AreEqual(0, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Attack));
        Assert.IsTrue(events.OfType<AttackReared>().Contains(new AttackReared(1)));
        Assert.AreEqual(50, spears.Hp);
    }

    [TestMethod]
    public void Attack_SetSpearAgainstBeast_StrikesFirstWithoutRearing()
    {
        var beast = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Beast = true,
            Melee = BoardTestData.HeavyMelee(6),
        });
        var spears = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            SetsSpear = true,
            SetSpearRearPercent = 100,
            StrikeBacks = 1,
        });
        var match = BoardTestData.Match(new[] { beast, spears }, seed: BoardTestData.SeedWithoutExtremes(4));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(1, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.SetSpear));
        Assert.AreEqual(1, events.OfType<StrikeRolled>().Count(s => s.Kind == StrikeKind.Attack));
        Assert.AreEqual(0, events.OfType<AttackReared>().Count());
    }

    [TestMethod]
    public void Move_SteppingAwayFromFacingEnemy_TakesPartingStrikeAndSpendsStrikeBack()
    {
        var mover = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50 });
        var enemy = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, Attack = 40, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { mover, enemy }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)));

        var parting = events.OfType<StrikeRolled>().Single();
        Assert.AreEqual(StrikeKind.Parting, parting.Kind);
        Assert.AreEqual(2, parting.AttackerId);
        Assert.AreEqual(0, enemy.StrikeBacks);
        Assert.AreEqual(new Hex(3, 2), mover.Hex);
    }

    [TestMethod]
    public void Move_SkirmisherStepsAway_SlipsAwayWithoutPartingStrike()
    {
        var skirmisher = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with { SlipsAway = true });
        var enemy = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Attack = 40, StrikeBacks = 1 });
        var match = BoardTestData.Match(new[] { skirmisher, enemy }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Move(BoardSide.West, 1, new Hex(3, 2)));

        Assert.AreEqual(0, events.OfType<StrikeRolled>().Count());
        Assert.AreEqual(1, enemy.StrikeBacks);
        Assert.AreEqual(new Hex(3, 2), skirmisher.Hex);
    }

    [TestMethod]
    public void Attack_PressedShooter_CannotShootDistantTargetButMayFightAdjacent()
    {
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.ArcherStats() with { Attack = 40 });
        var presser = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2));
        var distant = BoardTestData.Piece(3, BoardSide.East, new Hex(8, 2));
        var match = BoardTestData.Match(new[] { archer, presser, distant }, seed: BoardTestData.SeedWithoutExtremes(12));

        BoardTestData.Apply(match, BoardCommand.Attack(BoardSide.West, 1, 3), out var shootRefusal);
        var meleeEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(BoardRefusal.Pressed, shootRefusal);
        Assert.IsTrue(meleeEvents.OfType<StrikeRolled>().Any(s => s.Kind == StrikeKind.Attack && !s.Missile));
    }

    [TestMethod]
    public void Attack_ShooterBesideStaggeredOrShooterEnemy_IsNotPressed()
    {
        var archer1 = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.ArcherStats());
        var staggeredEnemy = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2));
        staggeredEnemy.Staggered = true;
        var archer2 = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 6), BoardTestData.ArcherStats());
        var enemyArcher = BoardTestData.Piece(4, BoardSide.East, new Hex(5, 6), BoardTestData.ArcherStats());
        var distant = BoardTestData.Piece(5, BoardSide.East, new Hex(8, 2));
        var match = BoardTestData.Match(new[] { archer1, staggeredEnemy, archer2, enemyArcher, distant });

        Assert.AreEqual(BoardRefusal.None, match.CanStrike(archer1, distant, archer1.Hex, 3));
        Assert.AreEqual(BoardRefusal.None, match.CanStrike(archer2, distant, archer2.Hex, 3));
    }

    [TestMethod]
    public void Attack_ShieldBreakerFiveShieldBlocks_BreaksShieldsAndRemovesDefenceAndWard()
    {
        var breaker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 4,
            Attack = 2,
            Melee = BoardTestData.HeavyMelee(2),
            BreaksShields = true,
        });
        var secondBreaker = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 1), BoardTestData.Stats() with
        {
            Figures = 1,
            Attack = 2,
            Melee = BoardTestData.HeavyMelee(2),
            BreaksShields = true,
        });
        var shielded = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Defence = 22,
            ShieldDefence = 10,
            WardPercent = 100,
            StrikeBacks = 0,
        });
        var archer = BoardTestData.Piece(4, BoardSide.West, new Hex(1, 2), BoardTestData.ArcherStats());
        var match = BoardTestData.Match(new[] { breaker, secondBreaker, shielded, archer }, seed: BoardTestData.SeedWithRollsInRange(5, 10, 19));

        var fourBlocks = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 3));
        Assert.IsFalse(shielded.ShieldLost);
        Assert.AreEqual(0, fourBlocks.OfType<ShieldsBroken>().Count());

        var fifthBlock = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 2, 3));
        var missileTerms = match.TermsOf(archer, shielded, archer.Hex, StrikeKind.Attack);

        Assert.IsTrue(shielded.ShieldLost);
        Assert.IsTrue(fifthBlock.OfType<ShieldsBroken>().Contains(new ShieldsBroken(3)));
        Assert.AreEqual(0, shielded.ShieldDefence);
        Assert.AreEqual(12, shielded.Defence);
        Assert.AreEqual(0, missileTerms.WardPercent);
    }

    [TestMethod]
    public void Attack_ShieldBreakerFiveMissileWards_BreaksShields()
    {
        var breaker = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.ArcherStats() with
        {
            Figures = 5,
            Attack = 40,
            Missile = BoardTestData.Crossbow(range: 6, damage: 4),
            BreaksShields = true,
        });
        var shielded = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Defence = 10,
            ShieldDefence = 2,
            WardPercent = 100,
        });
        var match = BoardTestData.Match(new[] { breaker, shielded }, seed: BoardTestData.SeedWithoutExtremes(5));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.AreEqual(5, events.OfType<StrikeRolled>().Single().Dice.Count(d => d.Outcome == BlowOutcome.Ward));
        Assert.IsTrue(shielded.ShieldLost);
        Assert.IsTrue(events.OfType<ShieldsBroken>().Contains(new ShieldsBroken(2)));
    }

    [TestMethod]
    public void Attack_MissileOfASquadThatStuns_StaggersNobody()
    {
        var shooter = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.ArcherStats() with
        {
            Figures = 1,
            Attack = 40,
            Missile = BoardTestData.Crossbow(range: 6, damage: 2),
            StunPercent = 100,
        });
        var target = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50 });
        var match = BoardTestData.Match(new[] { shooter, target }, seed: BoardTestData.SeedWithoutExtremes(2));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        Assert.IsFalse(target.Staggered);
        Assert.IsFalse(events.OfType<SquadStaggered>().Any());
    }

    [TestMethod]
    public void Attack_EffectsOnHit_StacksUpToCapReducesArmourAndSlowsOnlyMountedOrBeast()
    {
        var marker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            Attack = 40,
            Melee = BoardTestData.LightMelee(1),
            MeleeEffects = new[]
            {
                new EffectRule(BoardEffect.Bleed, step: 2, cap: 3, rounds: 2),
                new EffectRule(BoardEffect.Sunder, step: 2, cap: 4, rounds: 2),
                new EffectRule(BoardEffect.Slow, step: 2, cap: 2, rounds: 2),
            },
        });
        var foot = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Armour = 6, Move = 4, StrikeBacks = 0 });
        var horseman = BoardTestData.Piece(3, BoardSide.East, new Hex(5, 5), BoardTestData.Stats() with { Figures = 1, HpPerFigure = 50, Mounted = true, Move = 6, StrikeBacks = 0 });
        var marker2 = BoardTestData.Piece(4, BoardSide.West, new Hex(4, 5), marker.Stats with { Melee = BoardTestData.HeavyMelee(1) });
        var match = BoardTestData.Match(new[] { marker, foot, horseman, marker2 }, seed: BoardTestData.SeedWithoutExtremes(8));

        var footEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));
        var horseEvents = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 4, 3));

        Assert.AreEqual(3, foot.Effects[BoardEffect.Bleed]);
        Assert.AreEqual(4, foot.Effects[BoardEffect.Sunder]);
        Assert.AreEqual(2, foot.Armour);
        Assert.AreEqual(0, foot.Effects[BoardEffect.Slow]);
        Assert.AreEqual(4, foot.Move);
        Assert.IsFalse(footEvents.OfType<EffectGained>().Any(e => e.Effect == BoardEffect.Slow));
        Assert.AreEqual(2, horseman.Effects[BoardEffect.Slow]);
        Assert.AreEqual(4, horseman.Move);
        Assert.IsTrue(horseEvents.OfType<EffectGained>().Any(e => e.Effect == BoardEffect.Slow && e.Value == 2));
    }

    [TestMethod]
    public void Attack_DamageFellsFigures_ReducesLivingFiguresAndRollsFewerDice()
    {
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 2), BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 50,
            Attack = 40,
            Melee = BoardTestData.HeavyMelee(15),
        });
        var wounded = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 2), BoardTestData.Stats() with
        {
            Figures = 4,
            HpPerFigure = 10,
            DicePerFigure = 1,
            Attack = 5,
            StrikeBacks = 1,
        });
        var match = BoardTestData.Match(new[] { attacker, wounded }, seed: BoardTestData.SeedWithoutExtremes(10));

        var events = BoardTestData.MustApply(match, BoardCommand.Attack(BoardSide.West, 1, 2));

        var attack = events.OfType<StrikeRolled>().First(s => s.Kind == StrikeKind.Attack);
        var strikeBack = events.OfType<StrikeRolled>().First(s => s.Kind == StrikeKind.StrikeBack);
        Assert.AreEqual(25, attack.HpAfter);
        Assert.AreEqual(4, attack.FiguresBefore);
        Assert.AreEqual(3, attack.FiguresAfter);
        Assert.AreEqual(3, wounded.LivingFigures);
        Assert.AreEqual(3, wounded.AttackDice);
        Assert.AreEqual(3, strikeBack.Dice.Count);
    }
}
