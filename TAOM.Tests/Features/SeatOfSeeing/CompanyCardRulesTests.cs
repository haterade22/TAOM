using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The pure rules of the Company Cards strip: strength, role and tier pictures, which cards show, and who the strip claims a click from.</summary>
[TestClass]
public class CompanyCardRulesTests
{
    private static CompanyRead Read(int index, int units, bool selectable = true) =>
        new(index, units, selectable, 0, 0f, false, 0f, new List<TroopCount>(), 0, 0);

    [DataTestMethod]
    [DataRow(80, 100, 0.8f)]
    [DataRow(0, 100, 0f)]
    [DataRow(120, 100, 1f)]
    [DataRow(5, 0, 1f)]
    [DataRow(0, 0, 0f)]
    [DataRow(-3, 100, 0f)]
    public void Strength_AliveAgainstBaseline_ClampedToZeroAndOne(int alive, int baseline, float expected) =>
        Assert.AreEqual(expected, CompanyCardRules.Strength(alive, baseline), 0.0001f);

    [TestMethod]
    public void Cards_FiltersEmptyAndUnselectable_AndOrdersByIndex()
    {
        var reads = new List<CompanyRead> { Read(5, 10), Read(0, 3), Read(2, 7), Read(3, 0), Read(4, 8, selectable: false) };

        var cards = CompanyCardRules.Cards(reads, _ => false);

        CollectionAssert.AreEqual(new[] { 0, 2, 5 }, cards.Select(card => card.Index).ToArray());
    }

    [TestMethod]
    public void Cards_AnEmptiedCompanyThatHadSoldiers_KeepsItsCard()
    {
        var reads = new List<CompanyRead> { Read(1, 0, selectable: false), Read(2, 0, selectable: false), Read(3, 4) };

        var cards = CompanyCardRules.Cards(reads, index => index == 1);

        CollectionAssert.AreEqual(new[] { 1, 3 }, cards.Select(card => card.Index).ToArray());
    }

    [TestMethod]
    public void Cards_MoreThanEightReads_ShowsAtMostEight()
    {
        var reads = Enumerable.Range(0, 12).Select(i => Read(i, 5)).ToList();

        Assert.AreEqual(CompanyCardRules.MaxCards, CompanyCardRules.Cards(reads, _ => false).Count);
    }

    [TestMethod]
    public void MainTroop_TheLargestCount_Wins()
    {
        var troops = new List<TroopCount> { new("a", 4, 2), new("b", 9, 1), new("c", 3, 5) };

        Assert.AreEqual("b", CompanyCardRules.MainTroop(troops)?.Id);
    }

    [TestMethod]
    public void MainTroop_ATie_TakesTheHigherTier_ThenTheOrdinalId()
    {
        var byTier = new List<TroopCount> { new("a", 5, 2), new("b", 5, 4) };
        var byId = new List<TroopCount> { new("zeta", 5, 3), new("alpha", 5, 3) };

        Assert.AreEqual("b", CompanyCardRules.MainTroop(byTier)?.Id);
        Assert.AreEqual("alpha", CompanyCardRules.MainTroop(byId)?.Id);
    }

    [TestMethod]
    public void MainTroop_Empty_IsNull() => Assert.IsNull(CompanyCardRules.MainTroop(new List<TroopCount>()));

    [DataTestMethod]
    [DataRow(1, "General\\TroopTierIcons\\icon_tier_1")]
    [DataRow(7, "General\\TroopTierIcons\\icon_tier_7")]
    [DataRow(8, "General\\TroopTierIcons\\icon_tier_7")]
    [DataRow(0, "")]
    [DataRow(-2, "")]
    public void TierSprite_ByTier_NamesTheIconOrIsEmpty(int tier, string expected) =>
        Assert.AreEqual(expected, CompanyCardRules.TierSprite(tier));

    private static CardFacts Good() => new(SettingOn: true, Seated: true, FordsOfWar: false, NetworkSession: false, Deployment: false,
        OrderUiPresent: true, HideBattleUi: false, CursorShown: true, UiHidden: false);

    [TestMethod]
    public void Visible_EveryConditionMet_IsTrue() => Assert.IsTrue(CompanyCardRules.Visible(Good()));

    [TestMethod]
    public void Visible_AnyOneConditionBroken_IsFalse()
    {
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { SettingOn = false }), "setting off");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { Seated = false }), "not seated");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { FordsOfWar = true }), "Fords of War");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { NetworkSession = true }), "network session");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { Deployment = true }), "deployment");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { OrderUiPresent = false }), "no order interface");
        Assert.IsFalse(CompanyCardRules.Visible(Good() with { HideBattleUi = true }), "battle interface hidden by the player");
    }

    [TestMethod]
    public void Clickable_NeedsVisibleCursorAndInterfaceNotHidden()
    {
        Assert.IsTrue(CompanyCardRules.Clickable(Good()));
        Assert.IsFalse(CompanyCardRules.Clickable(Good() with { CursorShown = false }), "no cursor");
        Assert.IsFalse(CompanyCardRules.Clickable(Good() with { UiHidden = true }), "hide-interface key");
        Assert.IsFalse(CompanyCardRules.Clickable(Good() with { Seated = false }), "not visible");
    }

    [DataTestMethod]
    [DataRow(true, false, false, false, true)]
    [DataRow(true, true, true, false, true)]
    [DataRow(true, true, false, false, false)]
    [DataRow(false, false, false, false, false)]
    [DataRow(false, true, true, false, false)]
    [DataRow(true, false, false, true, false)]
    [DataRow(true, false, true, false, true)]
    public void Claims_OverTheStrip_OnlyWithNoDragFromTheField(bool overCard, bool buttonDown, bool pressBeganOnStrip, bool fieldPressReleased, bool expected) =>
        Assert.AreEqual(expected, CompanyCardRules.Claims(overCard, buttonDown, pressBeganOnStrip, fieldPressReleased));

    [DataTestMethod]
    [DataRow(true, false, false, true)]
    [DataRow(true, true, false, false)]
    [DataRow(false, false, false, false)]
    [DataRow(false, true, true, false)]
    [DataRow(true, false, true, false)]
    public void FieldPressReleased_IsTheFrameAFieldPressEnds(bool wasDown, bool down, bool pressBeganOnStrip, bool expected) =>
        Assert.AreEqual(expected, CompanyCardRules.FieldPressReleased(wasDown, down, pressBeganOnStrip));

    [DataTestMethod]
    [DataRow(10, false, 10)]
    [DataRow(10, true, 9)]
    [DataRow(0, true, 0)]
    public void PanelCount_TakesTheHeroOffHisOwnCompany(int units, bool heroIn, int expected) =>
        Assert.AreEqual(expected, CompanyCardRules.PanelCount(units, heroIn));
}
