using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Adapters;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Event playback on the field: walking hex by hex, late placement, closing and opening ranks, missiles, ordering, idle state and bad time steps.</summary>
[TestClass]
public class BoardPlaybackTests
{
    [TestMethod]
    public void Tick_WalkAlongMultiHexPath_GivesOneOrderPerHexAndHaltsOnlyAtLast()
    {
        var stage = new RecordingStage { Arrived = (_, _) => true };
        var shown = new List<BoardEvent>();
        var playback = new BoardPlayback(stage, shown.Add);
        var path = new[] { new Hex(1, 2), new Hex(2, 2), new Hex(3, 2), new Hex(4, 2) };
        var moved = new SquadMoved(1, path, 5);

        playback.Add(new BoardEvent[] { moved });
        playback.Tick(0.1f);

        Assert.IsTrue(playback.IsIdle);
        Assert.AreEqual(0, playback.Placed);
        Assert.AreEqual(0, stage.Placements.Count);
        Assert.AreEqual(3, stage.Walks.Count);
        Assert.AreEqual((1, new Hex(2, 2), 0, false), stage.Walks[0]);
        Assert.AreEqual((1, new Hex(3, 2), 0, false), stage.Walks[1]);
        Assert.AreEqual((1, new Hex(4, 2), 5, true), stage.Walks[2]);
    }

    [TestMethod]
    public void Tick_ASquadThatBreaksInAFight_IsNotCalledBackFromItsFlight()
    {
        var stage = new RecordingStage { Arrived = (_, _) => true };
        var playback = new BoardPlayback(stage, _ => { });

        playback.Add(new BoardEvent[] { new StrikeRolled { AttackerId = 1, TargetId = 2, Dice = new List<DieResult>() }, new SquadBroke(2) });
        for (var i = 0; i < 100; i++)
            playback.Tick(0.1f);

        Assert.IsTrue(playback.IsIdle);
        Assert.IsTrue(stage.Calls.IndexOf("Flee(2)") > stage.Calls.LastIndexOf("Reform(2)"), string.Join(" ", stage.Calls));
    }

    [TestMethod]
    public void Tick_SquadThatDoesNotArrive_IsPlacedOnLastHexAfterTimeLimit()
    {
        var stage = new RecordingStage { Arrived = (_, _) => false };
        var playback = new BoardPlayback(stage, _ => { });
        var path = new[] { new Hex(1, 2), new Hex(2, 2), new Hex(3, 2) };

        playback.Add(new BoardEvent[] { new SquadMoved(7, path, 4) });
        playback.Tick(0.1f);
        Assert.AreEqual(0, playback.Placed);

        playback.Tick(BoardPlayback.SecondsPerHex);
        Assert.AreEqual(0, playback.Placed);
        Assert.AreEqual(0, stage.Placements.Count);
        Assert.AreEqual(2, stage.Walks.Count);

        playback.Tick(BoardPlayback.SecondsPerHex + BoardPlayback.HaltSeconds - 0.1f);
        Assert.AreEqual(0, playback.Placed);
        Assert.IsFalse(playback.IsIdle);

        playback.Tick(0.2f);
        Assert.IsTrue(playback.IsIdle);
        Assert.AreEqual(1, playback.Placed);
        Assert.AreEqual(1, stage.Placements.Count);
        Assert.AreEqual((7, new Hex(3, 2), 4), stage.Placements[0]);
    }

    [TestMethod]
    public void Tick_AStrikeWithALinger_RestsThatMuchLonger()
    {
        var playback = new BoardPlayback(new RecordingStage(), _ => { }, () => 1.5f);

        playback.Add(new BoardEvent[] { MeleeStrike(1, 2, StrikeKind.Attack) });
        playback.Tick(0.01f);
        playback.Tick(BoardPlayback.CloseSeconds);
        playback.Tick(BoardPlayback.MeleeSeconds + 1.4f);
        Assert.IsFalse(playback.IsIdle);

        playback.Tick(0.2f);
        Assert.IsTrue(playback.IsIdle);
    }

