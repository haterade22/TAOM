using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.FactionUI.Resources;
using TAOM.Tests.Features.LoadTimeStamps;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>Issue #1712: a sprite sheet is in memory only while a screen holds it.</summary>
[TestClass]
public class SpriteSheetHoldsTests
{
    private const string Icons = SpriteSheetHolds.BannerIcons;
    private const string Pictures = SpriteSheetHolds.LoadingPictures;

    private sealed class FakeSheets : ISpriteSheetAdapter
    {
        private readonly Dictionary<string, int> _sheetOf = new()
        {
            [Icons + "/10003"] = 1,
            [Icons + "/17000"] = 2,
            [Pictures + "/ui_loading_10"] = 2,
            [Pictures + "/ui_loading_2"] = 1,
        };

        public Dictionary<string, int[]> InMemory { get; } = new();

        public HashSet<string> Missing { get; } = new();

        public int Calls { get; private set; }

        public bool Fails { get; set; }

        public int SheetCount(string category) => category == Icons || category == Pictures ? 2 : 0;

        public int SheetOf(string category, string spriteName) => _sheetOf.TryGetValue(category + "/" + spriteName, out var sheet) ? sheet : 0;

        public IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets)
        {
            Calls++;
            if (Fails)
                throw new InvalidOperationException("no texture");
            var loaded = sheets.Where(s => !Missing.Contains(category + "/" + s)).ToArray();
            InMemory[category] = loaded;
            return loaded;
        }
    }

    private readonly FakeSheets _sheets = new();
    private readonly IModLogger _logger = Substitute.For<IModLogger>();
    private readonly IOutcomeLog _outcomes = Substitute.For<IOutcomeLog>();
    private readonly object _editor = new();
    private readonly object _otherEditor = new();
    private readonly object _hud = new();
    private SpriteSheetHolds _sut = null!;

    [TestInitialize]
    public void Setup() => _sut = new SpriteSheetHolds(_sheets, _logger, _outcomes);

    private void AssertInMemory(string category, params int[] expected) =>
        CollectionAssert.AreEqual(expected, _sheets.InMemory.TryGetValue(category, out var sheets) ? sheets : Array.Empty<int>());

    [TestMethod]
    public void HoldAll_LoadsEverySheet_AndReleaseFreesThem()
    {
        _sut.HoldAll(_editor, Icons);
        AssertInMemory(Icons, 1, 2);

        _sut.Release(_editor, Icons);
        AssertInMemory(Icons);
    }

    [TestMethod]
    public void Release_WithASecondEditorOpen_KeepsItsSheets()
    {
        _sut.HoldAll(_editor, Icons);
        _sut.HoldAll(_otherEditor, Icons);

        _sut.Release(_editor, Icons);
        AssertInMemory(Icons, 1, 2);

        _sut.Release(_otherEditor, Icons);
        AssertInMemory(Icons);
    }

    [TestMethod]
    public void Release_Twice_OrByAScreenThatHeldNothing_LeavesTheOtherHolderAlone()
    {
        _sut.HoldAll(_editor, Icons);
        _sut.HoldAll(_otherEditor, Icons);

        _sut.Release(_editor, Icons);
        _sut.Release(_editor, Icons);
        _sut.Release(new object(), Icons);

        AssertInMemory(Icons, 1, 2);
    }

    [TestMethod]
    [DataRow("10003", 1)]
    [DataRow("17000", 2)]
    public void HoldSheetOf_LoadsOnlyTheSheetOfThePicture(string glyph, int sheet)
    {
        _sut.HoldSheetOf(_hud, Icons, glyph);

        AssertInMemory(Icons, sheet);
    }

    [TestMethod]
    public void Release_OfTheEditor_LeavesTheSheetThatTheHudDrawsFrom()
    {
        _sut.HoldSheetOf(_hud, Icons, "17000");
        _sut.HoldAll(_editor, Icons);
        AssertInMemory(Icons, 1, 2);

        _sut.Release(_editor, Icons);

        AssertInMemory(Icons, 2);
    }

    [TestMethod]
    public void HoldSheetOf_ASecondPicture_TakesThePlaceOfTheFirst()
    {
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");
        _sut.HoldSheetOf("window", Pictures, "ui_loading_2");

        AssertInMemory(Pictures, 1);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("fs_loading_loading_erebor")]
    [DataRow("battle_terrain_a")]
    public void HoldSheetOf_APictureOutsideTheCategory_FreesTheLastSheet(string? shown)
    {
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");

        _sut.HoldSheetOf("window", Pictures, shown);

        AssertInMemory(Pictures);
    }

    [TestMethod]
    public void HoldSheetOf_TheSamePictureAgain_AsksTheEngineAgain()
    {
        // The engine frees a sheet by itself before each loading screen (UnloadImage), so "already held" proves nothing.
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");

        Assert.AreEqual(2, _sheets.Calls);
    }

    [TestMethod]
    public void Holds_OfOneCategory_DoNotTouchTheOther()
    {
        _sut.HoldAll(_editor, Icons);
        _sut.HoldSheetOf("window", Pictures, "ui_loading_2");

        _sut.Release(_editor, Icons);

        AssertInMemory(Pictures, 1);
    }

    [TestMethod]
    public void HoldAll_OfACategoryTheEngineDoesNotKnow_HoldsNothing()
    {
        _sut.HoldAll(_editor, "ui_gone");

        AssertInMemory("ui_gone");
    }

    [TestMethod]
    public void Hold_ThatFails_WarnsOnceAndNeverThrows()
    {
        _sheets.Fails = true;

        _sut.HoldAll(_editor, Icons);
        _sut.Release(_editor, Icons);

        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Icons) && m.Contains("no texture")));
    }

    [TestMethod]
    public void Log_NamesAChangeOfSheets_AndIsSilentWithoutOne()
    {
        _sut.HoldSheetOf("window", Pictures, "fs_loading_loading_erebor");
        _logger.DidNotReceive().LogInfo(Arg.Any<string>());

        _sut.HoldAll(_editor, Icons);
        _sut.HoldAll(_otherEditor, Icons);

        _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("none -> 1+2")));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference HoldTemporaryEditor()
    {
        var editor = new object();
        _sut.HoldAll(editor, Icons);
        return new WeakReference(editor);
    }

    [TestMethod]
    public void OnGameEnd_DropsEveryBannerIconHolderAndUnrootsIt_AndNextEditorHoldsAgain()
    {
        var held = HoldTemporaryEditor();
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");
        AssertInMemory(Icons, 1, 2);

        _sut.OnGameEnd();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        AssertInMemory(Icons);
        AssertInMemory(Pictures, 2);
        Assert.IsFalse(held.IsAlive, "the ended screen must not stay rooted in SpriteSheetHolds");

        _sut.HoldAll(_editor, Icons);
        AssertInMemory(Icons, 1, 2);
    }

    [TestMethod]
    public void OnGameEnd_WithALiveHolder_WritesALineOfItsOwn_NotTheOneOfAScreenThatLetGo()
    {
        _sut.HoldAll(_editor, Icons);

        _sut.OnGameEnd();

        _outcomes.Received(1).Pass(SpriteSheetHolds.BannerIconsCheckId, "1+2->none by=game-end", "from=1+2 to=none by=game-end");
        _outcomes.DidNotReceive().Pass(SpriteSheetHolds.BannerIconsCheckId, "1+2->none", Arg.Any<string>());
    }

    [TestMethod]
    public void OnGameEnd_WhenTheEngineThrows_NeverThrowsOn_AndTheNextEditorLoadsAgain()
    {
        _sut.HoldAll(_editor, Icons);
        _sheets.Fails = true;

        _sut.OnGameEnd();

        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Icons)));
        _outcomes.Received(1).Fail(SpriteSheetHolds.BannerIconsCheckId, "error:InvalidOperationException", "reason=InvalidOperationException");
        _sheets.Fails = false;
        _sut.HoldAll(_editor, Icons);
        AssertInMemory(Icons, 1, 2);
    }

    [TestMethod]
    public void OnGameEnd_WhenNothingIsHeld_DoesNothing()
    {
        _sut.OnGameEnd();

        Assert.AreEqual(0, _sheets.Calls);
    }

    [TestMethod]
    public void Hold_ThatFailsInBothCategories_WarnsOnceForEachCategoryAndReportsOutcomeFailure()
    {
        _sheets.Fails = true;

        _sut.HoldAll(_editor, Icons);
        _sut.Release(_editor, Icons);
        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");
        _sut.HoldSheetOf("window", Pictures, "ui_loading_2");

        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Icons) && m.Contains("no texture")));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Pictures) && m.Contains("no texture")));
        _outcomes.Received().Fail(SpriteSheetHolds.BannerIconsCheckId, "error:InvalidOperationException", "reason=InvalidOperationException");
        _outcomes.Received().Fail(SpriteSheetHolds.LoadingPicturesCheckId, "error:InvalidOperationException", "reason=InvalidOperationException");
    }

    [TestMethod]
    public void KeepOnly_WhenARequestedSheetIsMissing_LogsOnlyLoadedSheetsAndFailsItsCategory()
    {
        _sheets.Missing.Add(Icons + "/2");

        _sut.HoldAll(_editor, Icons);

        AssertInMemory(Icons, 1);
        _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("none -> 1,") && !m.Contains("1+2")));
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Icons) && m.Contains("missing sheets 2")));
        _outcomes.Received(1).Fail(SpriteSheetHolds.BannerIconsCheckId, "missing:2", "reason=missing-sheets wanted=1+2 loaded=1");
        _outcomes.DidNotReceive().Pass(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void KeepOnly_WhenTheOnlyRequestedSheetIsMissing_LogsNoTransitionAndFailsItsCategory()
    {
        _sheets.Missing.Add(Pictures + "/2");

        _sut.HoldSheetOf("window", Pictures, "ui_loading_10");

        AssertInMemory(Pictures);
        _logger.DidNotReceive().LogInfo(Arg.Any<string>());
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains(Pictures) && m.Contains("missing sheets 2")));
        _outcomes.Received(1).Fail(SpriteSheetHolds.LoadingPicturesCheckId, "missing:2", "reason=missing-sheets wanted=2 loaded=none");
        _outcomes.DidNotReceive().Pass(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void Outcomes_UseValidIds_ReportTransitionsWithoutTiming_AndKeepTimingInInfoLog()
    {
        Assert.IsTrue(OutcomeLog.IsValidId(SpriteSheetHolds.BannerIconsCheckId), SpriteSheetHolds.BannerIconsCheckId);
        Assert.IsTrue(OutcomeLog.IsValidId(SpriteSheetHolds.LoadingPicturesCheckId), SpriteSheetHolds.LoadingPicturesCheckId);
        var checkLogger = Substitute.For<IModLogger>();
        var sut = new SpriteSheetHolds(_sheets, _logger, new OutcomeLog(checkLogger, new FakeStampClock(), () => 0));

        sut.HoldAll(_editor, Icons);
        sut.Release(_editor, Icons);
        sut.HoldSheetOf(_hud, Icons, "10003");
        sut.Release(_hud, Icons);
        sut.HoldSheetOf("window", Pictures, "ui_loading_10");
        sut.HoldSheetOf("window", Pictures, "fs_loading_loading_erebor");

        var lines = checkLogger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IModLogger.LogInfo))
            .Select(c => (string)c.GetArguments()[0])
            .ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "[Check] id=taom.sprite-sheets.banner-icons result=pass from=none to=1+2",
            "[Check] id=taom.sprite-sheets.banner-icons result=pass from=1+2 to=none",
            "[Check] id=taom.sprite-sheets.banner-icons result=pass from=none to=1",
            "[Check] id=taom.sprite-sheets.banner-icons result=pass from=1 to=none",
            "[Check] id=taom.sprite-sheets.loading-pictures result=pass from=none to=2",
            "[Check] id=taom.sprite-sheets.loading-pictures result=pass from=2 to=none",
        }, lines);
        _logger.Received(6).LogInfo(Arg.Is<string>(m => m.EndsWith(" ms", StringComparison.Ordinal)));
    }
}
