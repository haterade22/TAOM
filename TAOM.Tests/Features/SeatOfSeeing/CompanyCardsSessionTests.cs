using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Adapters;
using TAOM.Client.Features.SeatOfSeeing.CompanyCards;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The company cards session: when the strip shows and hides, what it reads and when, how a click acts, and that it always lets go of the vanilla cards.</summary>
[TestClass]
public class CompanyCardsSessionTests
{
    private FakeCompanyCardsAdapter _adapter = null!;
    private FakeSeatSettings _settings = null!;
    private IModLogger _logger = null!;
    private CompanyCardsSession _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        SeatPresence.Set(true);
        _adapter = new FakeCompanyCardsAdapter();
        _settings = new FakeSeatSettings { CompanyCards = true };
        _logger = Substitute.For<IModLogger>();
        _sut = new CompanyCardsSession(_adapter, _settings, _logger);
    }

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    private static CompanyRead Company(int index, int units, int joined = 0, int moved = 0, float morale = 55f, bool ammo = false, float ammoShare = 0f,
        string troop = "t_spear", int tier = 3, bool selectable = true) =>
        new(index, units, selectable && units > 0, 1, morale, ammo, ammoShare,
            units > 0 ? new List<TroopCount> { new(troop, units, tier) } : new List<TroopCount>(), joined, moved);

    private void Tick(float real, float mission = 0f)
    {
        _adapter.Real = real;
        _adapter.Mission = mission;
        _sut.Tick();
    }

    private CompanyCardVM CardOf(int index) => _sut.ViewModel.Cards.Single(card => card.Index == index);

    [TestMethod]
    public void Tick_NotSeated_ShowsNothingAndTouchesNoVanillaCard()
    {
        _adapter.Facts = _adapter.Facts with { Seated = false };

        Tick(0f);

        Assert.AreEqual(0, _adapter.Strips.Count);
        Assert.AreEqual(0, _adapter.VanillaWrites.Count);
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
    }

    [TestMethod]
    public void Tick_SeatedInABattle_ShowsTheStripOnce_HidesTheVanillaCards_AndReservesTheBottom()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(1, 30) };

        Tick(0f);
        Tick(0.016f);

        CollectionAssert.AreEqual(new[] { (true, true) }, _adapter.Strips);
        Assert.IsTrue(_sut.ViewModel.IsShown);
        Assert.IsTrue(_adapter.VanillaWrites.All(write => write), "the vanilla cards stay hidden every frame while the strip shows");
        Assert.AreEqual(2, _adapter.VanillaWrites.Count);
        Assert.AreEqual(170f, SeatPresence.CardsBottomReserve, 0.01f);
    }

    [TestMethod]
    public void Tick_EachCard_HasTheMarksOfItsOwnCompany()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(3, 30) };

        Tick(0f);

        Assert.AreSame(_adapter.Marks[0], _sut.ViewModel.Cards[0].Marks);
        Assert.AreSame(_adapter.Marks[3], _sut.ViewModel.Cards[1].Marks);
        Assert.AreNotSame(_adapter.Marks[0], _adapter.Marks[3]);
    }

    [TestMethod]
    public void Tick_CursorHidden_ShowsTheStripButNotClickable()
    {
        _adapter.Facts = _adapter.Facts with { CursorShown = false };
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };

        Tick(0f);

        CollectionAssert.AreEqual(new[] { (true, false) }, _adapter.Strips);
    }

    [TestMethod]
    public void Tick_TheHideKeyInForce_KeepsTheStripUpButDropsItsMouseMask_ThenBack()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f);

        _adapter.Facts = _adapter.Facts with { UiHidden = true };
        Tick(0.1f);
        _adapter.Facts = _adapter.Facts with { UiHidden = false };
        Tick(0.2f);

        CollectionAssert.AreEqual(new[] { (true, true), (true, false), (true, true) }, _adapter.Strips);
    }

    [TestMethod]
    public void Tick_LeavingTheSeat_HidesTheStrip_ReleasesTheVanillaCards_AndClearsTheReserve()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f);
        SeatPresence.SetPointerOverCard(true);

        _adapter.Facts = _adapter.Facts with { Seated = false };
        Tick(0.1f);

        Assert.AreEqual((false, false), _adapter.Strips.Last());
        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.IsFalse(_adapter.VanillaWrites.Last(), "the vanilla cards come back");
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
        Assert.IsFalse(SeatPresence.PointerOverCard);
    }

    [TestMethod]
    public void Tick_TheSettingTurnedOffWhileShown_HidesAtOnceAndGivesTheVanillaCardsBack()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f);

        _settings.CompanyCards = false;
        Tick(0.016f);

        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.IsFalse(_adapter.VanillaWrites.Last());
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
    }

    [DataTestMethod]
    [DataRow("deployment")]
    [DataRow("fords")]
    [DataRow("network")]
    [DataRow("noui")]
    [DataRow("hidebattleui")]
    public void Tick_WhereTheStripNeverShows_ItNeverHidesAVanillaCard(string reason)
    {
        _adapter.Facts = reason switch
        {
            "deployment" => _adapter.Facts with { Deployment = true },
            "fords" => _adapter.Facts with { FordsOfWar = true },
            "network" => _adapter.Facts with { NetworkSession = true },
            "noui" => _adapter.Facts with { OrderUiPresent = false },
            _ => _adapter.Facts with { HideBattleUi = true },
        };

        Tick(0f);
        Tick(1f);

        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.AreEqual(0, _adapter.VanillaWrites.Count);
    }

    [TestMethod]
    public void Tick_ReadsTheCompaniesEveryHalfSecondWhileShown()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };

        Tick(0f);
        Tick(0.3f);
        Tick(0.49f);
        Assert.AreEqual(1, _adapter.PollDetails.Count);
        Tick(0.5f);
        Tick(0.9f);

        Assert.AreEqual(2, _adapter.PollDetails.Count);
        Assert.IsTrue(_adapter.PollDetails.All(detail => detail), "the strip needs the morale and the ammunition too");
    }

    [TestMethod]
    public void Tick_WhileNotSeated_StillCountsTheCompaniesEveryTwoSeconds_WithoutDetail()
    {
        _adapter.Facts = _adapter.Facts with { Seated = false };
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };

        Tick(0f);
        Tick(1.9f);
        Tick(2.0f);

        CollectionAssert.AreEqual(new[] { false, false }, _adapter.PollDetails);
    }

    [TestMethod]
    public void Tick_TheSettingOff_ReadsNothing()
    {
        _settings.CompanyCards = false;

        Tick(0f);
        Tick(5f);

        Assert.AreEqual(0, _adapter.PollDetails.Count);
    }

    [TestMethod]
    public void Tick_WhileNotSeated_TheBaselineStillFollowsTheBattle_SoALateEntryShowsTheLosses()
    {
        _adapter.Facts = _adapter.Facts with { Seated = false };
        _adapter.Companies = new List<CompanyRead> { Company(0, 100) };
        Tick(0f, mission: 0f);
        _adapter.Companies = new List<CompanyRead> { Company(0, 40) };
        Tick(10f, mission: 10f);

        _adapter.Facts = _adapter.Facts with { Seated = true };
        Tick(10.1f, mission: 10.1f);

        Assert.AreEqual(0.4f, CardOf(0).StrengthWidth / CompanyCardLayout.InnerWidth(CardOf(0).CardWidth), 0.001f);
        Assert.AreEqual("40", CardOf(0).CountText);
    }

    [TestMethod]
    public void Cards_OnlyCompaniesWithSoldiersShow_InTheOrderOfTheNumberKeys()
    {
        _adapter.Companies = new List<CompanyRead> { Company(5, 10), Company(0, 20), Company(3, 0), Company(2, 15) };

        Tick(0f);

        CollectionAssert.AreEqual(new[] { 0, 2, 5 }, _sut.ViewModel.Cards.Select(card => card.Index).ToArray());
    }

    [TestMethod]
    public void Cards_CarryTheCountTheMoraleAndTheStrengthBar()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 80, morale: 61.7f) };
        Tick(0f);
        _adapter.Companies = new List<CompanyRead> { Company(0, 60, morale: 61.7f) };
        Tick(0.5f);

        var card = CardOf(0);
        Assert.AreEqual("60", card.CountText);
        Assert.AreEqual("61", card.MoraleText);
        Assert.AreEqual(CompanyCardLayout.InnerWidth(card.CardWidth) * 0.75f, card.StrengthWidth, 0.01f);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Cards_NonFiniteMorale_FormatsAsZero(float morale)
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50, morale: morale) };

        Tick(0f);

        Assert.AreEqual("0", CardOf(0).MoraleText);
    }

    [TestMethod]
    public void Cards_ARangedCompanyShowsItsAmmunitionBar_AMeleeCompanyDoesNot()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 40, ammo: true, ammoShare: 0.25f), Company(1, 40) };

        Tick(0f);

        Assert.IsTrue(CardOf(0).HasAmmo);
        Assert.AreEqual(CompanyCardLayout.InnerWidth(CardOf(0).CardWidth) * 0.25f, CardOf(0).AmmoWidth, 0.01f);
        Assert.IsFalse(CardOf(1).HasAmmo);
    }

    [TestMethod]
    public void Cards_TheMainTroopGivesTheTierIconAndAsksForOnePortrait()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 40, troop: "t_archer", tier: 4) };

        Tick(0f);
        Tick(0.5f);
        Tick(1f);

        Assert.AreEqual("General\\TroopTierIcons\\icon_tier_4", CardOf(0).TierSprite);
        Assert.IsTrue(CardOf(0).HasTier);
        CollectionAssert.AreEqual(new[] { "t_archer" }, _adapter.PortraitAsks);
    }

    [TestMethod]
    public void Cards_ReinforcementsShowAPlusForTenMissionSeconds()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f, mission: 0f);
        Tick(10f, mission: 10f);
        _adapter.Companies = new List<CompanyRead> { Company(0, 60, joined: 10) };
        Tick(10.5f, mission: 10.5f);
        Assert.IsTrue(CardOf(0).IsReinforced);

        _adapter.Companies = new List<CompanyRead> { Company(0, 60) };
        Tick(21f, mission: 21f);
        Assert.IsFalse(CardOf(0).IsReinforced);
        Assert.AreEqual(1f, CardOf(0).StrengthWidth / CompanyCardLayout.InnerWidth(CardOf(0).CardWidth), 0.001f, "the baseline grew with the joiners: 60 of 60");
    }

    [TestMethod]
    public void Cards_ATransferMovesTheBaselineWithTheSoldiers_NotALoss()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 100), Company(1, 50) };
        Tick(0f, mission: 0f);
        Tick(10f, mission: 10f);

        _adapter.Companies = new List<CompanyRead> { Company(0, 70, moved: -30), Company(1, 80, moved: 30) };
        Tick(10.5f, mission: 10.5f);

        Assert.AreEqual(1f, CardOf(0).StrengthWidth / CompanyCardLayout.InnerWidth(CardOf(0).CardWidth), 0.001f);
        Assert.AreEqual(1f, CardOf(1).StrengthWidth / CompanyCardLayout.InnerWidth(CardOf(1).CardWidth), 0.001f);
        Assert.IsFalse(CardOf(1).IsReinforced);
    }

    [TestMethod]
    public void Cards_ACompanyThatDropsToZero_KeepsItsCardGreyedWithACountOfZero()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(1, 30) };
        Tick(0f);
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(1, 0) };
        Tick(0.5f);

        Assert.AreEqual(2, _sut.ViewModel.Cards.Count);
        Assert.IsTrue(CardOf(1).IsGreyed);
        Assert.AreEqual("0", CardOf(1).CountText);
        Assert.AreEqual(0f, CardOf(1).StrengthWidth);
        Assert.IsFalse(CardOf(0).IsGreyed);
    }

    [TestMethod]
    public void Cards_TheSelectionIsReadEveryFrame()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(1, 30) };
        Tick(0f);
        Assert.IsFalse(CardOf(0).IsSelected);

        _adapter.Selected.Add(1);
        Tick(0.016f);

        Assert.IsTrue(CardOf(1).IsSelected);
        Assert.IsFalse(CardOf(0).IsSelected);
    }

    [TestMethod]
    public void Cards_AreSizedFromThePageWidth_AndTheReserveFollowsTheHeight()
    {
        _adapter.Page = new CardsPage(800f, 1f);
        _adapter.Companies = Enumerable.Range(0, 8).Select(i => Company(i, 10)).ToList();

        Tick(0f);

        var width = CardOf(0).CardWidth;
        Assert.AreEqual(90.5f, width, 0.01f);
        Assert.AreEqual(width * 150f / 110f, CardOf(0).CardHeight, 0.01f);
        Assert.IsTrue(CardOf(0).PortraitWidth >= CompanyCardLayout.InnerWidth(width), "the portrait covers the space inside the frame");
        Assert.AreEqual(CompanyCardLayout.PortraitHeight(CardOf(0).CardHeight), CardOf(0).PortraitHeight, 0.01f);
        Assert.AreEqual(CompanyCardLayout.BottomReserve(CardOf(0).CardHeight, true), SeatPresence.CardsBottomReserve, 0.01f);
    }

    [TestMethod]
    public void Click_APlainClick_ReplacesTheSelection()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(2, 30) };
        Tick(0f);

        CardOf(2).ExecuteClick();

        CollectionAssert.AreEqual(new[] { (2, SeatSelectAction.ReplaceWith) }, _adapter.Selects);
    }

    [TestMethod]
    public void Click_WithAModifier_AddsAndRemoves()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(2, 30) };
        _adapter.Keys = CardKeys.Ctrl;
        Tick(0f);
        _adapter.Selected.Add(0);

        CardOf(2).ExecuteClick();
        _adapter.Selected.Add(2);
        _adapter.Real = 5f;
        CardOf(2).ExecuteClick();

        CollectionAssert.AreEqual(new[] { (2, SeatSelectAction.Add), (2, SeatSelectAction.Remove) }, _adapter.Selects);
    }

    [TestMethod]
    public void Click_ShiftAfterAPlainClick_SelectsTheRangeThroughSelectRange()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50), Company(2, 30), Company(3, 30), Company(5, 30) };
        Tick(0f);
        CardOf(2).ExecuteClick();
        _adapter.Selects.Clear();
        _adapter.Keys = CardKeys.Shift;
        _adapter.Real = 5f;

        CardOf(5).ExecuteClick();

        Assert.AreEqual(0, _adapter.Selects.Count);
        Assert.AreEqual(1, _adapter.SelectRanges.Count);
        CollectionAssert.AreEqual(new[] { 2, 3, 5 }, _adapter.SelectRanges[0]);
    }

    [TestMethod]
    public void Click_ADoubleClick_AsksTheViewToFlyToTheCompany_AndSelectsNothingTheSecondTime()
    {
        _adapter.Companies = new List<CompanyRead> { Company(2, 30) };
        _adapter.Centre = (123f, 456f);
        Tick(0f);
        _adapter.Real = 10f;
        CardOf(2).ExecuteClick();
        _adapter.Selected.Add(2);
        _adapter.Real = 10.2f;

        CardOf(2).ExecuteClick();

        Assert.AreEqual(1, _adapter.Selects.Count, "only the first click selects");
        Assert.IsTrue(SeatPresence.TakeLookAt(out var x, out var y));
        Assert.AreEqual(123f, x);
        Assert.AreEqual(456f, y);
    }

    [TestMethod]
    public void Click_ADoubleClickOnACompanyWithNoPlace_FliesNowhere()
    {
        _adapter.Companies = new List<CompanyRead> { Company(2, 30) };
        _adapter.Centre = null;
        Tick(0f);
        _adapter.Real = 10f;
        CardOf(2).ExecuteClick();
        _adapter.Real = 10.1f;

        CardOf(2).ExecuteClick();

        Assert.IsFalse(SeatPresence.TakeLookAt(out _, out _));
    }

    [TestMethod]
    public void Click_AfterTheStripHid_DoesNothing()
    {
        _adapter.Companies = new List<CompanyRead> { Company(2, 30) };
        Tick(0f);
        var card = CardOf(2);
        _adapter.Facts = _adapter.Facts with { Seated = false };
        Tick(0.1f);

        card.ExecuteClick();

        Assert.AreEqual(0, _adapter.Selects.Count);
    }

    [TestMethod]
    public void Finish_ReleasesTheVanillaCardsTheStripAndTheReserve_Once()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f);

        _sut.Finish();
        _sut.Finish();

        Assert.IsFalse(_adapter.VanillaWrites.Last());
        Assert.AreEqual(1, _adapter.Drops);
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.AreEqual(0, _sut.ViewModel.Cards.Count, "the strip's view model is finalized");
    }

    [TestMethod]
    public void Finish_WhenTheStripNeverShowed_TouchesNoVanillaCard()
    {
        _adapter.Facts = _adapter.Facts with { Seated = false };
        Tick(0f);

        _sut.Finish();

        Assert.AreEqual(0, _adapter.VanillaWrites.Count);
        Assert.AreEqual(1, _adapter.Drops);
    }

    [TestMethod]
    public void Tick_AfterFinish_DoesNothing()
    {
        _sut.Finish();

        Tick(1f);

        Assert.AreEqual(0, _adapter.FactReads);
    }

    [TestMethod]
    public void Tick_AFaultInAnEngineRead_GivesTheVanillaCardsBack_LogsOnce_AndStaysOff()
    {
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };
        Tick(0f);

        _adapter.ReadThrows = new InvalidOperationException("boom");
        Tick(0.1f);
        Tick(0.2f);

        Assert.IsTrue(_sut.Faulted);
        Assert.IsFalse(_adapter.VanillaWrites.Last());
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
        Assert.AreEqual((false, false), _adapter.Strips.Last());
        _logger.Received(1).LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void Tick_FailedLayerBuild_KeepsVanillaCardsAndReservesNothing()
    {
        _adapter.StripBuilds = false;
        _adapter.Companies = new List<CompanyRead> { Company(0, 50) };

        Tick(0f);
        Tick(0.5f);

        Assert.IsFalse(_sut.ViewModel.IsShown);
        Assert.AreEqual(0, _adapter.VanillaWrites.Count);
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
        Assert.AreEqual(1, _adapter.Strips.Count);
    }
}