    [TestMethod]
    public void Tick_MeleeExchange_ClosesRanksOnceAndReformsAfterLastStrike()
    {
        var stage = new RecordingStage();
        var playback = new BoardPlayback(stage, _ => { });
        var first = MeleeStrike(1, 2, StrikeKind.Attack);
        var answer = MeleeStrike(2, 1, StrikeKind.StrikeBack);
        var second = MeleeStrike(1, 2, StrikeKind.Attack);

        playback.Add(new BoardEvent[] { first, answer, second });
        RunUntilIdle(playback);

        Assert.AreEqual(1, stage.Closes.Count);
        Assert.AreEqual((1, 2), stage.Closes[0]);

        var closeAt = stage.Calls.IndexOf("Close(1,2)");
        var lastStrikeAt = stage.Calls.FindLastIndex(c => c.StartsWith("Strike("));
        var reformOneAt = stage.Calls.IndexOf("Reform(1)");
        var reformTwoAt = stage.Calls.IndexOf("Reform(2)");

        Assert.IsTrue(closeAt >= 0 && closeAt < lastStrikeAt);
        Assert.AreEqual(3, stage.Calls.Count(c => c.StartsWith("Strike(")));
        Assert.IsTrue(reformOneAt > lastStrikeAt);
        Assert.IsTrue(reformTwoAt > lastStrikeAt);
    }

    [TestMethod]
    public void Tick_MissileStrike_DoesNotCloseOrReformRanks()
    {
        var stage = new RecordingStage();
        var playback = new BoardPlayback(stage, _ => { });

        playback.Add(new BoardEvent[] { MissileStrike(1, 2) });
        RunUntilIdle(playback);

        Assert.AreEqual(0, stage.Closes.Count);
        Assert.AreEqual(0, stage.Reforms.Count);
        Assert.AreEqual(1, stage.Strikes.Count);
    }

    [TestMethod]
    public void Tick_SequenceOfEvents_ShowsEveryEventInOrder()
    {
        var stage = new RecordingStage { Arrived = (_, _) => true };
        var shown = new List<BoardEvent>();
        var playback = new BoardPlayback(stage, shown.Add);
        var expected = new BoardEvent[]
        {
            new TurnBegan(1, BoardSide.West),
            new SquadMoved(1, new[] { new Hex(1, 2), new Hex(2, 2) }, 0),
            MeleeStrike(1, 2, StrikeKind.Attack),
            new SquadStaggered(2),
            new SquadGuarded(3, 0),
            new EffectHurt(2, BoardEffect.Bleed, 3, 27, 3),
            new SquadBroke(2),
            new MatchEnded(new BoardResult(BoardSide.West, BoardEndReason.NoSquadsLeft)),
        };

        playback.Add(expected);
        RunUntilIdle(playback);

        CollectionAssert.AreEqual(expected, shown);
        Assert.IsTrue(stage.Calls.Contains("Stagger(2)"));
        Assert.IsTrue(stage.Calls.Contains("Brace(3)"));
        Assert.IsTrue(stage.Calls.Contains("FallTo(2,3)"));
        Assert.IsTrue(stage.Calls.Contains("Flee(2)"));
        Assert.IsTrue(stage.Calls.Contains("Cheer(West)"));
    }

    [TestMethod]
    public void IsIdle_BeforeDuringAndAfterEvents_TracksPlaybackState()
    {
        var stage = new RecordingStage();
        var playback = new BoardPlayback(stage, _ => { });

        Assert.IsTrue(playback.IsIdle);

        playback.Add(new BoardEvent[] { new SquadGuarded(1, 0) });
        Assert.IsFalse(playback.IsIdle);

        playback.Tick(0.1f);
        Assert.IsFalse(playback.IsIdle);

        playback.Tick(BoardPlayback.NoteSeconds);
        Assert.IsTrue(playback.IsIdle);
    }

