using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia lines for the five resistances of #1652 slice 4: one line for each that the unconditional profile has, a negative value
// reading as easier, never a conditional row. These build TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberShockResistTests
{
    private static TroopRoleSubject Troop(string id) => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

    private static string[] Lines(ResistRow row, params ConditionalRow[] conditional)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Resist = row };
        if (conditional.Length > 0)
            config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>(conditional);
        return NewDescriber(config).TraitLines(Troop("t")).Select(l => l.ToString()).ToArray();
    }

    [TestMethod]
    public void EachResistance_AboveZero_GivesOneLine_WithItsPercent()
    {
        Assert.AreEqual("Resists being knocked down: +25%", Lines(new ResistRow { KnockdownPercent = 25f }).Single());
        Assert.AreEqual("Resists being knocked back: +40%", Lines(new ResistRow { KnockbackPercent = 40f }).Single());
        Assert.AreEqual("Resists being unhorsed: +30%", Lines(new ResistRow { DismountPercent = 30f }).Single());
        Assert.AreEqual("Resists staggering: +20%", Lines(new ResistRow { StaggerPercent = 20f }).Single());
        Assert.AreEqual("Resists fear: dread drains 35% less of his morale", Lines(new ResistRow { FearPercent = 35f }).Single());
    }

    [TestMethod]
    public void EachResistance_BelowZero_ReadsAsEasier_WithTheAbsoluteValue()
    {
        Assert.AreEqual("Easily knocked down: 25% less resistance", Lines(new ResistRow { KnockdownPercent = -25f }).Single());
        Assert.AreEqual("Easily knocked back: 40% less resistance", Lines(new ResistRow { KnockbackPercent = -40f }).Single());
        Assert.AreEqual("Easily unhorsed: 30% less resistance", Lines(new ResistRow { DismountPercent = -30f }).Single());
        Assert.AreEqual("Easily staggered: 20% less resistance", Lines(new ResistRow { StaggerPercent = -20f }).Single());
        Assert.AreEqual("Weak to fear: dread drains 35% more of his morale", Lines(new ResistRow { FearPercent = -35f }).Single());
    }

    [TestMethod]
    public void AFearWeaknessBeyondTheRowsRange_IsShownAsTheNinetyItIsHeldTo()
    {
        Assert.AreEqual("Weak to fear: dread drains 90% more of his morale", Lines(new ResistRow { FearPercent = -250f }).Single());
    }

    [TestMethod]
    public void AFearResistanceBeyondSeventyFive_IsShownAsTheSeventyFiveItIsHeldTo()
    {
        Assert.AreEqual("Resists fear: dread drains 75% less of his morale", Lines(new ResistRow { FearPercent = 250f }).Single());
    }

    [TestMethod]
    public void AValueThatRoundsToNothing_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(new ResistRow { KnockdownPercent = 0.4f, StaggerPercent = -0.4f, FearPercent = 0.2f }).Length);
    }

    [TestMethod]
    public void TheDamageLines_AndTheNewLines_ComeTogether_DamageFirst()
    {
        var lines = Lines(new ResistRow { CutPercent = 20f, KnockdownPercent = 25f, FearPercent = 10f });

        Assert.AreEqual(3, lines.Length);
        StringAssert.StartsWith(lines[0], "Resists cutting blows");
        StringAssert.StartsWith(lines[1], "Resists being knocked down");
        StringAssert.StartsWith(lines[2], "Resists fear");
    }

    [TestMethod]
    public void AConditionalEntrys_NewFields_AreNeverShown_BecauseThePageResolvesWithNeutralConditions()
    {
        var entry = new ConditionalRow(new ConditionWhen { Light = LightCondition.Day }, new TraitSet { Resist = new ResistRow { KnockdownPercent = 50f } }, null);

        Assert.AreEqual(0, Lines(new ResistRow(), entry).Length);
    }

    [TestMethod]
    public void EveryFieldOfTheResistRow_HasALineOfItsOwn_AndNoTwoShareOne()
    {
        var row = new ResistRow();
        foreach (var field in typeof(ResistRow).GetProperties())
            field.SetValue(row, 10f);

        var lines = Lines(row);

        Assert.AreEqual(typeof(ResistRow).GetProperties().Length, lines.Distinct().Count(), string.Join(" | ", lines));
    }
}
