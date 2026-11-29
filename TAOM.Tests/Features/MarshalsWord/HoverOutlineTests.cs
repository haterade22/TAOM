using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

[TestClass]
public sealed class HoverOutlineTests
{
    private sealed class HoverAdapter : IMarshalOutlineAdapter<int>
    {
        internal readonly Dictionary<int, uint> Wanted = new();
        internal readonly Dictionary<int, uint> Hovered = new();
        internal readonly List<(int Unit, uint? Colour)> Painted = new();
        internal int HoverReads;

        public void ReadWanted(Dictionary<int, uint> into)
        {
            foreach (var pair in Wanted)
                into[pair.Key] = pair.Value;
        }

        public void ReadHover(Dictionary<int, uint> into)
        {
            HoverReads++;
            foreach (var pair in Hovered)
                into[pair.Key] = pair.Value;
        }

        public void Paint(int unit, uint? colour) => Painted.Add((unit, colour));
    }

    [TestMethod]
    public void Colour_IsEmberOrange_AndDiffersFromTheGoldAndTheRedOfMarshalsWord()
    {
        Assert.AreEqual(0xFFFF8C1Au, MarshalTuning.HoverOutline);
        Assert.AreNotEqual(MarshalTuning.SelectedOutline, MarshalTuning.HoverOutline);
        Assert.AreNotEqual(MarshalTuning.MarkedOutline, MarshalTuning.HoverOutline);
    }

    [TestMethod]
    public void Applies_NeedsTheSettingASelectionAndAnEnemyUnderTheCursor()
    {
        Assert.IsTrue(HoverOutlineRule.Applies(true, 1, true));
        Assert.IsFalse(HoverOutlineRule.Applies(false, 1, true), "setting off");
        Assert.IsFalse(HoverOutlineRule.Applies(true, 0, true), "no company selected");
        Assert.IsFalse(HoverOutlineRule.Applies(true, 2, false), "nothing hostile under the cursor");
    }

    [TestMethod]
    public void Hover_WithMarshalOutlinesOff_PaintsTheHoveredUnits()
    {
        var adapter = new HoverAdapter { Hovered = { [7] = MarshalTuning.HoverOutline, [8] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);

        service.Pass(1.0, show: false, hover: true);

        Assert.AreEqual(2, service.PaintedCount);
        CollectionAssert.AreEquivalent(new[] { (7, (uint?)MarshalTuning.HoverOutline), (8, (uint?)MarshalTuning.HoverOutline) }, adapter.Painted);
    }

    [TestMethod]
    public void Hover_NeverOverwritesASelectedOrMarkedOutline()
    {
        var adapter = new HoverAdapter
        {
            Wanted = { [1] = MarshalTuning.SelectedOutline, [2] = MarshalTuning.MarkedOutline },
            Hovered = { [1] = MarshalTuning.HoverOutline, [2] = MarshalTuning.HoverOutline, [3] = MarshalTuning.HoverOutline },
        };
        var service = new MarshalOutlineService<int>(adapter);

        service.Pass(1.0, show: true, hover: true);

        CollectionAssert.AreEquivalent(
            new[] { (1, (uint?)MarshalTuning.SelectedOutline), (2, (uint?)MarshalTuning.MarkedOutline), (3, (uint?)MarshalTuning.HoverOutline) }, adapter.Painted);
    }

    [TestMethod]
    public void Hover_TheCursorLeaving_ClearsTheHoverOutlineInTheNextPass()
    {
        var adapter = new HoverAdapter { Hovered = { [7] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);
        service.Pass(1.0, show: false, hover: true);

        adapter.Hovered.Clear();
        service.Pass(1.25, show: false, hover: true);

        Assert.AreEqual(0, service.PaintedCount);
        Assert.AreEqual((7, (uint?)null), adapter.Painted.Last());
    }

    [TestMethod]
    public void Hover_TheSettingGoingOff_ClearsAndStopsReading()
    {
        var adapter = new HoverAdapter { Hovered = { [7] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);
        service.Pass(1.0, show: false, hover: true);
        var reads = adapter.HoverReads;

        service.Pass(1.25, show: false, hover: false);

        Assert.AreEqual(0, service.PaintedCount);
        Assert.AreEqual(reads, adapter.HoverReads, "the hover is not read while it is off");
        Assert.AreEqual((7, (uint?)null), adapter.Painted.Last());
    }

    [TestMethod]
    public void Hover_TheSameFormationStillHovered_PaintsNothingAgain()
    {
        var adapter = new HoverAdapter { Hovered = { [7] = MarshalTuning.HoverOutline, [8] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);
        service.Pass(1.0, show: false, hover: true);
        adapter.Painted.Clear();

        service.Pass(1.25, show: false, hover: true);
        service.Pass(1.5, show: false, hover: true);

        Assert.AreEqual(0, adapter.Painted.Count, "outlines change only when the hovered units change");
    }

    [TestMethod]
    public void Hover_ClearAllAndDrop_LeaveNoHoverOutlineOwed()
    {
        var adapter = new HoverAdapter { Hovered = { [7] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);
        service.Pass(1.0, show: false, hover: true);

        service.ClearAll();

        Assert.AreEqual(0, service.PaintedCount);
        Assert.AreEqual((7, (uint?)null), adapter.Painted.Last());
    }

    [TestMethod]
    public void Hover_ABecomesAMarkedTarget_TakesTheRedAndKeepsItWhenTheHoverLeaves()
    {
        var adapter = new HoverAdapter { Hovered = { [5] = MarshalTuning.HoverOutline } };
        var service = new MarshalOutlineService<int>(adapter);
        service.Pass(1.0, show: true, hover: true);

        adapter.Wanted[5] = MarshalTuning.MarkedOutline;
        service.Pass(1.25, show: true, hover: true);
        adapter.Hovered.Clear();
        service.Pass(1.5, show: true, hover: true);

        Assert.AreEqual((5, (uint?)MarshalTuning.MarkedOutline), adapter.Painted.Last());
        Assert.AreEqual(1, service.PaintedCount);
    }
}
