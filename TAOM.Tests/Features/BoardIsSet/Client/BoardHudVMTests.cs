using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>Choose-squad hint visibility and Details card phase gating on BoardHudVM.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BoardHudVMTests
{
    [TestMethod]
    public void Refresh_PlayersTurnWithNoSquadChosen_ShowsChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsTrue(hud.IsChooseHintVisible);
        Assert.AreEqual(BoardHudText.Hint(selection, false, HexKind.Open), hud.HintText);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithSquadChosen_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();

        Assert.IsFalse(hud.IsChooseHintVisible);
    }

    [TestMethod]
    public void Refresh_EachTurnState_TintsTheMiddlePlateForTheSideToMove()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (_, _, deploying) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Deploying);
        var (_, _, own) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);
        var (_, _, enemy) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.East), BoardPhase.Playing);

        deploying.Refresh();
        own.Refresh();
        enemy.Refresh();

        Assert.AreEqual(BoardHudText.Deploying(), deploying.Band.TurnText);
        Assert.AreEqual(BoardPalette.Own, deploying.Band.TurnColor);
        Assert.AreEqual(BoardHudText.YourTurn(), own.Band.TurnText);
        Assert.AreEqual(BoardPalette.Own, own.Band.TurnColor);
        Assert.AreEqual(BoardHudText.EnemyTurn(), enemy.Band.TurnText);
        Assert.AreEqual(BoardPalette.Enemy, enemy.Band.TurnColor);
    }

    [TestMethod]
    public void Refresh_EastHeldStoneAndBreakLine_ShowEnemyStoneAndBreakZone()
    {
        var rules = BoardTestData.Rules with { ArmyBreakPercent = 20 };
        var stones = new[] { new Hex(13, 4) };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, stones: stones, rules: rules), BoardPhase.Playing);

        hud.Refresh();

        Assert.AreEqual(BoardPalette.Enemy, hud.Band.Stones[0].Color);
        Assert.IsFalse(hud.Band.Stones[0].IsContested);
        Assert.AreEqual(BoardBandSideVM.WorthBarWidth * 20f / 100f, hud.Band.East.BreakZoneWidth, 0.01f);
        Assert.AreEqual(BoardBandSideVM.WorthBarBorder + hud.Band.East.BreakZoneWidth, hud.Band.East.BreakTickOffset, 0.01f);
    }

    [TestMethod]
    public void Refresh_EnemysTurn_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.East), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsFalse(hud.IsChooseHintVisible);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithEverySquadDone_HidesChooseHint()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        west.Done = true;
        hud.Refresh();

        Assert.IsTrue(hud.IsTurnDue);
        Assert.IsFalse(hud.IsChooseHintVisible, "with no squad left to act the lit End turn button is the next step, not a squad");
    }

    [TestMethod]
    public void Refresh_Deploying_HidesChooseHint() => Assert.IsFalse(ChooseHintAfterRefresh(BoardPhase.Deploying));

    [TestMethod]
    public void Refresh_MatchOver_HidesChooseHint() => Assert.IsFalse(ChooseHintAfterRefresh(BoardPhase.Over));

    [TestMethod]
    public void Refresh_PlayersTurnWithPointerOnEmptyWoods_ShowsTheWoodsRule()
    {
        var wood = new Hex(7, 4);
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var grid = new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [wood] = HexKind.Wood });
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, grid, first: BoardSide.West), BoardPhase.Playing);

        selection.Hover(wood);
        hud.Refresh();

        Assert.IsTrue(hud.IsChooseHintVisible);
        Assert.AreEqual(BoardGroundText.Rule(HexKind.Wood), hud.HintText);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnWhileDeploying_HidesCardsUntilPlaying()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Deploying);

        hud.ExecuteDetails();
        Assert.IsFalse(hud.AreDetailsVisible);

        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible);

        session.Phase = BoardPhase.Playing;
        hud.Refresh();
        Assert.IsTrue(hud.AreDetailsVisible);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnWhilePlaying_ShowsCardsAndHidesWhenOver()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);

        hud.ExecuteDetails();
        Assert.IsTrue(hud.AreDetailsVisible);

        hud.Refresh();
        Assert.IsTrue(hud.AreDetailsVisible);

        session.Phase = BoardPhase.Over;
        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible);
    }

    [TestMethod]
    public void ExecuteDetails_SwitchedOnThenOffWhileDeploying_StaysHiddenInPlayAndAClickInPlayToggles()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Deploying);

        hud.ExecuteDetails();
        hud.ExecuteDetails();
        session.Phase = BoardPhase.Playing;
        hud.Refresh();
        Assert.IsFalse(hud.AreDetailsVisible, "switched off in the muster, the cards stay hidden in play");

        hud.ExecuteDetails();
        Assert.IsTrue(hud.AreDetailsVisible);
        hud.ExecuteDetails();
        Assert.IsFalse(hud.AreDetailsVisible);
    }

    [TestMethod]
    public void Refresh_BeforeScoring_ShowsScoresFromRulePreScoringNoteAndIdleGain()
    {
        var rules = BoardTestData.Rules with { FirstScoringRound = 3, RoundLimit = 10, PointsToWin = 10, ArmyBreakPercent = 20 };
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, stones: stones, rules: rules), BoardPhase.Playing);

        hud.Refresh();

        Assert.AreEqual(BoardHudText.Round(1, 10), hud.Band.RoundText);
        Assert.AreEqual(BoardHudText.ScoresFrom(3), hud.Band.RuleText);
        Assert.AreEqual(BoardPalette.Muted, hud.Band.RuleColor);
        Assert.IsTrue(hud.Band.IsPreScoringVisible);
        Assert.AreEqual(BoardHudText.RoundShort(3), hud.Band.PreScoringText);
        Assert.AreEqual("0", hud.Band.West.GainText);
        Assert.AreEqual(BoardPalette.Muted, hud.Band.West.GainTextColor);
        Assert.AreEqual(10, hud.Band.RoundPips.Count);
        Assert.IsTrue(hud.Band.RoundPips[2].HasGate);
        Assert.IsFalse(hud.Band.RoundPips[0].HasGate);
    }

    [TestMethod]
    public void Refresh_FinalRound_ShowsFinalRoundRuleAndLitColor()
    {
        var rules = BoardTestData.Rules with { FirstScoringRound = 3, RoundLimit = 4, PointsToWin = 10, ArmyBreakPercent = 20 };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west, east }, rules: rules);
        var (_, _, hud) = OpenHud(match, BoardPhase.Playing);

        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);
        hud.Refresh();

        Assert.AreEqual(BoardHudText.Round(4, 4), hud.Band.RoundText);
        Assert.AreEqual(BoardHudText.FinalRound(), hud.Band.RuleText);
        Assert.AreEqual(BoardPalette.Text, hud.Band.RuleColor);
        Assert.IsFalse(hud.Band.IsPreScoringVisible);
    }

    [TestMethod]
    public void Refresh_WinningGain_SetsGainTextAndSideColorWinPlate()
    {
        var rules = BoardTestData.Rules with { FirstScoringRound = 2, RoundLimit = 10, PointsToWin = 4, ArmyBreakPercent = 20 };
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var west1 = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var west2 = BoardTestData.Piece(2, BoardSide.West, new Hex(8, 4));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(14, 4));
        var match = BoardTestData.Match(new[] { west1, west2, east }, stones: stones, rules: rules);
        var (_, _, hud) = OpenHud(match, BoardPhase.Playing);

        BoardTestData.EndRound(match);
        BoardTestData.EndRound(match);
        hud.Refresh();

        Assert.AreEqual("2", hud.Band.West.PointsText);
        Assert.AreEqual("/4", hud.Band.West.TargetText);
        Assert.AreEqual("+2", hud.Band.West.GainText);
        Assert.AreEqual(BoardPalette.Own, hud.Band.West.GainPlateColor);
        Assert.AreEqual(BoardPalette.Ink, hud.Band.West.GainTextColor);
        Assert.AreEqual(BoardPalette.Text, hud.Band.West.Pips[3].FrameColor);
        Assert.IsTrue(hud.Band.West.Pips[3].IsHatched);
        Assert.AreEqual("+1", hud.Band.East.GainText);
        Assert.AreEqual(BoardPalette.Well, hud.Band.East.GainPlateColor);
        Assert.AreEqual(BoardPalette.Enemy, hud.Band.East.GainTextColor);
    }

    [TestMethod]
    public void Refresh_ContestedStone_ShowsTwoHalvesAndFreeStoneIsFaint()
    {
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var westOwn = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var westContest = BoardTestData.Piece(2, BoardSide.West, new Hex(7, 4));
        var eastContest = BoardTestData.Piece(3, BoardSide.East, new Hex(9, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { westOwn, westContest, eastContest }, stones: stones), BoardPhase.Playing);

        hud.Refresh();

        Assert.AreEqual(3, hud.Band.Stones.Count);
        Assert.IsFalse(hud.Band.Stones[0].IsContested);
        Assert.AreEqual(BoardPalette.Own, hud.Band.Stones[0].Color);
        Assert.IsTrue(hud.Band.Stones[1].IsContested);
        Assert.IsFalse(hud.Band.Stones[2].IsContested);
        Assert.AreEqual(BoardPalette.Faint, hud.Band.Stones[2].Color);
    }

    [TestMethod]
    public void Refresh_WoundedArmy_ScalesWorthFillWidthAndLightsNearBreakPlate()
    {
        var rules = BoardTestData.Rules with { ArmyBreakPercent = 20 };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Cost = 100, Figures = 4, HpPerFigure = 10 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(12, 4), BoardTestData.Stats() with { Cost = 100, Figures = 4, HpPerFigure = 10 });
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, rules: rules), BoardPhase.Playing);
        hud.Refresh();
        west.Hp = 10;

        hud.Refresh();
        Assert.AreEqual("100%", hud.Band.West.WorthText, "the rules have settled the wound, but the field has not shown it");

        session.Show(new EffectHurt(west.Id, BoardEffect.Bleed, 30, 10, 1));
        hud.Refresh();

        Assert.AreEqual("25%", hud.Band.West.WorthText);
        Assert.AreEqual(BoardBandSideVM.WorthBarWidth * 25f / 100f, hud.Band.West.WorthFillWidth, 0.01f);
        Assert.IsTrue(hud.Band.West.IsNearBreak);
        Assert.AreEqual(BoardPalette.BandOwnPlate, hud.Band.West.WorthPlateColor);
        Assert.AreEqual("100%", hud.Band.East.WorthText);
        Assert.AreEqual(BoardBandSideVM.WorthBarWidth, hud.Band.East.WorthFillWidth, 0.01f);
        Assert.IsFalse(hud.Band.East.IsNearBreak);
        Assert.AreEqual(BoardPalette.None, hud.Band.East.WorthPlateColor);
    }

    [TestMethod]
    public void Refresh_RepeatedCalls_KeepSamePipAndStoneItemInstances()
    {
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4));
        var match = BoardTestData.Match(new[] { west, east }, stones: stones);
        var (_, _, hud) = OpenHud(match, BoardPhase.Playing);

        hud.Refresh();
        var roundPips = hud.Band.RoundPips.ToArray();
        var stoneItems = hud.Band.Stones.ToArray();
        var westPips = hud.Band.West.Pips.ToArray();
        var eastPips = hud.Band.East.Pips.ToArray();
        var roundBefore = match.Round;

        BoardTestData.EndRound(match);
        hud.Refresh();

        for (var i = 0; i < roundPips.Length; i++)
            Assert.AreSame(roundPips[i], hud.Band.RoundPips[i]);
        for (var i = 0; i < stoneItems.Length; i++)
            Assert.AreSame(stoneItems[i], hud.Band.Stones[i]);
        for (var i = 0; i < westPips.Length; i++)
            Assert.AreSame(westPips[i], hud.Band.West.Pips[i]);
        for (var i = 0; i < eastPips.Length; i++)
            Assert.AreSame(eastPips[i], hud.Band.East.Pips[i]);

        Assert.AreEqual(roundBefore + 1, match.Round);
        var oldPip = hud.Band.RoundPips[roundBefore - 1];
        var newPip = hud.Band.RoundPips[match.Round - 1];
        Assert.AreNotEqual(BoardBandRoundPipVM.CurrentHeight, oldPip.Height, "the kept pip of the old round must stop showing as current");
        Assert.AreEqual(BoardPalette.MutedDone, oldPip.Color);
        Assert.AreEqual(BoardBandRoundPipVM.CurrentHeight, newPip.Height, "the kept pip of the new round must show as current");
        Assert.AreEqual(BoardPalette.Text, newPip.Color);
    }

    [TestMethod]
    public void Refresh_UnchangedState_RaisesNoBandNotificationOrListChange()
    {
        var stones = new[] { new Hex(3, 4), new Hex(8, 4), new Hex(13, 4) };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4));
        var match = BoardTestData.Match(new[] { west, east }, stones: stones);
        var (_, _, hud) = OpenHud(match, BoardPhase.Playing);
        hud.Refresh();

        var told = new List<string>();
        void Listen(TaleWorlds.Library.ViewModel vm, string who)
        {
            vm.PropertyChanged += (_, e) => told.Add(who + "." + e.PropertyName);
            vm.PropertyChangedWithValue += (_, e) => told.Add(who + "." + e.PropertyName);
            vm.PropertyChangedWithBoolValue += (_, e) => told.Add(who + "." + e.PropertyName);
            vm.PropertyChangedWithFloatValue += (_, e) => told.Add(who + "." + e.PropertyName);
        }
        void ListenList<T>(TaleWorlds.Library.MBBindingList<T> list, string who) where T : TaleWorlds.Library.ViewModel
        {
            list.ListChanged += (_, e) => told.Add(who + " list " + e.ListChangedType);
            for (var i = 0; i < list.Count; i++)
                Listen(list[i], who + "[" + i + "]");
        }
        Listen(hud.Band, "Band");
        Listen(hud.Band.West, "West");
        Listen(hud.Band.East, "East");
        ListenList(hud.Band.RoundPips, "RoundPips");
        ListenList(hud.Band.Stones, "Stones");
        ListenList(hud.Band.West.Pips, "WestPips");
        ListenList(hud.Band.East.Pips, "EastPips");

        hud.Refresh();

        Assert.AreEqual(0, told.Count, "a refresh with nothing changed told: " + string.Join(", ", told));
    }

    [TestMethod]
    public void Place_PlateAboveBand_ClampsTopEdgeToScaledPlateMinTop()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(13, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing, id => (id, 0f, 0f));
        hud.Refresh();

        const float scale = 1.5f;
        hud.Place(p => p.X < 1.5f ? (200f, 40f) : (400f, 300f), scale, 0f);

        var westPlate = hud.Plates.Single(p => p.PieceId == 1);
        var eastPlate = hud.Plates.Single(p => p.PieceId == 2);
        Assert.AreEqual(84f, BoardHudVM.PlateMinTop);
        Assert.AreEqual(BoardHudVM.PlateMinTop * scale, westPlate.Y, 0.01f);
        Assert.AreEqual(300f - BoardPlateVM.Height * scale, eastPlate.Y, 0.01f);
    }

    private static bool ChooseHintAfterRefresh(BoardPhase phase)
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), phase);
        hud.Refresh();
        return hud.IsChooseHintVisible;
    }

    private static (BoardSession Session, BoardSelection Selection, BoardHudVM Hud) OpenHud(
        BoardMatch match, BoardPhase phase, Func<int, (float X, float Y, float Z)?>? whereIs = null)
    {
        var session = new BoardSession();
        var setup = new BoardMatchSetup("test_field", "west", "east", BoardAiLevel.Captain, 1, WestAi: false);
        var geometry = new BoardGeometry(match.Grid.Width, match.Grid.Height, new GroundPoint(0f, 0f), 0f, 4f);
        session.Open(
            setup,
            match,
            geometry,
            command =>
            {
                var events = new List<BoardEvent>();
                var refusal = match.Apply(command, events);
                if (refusal == BoardRefusal.None)
                    events.ForEach(session.Show);
                return refusal;
            },
            (id, to) => match.Redeploy(id, to, hex => BoardSetup.IsDeployHex(match.Rules, BoardSide.West, hex), out _),
            () => session.Phase = BoardPhase.Playing,
            whereIs ?? (_ => null));
        session.Phase = phase;
        var selection = new BoardSelection(session);
        var hud = new BoardHudVM(session, selection, "West", "East", () => { }, () => { }, null);
        return (session, selection, hud);
    }
}
