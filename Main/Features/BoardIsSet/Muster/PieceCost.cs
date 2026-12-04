using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// What a squad costs, measured on the board's own arithmetic: how hard it strikes a plain squad of the middle tier and how long it stands against one, as a share of
/// what that plain squad does against itself, which costs 100. A change in the rules or in a role then moves the prices with it.
/// </summary>
internal static class PieceCost
{
    private const int PlainCost = 100;
    private const double PerHexOfMove = 0.03;
    private const double PerHexOfRange = 0.12;
    private const int PlainMove = 3;

    private const double RiderShare = 0.87;

    /// <summary>
    /// What the arithmetic does not see: how well a role uses its strength on a whole board. Each share was corrected by what the squads of the role won and lost, over 3,840 matches of the computer player at a time,
    /// until it stood still. Measure them again after a change of the rules, the ground or the computer player.
    /// </summary>
    private static readonly Dictionary<string, double> RoleShare = new()
    {
        ["beast_rider"] = 0.90,
        ["bowman"] = 1.12,
        ["crossbowman"] = 1.35,
        ["horse_archer"] = 0.67,
        ["hybrid_archer"] = 1.25,
        ["outrider"] = 0.85,
        ["shieldbearer"] = 1.06,
        ["shock"] = 0.88,
        ["shock_cavalry"] = 0.93,
        ["skirmisher"] = 1.35,
        ["spear"] = 0.93,
    };

    private static readonly PieceStats Plain = new()
    {
        TroopId = "plain",
        Tier = 5,
        Figures = 5,
        HpPerFigure = 13,
        MaxNerve = 10,
        Attack = 8,
        Defence = 18,
        ShieldDefence = 1,
        Armour = 4,
        Move = PlainMove,
        StrikeBacks = 1,
        Melee = new PieceWeapon(WeaponFamily.OneHanded, new DamageRoll(1, 6, 2), 1, DamageKind.Cut),
    };

    /// <summary>
    /// What no squad's own sum sees: how a kingdom's whole army fares. Fast armies choose their fights, and the worth of that goes to the other squads of the army, so no share of a role
    /// or a stat can carry it. Each share was corrected by half of what the kingdom's squads won and lost, in rounds of 3,900 matches in which every kingdom met every other, and is the
    /// mean of the last three rounds. A kingdom not listed pays 1. Measure them again with the role shares: the test Balance_EveryKingdom_WinsThirtyFiveToSixtyFivePercent prints each
    /// kingdom's worth; multiply its share by 1 + worth / 2 and run it again until the worths stand still.
    /// </summary>
    private static readonly Dictionary<string, double> KingdomShare = new()
    {
        ["anduinvale"] = 0.92,
        ["angaladh"] = 0.94,
        ["aserai"] = 1.03,
        ["cardolan"] = 0.97,
        ["dolguldur"] = 1.04,
        ["dorwinion"] = 0.97,
        ["empire"] = 1.04,
        ["eredluin"] = 0.90,
        ["goblin"] = 1.11,
        ["gundabad"] = 1.06,
        ["khuzait"] = 1.02,
        ["lindon"] = 0.97,
        ["lothlorien"] = 1.04,
        ["mirkwood"] = 0.97,
        ["mordor"] = 1.05,
        ["rhudaur"] = 0.97,
        ["rivendell"] = 1.01,
        ["shaghana"] = 0.99,
        ["southrhovanion"] = 1.04,
        ["sturgia"] = 0.99,
        ["umbar"] = 0.95,
        ["vlandia"] = 1.04,
    };

    private static readonly double PlainStrength = Strength(Plain);

    /// <summary>The price of a squad; <paramref name="kingdom"/> is the culture id of its troop.</summary>
    public static int Of(PieceStats stats, string kingdom = "")
    {
        var mobility = 1.0 + PerHexOfMove * (stats.Move - PlainMove);
        var reach = 1.0 + PerHexOfRange * ((stats.Missile?.Range ?? 1) - 1);
        var rider = stats.Mounted && stats.Missile == null ? RiderShare : 1.0;
        var role = RoleShare.TryGetValue(stats.RoleId, out var share) ? share : 1.0;
        var realm = KingdomShare.TryGetValue(kingdom, out var part) ? part : 1.0;
        return Math.Max(10, (int)Math.Round(PlainCost * Strength(stats) / PlainStrength * mobility * reach * rider * role * realm / 5.0) * 5);
    }

    private static double Strength(PieceStats stats)
    {
        var dealt = Dealt(stats, stats.Melee, 1);
        if (stats.Missile != null)
            dealt = Math.Max(dealt, Dealt(stats, stats.Missile, Math.Max(2, stats.Missile.Range / 2 + 1)));
        dealt *= 1.0 + 0.1 * stats.StrikeBacks;
        var taken = Dealt(Plain, Plain.Melee, 1, stats);
        return Math.Sqrt(dealt * stats.MaxHp / taken);
    }

    private static double Dealt(PieceStats own, PieceWeapon weapon, int distance) => Dealt(own, weapon, distance, Plain);

    /// <summary>The wound of an average turn: one with all three action points and one after a full move, with the charge where there is one.</summary>
    private static double Dealt(PieceStats own, PieceWeapon weapon, int distance, PieceStats against)
    {
        var rules = BoardRules.Default;
        var grid = new BoardGrid(distance + 8, 1);
        var attacker = new Piece(0, BoardSide.West, own, new Hex(4, 0));
        var target = new Piece(1, BoardSide.East, against, new Hex(4 + distance, 0));
        var pieces = new List<Piece> { attacker, target };
        var standing = Wound(rules, grid, pieces, attacker, target) * weapon.StrikesWith(rules.Actions);
        attacker.TurnStart = new Hex(4 - Math.Min(4, rules.ChargeHexes), 0);
        var arriving = Wound(rules, grid, pieces, attacker, target) * weapon.StrikesWith(rules.Actions - 2);
        return Math.Max(0.1, (standing + 2 * arriving) / 3.0);
    }

    private static double Wound(BoardRules rules, BoardGrid grid, List<Piece> pieces, Piece attacker, Piece target)
    {
        var terms = BlowReckoner.Terms(rules, grid, pieces, attacker, target, attacker.Hex, StrikeKind.Attack);
        return StrikeOdds.Of(terms, attacker.AttackDice, target.Hp).AverageWound;
    }
}
