using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia line for the shield wall (#1690 slice 4): the one conditional row the page shows, because the player gives the order it asks for.
// These build TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberWallTests
{
    private static ConditionalRow Row(DynamicCondition when, float missilePercent = 25f) =>
        new ConditionalRow(new ConditionWhen { Dynamic = when }, new TraitSet { Resist = new ResistRow { MissilePercent = missilePercent } }, null);

    private static string[] Lines(TroopRoleFunction rowOf, bool rolesOn, params ConditionalRow[] rows) =>
        Lines("t", rowOf, new TaomSettings { EnableTroopRoles = rolesOn }, rows);

    private static string[] Lines(string troopId, TroopRoleFunction rowOf, TaomSettings settings, params ConditionalRow[] rows)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.FunctionConditionals[rowOf] = new List<ConditionalRow>(rows);
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings));
        return describer.TraitLines(new TroopRoleSubject(troopId, "c", HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
    }

    [TestMethod]
    public void AWallRow_GivesOneLine_WithItsPercent()
    {
        CollectionAssert.AreEqual(new[] { "Shield wall: 25% less damage from missiles while his formation is in the shield wall" },
            Lines(TroopRoleFunction.Shieldbearer, true, Row(new DynamicCondition(shieldWall: true))));
    }

    [TestMethod]
    public void AnotherDynamicKey_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(TroopRoleFunction.Shieldbearer, true, Row(new DynamicCondition(braced: true)), Row(new DynamicCondition(outnumberedFrom: 2f))).Length);
    }

    [TestMethod]
    public void AWallRowOfAnotherFunction_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(TroopRoleFunction.Line, true, Row(new DynamicCondition(shieldWall: true))).Length);
    }

    [TestMethod]
    public void ATroopWithNoRole_TakesNoLineFromTheFunctionHeFallsBackTo()
    {
        Assert.AreEqual(0, Lines("no_such_troop", TroopRoleFunction.Line, new TaomSettings(), Row(new DynamicCondition(shieldWall: true))).Length);
    }

    [TestMethod]
    public void TheEffectsOff_KeepsTheLine_BecauseTheWallIsNoEffectOfAHit()
    {
        Assert.AreEqual(1, Lines("t", TroopRoleFunction.Shieldbearer, new TaomSettings { EnableRoleEffects = false }, Row(new DynamicCondition(shieldWall: true))).Length);
    }

    [TestMethod]
    public void RolesOff_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(TroopRoleFunction.Shieldbearer, false, Row(new DynamicCondition(shieldWall: true))).Length);
    }
}
