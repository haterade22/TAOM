using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>One kind of ground is not the same for two squads: each reads its own row for the steps, the attack, the defence and the charge.</summary>
[TestClass]
public class GroundEffectTests
{
    private static readonly Hex AttackerHex = new(4, 2);
    private static readonly Hex TargetHex = new(5, 2);

    private static PieceStats With(PieceStats stats, HexKind kind, GroundEffect effect)
    {
        var rows = GroundEffect.Common.ToArray();
        rows[(int)kind] = effect;
        return stats with { Ground = rows };
    }

    private static BlowTerms Blow(PieceStats attacker, PieceStats target, HexKind under, HexKind targetKind, Hex? began = null)
    {
        var grid = new BoardGrid(10, 5, new Dictionary<Hex, HexKind> { [AttackerHex] = under, [TargetHex] = targetKind });
        var own = BoardTestData.Piece(1, BoardSide.West, AttackerHex, attacker);
        own.TurnStart = began ?? AttackerHex;
        var theirs = BoardTestData.Piece(2, BoardSide.East, TargetHex, target);
        return BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { own, theirs }, own, theirs, AttackerHex, StrikeKind.Attack);
    }

    [TestMethod]
    public void Move_TheSameHex_CostsEachSquadTheStepsOfItsOwnRow()
    {
        var soft = new Hex(2, 2);
        var grid = new BoardGrid(6, 5, new Dictionary<Hex, HexKind> { [soft] = HexKind.Marsh });
        var slow = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 2), With(BoardTestData.Stats(), HexKind.Marsh, new GroundEffect { Steps = 3 }));
        var quick = BoardTestData.Piece(2, BoardSide.West, new Hex(1, 2), With(BoardTestData.Stats(), HexKind.Marsh, GroundEffect.None));

        Assert.AreEqual(3, MoveMap.For(grid, new[] { slow }, slow, 3).CostTo(soft));
        Assert.AreEqual(1, MoveMap.For(grid, new[] { quick }, quick, 3).CostTo(soft));
    }

    [TestMethod]
    public void Terms_AttackerOnItsGround_AddsTheAttackOfItsRowAndNotOfTheTargets()
    {
        var plain = BoardTestData.Stats();
        var better = With(plain, HexKind.Grass, new GroundEffect { MeleeAttack = 3, MissileAttack = 7 });

        var without = Blow(plain, better, HexKind.Grass, HexKind.Grass);
        var with = Blow(better, plain, HexKind.Grass, HexKind.Open);

        Assert.AreEqual(plain.Attack, without.Bonus);
        Assert.AreEqual(plain.Attack + 3, with.Bonus);
    }

    [TestMethod]
    public void Terms_TargetOnItsGround_AddsTheDefenceAgainstThatKindOfBlow()
    {
        var plain = BoardTestData.Stats();
        var held = With(plain, HexKind.Stony, new GroundEffect { MeleeDefence = 3, MissileDefence = -2 });
        var archer = BoardTestData.ArcherStats();

        var melee = Blow(plain, held, HexKind.Open, HexKind.Stony);
        var grid = new BoardGrid(10, 5, new Dictionary<Hex, HexKind> { [TargetHex] = HexKind.Stony });
        var shooter = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 2), archer);
        var target = BoardTestData.Piece(2, BoardSide.East, TargetHex, held);
        var shot = BlowReckoner.Terms(BoardTestData.Rules, grid, new[] { shooter, target }, shooter, target, shooter.Hex, StrikeKind.Attack);

        Assert.AreEqual(held.Defence + 3, melee.Defence);
        Assert.AreEqual(held.Defence - 2, shot.Defence);
    }

    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    public void Terms_Charge_IsLostOnAndIntoGroundThatStopsIt(bool fromWood, bool intoWood, bool charged)
    {
        var rider = With(BoardTestData.Stats() with { ChargePercent = 40 }, HexKind.Wood, new GroundEffect { Steps = 3, StopsCharge = true });

        var blow = Blow(rider, BoardTestData.Stats(), fromWood ? HexKind.Wood : HexKind.Open, intoWood ? HexKind.Wood : HexKind.Open, new Hex(0, 2));

        Assert.AreEqual(charged, blow.Charged);
    }

    [TestMethod]
    public void Bare_AMixedBoard_KeepsOnlyWhatStopsTheWay()
    {
        var grid = new BoardGrid(6, 4, new Dictionary<Hex, HexKind> { [new Hex(1, 1)] = HexKind.Wood, [new Hex(2, 2)] = HexKind.Blocked });

        var bare = grid.Bare();

        Assert.AreEqual(HexKind.Open, bare.KindAt(new Hex(1, 1)));
        Assert.AreEqual(HexKind.Blocked, bare.KindAt(new Hex(2, 2)));
    }
}
