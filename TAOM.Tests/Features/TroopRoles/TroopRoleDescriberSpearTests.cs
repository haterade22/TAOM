using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia lines for the two spear traits of #1652 slice 10: a still spearman's bonus against a charging rider or mount and his chance to rear
// the mount, and the reach of a polearm thrust. Never a conditional row. These build TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberSpearTests
{
    private static TroopRoleSubject Troop(string id) => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

    private static string[] Lines(TraitSet set, params ConditionalRow[] conditional)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = set;
        if (conditional.Length > 0)
            config.FunctionConditionals[TroopRoleFunction.Spear] = new List<ConditionalRow>(conditional);
        return NewDescriber(config).TraitLines(Troop("t")).Select(l => l.ToString()).ToArray();
    }

    private static TraitSet Set(float mounted, float chance) =>
        new TraitSet { SetSpear = new SetSpearRow { MountedPercent = mounted, RearChance = chance } };

    private static TraitSet Reach(float penetration, float nonTip) =>
        new TraitSet { Reach = new ReachRow { KnockbackPenetration = penetration, NonTipPercent = nonTip } };

    [TestMethod]
    public void ASetSpear_WithBoth_GetsOneLine_WithThePercentAndTheChance()
    {
        Assert.AreEqual("Set spear: +40% damage to a charging rider or mount while standing still, and a 35% chance to make the mount rear", Lines(Set(40f, 0.35f)).Single());
    }

    [TestMethod]
    public void ASetSpear_WithADamageAlone_SaysOnlyTheDamage()
    {
        Assert.AreEqual("Set spear: +25% damage to a charging rider or mount while standing still", Lines(Set(25f, 0f)).Single());
    }

    [TestMethod]
    public void ASetSpear_WithARearChanceAlone_SaysOnlyTheChance()
    {
        Assert.AreEqual("Set spear: a 20% chance to make a charging mount rear while standing still", Lines(Set(0f, 0.2f)).Single());
    }

    [TestMethod]
    public void ASetSpear_ThatRoundsToNothing_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(Set(0.2f, 0.001f)).Length);
    }

    [TestMethod]
    public void AReach_WithAPenetration_SaysPolearmThrustsPushAnEnemyBack()
    {
        Assert.AreEqual("Reach: polearm thrusts push an enemy back", Lines(Reach(0.08f, 0f)).Single());
    }

    [TestMethod]
    public void AReach_WithANonTipPercent_SaysSoInItsOwnLine()
    {
        Assert.AreEqual("Reach: a polearm thrust that misses with the tip does 100% more damage", Lines(Reach(0f, 100f)).Single());
    }

    [TestMethod]
    public void AReach_WithBoth_GetsTheTwoLines_PushFirst()
    {
        CollectionAssert.AreEqual(
            new[] { "Reach: polearm thrusts push an enemy back", "Reach: a polearm thrust that misses with the tip does 50% more damage" },
            Lines(Reach(0.08f, 50f)));
    }

    [TestMethod]
    public void AReach_ThatRoundsToNothing_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(Reach(0.004f, 0.2f)).Length);
    }

    [TestMethod]
    public void AConditionalEntrysSpearTraits_AreNeverShown()
    {
        var entry = new ConditionalRow(new ConditionWhen { Siege = true }, new TraitSet
        {
            SetSpear = new SetSpearRow { MountedPercent = 40f, RearChance = 0.3f },
            Reach = new ReachRow { KnockbackPenetration = 0.1f, NonTipPercent = 50f },
        }, null);

        Assert.AreEqual(0, Lines(new TraitSet(), entry).Length, "the page resolves with neutral conditions, so no conditional row matches");
    }

    // ---- the marksman trait (#1649) ----

    [TestMethod]
    public void AMarksman_GetsOneLineForEachPercentThatIsNotZero_AndAnotherWordingBelowZero()
    {
        CollectionAssert.AreEqual(new[] { "Quick hands: reloads 8% faster" },
            Lines(new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 8f } }));
        CollectionAssert.AreEqual(new[] { "Steady aim: 15% less missile spread" },
            Lines(new TraitSet { Marksman = new MarksmanRow { AccuracyPercent = 15f } }));
        CollectionAssert.AreEqual(new[] { "Slow hands: reloads 10% slower", "Unsteady aim: 20% more missile spread" },
            Lines(new TraitSet { Marksman = new MarksmanRow { ReloadPercent = -10f, AccuracyPercent = -20f } }));
    }

    // ---- the range percent of a longbowman (#1680) ----

    [TestMethod]
    public void AMarksmanWithARangePercent_GetsTheLongShotLine_AfterTheOthers_WithAWholePercent()
    {
        CollectionAssert.AreEqual(new[] { "Quick hands: reloads 12% faster", "Long shot: shoots from up to 12% farther away" },
            Lines(new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 12f, RangePercent = 12f } }));
        CollectionAssert.AreEqual(new[] { "Long shot: shoots from up to 10% farther away" },
            Lines(new TraitSet { Marksman = new MarksmanRow { RangePercent = 10.4f } }), "10.4 shows as 10");
        CollectionAssert.AreEqual(new[] { "Steady aim: 15% less missile spread", "Long shot: shoots from up to 8% farther away" },
            Lines(new TraitSet { Marksman = new MarksmanRow { AccuracyPercent = 15f, RangePercent = 8f } }));
    }

    [TestMethod]
    public void AMarksmanWithNoRangePercent_OrOneThatRoundsToNothing_GetsNoLongShotLine()
    {
        CollectionAssert.AreEqual(new[] { "Quick hands: reloads 8% faster" },
            Lines(new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 8f, RangePercent = 0.4f } }));
        CollectionAssert.AreEqual(new[] { "Quick hands: reloads 8% faster" },
            Lines(new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 8f } }), "a bowman's lines are what they were");
    }
}
