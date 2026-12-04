using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Shared builders, deterministic seed finders and command helpers for Board Is Set domain tests.</summary>
internal static class BoardTestData
{
    /// <summary>Ground rows of a squad that a wood slows and covers.</summary>
    public static readonly GroundEffect[] SlowWood =
    {
        GroundEffect.None, new GroundEffect { Steps = 2, MissileDefence = 4 }, GroundEffect.None, GroundEffect.None, GroundEffect.None, GroundEffect.None, GroundEffect.None,
    };

    public static PieceWeapon LightMelee(int damage = 5, DamageKind kind = DamageKind.Cut, WeaponFamily family = WeaponFamily.OneHanded, int weaponClassId = -1) =>
        new(family, new DamageRoll(1, 1, damage - 1), 1, kind, repeats: true, minActions: 1, weaponClassId: weaponClassId);

    public static PieceWeapon HeavyMelee(int damage = 8, DamageKind kind = DamageKind.Cut, int weaponClassId = -1) =>
        new(WeaponFamily.TwoHanded, new DamageRoll(1, 1, damage - 1), 1, kind, repeats: false, minActions: 1, weaponClassId: weaponClassId);

    public static PieceWeapon UnarmedMelee(int damage = 2) =>
        new(WeaponFamily.Unarmed, new DamageRoll(1, 1, damage - 1), 1, DamageKind.Blunt, repeats: true, minActions: 1);

    public static PieceWeapon Bow(int range = 6, int damage = 4, int weaponClassId = -1) =>
        new(WeaponFamily.Bow, new DamageRoll(1, 1, damage - 1), range, DamageKind.Pierce, repeats: true, minActions: 1, weaponClassId: weaponClassId);

    public static PieceWeapon Crossbow(int range = 6, int damage = 8, int weaponClassId = -1) =>
        new(WeaponFamily.Crossbow, new DamageRoll(1, 1, damage - 1), range, DamageKind.Pierce, repeats: false, minActions: 2, weaponClassId: weaponClassId);

    public static PieceStats Stats() => new()
    {
        TroopId = "test_foot",
        Name = "Test Foot",
        RoleId = "line",
        Tier = 2,
        Cost = 100,
        Figures = 4,
        HpPerFigure = 10,
        DicePerFigure = 1,
        MaxNerve = 10,
        Attack = 5,
        Defence = 12,
        ShieldDefence = 0,
        Armour = 0,
        Move = 4,
        Melee = LightMelee(5),
        StrikeBacks = 1,
    };

    public static PieceStats ArcherStats() => Stats() with
    {
        TroopId = "test_archer",
        Name = "Test Archer",
        RoleId = "archer",
        Missile = Bow(),
        StrikeBacks = 0,
    };

    public static Piece Piece(int id, BoardSide side, Hex hex, PieceStats? stats = null) =>
        new(id, side, stats ?? Stats(), hex);

    public static BoardMatch Match(
        IEnumerable<Piece> pieces,
        BoardGrid? grid = null,
        IReadOnlyList<Hex>? stones = null,
        BoardRules? rules = null,
        uint seed = 1,
        BoardSide first = BoardSide.West) =>
        new(grid ?? new BoardGrid(16, 9), stones ?? Array.Empty<Hex>(), pieces, rules ?? Rules, seed, first);

    /// <summary>Numbers of the tests' own, so a tuned rules file moves the pace tests and not these.</summary>
    public static readonly BoardRules Rules = new()
    {
        FirstTurnMovePercent = 100,
        FirstScoringRound = 2,
        PointsToWin = 10,
        RoundLimit = 10,
        TrueAimRange = 3,
        ArmyBreakPercent = 0,
    };

    public static List<BoardEvent> Apply(BoardMatch match, BoardCommand command, out BoardRefusal refusal)
    {
        var events = new List<BoardEvent>();
        refusal = match.Apply(command, events);
        return events;
    }

    public static List<BoardEvent> MustApply(BoardMatch match, BoardCommand command)
    {
        var events = Apply(match, command, out var refusal);
        Assert.AreEqual(BoardRefusal.None, refusal, $"Command '{command}' was refused with {refusal}.");
        return events;
    }

    public static List<BoardEvent> EndRound(BoardMatch match)
    {
        var events = new List<BoardEvent>();
        var startRound = match.Round;
        while (!match.IsOver && match.Round == startRound)
            events.AddRange(MustApply(match, BoardCommand.EndTurn(match.ActiveSide)));
        return events;
    }

    public static uint SeedWithoutExtremes(int rollCount) => SeedWithRollsInRange(rollCount, 2, 19);

    public static uint SeedWithRoll(int wantedRoll) => SeedWithRollsInRange(1, wantedRoll, wantedRoll);

    public static uint SeedWithRollsInRange(int rollCount, int minRoll, int maxRoll)
    {
        for (uint seed = 1; seed < uint.MaxValue; seed++)
        {
            var dice = new BoardDice(seed);
            var ok = true;
            for (var i = 0; i < rollCount; i++)
            {
                var roll = dice.Roll(BlowTerms.DiceFaces);
                if (roll < minRoll || roll > maxRoll)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
                return seed;
        }

        throw new InvalidOperationException($"No seed found for {rollCount} rolls in [{minRoll}, {maxRoll}].");
    }
}
