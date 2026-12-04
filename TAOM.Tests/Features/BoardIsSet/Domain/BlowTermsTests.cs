using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Dice outcome borders, wound calculation order and minimum, and combat term modifiers.</summary>
[TestClass]
public class BlowTermsTests
{
    private static BlowTerms BaseTerms(int bonus = 5, int defence = 15, int shieldDefence = 3, int parryMargin = 6) => new()
    {
        Bonus = bonus,
        Defence = defence,
        ShieldDefence = shieldDefence,
        ParryMargin = parryMargin,
        Damage = new DamageRoll(1, 6, 0),
    };

    [TestMethod]
    public void Judge_NaturalTwenty_IsCriticalRegardlessOfDefence()
    {
        var terms = BaseTerms(bonus: 0, defence: 99);

        var outcome = terms.Judge(20);

        Assert.AreEqual(BlowOutcome.Critical, outcome);
    }

    [TestMethod]
    public void Judge_NaturalOne_AlwaysMissesRegardlessOfBonus()
    {
        var terms = BaseTerms(bonus: 99, defence: 1, shieldDefence: 5, parryMargin: 6);

        var outcome = terms.Judge(1);

        Assert.AreEqual(BlowOutcome.Miss, outcome);
    }

    [TestMethod]
    public void Judge_RollAtDefenceBorder_HitsAtExactDefenceAndNotOneBelow()
    {
        var terms = BaseTerms(bonus: 5, defence: 15, shieldDefence: 0, parryMargin: 0);

        var atDefence = terms.Judge(10);
        var belowDefence = terms.Judge(9);

        Assert.AreEqual(BlowOutcome.Hit, atDefence);
        Assert.AreEqual(BlowOutcome.Miss, belowDefence);
    }

    [TestMethod]
    public void Judge_RollAtShieldBlockBorder_BlocksUpToShieldDefenceAndNotPast()
    {
        var terms = BaseTerms(bonus: 5, defence: 15, shieldDefence: 3, parryMargin: 6);

        var missedByOne = terms.Judge(9);
        var missedByShieldDefence = terms.Judge(7);
        var missedPastShieldDefence = terms.Judge(6);

        Assert.AreEqual(BlowOutcome.ShieldBlock, missedByOne);
        Assert.AreEqual(BlowOutcome.ShieldBlock, missedByShieldDefence);
        Assert.AreEqual(BlowOutcome.Parry, missedPastShieldDefence);
    }

    [TestMethod]
    public void Judge_ZeroShieldDefence_NeverProducesShieldBlock()
    {
        var terms = BaseTerms(bonus: 5, defence: 15, shieldDefence: 0, parryMargin: 6);

        var missedByOne = terms.Judge(9);

        Assert.AreEqual(BlowOutcome.Parry, missedByOne);
    }

    [TestMethod]
    public void Judge_RollAtParryBorder_ParriesUnderSixAndMissesAtSix()
    {
        var terms = BaseTerms(bonus: 5, defence: 15, shieldDefence: 0, parryMargin: 6);

        var missedByFive = terms.Judge(5);
        var missedBySix = terms.Judge(4);

        Assert.AreEqual(BlowOutcome.Parry, missedByFive);
        Assert.AreEqual(BlowOutcome.Miss, missedBySix);
    }

    [TestMethod]
    public void Judge_ZeroParryMargin_MissesWhereParryWouldHaveHappened()
    {
        var terms = BaseTerms(bonus: 5, defence: 15, shieldDefence: 0, parryMargin: 0);

        var missedByOne = terms.Judge(9);

        Assert.AreEqual(BlowOutcome.Miss, missedByOne);
    }

