using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>Where the panel set goes (build-spec 10): before the legacy layout's trailing Return, last everywhere else.</summary>
[TestClass]
public class MarshalPanelRulesTests
{
    [TestMethod]
    public void SetIndex_LegacyWithATrailingReturn_GoesBeforeIt_SoItTakesTheEighthShortcut()
    {
        Assert.AreEqual(7, MarshalPanelRules.SetIndex(MarshalPanelRules.LegacyLayout, setCount: 8, lastIsReturn: true));
    }

    [TestMethod]
    public void SetIndex_LegacyOnAGamepad_HasNoTrailingReturn_AndGoesLast()
    {
        Assert.AreEqual(3, MarshalPanelRules.SetIndex(MarshalPanelRules.LegacyLayout, setCount: 3, lastIsReturn: false));
    }

    [TestMethod]
    public void SetIndex_TheDefaultLayout_GoesLast_EvenWhenItsLastSetIsAReturn()
    {
        Assert.AreEqual(9, MarshalPanelRules.SetIndex(0, setCount: 9, lastIsReturn: false));
        Assert.AreEqual(5, MarshalPanelRules.SetIndex(0, setCount: 5, lastIsReturn: true), "only the legacy layout keeps a Return it must stay in front of");
    }

    [TestMethod]
    public void SetIndex_AnEmptyList_IsIndexZero()
    {
        Assert.AreEqual(0, MarshalPanelRules.SetIndex(MarshalPanelRules.LegacyLayout, setCount: 0, lastIsReturn: true));
        Assert.AreEqual(0, MarshalPanelRules.SetIndex(0, 0, false));
    }

    // The screenshot case: the set is the tenth row, so its four-entry column starts at 867 of 1080 and ends at 1199.
    [TestMethod]
    public void ColumnShift_AColumnThatEndsBelowTheScreen_MovesUpByTheOverflowPlusTheMargin()
    {
        Assert.AreEqual(-(1199f - (1080f - 20f)), MarshalPanelRules.ColumnShift(top: 867f, height: 332f, pageHeight: 1080f, margin: 20f), 0.001f);
    }

    [TestMethod]
    public void ColumnShift_AColumnThatFits_StaysWhereVanillaPutsIt()
    {
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: 120f, height: 664f, pageHeight: 1080f, margin: 20f), 0.001f);
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: 700f, height: 360f, pageHeight: 1080f, margin: 20f), 0.001f, "ends exactly on the margin");
    }

    [TestMethod]
    public void ColumnShift_AColumnTallerThanTheScreen_StopsAtTheTopMargin()
    {
        Assert.AreEqual(-(300f - 20f), MarshalPanelRules.ColumnShift(top: 300f, height: 2000f, pageHeight: 1080f, margin: 20f), 0.001f);
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: 10f, height: 2000f, pageHeight: 1080f, margin: 20f), 0.001f, "already above the margin: never pushed down");
    }

    [TestMethod]
    public void ColumnShift_ANotYetMeasuredPage_IsZero()
    {
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: 867f, height: 332f, pageHeight: 0f, margin: 20f));
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: 867f, height: 0f, pageHeight: 1080f, margin: 20f));
        Assert.AreEqual(0f, MarshalPanelRules.ColumnShift(top: float.NaN, height: 332f, pageHeight: 1080f, margin: 20f));
    }

    [TestMethod]
    public void ColumnShift_BottomReserveOnlyBlocksTheBottom_NotTheUpwardRoom()
    {
        Assert.AreEqual(-70f, MarshalPanelRules.ColumnShift(top: 150f, height: 450f, pageHeight: 720f, topMargin: 20f, bottomMargin: 190f), 0.001f);
        Assert.AreEqual(-130f, MarshalPanelRules.ColumnShift(top: 150f, height: 600f, pageHeight: 720f, topMargin: 20f, bottomMargin: 190f), 0.001f);
    }
}
