using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>Single click against double click on a card (the UI toolkit has no double click), and the selection action a card click gives.</summary>
[TestClass]
public class CompanyCardClickRuleTests
{
    private static readonly int[] Strip = { 0, 2, 3, 5, 6, 7 };

    [TestMethod]
    public void Step_AFirstPlainClick_ReplacesTheSelection_WithNoFly()
    {
        var rule = new CompanyCardClickRule();

        var click = rule.Step(2, 10f, keys: CardKeys.None, alreadySelected: false, selectedCount: 0, panelOpen: false, strip: Strip);

        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Step_ASecondClickOnTheSameCardWithinTheWindow_FliesAndSelectsNothing()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, CardKeys.None, false, 0, false, Strip);

        var click = rule.Step(2, 10.3f, CardKeys.None, true, 1, false, Strip);

        Assert.AreEqual(SeatSelectAction.None, click.Action);
        Assert.IsTrue(click.Fly);
    }

    [TestMethod]
    public void Step_ASecondClickAfterTheWindow_IsANewFirstClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, CardKeys.None, false, 0, false, Strip);

        var click = rule.Step(2, 10.4f, CardKeys.None, true, 3, false, Strip);

        Assert.IsFalse(click.Fly);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_ASecondClickOnAnotherCard_IsNoDoubleClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, CardKeys.None, false, 0, false, Strip);

        var click = rule.Step(3, 10.1f, CardKeys.None, false, 1, false, Strip);

        Assert.IsFalse(click.Fly);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_AThirdQuickClick_IsANewFirstClick_BecauseThePairIsUsedUp()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, CardKeys.None, false, 0, false, Strip);
        rule.Step(2, 10.1f, CardKeys.None, true, 1, false, Strip);

        var third = rule.Step(2, 10.2f, CardKeys.None, true, 1, false, Strip);

        Assert.IsFalse(third.Fly);
    }

    [TestMethod]
    public void Step_AModifierClick_AddsOrRemoves_AndNeverPairs()
    {
        var rule = new CompanyCardClickRule();

        var add = rule.Step(2, 10f, keys: CardKeys.Ctrl, alreadySelected: false, selectedCount: 1, panelOpen: false, strip: Strip);
        var remove = rule.Step(2, 10.1f, keys: CardKeys.Ctrl, alreadySelected: true, selectedCount: 2, panelOpen: false, strip: Strip);

        Assert.AreEqual(SeatSelectAction.Add, add.Action);
        Assert.AreEqual(SeatSelectAction.Remove, remove.Action);
        Assert.IsFalse(remove.Fly);
    }

    [TestMethod]
    public void Step_ClickOnTheOnlySelectedCard_KeepsItWithNoFly()
    {
        var rule = new CompanyCardClickRule();

        var click = rule.Step(2, 10f, CardKeys.None, alreadySelected: true, selectedCount: 1, panelOpen: false, strip: Strip);

        Assert.AreEqual(SeatSelectAction.None, click.Action);
        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Reset_ForgetsThePendingClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, CardKeys.None, false, 0, false, Strip);
        rule.Reset();

        Assert.IsFalse(rule.Step(2, 10.1f, CardKeys.None, true, 1, false, Strip).Fly);
    }

    private static CardClick Click(CompanyCardClickRule rule, int index, float at, CardKeys keys, bool selected = false, int count = 0)
        => rule.Step(index, at, keys, selected, count, false, Strip);

    [TestMethod]
    public void Step_ShiftClick_SelectsEveryCardFromTheAnchorToTheClick_InStripOrder()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 2, 10f, CardKeys.None);

        var click = Click(rule, 6, 20f, CardKeys.Shift, selected: false, count: 1);

        CollectionAssert.AreEqual(new[] { 2, 3, 5, 6 }, click.Range!.ToArray());
        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Step_ShiftClickBeforeTheAnchor_SelectsTheSameRange_InStripOrder()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 6, 10f, CardKeys.None);

        var click = Click(rule, 2, 20f, CardKeys.Shift);

        CollectionAssert.AreEqual(new[] { 2, 3, 5, 6 }, click.Range!.ToArray());
    }

    [TestMethod]
    public void Step_ShiftClickOnTheAnchor_SelectsThatOneCard()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 3, 10f, CardKeys.None);

        var click = Click(rule, 3, 20f, CardKeys.Shift);

        CollectionAssert.AreEqual(new[] { 3 }, click.Range!.ToArray());
    }

    [TestMethod]
    public void Step_ShiftClickKeepsTheAnchor_SoASecondShiftClickRangesFromTheSameCard()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 2, 10f, CardKeys.None);
        Click(rule, 6, 20f, CardKeys.Shift);

        var click = Click(rule, 3, 30f, CardKeys.Shift);

        CollectionAssert.AreEqual(new[] { 2, 3 }, click.Range!.ToArray());
    }

    [TestMethod]
    public void Step_ShiftClickWithNoAnchor_ActsLikeAPlainClick()
    {
        var rule = new CompanyCardClickRule();

        var click = Click(rule, 5, 10f, CardKeys.Shift);

        Assert.IsNull(click.Range);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_ShiftClick_WhenTheAnchorCardLeftTheStrip_ActsLikeAPlainClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(4, 10f, CardKeys.None, false, 0, false, Strip);

        var click = Click(rule, 5, 20f, CardKeys.Shift);

        Assert.IsNull(click.Range);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_CtrlClick_TogglesOneCard_AndMovesTheAnchorThere()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 0, 10f, CardKeys.None);

        var add = Click(rule, 5, 20f, CardKeys.Ctrl, selected: false, count: 1);
        var range = Click(rule, 7, 30f, CardKeys.Shift, selected: false, count: 2);

        Assert.AreEqual(SeatSelectAction.Add, add.Action);
        Assert.IsNull(add.Range);
        CollectionAssert.AreEqual(new[] { 5, 6, 7 }, range.Range!.ToArray());
    }

    [TestMethod]
    public void Step_ShiftClick_NeverPairsIntoADoubleClick()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 2, 10f, CardKeys.None);

        var click = Click(rule, 2, 10.1f, CardKeys.Shift);

        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Reset_ForgetsTheAnchor()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 2, 10f, CardKeys.None);
        rule.Reset();

        Assert.IsNull(Click(rule, 6, 20f, CardKeys.Shift).Range);
    }

    [TestMethod]
    public void Step_ShiftClickWithNoAnchor_NeverArmsDoubleClick_ForAFollowingPlainClick()
    {
        var rule = new CompanyCardClickRule();
        Click(rule, 2, 10f, CardKeys.Shift);

        var followUp = Click(rule, 2, 10.2f, CardKeys.None, selected: true, count: 1);

        Assert.IsFalse(followUp.Fly);
    }
}