    [TestMethod]
    public void Tick_ZeroNegativeAndNaNTimeSteps_DoNothing()
    {
        var stage = new RecordingStage();
        var shown = new List<BoardEvent>();
        var playback = new BoardPlayback(stage, shown.Add);

        playback.Add(new BoardEvent[] { new SquadGuarded(1, 0) });
        foreach (var badDt in new[] { 0f, -0.5f, float.NaN, float.NegativeInfinity })
            playback.Tick(badDt);

        Assert.AreEqual(0, shown.Count);
        Assert.AreEqual(0, stage.Calls.Count);
        Assert.IsFalse(playback.IsIdle);

        playback.Tick(0.1f);
        Assert.AreEqual(1, shown.Count);
        foreach (var badDt in new[] { 0f, -2f, float.NaN })
            playback.Tick(badDt);

        Assert.IsFalse(playback.IsIdle);
    }

    private static StrikeRolled MeleeStrike(int attackerId, int targetId, StrikeKind kind) => new()
    {
        AttackerId = attackerId,
        TargetId = targetId,
        Kind = kind,
        Missile = false,
    };

    private static StrikeRolled MissileStrike(int attackerId, int targetId) => new()
    {
        AttackerId = attackerId,
        TargetId = targetId,
        Kind = StrikeKind.Attack,
        Missile = true,
    };

    private static void RunUntilIdle(BoardPlayback playback)
    {
        for (var i = 0; i < 200 && !playback.IsIdle; i++)
            playback.Tick(0.5f);
        Assert.IsTrue(playback.IsIdle, "Playback did not reach idle within the tick limit.");
    }

    private sealed class RecordingStage : IBoardStageAdapter
    {
        public System.Func<int, bool, bool> Arrived { get; set; } = (_, _) => false;

        public List<string> Calls { get; } = new();

        public List<(int PieceId, Hex To, int Facing, bool Halt)> Walks { get; } = new();

        public List<(int PieceId, Hex At, int Facing)> Placements { get; } = new();

        public List<(int A, int B)> Closes { get; } = new();

        public List<int> Reforms { get; } = new();

        public List<StrikeRolled> Strikes { get; } = new();

        public List<Piece> Exchanged { get; } = new();

        public void Exchange(Piece piece) => Exchanged.Add(piece);

        public void Walk(int pieceId, Hex to, int facing, bool halt)
        {
            Walks.Add((pieceId, to, facing, halt));
            Calls.Add($"Walk({pieceId},{to},{facing},{halt})");
        }

        public bool HasArrived(int pieceId, bool halt) => Arrived(pieceId, halt);

        public void Place(int pieceId, Hex at, int facing)
        {
            Placements.Add((pieceId, at, facing));
            Calls.Add($"Place({pieceId},{at},{facing})");
        }

        public void Face(int pieceId, int facing) => Calls.Add($"Face({pieceId},{facing})");

        public void Close(int attackerId, int targetId)
        {
            Closes.Add((attackerId, targetId));
            Calls.Add($"Close({attackerId},{targetId})");
        }

        public void Strike(StrikeRolled strike)
        {
            Strikes.Add(strike);
            Calls.Add($"Strike({strike.AttackerId}->{strike.TargetId})");
        }

        public void Reform(int pieceId)
        {
            Reforms.Add(pieceId);
            Calls.Add($"Reform({pieceId})");
        }

        public void FallTo(int pieceId, int figures) => Calls.Add($"FallTo({pieceId},{figures})");

        public void Brace(int pieceId) => Calls.Add($"Brace({pieceId})");

        public void Stagger(int pieceId) => Calls.Add($"Stagger({pieceId})");

        public void Flee(int pieceId) => Calls.Add($"Flee({pieceId})");

        public void Cheer(BoardSide side) => Calls.Add($"Cheer({side})");

        public int Felled => 0;

        public int ShotsShown => 0;

        public bool IsLeaving(int pieceId) => false;

        public int StandingOf(int pieceId) => 0;
    }
}