    [TestMethod]
    public void Terms_ParryMargin_ZeroForMissilesStaggeredOrUnarmedTarget()
    {
        var grid = new BoardGrid(10, 5);
        var melee = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var archer = BoardTestData.Piece(2, BoardSide.West, new Hex(0, 2), BoardTestData.ArcherStats());
        var armed = BoardTestData.Piece(3, BoardSide.East, new Hex(3, 2));
        var staggered = BoardTestData.Piece(4, BoardSide.East, new Hex(3, 2));
        staggered.Staggered = true;
        var unarmed = BoardTestData.Piece(5, BoardSide.East, new Hex(3, 2), BoardTestData.Stats() with { Melee = BoardTestData.UnarmedMelee() });

        var normalTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { melee, armed }, melee, armed, melee.Hex, StrikeKind.Attack);
        var missileTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { archer, armed }, archer, armed, archer.Hex, StrikeKind.Attack);
        var staggeredTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { melee, staggered }, melee, staggered, melee.Hex, StrikeKind.Attack);
        var unarmedTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { melee, unarmed }, melee, unarmed, melee.Hex, StrikeKind.Attack);

        Assert.AreEqual(BoardTestData.Rules.ParryMargin, normalTerms.ParryMargin);
        Assert.AreEqual(0, missileTerms.ParryMargin);
        Assert.AreEqual(0, staggeredTerms.ParryMargin);
        Assert.AreEqual(0, unarmedTerms.ParryMargin);
    }

    [TestMethod]
    public void Wound_AttackThenArmourThenResistance_AppliesInSequentialOrder()
    {
        var attackThenArmour = new BlowTerms { DamagePercent = 50, ArmourPercent = 50, ResistPercent = 50 };
        var armourThenResist = new BlowTerms { DamagePercent = 0, ArmourPercent = 15, ResistPercent = 50 };

        var first = attackThenArmour.Wound(5);
        var second = armourThenResist.Wound(10);

        Assert.AreEqual(2, first);
        Assert.AreEqual(5, second);
    }

    [TestMethod]
    public void Wound_HeavyReductionOrZeroRoll_HasMinimumOfOne()
    {
        var terms = new BlowTerms { DamagePercent = 0, ArmourPercent = 50, ResistPercent = 100 };

        var reduced = terms.Wound(10);
        var zeroRoll = new BlowTerms().Wound(0);

        Assert.AreEqual(1, reduced);
        Assert.AreEqual(1, zeroRoll);
    }

    [TestMethod]
    public void Terms_ArmourCapAndPiercing_ClampsAtFiftyPercentBeforePiercing()
    {
        var grid = new BoardGrid(8, 5);
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { ArmourPiercePercent = 40 });
        var cappedTarget = BoardTestData.Piece(2, BoardSide.East, new Hex(3, 2), BoardTestData.Stats() with { Armour = 14 });
        var plainAttacker = BoardTestData.Piece(3, BoardSide.West, new Hex(2, 2));

        var uncappedPierce = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { plainAttacker, cappedTarget }, plainAttacker, cappedTarget, plainAttacker.Hex, StrikeKind.Attack);
        var pierced = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { attacker, cappedTarget }, attacker, cappedTarget, attacker.Hex, StrikeKind.Attack);

        Assert.AreEqual(50, uncappedPierce.ArmourPercent);
        Assert.AreEqual(30, pierced.ArmourPercent);
    }

    [TestMethod]
    public void Terms_MissileRangePenaltyAndCover_ApplyBeyondTwoHexesAndInTheWood()
    {
        var targetHex = new Hex(6, 2);
        var grid = new BoardGrid(10, 5, new Dictionary<Hex, HexKind> { [targetHex] = HexKind.Wood });
        var archer = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), BoardTestData.ArcherStats() with { Attack = 8 });
        var melee = BoardTestData.Piece(2, BoardSide.West, new Hex(5, 2), BoardTestData.Stats() with { Attack = 8 });
        var target = BoardTestData.Piece(3, BoardSide.East, targetHex, BoardTestData.Stats() with { Defence = 12, Ground = BoardTestData.SlowWood });

        var shotAtFive = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { archer, target }, archer, target, archer.Hex, StrikeKind.Attack);
        var shotAtThree = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { archer, target }, archer, target, new Hex(3, 2), StrikeKind.Attack);
        var meleeOnRough = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { melee, target }, melee, target, melee.Hex, StrikeKind.Attack);

        Assert.AreEqual(6, shotAtFive.Bonus);
        Assert.AreEqual(8, shotAtThree.Bonus);
        Assert.AreEqual(16, shotAtFive.Defence);
        Assert.AreEqual(12, meleeOnRough.Defence, "cover is against missiles alone");
    }

    [TestMethod]
    public void Terms_ShakenAtHalfNerve_ReducesAttackUnlessHoldNerve()
    {
        var grid = new BoardGrid(8, 5);
        var shaken = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Attack = 8, MaxNerve = 10 });
        shaken.Nerve = 5;
        var steady = BoardTestData.Piece(2, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Attack = 8, MaxNerve = 10 });
        steady.Nerve = 6;
        var fearless = BoardTestData.Piece(3, BoardSide.West, new Hex(2, 2), BoardTestData.Stats() with { Attack = 8, MaxNerve = 10, HoldsNerve = true });
        fearless.Nerve = 1;
        var target = BoardTestData.Piece(4, BoardSide.East, new Hex(3, 2));

        var shakenTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { shaken, target }, shaken, target, shaken.Hex, StrikeKind.Attack);
        var steadyTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { steady, target }, steady, target, steady.Hex, StrikeKind.Attack);
        var fearlessTerms = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { fearless, target }, fearless, target, fearless.Hex, StrikeKind.Attack);

        Assert.AreEqual(6, shakenTerms.Bonus);
        Assert.AreEqual(8, steadyTerms.Bonus);
        Assert.AreEqual(8, fearlessTerms.Bonus);
    }

    [TestMethod]
    public void Terms_BattleLine_AddsOneDefenceBesideFriendlyFootOnly()
    {
        var grid = new BoardGrid(8, 5);
        var attacker = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2));
        var line = BoardTestData.Piece(2, BoardSide.East, new Hex(3, 2), BoardTestData.Stats() with { Defence = 12, HoldsLine = true });
        var footFriend = BoardTestData.Piece(3, BoardSide.East, new Hex(4, 2));
        var mountedFriend = BoardTestData.Piece(4, BoardSide.East, new Hex(4, 2), BoardTestData.Stats() with { Mounted = true });
        var beastFriend = BoardTestData.Piece(5, BoardSide.East, new Hex(4, 2), BoardTestData.Stats() with { Beast = true });

        var withFoot = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { attacker, line, footFriend }, attacker, line, attacker.Hex, StrikeKind.Attack);
        var withMounted = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { attacker, line, mountedFriend }, attacker, line, attacker.Hex, StrikeKind.Attack);
        var withBeast = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { attacker, line, beastFriend }, attacker, line, attacker.Hex, StrikeKind.Attack);

        Assert.AreEqual(13, withFoot.Defence);
        Assert.AreEqual(12, withMounted.Defence);
        Assert.AreEqual(12, withBeast.Defence);
    }
}
