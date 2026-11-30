using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia line for Last Stand (#1652 slice 3): an unconditional holdNerve says "Never routs". A dynamic rule is a conditional row,
// and the page resolves outside a battle with neutral conditions, so it shows none. These build TextObjects, so they are tagged
// RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberNerveTests
{
    private static string[] Lines(TraitSet row, params ConditionalRow[] conditional)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = row;
        if (conditional.Length > 0)
            config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>(conditional);
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));
        return describer.TraitLines(new TroopRoleSubject("t", "c", HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
    }

    [TestMethod]
    public void HoldNerve_Unconditional_GivesOneLine()
    {
        CollectionAssert.AreEqual(new[] { "Never routs" }, Lines(new TraitSet { HoldNerve = true }));
    }

    [TestMethod]
    public void HoldNerve_False_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(new TraitSet { HoldNerve = false }).Length);
    }

    [TestMethod]
    public void HoldNerve_IsTheLastLine_AfterTheStaminaLine()
    {
        var lines = Lines(new TraitSet { HoldNerve = true, Stamina = new StaminaRow { Pool = 1.2f, Regen = 1f }, Might = new MightRow { MeleePercent = 10f } });

        Assert.AreEqual("Never routs", lines[lines.Length - 1]);
        Assert.AreEqual(3, lines.Length);
    }

    [TestMethod]
    public void HoldNerve_InADynamicEntry_IsNotShownOutsideABattle()
    {
        var dynamic = new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(outnumberedFrom: 2f) }, new TraitSet { HoldNerve = true }, null);

        Assert.AreEqual(0, Lines(new TraitSet(), dynamic).Length, "the page shows what a troop has unconditionally, never a conditional row");
    }
}
