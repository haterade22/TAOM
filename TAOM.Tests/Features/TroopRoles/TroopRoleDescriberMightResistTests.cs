using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia lines for might and resist (#1652, slice 1). The page resolves outside a battle with neutral conditions, so
// it shows the role a troop has unconditionally and never a conditional row. These build TextObjects, so they are tagged
// RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberMightResistTests
{
    private static TroopRoleSubject Troop(string id) => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

    private static string[] Lines(TraitSet row, params ConditionalRow[] conditional)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = row;
        if (conditional.Length > 0)
            config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>(conditional);
        return NewDescriber(config).TraitLines(Troop("t")).Select(l => l.ToString()).ToArray();
    }

    private static TraitSet Might(float melee, float missile = 0f) => new TraitSet { Might = new MightRow { MeleePercent = melee, MissilePercent = missile } };

    private static TraitSet Resist(float cut = 0f, float pierce = 0f, float blunt = 0f, float missile = 0f) =>
        new TraitSet { Resist = new ResistRow { CutPercent = cut, PiercePercent = pierce, BluntPercent = blunt, MissilePercent = missile } };

    [TestMethod]
    public void Might_MeleeAndMissile_OneLineEach()
    {
        var lines = Lines(Might(25f, 10f));

        CollectionAssert.AreEqual(new[] { "Might: +25% melee damage", "Might: +10% missile damage" }, lines);
    }

    [TestMethod]
    public void Might_ZeroSide_GetsNoLine()
    {
        CollectionAssert.AreEqual(new[] { "Might: +25% melee damage" }, Lines(Might(25f, 0f)));
        CollectionAssert.AreEqual(new[] { "Might: +10% missile damage" }, Lines(Might(0f, 10f)));
    }

    [TestMethod]
    public void Might_Negative_ReadsAsLess()
    {
        var lines = Lines(Might(-30f, -15f));

        CollectionAssert.AreEqual(new[] { "Might: 30% less melee damage", "Might: 15% less missile damage" }, lines);
    }

    [TestMethod]
    public void Might_ARoundedZero_GetsNoLine()
    {
        Assert.AreEqual(0, Lines(Might(0.4f, -0.4f)).Length, "a percent that rounds to nothing says nothing");
    }

    [TestMethod]
    public void Resist_EachTypeAndMissile_OneLineEach_InAFixedOrder()
    {
        var lines = Lines(Resist(cut: 20f, pierce: 30f, blunt: 40f, missile: 50f));

        CollectionAssert.AreEqual(new[]
        {
            "Resists cutting blows: 20% less damage",
            "Resists piercing blows: 30% less damage",
            "Resists blunt blows: 40% less damage",
            "Resists missiles: 50% less damage",
        }, lines);
    }

    [TestMethod]
    public void Resist_Negative_ReadsAsTakesMore()
    {
        var lines = Lines(Resist(cut: -25f, pierce: -10f, blunt: -5f, missile: -50f));

        CollectionAssert.AreEqual(new[]
        {
            "Weak to cutting blows: takes 25% more damage",
            "Weak to piercing blows: takes 10% more damage",
            "Weak to blunt blows: takes 5% more damage",
            "Weak to missiles: takes 50% more damage",
        }, lines);
    }

    [TestMethod]
    public void Resist_OnlyTheTypesTheProfileHas_GetALine()
    {
        CollectionAssert.AreEqual(new[] { "Resists piercing blows: 30% less damage" }, Lines(Resist(pierce: 30f)));
    }

    [TestMethod]
    public void ConditionalRows_NeverShow_BecauseThePageResolvesWithNeutralConditions()
    {
        var night = new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, Might(-50f, -50f), null);
        var always = new ConditionalRow(new ConditionWhen { Siege = false }, Resist(cut: 40f), null);

        var lines = Lines(Might(10f), night, always);

        CollectionAssert.AreEqual(new[] { "Might: +10% melee damage" }, lines, "the unconditional might alone: not the night's -50, not a conditional resist");
    }

    [TestMethod]
    public void ARowWithOnlyConditionalMight_GivesNoMightLine()
    {
        var night = new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, Might(-50f), null);

        Assert.AreEqual(0, Lines(new TraitSet(), night).Length);
    }

    [TestMethod]
    public void TheKeys_AreTheTroopTraitKeysOfTheRestOfTheLines()
    {
        var source = TAOM.Tests.Infrastructure.RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRoleDescriber.cs", stripComments: true);
        var keys = System.Text.RegularExpressions.Regex.Matches(source, @"\{=(taom_troop_trait_(?:might|resist)_\w+)\}").Cast<System.Text.RegularExpressions.Match>()
            .Select(m => m.Groups[1].Value).ToList();

        Assert.AreEqual(24, keys.Count, "twelve of slice 1, ten of slice 4 and two of slice 9: " + string.Join(",", keys));
        Assert.AreEqual(24, keys.Distinct().Count(), "one key for each text");
    }
}
