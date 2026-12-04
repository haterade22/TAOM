using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BattleHud;

// Issue #1722: what the plate under the name of the soldier at the crosshair shows, and when it is built again.
[TestClass]
public class CrosshairRoleLineTests
{
    private static TroopMarkCard Card(TroopRoleFunction function, string name, params EffectMark[] marks) => new TroopMarkCard(function, name, marks);

    private static EffectMark[] Shown(CrosshairRoleLine line) =>
        Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().Where(line.Has).ToArray();

    [TestMethod]
    public void IsNewTarget_IsTrueOnce_ForEachSoldier_AndOnceWhenHeIsLost()
    {
        var line = new CrosshairRoleLine();
        var one = new object();
        var two = new object();

        Assert.IsFalse(line.IsNewTarget(null), "a battle starts with no target");
        Assert.IsTrue(line.IsNewTarget(one));
        Assert.IsFalse(line.IsNewTarget(one), "the same soldier builds nothing");
        Assert.IsTrue(line.IsNewTarget(two));
        Assert.IsTrue(line.IsNewTarget(null));
        Assert.IsFalse(line.IsNewTarget(null));
    }

    [TestMethod]
    public void IsNewTarget_ComparesTheReference_NeverTheValue()
    {
        var line = new CrosshairRoleLine();

        Assert.IsTrue(line.IsNewTarget(new string('a', 3)));
        Assert.IsTrue(line.IsNewTarget(new string('a', 3)));
    }

    [TestMethod]
    public void Show_ACard_ShowsItsRoleItsWordsAndItsMarks()
    {
        var line = new CrosshairRoleLine();

        line.Show(Card(TroopRoleFunction.Pike, "Heavy Pikemen", EffectMark.Bleed, EffectMark.Slow));

        Assert.IsTrue(line.Shown);
        Assert.AreEqual((int)TroopRoleFunction.Pike, line.Role);
        Assert.AreEqual("Heavy Pikemen", line.RoleName);
        CollectionAssert.AreEqual(new[] { EffectMark.Bleed, EffectMark.Slow }, Shown(line));
    }

    [TestMethod]
    public void Show_NoCard_HidesTheLine()
    {
        var line = new CrosshairRoleLine();
        line.Show(Card(TroopRoleFunction.Pike, "Heavy Pikemen", EffectMark.Bleed));

        line.Show(null);

        Assert.IsFalse(line.Shown);
    }

    [TestMethod]
    public void Show_ATroopWithoutMarks_ClearsTheMarksOfTheOneBefore()
    {
        var line = new CrosshairRoleLine();
        line.Show(Card(TroopRoleFunction.Pike, "Heavy Pikemen", EffectMark.Bleed));

        line.Show(Card(TroopRoleFunction.Line, "Light Infantry"));

        Assert.IsTrue(line.Shown);
        Assert.AreEqual(0, Shown(line).Length);
    }

    [TestMethod]
    public void Show_MoreThanFourMarks_KeepsTheFirstFour()
    {
        var line = new CrosshairRoleLine();

        line.Show(Card(TroopRoleFunction.Shock, "Heavy Shock Infantry", Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().ToArray()));

        CollectionAssert.AreEqual(new[] { EffectMark.Bleed, EffectMark.Puncture, EffectMark.Poison, EffectMark.Sunder }, Shown(line));
    }

    [TestMethod]
    public void OffsetFor_PutsThePlateInTheEmptyRowUnderTheName_AndBelowAnActionThatFillsIt()
    {
        Assert.AreEqual(CrosshairRoleLine.RowOffset, CrosshairRoleLine.OffsetFor(null, hasEffects: false));
        Assert.AreEqual(CrosshairRoleLine.RowOffset, CrosshairRoleLine.OffsetFor("", hasEffects: false));
        Assert.AreEqual(CrosshairRoleLine.BelowOffset, CrosshairRoleLine.OffsetFor("F Talk", hasEffects: false));
        Assert.AreEqual(CrosshairRoleLine.RowOffset + CrosshairRoleLine.EffectsRowHeight, CrosshairRoleLine.OffsetFor(null, hasEffects: true));
        Assert.AreEqual(CrosshairRoleLine.RowOffset + CrosshairRoleLine.EffectsRowHeight, CrosshairRoleLine.OffsetFor("", hasEffects: true));
        Assert.AreEqual(CrosshairRoleLine.BelowOffset + CrosshairRoleLine.EffectsRowHeight, CrosshairRoleLine.OffsetFor("F Talk", hasEffects: true));
    }

    [TestMethod]
    public void ThePlate_CoversNeitherTheNameNorAnAction()
    {
        // AgentFocus.xml: the text block ends 40 above the bottom and each row is 42 high, the action's row under the name's.
        Assert.IsTrue(-CrosshairRoleLine.RowOffset >= 40f && -CrosshairRoleLine.RowOffset + CrosshairRoleLine.PlateHeight <= 82f);
        Assert.IsTrue(-CrosshairRoleLine.BelowOffset >= 0f && -CrosshairRoleLine.BelowOffset + CrosshairRoleLine.PlateHeight <= 40f);
        var expandedHeight = CrosshairRoleLine.PlateHeight + CrosshairRoleLine.EffectsRowHeight;
        var rowWithEffects = CrosshairRoleLine.OffsetFor(null, hasEffects: true);
        var belowWithEffects = CrosshairRoleLine.OffsetFor("F Talk", hasEffects: true);
        Assert.AreEqual(-CrosshairRoleLine.RowOffset + CrosshairRoleLine.PlateHeight, -rowWithEffects + expandedHeight);
        Assert.IsTrue(-rowWithEffects >= 0f && -rowWithEffects + expandedHeight <= 82f);
        Assert.AreEqual(-CrosshairRoleLine.BelowOffset + CrosshairRoleLine.PlateHeight, -belowWithEffects + expandedHeight);
    }

    [TestMethod]
    public void ARolesNumber_IsItsPlaceInTheListOfPictures()
    {
        // TaomTroopRoleWidget keeps one picture for each value and takes the role as the index.
        CollectionAssert.AreEqual(
            Enumerable.Range(0, CrosshairRoleLine.Roles).ToArray(),
            Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>().Select(f => (int)f).ToArray());
    }
}
