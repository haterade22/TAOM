using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>Single click against double click on a card (the UI toolkit has no double click), and the selection action a card click gives.</summary>
[TestClass]
public class CompanyCardClickRuleTests
{
    [TestMethod]
    public void Step_AFirstPlainClick_ReplacesTheSelection_WithNoFly()
    {
        var rule = new CompanyCardClickRule();

        var click = rule.Step(2, 10f, modifier: false, alreadySelected: false, selectedCount: 0, panelOpen: false);

        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Step_ASecondClickOnTheSameCardWithinTheWindow_FliesAndSelectsNothing()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, false, false, 0, false);

        var click = rule.Step(2, 10.3f, false, true, 1, false);

        Assert.AreEqual(SeatSelectAction.None, click.Action);
        Assert.IsTrue(click.Fly);
    }

    [TestMethod]
    public void Step_ASecondClickAfterTheWindow_IsANewFirstClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, false, false, 0, false);

        var click = rule.Step(2, 10.4f, false, true, 3, false);

        Assert.IsFalse(click.Fly);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_ASecondClickOnAnotherCard_IsNoDoubleClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, false, false, 0, false);

        var click = rule.Step(3, 10.1f, false, false, 1, false);

        Assert.IsFalse(click.Fly);
        Assert.AreEqual(SeatSelectAction.ReplaceWith, click.Action);
    }

    [TestMethod]
    public void Step_AThirdQuickClick_IsANewFirstClick_BecauseThePairIsUsedUp()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, false, false, 0, false);
        rule.Step(2, 10.1f, false, true, 1, false);

        var third = rule.Step(2, 10.2f, false, true, 1, false);

        Assert.IsFalse(third.Fly);
    }

    [TestMethod]
    public void Step_AModifierClick_AddsOrRemoves_AndNeverPairs()
    {
        var rule = new CompanyCardClickRule();

        var add = rule.Step(2, 10f, modifier: true, alreadySelected: false, selectedCount: 1, panelOpen: false);
        var remove = rule.Step(2, 10.1f, modifier: true, alreadySelected: true, selectedCount: 2, panelOpen: false);

        Assert.AreEqual(SeatSelectAction.Add, add.Action);
        Assert.AreEqual(SeatSelectAction.Remove, remove.Action);
        Assert.IsFalse(remove.Fly);
    }

    [TestMethod]
    public void Step_ClickOnTheOnlySelectedCard_KeepsItWithNoFly()
    {
        var rule = new CompanyCardClickRule();

        var click = rule.Step(2, 10f, false, alreadySelected: true, selectedCount: 1, panelOpen: false);

        Assert.AreEqual(SeatSelectAction.None, click.Action);
        Assert.IsFalse(click.Fly);
    }

    [TestMethod]
    public void Reset_ForgetsThePendingClick()
    {
        var rule = new CompanyCardClickRule();
        rule.Step(2, 10f, false, false, 0, false);
        rule.Reset();

        Assert.IsFalse(rule.Step(2, 10.1f, false, true, 1, false).Fly);
    }
}
