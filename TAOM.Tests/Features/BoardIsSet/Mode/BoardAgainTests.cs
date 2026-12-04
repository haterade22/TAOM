using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The wish for another battle waits for the main menu and starts once; the clock runs at levels the mission knows.</summary>
[TestClass]
public class BoardAgainTests
{
    private readonly List<BoardMatchSetup> _started = new();
    private readonly IBoardGameManagerFactory _factory = Substitute.For<IBoardGameManagerFactory>();

    [TestMethod]
    public void Tick_AfterAWish_StartsOnceWhenTheMenuHasStoodAMoment()
    {
        var again = Again();
        again.Ask(Setup(), Match());

        again.Tick(5f, () => false);
        Assert.AreEqual(0, _started.Count, "the match is still running");
        again.Tick(BoardAgain.MenuSeconds / 2, () => true);
        Assert.AreEqual(0, _started.Count, "the menu has just come up");
        again.Tick(BoardAgain.MenuSeconds, () => true);
        again.Tick(BoardAgain.MenuSeconds, () => true);

        Assert.AreEqual(1, _started.Count);
        Assert.IsFalse(again.IsWanted);
    }

    /// <summary>A frame time that is not a number must not count as the menu having stood its moment, nor stop the clock after it.</summary>
    [TestMethod]
    public void Tick_ATimeThatIsNotANumber_StartsNothingAndTheClockRunsOn()
    {
        var again = Again();
        again.Ask(Setup(), Match());

        again.Tick(float.NaN, () => true);
        Assert.AreEqual(0, _started.Count);
        again.Tick(BoardAgain.MenuSeconds, () => true);

        Assert.AreEqual(1, _started.Count);
    }

    [TestMethod]
    public void Ask_KeepsTheKingdomsAndTheOwnArmy_OnNewGround()
    {
        var again = Again();
        var last = Setup();

        again.Ask(last, Match());
        again.Tick(1f, () => true);

        var next = _started.Single();
        Assert.AreEqual(last.WestCulture, next.WestCulture);
        Assert.AreEqual(last.EastCulture, next.EastCulture);
        Assert.AreEqual(last.Scene, next.Scene);
        Assert.AreEqual("guards,riders", next.WestTroops);
        Assert.AreEqual("", next.EastTroops);
        Assert.AreNotEqual(last.Seed, next.Seed);
    }

    [TestMethod]
    public void Tick_WithoutAWish_NeverLooksForTheMenu()
    {
        Again().Tick(1f, () => throw new AssertFailedException("asked for the menu"));
    }

    [TestMethod]
    public void Pace_IsAlwaysALevelTheMissionKnows()
    {
        foreach (var chosen in new[] { 1, 2, 4, 10 })
            foreach (var enemysTurn in new[] { false, true })
                foreach (var held in new[] { false, true })
                {
                    var pace = BoardPace.Of(chosen, enemysTurn, held);
                    Assert.IsTrue(FordsGameSpeed.IsLevel(pace) && pace >= chosen, $"{chosen} {enemysTurn} {held}: {pace}");
                }

        Assert.AreEqual(2, BoardPace.Of(1, enemysTurn: true, held: false));
        Assert.AreEqual(4, BoardPace.Of(1, enemysTurn: false, held: true));
    }

    private BoardAgain Again()
    {
        _factory.Start(Arg.Do<BoardMatchSetup>(_started.Add)).Returns(true);
        var logger = Substitute.For<IModLogger>();
        return new BoardAgain(new BoardSetupPrompt(null!, Substitute.For<IBoardMenuAdapter>(), _factory, logger), logger);
    }

    private static BoardMatchSetup Setup() => new("field", "gondor", "mordor", BoardAiLevel.Captain, 7, EastTroops: "named_for_a_picture");

    private static BoardMatch Match() => BoardTestData.Match(new[]
    {
        BoardTestData.Piece(0, BoardSide.West, new Hex(1, 2), BoardTestData.Stats() with { TroopId = "guards" }),
        BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4), BoardTestData.Stats() with { TroopId = "riders" }),
        BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4)),
    });
}
