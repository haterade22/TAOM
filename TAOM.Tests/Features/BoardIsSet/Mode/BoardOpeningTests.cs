using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The start of a match: no place or no army opens nothing and says why; named troops are taken as named; the seed decides the side that begins.</summary>
[TestClass]
public class BoardOpeningTests
{
    private static readonly BoardMap Field = new("field", "Field", Reach: 0f);

    private IBoardRosters _rosters = null!;
    private IModLogger _logger = null!;

    [TestInitialize]
    public void SetUp()
    {
        _rosters = Substitute.For<IBoardRosters>();
        _rosters.Draft(Arg.Any<string>(), Arg.Any<BoardDice>()).Returns(Army("drafted"));
        _rosters.Named(Arg.Any<string>(), Arg.Any<string>()).Returns(Army("named"));
        _logger = Substitute.For<IModLogger>();
    }

    [TestMethod]
    public void Open_AFieldWithNoGroundToStandOn_OpensNothingAndSaysWhy()
    {
        var opening = BoardOpening.Open(Setup(1u), Field, new Ground(_ => null), _rosters, _logger);

        Assert.IsNull(opening);
        _logger.Received(1).LogError(Arg.Is<string>(line => line.Contains("field has no ground for a board")));
        _rosters.DidNotReceiveWithAnyArgs().Draft(default!, default!);
    }

    [TestMethod]
    public void Open_AKingdomWithNoArmy_OpensNothingAndNamesIt()
    {
        _rosters.Draft("east", Arg.Any<BoardDice>()).Returns(Array.Empty<PieceStats>());

        var opening = BoardOpening.Open(Setup(1u), Field, new Ground(_ => 0f), _rosters, _logger);

        Assert.IsNull(opening);
        _logger.Received(1).LogError(Arg.Is<string>(line => line.Contains("no army for east")));
    }

    [TestMethod]
    public void Open_PlaceWithTooFewFreeDeployHexes_OpensNothingAndLogsError()
    {
        // A 24 m disk around (0, 0) keeps 100 of 144 hexes open at every turn (accepted by BoardGroundFinder) while blocking every deploy hex (all >= 25 m from centre).
        var ground = new Ground(p => p.X * p.X + p.Y * p.Y < 24f * 24f ? 0f : (float?)null);

        var opening = BoardOpening.Open(Setup(1u), Field, ground, _rosters, _logger);

        Assert.IsNull(opening);
        _logger.Received(1).LogError("[BoardIsSet] field: the board's place leaves the West side 0 free hexes for 2 squads; the match cannot start");
    }

    [TestMethod]
    public void Open_TroopsNamedForOneSide_TakesThoseAndDraftsOnlyTheOther()
    {
        var opening = BoardOpening.Open(Setup(1u) with { WestTroops = "a,b" }, Field, new Ground(_ => 0f), _rosters, _logger);

        Assert.IsNotNull(opening);
        _rosters.Received(1).Named("west", "a,b");
        _rosters.DidNotReceive().Draft("west", Arg.Any<BoardDice>());
        _rosters.Received(1).Draft("east", Arg.Any<BoardDice>());
        Assert.IsTrue(opening.Value.Match.On(BoardSide.West).All(p => p.Stats.TroopId.StartsWith("named")));
        Assert.IsTrue(opening.Value.Match.On(BoardSide.East).All(p => p.Stats.TroopId.StartsWith("drafted")));
        _logger.DidNotReceiveWithAnyArgs().LogError(default!);
    }

    [TestMethod]
    public void Open_TheSameSeed_BeginsWithTheSameSide_AndSomeSeedsBeginWithEach()
    {
        var first = new List<BoardSide>();
        for (var seed = 1u; seed <= 24u; seed++)
        {
            var side = BoardOpening.Open(Setup(seed), Field, new Ground(_ => 0f), _rosters, _logger)!.Value.Match.FirstSide;
            Assert.AreEqual(side, BoardOpening.Open(Setup(seed), Field, new Ground(_ => 0f), _rosters, _logger)!.Value.Match.FirstSide, $"seed {seed}");
            first.Add(side);
        }

        CollectionAssert.Contains(first, BoardSide.West);
        CollectionAssert.Contains(first, BoardSide.East);
    }

    private static BoardMatchSetup Setup(uint seed) => new("field", "west", "east", BoardAiLevel.Captain, seed);

    private static IReadOnlyList<PieceStats> Army(string name) =>
        new[] { BoardTestData.Stats() with { TroopId = name + "_1" }, BoardTestData.Stats() with { TroopId = name + "_2" } };

    private sealed class Ground : IBoardGroundAdapter
    {
        private readonly Func<GroundPoint, float?> _height;

        public Ground(Func<GroundPoint, float?> height) => _height = height;

        public GroundPoint Middle() => new(0f, 0f);

        public float? StandingHeightAt(GroundPoint point) => _height(point);
    }
}
