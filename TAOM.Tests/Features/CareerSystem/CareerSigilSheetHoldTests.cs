using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.UI;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Tests.Features.CareerSystem;

/// <summary>Issue #1712: the battle HUD holds only its career sigil's sheet and avoids per-frame reloads.</summary>
[TestClass]
public class CareerSigilSheetHoldTests
{
    private sealed class FakeSheets : ISpriteSheetAdapter
    {
        private readonly Dictionary<string, int> _sheetOf = new()
        {
            ["10003"] = 1,
            ["17000"] = 2,
        };

        public int[] InMemory { get; private set; } = Array.Empty<int>();

        public int Calls { get; private set; }

        public int SheetCount(string category) => category == SpriteSheetHolds.BannerIcons ? 2 : 0;

        public int SheetOf(string category, string spriteName) =>
            category == SpriteSheetHolds.BannerIcons && _sheetOf.TryGetValue(spriteName, out var sheet) ? sheet : 0;

        public IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets)
        {
            Calls++;
            InMemory = sheets.ToArray();
            return InMemory;
        }
    }

    private readonly FakeSheets _sheets = new();
    private readonly object _holder = new();
    private CareerSigilSheetHold _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        var holds = new SpriteSheetHolds(_sheets, Substitute.For<IModLogger>(), Substitute.For<IOutcomeLog>());
        _sut = new CareerSigilSheetHold(holds, _holder);
    }

    [TestMethod]
    public void Show_FirstSigil_HoldsItsSheet()
    {
        _sut.Show("10003");

        CollectionAssert.AreEqual(new[] { 1 }, _sheets.InMemory);
        Assert.AreEqual(1, _sheets.Calls);
    }

    [TestMethod]
    public void Show_SameSigilAgain_DoesNotCallHoldsAgain()
    {
        _sut.Show("10003");
        _sut.Show("10003");

        CollectionAssert.AreEqual(new[] { 1 }, _sheets.InMemory);
        Assert.AreEqual(1, _sheets.Calls);
    }

    [TestMethod]
    public void Show_AnotherSigil_SwapsToItsSheet()
    {
        _sut.Show("10003");
        _sut.Show("17000");

        CollectionAssert.AreEqual(new[] { 2 }, _sheets.InMemory);
        Assert.AreEqual(2, _sheets.Calls);
    }

    [TestMethod]
    public void Show_NoneBeforeAnySigil_HoldsNothing()
    {
        _sut.Show("");
        _sut.Show(null);

        CollectionAssert.AreEqual(Array.Empty<int>(), _sheets.InMemory);
        Assert.AreEqual(0, _sheets.Calls);
    }

    [TestMethod]
    public void Show_NoneAfterASigil_KeepsTheHeldSheet()
    {
        _sut.Show("10003");
        _sut.Show("");
        _sut.Show(null);

        CollectionAssert.AreEqual(new[] { 1 }, _sheets.InMemory);
        Assert.AreEqual(1, _sheets.Calls);
    }

    [TestMethod]
    public void Release_FreesTheHeldSheet_AndALaterSigilHoldsAgain()
    {
        _sut.Show("10003");
        _sut.Release();
        _sut.Release();

        CollectionAssert.AreEqual(Array.Empty<int>(), _sheets.InMemory);
        Assert.AreEqual(2, _sheets.Calls);

        _sut.Show("10003");
        CollectionAssert.AreEqual(new[] { 1 }, _sheets.InMemory);
    }
}
