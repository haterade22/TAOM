using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// The start of a match from what the player chose: the place of the board on the field, the two armies, the ground and the side that begins. The two drafts and the first
/// side draw from one seeded dice in that order, so a seed opens the same match each time. When the field has no place or a kingdom no army, it logs why and opens nothing.
/// </summary>
internal static class BoardOpening
{
    internal const float HexWidth = 4f;
    internal const float SearchStep = 20f;

    internal static (BoardMatch Match, BoardPlace Place)? Open(BoardMatchSetup setup, BoardMap map, IBoardGroundAdapter ground, IBoardRosters rosters, IModLogger logger)
    {
        var rules = BoardRules.Default;
        var place = new BoardGroundFinder(rules.BoardWidth, rules.BoardHeight, HexWidth).Find(ground, ground.Middle(), map.Reach, SearchStep, map.Turned);
        if (place == null)
        {
            logger.LogError($"[BoardIsSet] {map.Scene} has no ground for a board within {map.Reach:F0} m of its middle");
            return null;
        }

        var dice = new BoardDice(setup.Seed);
        var west = Army(rosters, setup.WestCulture, setup.WestTroops, dice);
        var east = Army(rosters, setup.EastCulture, setup.EastTroops, dice);
        if (west.Count == 0 || east.Count == 0)
        {
            logger.LogError($"[BoardIsSet] no army for {(west.Count == 0 ? setup.WestCulture : setup.EastCulture)}; the match cannot start");
            return null;
        }

        var grid = new BoardGrid(rules.BoardWidth, rules.BoardHeight, BoardScatter.Lay(rules, BoardSetup.Stones(rules), setup.Seed, BoardGroundFinder.BlockedHexes(ground, place.Geometry)));
        foreach (var (side, army) in new[] { (BoardSide.West, west), (BoardSide.East, east) })
        {
            var free = BoardSetup.FreeDeployHexes(rules, side, grid);
            if (free < army.Count)
            {
                logger.LogError($"[BoardIsSet] {map.Scene}: the board's place leaves the {side} side {free} free hexes for {army.Count} squads; the match cannot start");
                return null;
            }
        }

        return (BoardSetup.Create(rules, west, east, grid, setup.Seed, dice.Roll(2) == 1 ? BoardSide.West : BoardSide.East), place);
    }

    private static IReadOnlyList<PieceStats> Army(IBoardRosters rosters, string cultureId, string troopIds, BoardDice dice) =>
        troopIds.Length > 0 ? rosters.Named(cultureId, troopIds) : rosters.Draft(cultureId, dice);
}
