using System;
using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Adds up the terms of a strike from two squads, the ground between them and the friends around (docs/features/the-board-is-set/rules.md).</summary>
internal static class BlowReckoner
{
    /// <summary>The weapon a squad uses at a distance: hand to hand beside the enemy, else its missiles; null when neither reaches.</summary>
    public static PieceWeapon? WeaponAt(PieceStats stats, int distance)
    {
        if (distance < 1)
            return null;
        if (distance <= stats.Melee.Range)
            return stats.Melee;
        return stats.Missile != null && distance <= stats.Missile.Range ? stats.Missile : null;
    }

    /// <summary>The action points a move of <paramref name="steps"/> takes: none, one up to half a full move, two beyond.</summary>
    public static int ActionsForMove(int steps, int fullMove) => steps <= 0 ? 0 : steps * 2 <= fullMove + 1 ? 1 : 2;

    /// <summary>Half the nerve or less, unless the squad never wavers: it strikes worse, and its plate shows it.</summary>
    public static bool IsShaken(PieceStats stats, int nerve) => !stats.HoldsNerve && nerve * 2 <= stats.MaxNerve;

    public static int ActionsLeft(BoardRules rules, Piece piece, int stepsWalked) =>
        piece.Done ? 0 : Math.Max(0, rules.Actions - (piece.BeganStaggered ? 1 : 0) - ActionsForMove(stepsWalked, piece.Move));

    /// <summary>Whether the squad could strike the target from <paramref name="from"/> with <paramref name="actions"/> points left.</summary>
    public static BoardRefusal CanStrike(BoardGrid grid, IReadOnlyList<Piece> pieces, Piece attacker, Piece target, Hex from, int actions)
    {
        var weapon = WeaponAt(attacker.Stats, from.DistanceTo(target.Hex));
        if (weapon == null)
            return BoardRefusal.OutOfRange;
        if (weapon.StrikesWith(actions) == 0)
            return BoardRefusal.NotEnoughActions;
        if (weapon == attacker.Stats.Missile && IsPressed(pieces, attacker, from))
            return BoardRefusal.Pressed;
        return grid.HasLineOfSight(from, target.Hex) ? BoardRefusal.None : BoardRefusal.NoLineOfSight;
    }

    /// <summary>The terms of one strike from <paramref name="from"/>; <paramref name="under"/> is the attacker's ground when it is not the ground of that hex.</summary>
    public static BlowTerms Terms(
        BoardRules rules, BoardGrid grid, IReadOnlyList<Piece> pieces, Piece attacker, Piece target, Hex from, StrikeKind kind, HexKind? under = null)
    {
        var own = attacker.Stats;
        var distance = from.DistanceTo(target.Hex);
        var weapon = WeaponAt(own, distance) ?? own.Melee;
        var missile = weapon == own.Missile;
        var ground = own.On(under ?? grid.KindAt(from));
        var targetKind = grid.KindAt(target.Hex);
        var targetGround = target.Stats.On(targetKind);
        var flank = !missile && kind == StrikeKind.Attack && !target.Faces(from);
        var charged = !missile && kind == StrikeKind.Attack && own.ChargePercent > 0 && attacker.TurnStart.DistanceTo(from) >= rules.ChargeHexes
            && !ground.StopsCharge && !own.On(targetKind).StopsCharge;
        var shaken = IsShaken(own, attacker.Nerve);
        return new BlowTerms
        {
            Missile = missile,
            Charged = charged,
            Flank = flank,
            Bonus = own.Attack + (flank ? rules.FlankAttack : 0) - (shaken ? rules.ShakenAttack : 0)
                - (kind == StrikeKind.Watch && !own.SetsSpear ? rules.WatchAttack : 0)
                + (missile ? own.MissileAttack + ground.MissileAttack - Math.Max(0, distance - rules.TrueAimRange) : ground.MeleeAttack),
            Defence = target.Defence + (target.Guarding ? rules.GuardDefence : 0) + (StandsInLine(pieces, target) ? rules.LineDefence : 0)
                + (missile ? targetGround.MissileDefence : targetGround.MeleeDefence),
            Damage = weapon.Damage,
            DamagePercent = AttackPercent(own, target.Stats, weapon, missile, charged, kind),
            ArmourPercent = ArmourPercent(rules, own, target),
            ResistPercent = Math.Min(100, target.Stats.ResistPercent(weapon.Kind) + (missile ? target.Stats.ResistMissilePercent : 0)),
            WardPercent = missile && !target.ShieldLost ? target.Stats.WardPercent : 0,
            ShieldDefence = target.ShieldDefence,
            ParryMargin = missile || target.Staggered || target.Stats.Melee.Family == WeaponFamily.Unarmed ? 0 : rules.ParryMargin,
        };
    }

    public static bool IsPressed(IReadOnlyList<Piece> pieces, Piece shooter, Hex from)
    {
        foreach (var piece in pieces)
            if (piece.Side != shooter.Side && MoveMap.HoldsGround(piece) && piece.Hex.IsBeside(from))
                return true;
        return false;
    }

    private static bool StandsInLine(IReadOnlyList<Piece> pieces, Piece piece)
    {
        if (!piece.Stats.HoldsLine)
            return false;

        foreach (var friend in pieces)
            if (friend.OnBoard && friend.Side == piece.Side && friend.Id != piece.Id && !friend.Stats.Mounted && !friend.Stats.Beast && friend.Hex.IsBeside(piece.Hex))
                return true;
        return false;
    }

    private static int AttackPercent(PieceStats own, PieceStats target, PieceWeapon weapon, bool missile, bool charged, StrikeKind kind)
    {
        var percent = missile ? own.MissilePercent : own.MeleePercent;
        percent += Math.Max(target.Mounted ? own.VersusMountedPercent : 0, target.Beast ? own.VersusBeastPercent : 0);
        if (own.VersusRacePercent.TryGetValue(target.RaceId, out var race))
            percent += race;
        if (target.WeakToClassPercent.TryGetValue(weapon.WeaponClassId, out var weak))
            percent += weak;
        if (charged)
            percent += own.ChargePercent;
        return kind == StrikeKind.SetSpear || (kind == StrikeKind.Watch && own.SetsSpear) ? percent + own.SetSpearPercent : percent;
    }

    private static int ArmourPercent(BoardRules rules, PieceStats own, Piece target)
    {
        var armour = Math.Min(rules.ArmourPercentMax, target.Armour * rules.ArmourPercent);
        return Percent.Of(armour, 100 - Math.Min(100, own.ArmourPiercePercent));
    }
}
