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
    public void Refresh_PlayersTurnWithNoSquadChosen_ShowsChooseHintInRibbon()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsTrue(hud.IsHintRibbonVisible);
        Assert.IsTrue(hud.IsCompactCallsVisible);
        Assert.AreEqual(BoardHudVM.CompactFullWidth, hud.CompactCallsWidth);
        Assert.AreEqual(BoardHudText.Hint(selection, false, HexKind.Open), hud.HintText);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithSquadChosen_ShowsOwnFolioAndHintRibbon()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();

        Assert.IsTrue(hud.IsOwnFolioVisible);
        Assert.IsTrue(hud.IsDrawerVisible);
        Assert.AreEqual(BoardFolioVM.FullHeight, hud.OwnFolioHeight);
        Assert.IsFalse(hud.IsCompactCallsVisible);
        Assert.IsTrue(hud.IsHintRibbonVisible);
        Assert.AreEqual(BoardHudText.Hint(selection, false, HexKind.Open), hud.HintText);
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
    public void Refresh_EnemysTurn_HidesHintRibbon()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.East), BoardPhase.Playing);

        hud.Refresh();

        Assert.IsFalse(hud.IsHintRibbonVisible);
    }

    [TestMethod]
    public void Refresh_PlayersTurnWithEverySquadDone_ShowsDuePanelAndHidesHintRibbon()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        west.Done = true;
        hud.Refresh();

        Assert.IsTrue(hud.IsTurnDue);
        Assert.IsTrue(hud.IsTurnDueVisible);
        Assert.IsFalse(hud.IsOwnTurnNormalVisible);
        Assert.IsFalse(hud.IsHintRibbonVisible, "with no squad left to act the due End turn button is the next step");
        Assert.IsTrue(hud.IsCompactCallsVisible);
        Assert.AreEqual(BoardHudVM.CompactNarrowWidth, hud.CompactCallsWidth);
    }

    [TestMethod]
    public void Refresh_Deploying_HidesHintRibbon() => Assert.IsFalse(HintRibbonAfterRefresh(BoardPhase.Deploying));

    [TestMethod]
    public void Refresh_MatchOver_HidesHintRibbon() => Assert.IsFalse(HintRibbonAfterRefresh(BoardPhase.Over));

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

        Assert.IsTrue(hud.IsHintRibbonVisible);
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
        Assert.AreEqual(94f, BoardPlateVM.Width);
        Assert.AreEqual(73f, BoardPlateVM.Height);
        Assert.AreEqual(84f, BoardHudVM.PlateMinTop);
        Assert.AreEqual(BoardHudVM.PlateMinTop * scale, westPlate.Y, 0.01f);
        Assert.AreEqual(400f - BoardPlateVM.Width / 2f * scale, eastPlate.X, 0.01f);
        Assert.AreEqual(300f - BoardPlateVM.Height * scale, eastPlate.Y, 0.01f);
    }

    [TestMethod]
    public void Palette_UsesApprovedBoardColors()
    {
        Assert.AreEqual("#78BDF5FF", BoardPalette.Own);
        Assert.AreEqual("#F68564FF", BoardPalette.Enemy);
        Assert.AreEqual("#BCA6E8FF", BoardPalette.Nerve);
        Assert.AreEqual("#E89AB8FF", BoardPalette.Bad);
        Assert.AreEqual("#F2EAD6FF", BoardPalette.Text);
        Assert.AreEqual("#14110EFF", BoardPalette.Ink);
        Assert.AreEqual("#C4B9A0FF", BoardPalette.Muted);
        Assert.AreEqual("#A3221BFF", BoardPalette.EndTurn);
        Assert.AreEqual("#B8291FFF", BoardPalette.EndTurnDue);
        Assert.AreEqual("#F2EAD6CC", BoardPalette.EndTurnDueRim);
    }

    [TestMethod]
    public void Refresh_TurnStatesForBothSides_SetsReadySteadyAndDonePlates()
    {
        var westReady = BoardTestData.Piece(1, BoardSide.West, new Hex(3, 4));
        var westDone = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 4));
        var eastReady = BoardTestData.Piece(3, BoardSide.East, new Hex(11, 4));
        var eastDone = BoardTestData.Piece(4, BoardSide.East, new Hex(12, 4));
        westDone.Done = true;
        eastDone.Done = true;

        var (_, _, westTurnHud) = OpenHud(
            BoardTestData.Match(new[] { westReady, westDone, eastReady }, first: BoardSide.West),
            BoardPhase.Playing);
        westTurnHud.Refresh();

        var wReady = westTurnHud.Plates.Single(p => p.PieceId == 1);
        Assert.IsTrue(wReady.IsReady);
        Assert.AreEqual(BoardPlateVM.ReadyUnderOffset, wReady.UnderOffset);
        Assert.AreEqual(BoardPalette.Own, wReady.UnderColor);
        Assert.AreEqual(BoardPalette.OwnPlate, wReady.PlateColor);
        Assert.AreEqual(BoardPalette.Text, wReady.CountColor);
        Assert.AreEqual(BoardPalette.Text, wReady.RoleColor);
        Assert.AreEqual(BoardPalette.Own, wReady.HealthColor);

        var wDone = westTurnHud.Plates.Single(p => p.PieceId == 2);
        Assert.IsFalse(wDone.IsReady);
        Assert.AreEqual(0f, wDone.UnderOffset);
        Assert.AreEqual(BoardPalette.PlateDone, wDone.PlateColor);
        Assert.AreEqual(BoardPalette.Muted, wDone.CountColor);
        Assert.AreEqual(BoardPalette.TextDone, wDone.RoleColor);
        Assert.AreEqual(BoardPalette.OwnDone, wDone.HealthColor);

        var eSteady = westTurnHud.Plates.Single(p => p.PieceId == 3);
        Assert.IsFalse(eSteady.IsReady);
        Assert.AreEqual(0f, eSteady.UnderOffset);
        Assert.AreEqual(BoardPalette.EnemyPlate, eSteady.PlateColor);
        Assert.AreEqual(BoardPalette.Text, eSteady.CountColor);
        Assert.AreEqual(BoardPalette.Enemy, eSteady.HealthColor);

        var (_, _, eastTurnHud) = OpenHud(
            BoardTestData.Match(new[] { westReady, eastReady, eastDone }, first: BoardSide.East),
            BoardPhase.Playing);
        eastTurnHud.Refresh();

        var eReady = eastTurnHud.Plates.Single(p => p.PieceId == 3);
        Assert.IsTrue(eReady.IsReady);
        Assert.AreEqual(BoardPlateVM.ReadyUnderOffset, eReady.UnderOffset);
        Assert.AreEqual(BoardPalette.Enemy, eReady.UnderColor);
        Assert.AreEqual(BoardPalette.EnemyPlate, eReady.PlateColor);
        Assert.AreEqual(BoardPalette.Enemy, eReady.HealthColor);

        var eDone = eastTurnHud.Plates.Single(p => p.PieceId == 4);
        Assert.IsFalse(eDone.IsReady);
        Assert.AreEqual(0f, eDone.UnderOffset);
        Assert.AreEqual(BoardPalette.PlateDone, eDone.PlateColor);
        Assert.AreEqual(BoardPalette.Muted, eDone.CountColor);
        Assert.AreEqual(BoardPalette.TextDone, eDone.RoleColor);
        Assert.AreEqual(BoardPalette.EnemyDone, eDone.HealthColor);

        var wSteady = eastTurnHud.Plates.Single(p => p.PieceId == 1);
        Assert.IsFalse(wSteady.IsReady);
        Assert.AreEqual(0f, wSteady.UnderOffset);
        Assert.AreEqual(BoardPalette.OwnPlate, wSteady.PlateColor);
        Assert.AreEqual(BoardPalette.Own, wSteady.HealthColor);
    }

    [TestMethod]
    public void Refresh_ChosenSquad_SetsIsChosenAndUsesCreamRole()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();

        var westPlate = hud.Plates.Single(p => p.PieceId == 1);
        var eastPlate = hud.Plates.Single(p => p.PieceId == 2);
        Assert.IsTrue(westPlate.IsChosen);
        Assert.IsFalse(eastPlate.IsChosen);
        Assert.AreEqual(BoardPalette.Text, westPlate.RoleColor);
    }

    [TestMethod]
    public void Refresh_RailStates_FollowsPriorityOrderCapsAtTwoAndScopesCallSpentToActiveTurn()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);
        hud.Refresh();

        var westPlate = hud.Plates.Single(p => p.PieceId == 1);
        var eastPlate = hud.Plates.Single(p => p.PieceId == 2);
        Assert.IsFalse(westPlate.HasStates);
        Assert.AreEqual(BoardPlateVM.CleanCountWidth, westPlate.CountWidth);

        east.CallSpent = true;
        hud.Refresh();
        Assert.AreEqual(0, eastPlate.States.Count, "call spent only shows while it is that side's turn");

        west.CallSpent = true;
        hud.Refresh();
        Assert.AreEqual(1, westPlate.States.Count);
        Assert.AreEqual(BoardPalette.CallSpentSprite, westPlate.States[0].Sprite);
        Assert.AreEqual(BoardPalette.Muted, westPlate.States[0].Color);
        Assert.AreEqual(BoardPlateVM.SingleStateSize, westPlate.States[0].Size);
        Assert.AreEqual(BoardPlateVM.RailCountWidth, westPlate.CountWidth);

        session.Show(new NerveChanged(west.Id, -5, 5));
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardPalette.CallSpentSprite, BoardPalette.ShakenSprite },
            westPlate.States.Select(s => s.Sprite).ToArray());
        Assert.AreEqual(BoardPalette.Nerve, westPlate.States[1].Color);
        Assert.AreEqual(BoardPlateVM.PairStateSize, westPlate.States[0].Size);
        Assert.AreEqual(BoardPlateVM.PairStateSize, westPlate.States[1].Size);

        west.ShieldLost = true;
        session.Show(new ShieldsBroken(west.Id));
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardPalette.ShieldLostSprite, BoardPalette.CallSpentSprite },
            westPlate.States.Select(s => s.Sprite).ToArray(),
            "shaken is dropped from the rail once two higher-priority marks exist");
        Assert.AreEqual(BoardPalette.Bad, westPlate.States[0].Color);
        Assert.IsTrue(westPlate.IsShaken, "cracked left edge stays on even when the rail is full");

        west.Watching = true;
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardPalette.WatchSprite, BoardPalette.ShieldLostSprite },
            westPlate.States.Select(s => s.Sprite).ToArray());
        Assert.AreEqual(BoardPalette.Text, westPlate.States[0].Color);

        west.Guarding = true;
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardPalette.GuardSprite, BoardPalette.WatchSprite },
            westPlate.States.Select(s => s.Sprite).ToArray());
        Assert.AreEqual(BoardPalette.Text, westPlate.States[0].Color);
    }

    [TestMethod]
    public void Refresh_ShakenFromShownNerve_SetsIsShakenOnlyAtHalfOrLess()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { MaxNerve = 10 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4), BoardTestData.Stats() with { MaxNerve = 10, HoldsNerve = true });
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        hud.Refresh();

        west.Nerve = 5;
        hud.Refresh();
        Assert.IsFalse(hud.Plates.Single(p => p.PieceId == 1).IsShaken, "live nerve drop must not shake the plate before NerveChanged is shown");

        session.Show(new NerveChanged(west.Id, -4, 6));
        hud.Refresh();
        Assert.IsFalse(hud.Plates.Single(p => p.PieceId == 1).IsShaken);

        session.Show(new NerveChanged(west.Id, -1, 5));
        session.Show(new NerveChanged(east.Id, -5, 5));
        hud.Refresh();
        Assert.IsTrue(hud.Plates.Single(p => p.PieceId == 1).IsShaken);
        Assert.IsFalse(hud.Plates.Single(p => p.PieceId == 2).IsShaken, "a squad with HoldsNerve is never shaken");
    }

    [TestMethod]
    public void Refresh_LiveHpAndShieldLost_DoNotReachPlateUntilEventsAreShown()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4), BoardTestData.Stats() with { Figures = 4, HpPerFigure = 10 });
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        hud.Refresh();

        var eastPlate = hud.Plates.Single(p => p.PieceId == 2);
        session.IsBusy = true;
        east.Hp = 20;
        east.ShieldLost = true;
        hud.Refresh();

        Assert.AreEqual("4", eastPlate.CountText);
        Assert.AreEqual(BoardPlateVM.BarWidth, eastPlate.HealthWidth, 0.01f);
        Assert.AreEqual(0, eastPlate.States.Count);

        session.Show(new StrikeRolled { AttackerId = 1, TargetId = 2, HpAfter = 20, FiguresBefore = 4, FiguresAfter = 2 });
        hud.Refresh();
        hud.Place(_ => null, 1f, BoardShown.MeleeLands - 0.1f);
        hud.Refresh();
        Assert.AreEqual("4", eastPlate.CountText, "hit points stay unchanged until the blow lands");
        Assert.AreEqual(BoardPlateVM.BarWidth, eastPlate.HealthWidth, 0.01f);

        hud.Place(_ => null, 1f, 0.2f);
        hud.Refresh();
        Assert.AreEqual("2", eastPlate.CountText);
        Assert.AreEqual(BoardPlateVM.BarWidth * 20f / 40f, eastPlate.HealthWidth, 0.01f);
        Assert.AreEqual(0, eastPlate.States.Count, "shield lost stays hidden until ShieldsBroken is shown");

        session.Show(new ShieldsBroken(east.Id));
        hud.Refresh();
        Assert.AreEqual(1, eastPlate.States.Count);
        Assert.AreEqual(BoardPalette.ShieldLostSprite, eastPlate.States[0].Sprite);
        Assert.AreEqual(BoardPalette.Bad, eastPlate.States[0].Color);
    }

    [TestMethod]
    public void Refresh_LiveStaggerGuardAndEffect_DoNotReachPlateWhileTheFieldIsBusy()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        east.Guarding = true;
        hud.Refresh();
        var plate = hud.Plates.Single(p => p.PieceId == 2);
        Assert.AreEqual(BoardPalette.GuardSprite, plate.States.Single().Sprite);

        session.IsBusy = true;
        east.Staggered = true;
        east.Guarding = false;
        east.Effects.Add(new EffectRule(BoardEffect.Bleed, 4, 4, 2));
        hud.Refresh();
        Assert.IsFalse(plate.IsStaggered, "the hatch waits for SquadStaggered");
        Assert.AreEqual(BoardPalette.GuardSprite, plate.States.Single().Sprite, "the guard mark waits for the stagger");
        Assert.AreEqual(0, plate.Effects.Count);

        session.Show(new SquadStaggered(east.Id));
        session.Show(new EffectGained(east.Id, BoardEffect.Bleed, 4, 2));
        hud.Refresh();
        Assert.IsTrue(plate.IsStaggered);
        Assert.AreEqual(0, plate.States.Count);
        CollectionAssert.AreEqual(new[] { BoardPalette.StunSprite, BoardPalette.EffectSprite(BoardEffect.Bleed) }, plate.Effects.Select(e => e.Sprite).ToArray());
    }

    [TestMethod]
    public void Refresh_ActionsSpentByAnUnshownOrder_KeepTheSquadReadyUntilTheFieldIsIdle()
    {
        var rider = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { rider, east }, first: BoardSide.West), BoardPhase.Playing);
        hud.Refresh();
        var plate = hud.Plates.Single(p => p.PieceId == 1);
        Assert.IsTrue(plate.IsReady);

        session.IsBusy = true;
        rider.Done = true;
        hud.Refresh();
        Assert.IsTrue(plate.IsReady, "whether a skirmisher keeps its steps depends on the strike-backs: the plate waits for the field");

        session.IsBusy = false;
        hud.Refresh();
        Assert.IsFalse(plate.IsReady);
        Assert.AreEqual(BoardPalette.PlateDone, plate.PlateColor);
    }

    [TestMethod]
    public void Refresh_EndTurnAndUnshownFall_KeepTheTurnStateUntilShown()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var walker = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 6));
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(10, 4));
        var (session, _, hud) = OpenHud(BoardTestData.Match(new[] { west, walker, east }, first: BoardSide.West), BoardPhase.Playing);
        hud.Refresh();
        var walkerPlate = hud.Plates.Single(p => p.PieceId == 2);
        var eastPlate = hud.Plates.Single(p => p.PieceId == 3);
        Assert.IsTrue(walkerPlate.IsReady);

        session.IsBusy = true;
        walker.OnBoard = false;
        hud.Refresh();
        Assert.IsTrue(walkerPlate.IsReady, "a fall the field has not shown leaves the squad ready");

        Assert.AreEqual(BoardRefusal.None, session.Match!.Apply(BoardCommand.EndTurn(BoardSide.West), new List<BoardEvent>()));
        hud.Refresh();
        Assert.IsFalse(eastPlate.IsReady, "the enemy is ready when TurnBegan is shown");
        Assert.IsTrue(hud.Plates.Single(p => p.PieceId == 1).IsReady);

        session.Show(new TurnBegan(1, BoardSide.East));
        hud.Refresh();
        Assert.IsTrue(eastPlate.IsReady);
        Assert.IsFalse(hud.Plates.Single(p => p.PieceId == 1).IsReady);

        session.Show(new MatchEnded(new BoardResult(BoardSide.East, BoardEndReason.NoSquadsLeft)));
        hud.Refresh();
        Assert.IsFalse(eastPlate.IsReady, "no squad is ready once the field shows the end");
        Assert.AreEqual(0f, eastPlate.UnderOffset);
    }

    [TestMethod]
    public void Refresh_HealthCells_CutsBarForTwoToTenFiguresAndLeavesPlainOtherwise()
    {
        var one = BoardTestData.Piece(1, BoardSide.West, new Hex(2, 4), BoardTestData.Stats() with { Figures = 1 });
        var two = BoardTestData.Piece(2, BoardSide.West, new Hex(3, 4), BoardTestData.Stats() with { Figures = 2 });
        var four = BoardTestData.Piece(3, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Figures = 4 });
        var ten = BoardTestData.Piece(4, BoardSide.East, new Hex(12, 4), BoardTestData.Stats() with { Figures = 10 });
        var eleven = BoardTestData.Piece(5, BoardSide.East, new Hex(13, 4), BoardTestData.Stats() with { Figures = 11 });
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { one, two, four, ten, eleven }), BoardPhase.Playing);

        hud.Refresh();

        Assert.AreEqual(0, hud.Plates.Single(p => p.PieceId == 1).HealthCuts.Count);
        var twoCuts = hud.Plates.Single(p => p.PieceId == 2).HealthCuts;
        Assert.AreEqual(1, twoCuts.Count);
        Assert.AreEqual(BoardPlateVM.BarWidth / 2f - 1f, twoCuts[0].Offset, 0.01f);
        Assert.AreEqual(3, hud.Plates.Single(p => p.PieceId == 3).HealthCuts.Count);
        Assert.AreEqual(9, hud.Plates.Single(p => p.PieceId == 4).HealthCuts.Count);
        Assert.AreEqual(0, hud.Plates.Single(p => p.PieceId == 5).HealthCuts.Count);
    }

    [TestMethod]
    public void Refresh_EffectsAbovePlate_OrdersStaggeredThenByStacksAndCapsWithOverflowChip()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
        west.Effects.Add(new EffectRule(BoardEffect.Slow, 1, 1, 2));
        west.Effects.Add(new EffectRule(BoardEffect.Bleed, 4, 4, 2));
        west.Effects.Add(new EffectRule(BoardEffect.Poison, 2, 2, 2));
        hud.Refresh();

        var plate = hud.Plates.Single(p => p.PieceId == 1);
        CollectionAssert.AreEqual(
            new[] { BoardPalette.EffectSprite(BoardEffect.Bleed), BoardPalette.EffectSprite(BoardEffect.Poison), BoardPalette.EffectSprite(BoardEffect.Slow) },
            plate.Effects.Select(e => e.Sprite).ToArray());
        CollectionAssert.AreEqual(new[] { "4", "2", "1" }, plate.Effects.Select(e => e.Text).ToArray());

        west.Staggered = true;
        hud.Refresh();
        Assert.IsTrue(plate.IsStaggered);
        Assert.AreEqual(3, plate.Effects.Count);
        Assert.AreEqual(BoardPalette.StunSprite, plate.Effects[0].Sprite);
        Assert.IsTrue(plate.Effects[0].HasSprite);
        Assert.IsFalse(plate.Effects[0].HasText);
        Assert.AreEqual(BoardPalette.EffectSprite(BoardEffect.Bleed), plate.Effects[1].Sprite);
        Assert.AreEqual("4", plate.Effects[1].Text);
        Assert.IsFalse(plate.Effects[2].HasSprite);
        Assert.IsTrue(plate.Effects[2].HasText);
        Assert.AreEqual("+2", plate.Effects[2].Text);
    }

    [TestMethod]
    public void Refresh_UnchangedPlateState_RaisesNoPlateNotificationOrListChange()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        west.Guarding = true;
        west.Effects.Add(new EffectRule(BoardEffect.Bleed, 2, 2, 2));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }), BoardPhase.Playing);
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
        for (var i = 0; i < hud.Plates.Count; i++)
        {
            var p = hud.Plates[i];
            Listen(p, "Plate[" + i + "]");
            ListenList(p.Effects, "Plate[" + i + "].Effects");
            ListenList(p.States, "Plate[" + i + "].States");
            ListenList(p.HealthCuts, "Plate[" + i + "].HealthCuts");
        }

        hud.Refresh();

        Assert.AreEqual(0, told.Count, "an unchanged refresh told: " + string.Join(", ", told));
    }

    [TestMethod]
    public void Refresh_StripRegionsAcrossTurnAndAimStates_ToggleExpectedRegions()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(5, 4));
        var (session, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Deploying);

        hud.Refresh();
        Assert.IsFalse(hud.IsOwnFolioVisible);
        Assert.IsFalse(hud.IsCompactCallsVisible);
        Assert.IsFalse(hud.IsEnemyFolioVisible);
        Assert.IsFalse(hud.IsTurnPanelVisible);
        Assert.IsFalse(hud.IsHintRibbonVisible);
        Assert.IsFalse(hud.IsMiddleSlotVisible);

        session.Phase = BoardPhase.Playing;
        hud.Refresh();
        Assert.IsFalse(hud.IsOwnFolioVisible);
        Assert.IsTrue(hud.IsCompactCallsVisible);
        Assert.IsTrue(hud.IsCompactNextVisible);
        Assert.AreEqual(BoardHudVM.CompactFullWidth, hud.CompactCallsWidth);
        Assert.IsFalse(hud.IsEnemyFolioVisible);
        Assert.IsTrue(hud.IsTurnPanelVisible);
        Assert.IsTrue(hud.IsOwnTurnNormalVisible);
        Assert.IsFalse(hud.IsTurnDueVisible);
        Assert.IsFalse(hud.IsEnemyTurn);
        Assert.IsTrue(hud.IsHintRibbonVisible);
        Assert.IsFalse(hud.IsMiddleSlotVisible);

        selection.Click(west.Hex);
        selection.Hover(east.Hex);
        hud.Refresh();
        Assert.IsTrue(hud.IsOwnFolioVisible);
        Assert.IsTrue(hud.IsDrawerVisible);
        Assert.AreEqual(BoardFolioVM.FullHeight, hud.OwnFolioHeight);
        Assert.IsTrue(hud.IsEnemyFolioVisible);
        Assert.IsTrue(hud.IsMiddleSlotVisible, "aiming shows the odds slot");
        Assert.IsFalse(hud.IsHintRibbonVisible, "odds replace the hint ribbon");
        Assert.AreEqual(BoardPalette.Own, hud.MiddleTopColor);

        selection.EndTurn();
        selection.Hover(west.Hex);
        hud.Refresh();
        Assert.IsTrue(hud.IsOwnFolioVisible);
        Assert.IsFalse(hud.IsDrawerVisible);
        Assert.AreEqual(BoardFolioVM.CardOnlyHeight, hud.OwnFolioHeight);
        Assert.IsFalse(hud.IsCompactCallsVisible);
        Assert.IsTrue(hud.IsTurnPanelVisible);
        Assert.IsTrue(hud.IsEnemyTurn);
        Assert.IsFalse(hud.IsOwnTurnNormalVisible);
        Assert.IsFalse(hud.IsTurnDueVisible);
        Assert.IsFalse(hud.IsHintRibbonVisible);
    }

    [TestMethod]
    public void Refresh_CallRowForms_ShowButtonArmedZeroLeftSpentAndNoRoleCall()
    {
        var watcher = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var plain = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 6), BoardTestData.Stats() with { Call = RoleCall.None });
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { watcher, plain, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(watcher.Hex);
        hud.Refresh();
        Assert.IsTrue(hud.IsCallButtonVisible);
        Assert.IsFalse(hud.IsCallStatusVisible);
        Assert.IsTrue(hud.CanCall);
        Assert.IsFalse(hud.IsCallArmed);
        Assert.IsFalse(hud.IsZeroCallsLeftVisible);
        Assert.AreEqual(BoardHudText.CallName(RoleCall.Watch), hud.CallText);
        Assert.AreEqual("2/2", hud.CallsCountText);
        CollectionAssert.AreEqual(new[] { BoardPalette.Text, BoardPalette.Text }, hud.Calls.Select(c => c.Color).ToArray());

        selection.ToggleCall();
        hud.Refresh();
        Assert.IsTrue(hud.IsCallArmed);
        Assert.AreEqual(BoardPalette.Text, hud.CallBorderColor);
        Assert.AreEqual(BoardPalette.OwnPlate, hud.HintRibbonBackColor);

        selection.ToggleCall();
        watcher.CallSpent = true;
        hud.Refresh();
        Assert.IsFalse(hud.IsCallButtonVisible);
        Assert.IsTrue(hud.IsCallStatusVisible);
        Assert.IsTrue(hud.IsCallSpentIconVisible);
        Assert.AreEqual(BoardHudText.CallSpentStatus(RoleCall.Watch), hud.CallStatusText);

        selection.Click(plain.Hex);
        hud.Refresh();
        Assert.IsFalse(hud.IsCallButtonVisible);
        Assert.IsTrue(hud.IsCallStatusVisible);
        Assert.IsFalse(hud.IsCallSpentIconVisible);
        Assert.AreEqual(BoardHudText.NoRoleCall(), hud.CallStatusText);
    }

    [TestMethod]
    public void Refresh_ZeroCallsLeftWithUnspentSquadCall_DisablesButtonAndShowsZeroLeftTag()
    {
        var rules = BoardTestData.Rules with { CallsPerTurn = 1 };
        var first = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var second = BoardTestData.Piece(2, BoardSide.West, new Hex(4, 6), BoardTestData.Stats() with { Call = RoleCall.Skirmish });
        var east = BoardTestData.Piece(3, BoardSide.East, new Hex(10, 4));
        var match = BoardTestData.Match(new[] { first, second, east }, rules: rules, first: BoardSide.West);
        var (_, selection, hud) = OpenHud(match, BoardPhase.Playing);

        BoardTestData.MustApply(match, BoardCommand.Guard(BoardSide.West, first.Id, 0, call: true));
        selection.Click(second.Hex);
        hud.Refresh();

        Assert.IsTrue(hud.IsCallButtonVisible);
        Assert.IsFalse(hud.CanCall);
        Assert.IsTrue(hud.IsZeroCallsLeftVisible);
        Assert.AreEqual("0/1", hud.CallsCountText);
        CollectionAssert.AreEqual(new[] { BoardPalette.MutedDone }, hud.Calls.Select(c => c.Color).ToArray());
    }

    [TestMethod]
    public void Refresh_FolioChips_FollowOrderCapAtTwoOrThreeAndShowQuietFallbacks()
    {
        var stats = BoardTestData.Stats() with { Call = RoleCall.Watch, StrikeBacks = 0 };
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), stats);
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();
        Assert.IsFalse(hud.OwnFolio.HasChips);
        Assert.IsTrue(hud.OwnFolio.HasQuietText);
        Assert.AreEqual(BoardHudText.Steady(), hud.OwnFolio.QuietText);

        west.CallSpent = true;
        hud.Refresh();
        Assert.AreEqual(BoardHudText.CallSpentQuiet(RoleCall.Watch), hud.OwnFolio.QuietText);

        west.Effects.Add(new EffectRule(BoardEffect.Bleed, 4, 4, 3));
        west.Effects.Add(new EffectRule(BoardEffect.Poison, 3, 3, 2));
        west.Effects.Add(new EffectRule(BoardEffect.Sunder, 2, 2, 1));
        west.Effects.Add(new EffectRule(BoardEffect.Slow, 1, 1, 2));
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardHudText.EffectChip(4, 3), BoardHudText.EffectChip(3, 2), BoardHudText.EffectChip(2, 1), "+1" },
            hud.OwnFolio.Chips.Select(c => c.Text).ToArray(),
            "with fewer than two state chips, up to three effects show before +n");

        west.Guarding = true;
        west.Watching = true;
        west.StrikeBacks = 2;
        west.ShieldLost = true;
        west.Staggered = true;
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[]
            {
                BoardHudText.WatchGuard(BoardTestData.Rules.GuardDefence),
                BoardHudText.StrikeBacks(2),
                BoardHudText.NoShield(),
                BoardHudText.Stun(),
                BoardHudText.EffectChip(4, 3),
                BoardHudText.EffectChip(3, 2),
                "+2",
            },
            hud.OwnFolio.Chips.Select(c => c.Text).ToArray(),
            "with two or more state chips, effects cap at two before +n: " + string.Join(" | ", hud.OwnFolio.Chips.Select(c => c.Text)));
        Assert.AreEqual(BoardPalette.WatchSprite, hud.OwnFolio.Chips[0].Sprite);
        Assert.AreEqual(BoardPalette.Own, hud.OwnFolio.Chips[0].BorderColor);
        Assert.AreEqual(BoardPalette.ShieldLostSprite, hud.OwnFolio.Chips[2].Sprite);
        Assert.AreEqual(BoardPalette.Bad, hud.OwnFolio.Chips[2].BorderColor);
        Assert.AreEqual(BoardPalette.Bad, hud.OwnFolio.Chips[2].TextColor);
        Assert.AreEqual(BoardPalette.StunSprite, hud.OwnFolio.Chips[3].Sprite);
        Assert.AreEqual(BoardPalette.Text, hud.OwnFolio.Chips[3].BorderColor);

        west.Guarding = false;
        hud.Refresh();
        Assert.AreEqual(BoardHudText.Watch(), hud.OwnFolio.Chips[0].Text);

        west.Watching = false;
        west.Guarding = true;
        hud.Refresh();
        Assert.AreEqual(BoardHudText.GuardBonus(BoardTestData.Rules.GuardDefence), hud.OwnFolio.Chips[0].Text);
        Assert.AreEqual(BoardPalette.GuardSprite, hud.OwnFolio.Chips[0].Sprite);
    }

    [TestMethod]
    public void Refresh_FolioPaceAndActionPips_ShowsStepsOrDoneWithCreamPips()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Move = 6, Tier = 3, RoleName = "Outrider", Figures = 4 });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (_, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        west.MoveSpent = 2;
        selection.Click(west.Hex);
        hud.Refresh();

        Assert.IsTrue(hud.OwnFolio.HasNotch);
        Assert.IsFalse(hud.OwnFolio.IsDone);
        Assert.IsTrue(hud.OwnFolio.HasSteps);
        Assert.IsFalse(hud.OwnFolio.IsDonePillVisible);
        Assert.AreEqual(BoardHudText.StepsLeft(4, 6), hud.OwnFolio.StepsText);
        Assert.AreEqual(BoardHudText.FolioMeta("Outrider", 3, 4, 4), hud.OwnFolio.MetaText);
        CollectionAssert.AreEqual(
            new[] { BoardPalette.Text, BoardPalette.Text, BoardPalette.MutedDone },
            hud.OwnFolio.Actions.Select(a => a.Color).ToArray());

        west.Done = true;
        selection.Hover(west.Hex);
        hud.Refresh();

        Assert.IsFalse(hud.OwnFolio.HasNotch);
        Assert.IsTrue(hud.OwnFolio.IsDone);
        Assert.IsFalse(hud.OwnFolio.HasSteps);
        Assert.IsTrue(hud.OwnFolio.IsDonePillVisible);
        Assert.AreEqual(BoardHudText.Done(), hud.OwnFolio.DoneText);
        Assert.AreEqual(BoardPalette.Muted, hud.OwnFolio.NameColor);
        Assert.AreEqual(BoardPalette.PlateDone, hud.OwnFolio.CardColor);
        CollectionAssert.AreEqual(
            new[] { BoardPalette.MutedDone, BoardPalette.MutedDone, BoardPalette.MutedDone },
            hud.OwnFolio.Actions.Select(a => a.Color).ToArray());
    }

    [TestMethod]
    public void Refresh_FolioShakenAndHoldsNerve_FormatsNerveHeaderAndWidth()
    {
        var shaken = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { MaxNerve = 9 });
        var steadfast = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4), BoardTestData.Stats() with { MaxNerve = 9, HoldsNerve = true });
        var (session, selection, hud) = OpenHud(BoardTestData.Match(new[] { shaken, steadfast }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(shaken.Hex);
        selection.Hover(steadfast.Hex);
        hud.Refresh();
        Assert.AreEqual(BoardHudText.NerveLabel(), hud.OwnFolio.NerveLabel);
        Assert.AreEqual(BoardPalette.Muted, hud.OwnFolio.NerveLabelColor);
        Assert.AreEqual("9/9", hud.OwnFolio.NerveText);
        Assert.AreEqual(BoardHudText.HoldsNerve(), hud.EnemyFolio.NerveText);
        Assert.AreEqual(BoardFolioVM.NerveBarWidth, hud.EnemyFolio.NerveWidth, 0.01f);

        session.Show(new NerveChanged(shaken.Id, -5, 4));
        hud.Refresh();
        Assert.AreEqual(BoardHudText.ShakenLabel(), hud.OwnFolio.NerveLabel);
        Assert.AreEqual(BoardPalette.Nerve, hud.OwnFolio.NerveLabelColor);
        Assert.AreEqual(BoardPalette.Nerve, hud.OwnFolio.NerveValueColor);
        Assert.AreEqual("4/9", hud.OwnFolio.NerveText);
        Assert.AreEqual(BoardFolioVM.NerveBarWidth * 4f / 9f, hud.OwnFolio.NerveWidth, 0.01f);
    }

    [TestMethod]
    public void Refresh_WhileBusy_DisablesOrdersShowsOrderPlayingAndSuppressesDue()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Call = RoleCall.Watch });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();
        Assert.IsTrue(hud.CanOrder);
        Assert.IsTrue(hud.CanGuard);
        Assert.IsTrue(hud.CanNext);
        Assert.IsTrue(hud.CanCall);
        Assert.AreEqual(BoardHudText.YourTurn(), hud.TurnStatusText);
        Assert.AreEqual(BoardPalette.Own, hud.TurnStatusColor);

        session.IsBusy = true;
        west.Done = true;
        hud.Refresh();

        Assert.IsFalse(hud.CanOrder);
        Assert.IsFalse(hud.CanGuard);
        Assert.IsFalse(hud.CanNext);
        Assert.IsFalse(hud.CanCall);
        Assert.IsFalse(hud.IsTurnDue);
        Assert.IsFalse(hud.IsTurnDueVisible);
        Assert.IsTrue(hud.IsOwnTurnNormalVisible);
        Assert.AreEqual(BoardHudText.OrderPlaying(), hud.TurnStatusText);
        Assert.AreEqual(BoardPalette.Muted, hud.TurnStatusColor);
        Assert.AreEqual(BoardHudText.OrderPlayingOut(), hud.HintText);
        Assert.AreEqual(BoardPalette.Muted, hud.HintRibbonTextColor);
    }

    [TestMethod]
    public void Refresh_TurnEndedButNotShown_KeepsTheOwnTurnUntilTheFieldShowsIt()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var match = BoardTestData.Match(new[] { west, east }, first: BoardSide.West);
        var (session, _, hud) = OpenHud(match, BoardPhase.Playing);
        hud.Refresh();
        Assert.IsTrue(hud.AreOrdersVisible);

        session.IsBusy = true;
        var events = new List<BoardEvent>();
        Assert.AreEqual(BoardRefusal.None, match.Apply(BoardCommand.EndTurn(BoardSide.West), events));
        Assert.AreEqual(BoardSide.East, match.ActiveSide);
        hud.Refresh();

        Assert.IsTrue(hud.AreOrdersVisible, "the rules moved the turn, the field has not shown it");
        Assert.IsFalse(hud.IsEnemyTurn);
        Assert.IsTrue(hud.IsOwnTurnNormalVisible);

        events.ForEach(session.Show);
        hud.Refresh();

        Assert.IsFalse(hud.AreOrdersVisible);
        Assert.IsTrue(hud.IsEnemyTurn);
    }

    [TestMethod]
    public void Refresh_LiveChangesDuringPlayback_FolioKeepsShownValuesUntilEventOrIdle()
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4), BoardTestData.Stats() with { Move = 6, Figures = 4, HpPerFigure = 10, MaxNerve = 10, StrikeBacks = 2, Call = RoleCall.Watch });
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(10, 4));
        var (session, selection, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), BoardPhase.Playing);

        selection.Click(west.Hex);
        hud.Refresh();
        Assert.AreEqual("40/40", hud.OwnFolio.HpText);
        Assert.AreEqual("10/10", hud.OwnFolio.NerveText);
        Assert.AreEqual(BoardHudText.StepsLeft(6, 6), hud.OwnFolio.StepsText);
        Assert.AreEqual(BoardHudText.StrikeBacks(2), hud.OwnFolio.Chips.Single().Text);
        Assert.AreEqual(3, hud.OwnFolio.Actions.Count(a => a.Color == BoardPalette.Text));

        session.IsBusy = true;
        west.Hp = 20;
        west.Nerve = 4;
        west.MoveSpent = 4;
        west.Done = true;
        west.StrikeBacks = 0;
        west.ShieldLost = true;
        west.Staggered = true;
        west.Guarding = true;
        west.CallSpent = true;
        west.Effects.Add(new EffectRule(BoardEffect.Bleed, 3, 3, 2));
        hud.Refresh();

        Assert.AreEqual("40/40", hud.OwnFolio.HpText);
        Assert.AreEqual("10/10", hud.OwnFolio.NerveText);
        Assert.AreEqual(BoardHudText.NerveLabel(), hud.OwnFolio.NerveLabel);
        Assert.AreEqual(BoardHudText.StepsLeft(6, 6), hud.OwnFolio.StepsText);
        Assert.IsFalse(hud.OwnFolio.IsDone);
        Assert.AreEqual(3, hud.OwnFolio.Actions.Count(a => a.Color == BoardPalette.Text));
        CollectionAssert.AreEqual(new[] { BoardHudText.StrikeBacks(2) }, hud.OwnFolio.Chips.Select(c => c.Text).ToArray());
        Assert.IsTrue(hud.IsCallButtonVisible, "call row waits for CallSpent or idle settle");

        session.Show(new EffectGained(west.Id, BoardEffect.Bleed, 3, 2));
        session.Show(new ShieldsBroken(west.Id));
        hud.Refresh();
        CollectionAssert.AreEqual(
            new[] { BoardHudText.StrikeBacks(2), BoardHudText.NoShield(), BoardHudText.EffectChip(3, 2) },
            hud.OwnFolio.Chips.Select(c => c.Text).ToArray());

        session.IsBusy = false;
        hud.Refresh();
        Assert.IsTrue(hud.OwnFolio.IsDone);
        Assert.AreEqual(0, hud.OwnFolio.Actions.Count(a => a.Color == BoardPalette.Text));
        Assert.IsFalse(hud.OwnFolio.HasSteps);
        Assert.IsTrue(hud.OwnFolio.IsDonePillVisible);
        Assert.IsTrue(hud.IsCallStatusVisible);
    }

    private static bool HintRibbonAfterRefresh(BoardPhase phase)
    {
        var west = BoardTestData.Piece(1, BoardSide.West, new Hex(1, 4));
        var east = BoardTestData.Piece(2, BoardSide.East, new Hex(14, 4));
        var (_, _, hud) = OpenHud(BoardTestData.Match(new[] { west, east }, first: BoardSide.West), phase);
        hud.Refresh();
        return hud.IsHintRibbonVisible;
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
