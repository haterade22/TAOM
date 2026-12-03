using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia lines of the auras of #1652 slice 7: one line for each aura row the troop's unconditional profile has, and "It grows while he lives" after a
// row that grows. Never a conditional row, and never the culture's banner aura (it belongs to whoever carries the standard, not to a troop). These build
// TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberAuraTests
{
    private static TroopRoleSubject Troop(string id) => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

    private static AuraRow Row(string kind, float radius = 8f, float value = 5f, float? growth = null, float? ceiling = null) =>
        new AuraRow { Kind = kind, Radius = radius, Value = value, GrowthPerMinute = growth, Ceiling = ceiling };

    private static string[] Lines(params AuraRow[] rows)
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Support);
        config.TraitOverrides["t"] = new TraitSet { Auras = rows.ToList() };
        return NewDescriber(config).TraitLines(Troop("t")).Select(l => l.ToString()).ToArray();
    }

    [TestMethod]
    public void EachKind_GivesOneLine_WithItsRadiusAndItsPercent()
    {
        Assert.AreEqual("Aura: allies within 8 m deal 5% more melee damage", Lines(Row("melee")).Single());
        Assert.AreEqual("Aura: allies within 12 m regain morale", Lines(Row("morale", radius: 12f, value: 1f)).Single());
        Assert.AreEqual("Aura: allies within 6 m charge 10% harder", Lines(Row("charge", radius: 6f, value: 10f)).Single());
        Assert.AreEqual("Aura: allies within 9 m recover stamina 25% faster", Lines(Row("staminaRegen", radius: 9f, value: 25f)).Single());
    }

    [TestMethod]
    public void AGrowingAura_IsFollowedByItsLine_AFixedOneIsNot()
    {
        var growing = Lines(Row("melee", growth: 2f));
        var fixedOne = Lines(Row("melee"));

        CollectionAssert.AreEqual(new[] { "Aura: allies within 8 m deal 5% more melee damage", "It grows while he lives" }, growing);
        Assert.AreEqual(1, fixedOne.Length);
    }

    [TestMethod]
    public void SeveralAuras_GiveTheirLinesInTheOrderOfTheRows_EachWithItsOwnGrowthLine()
    {
        var lines = Lines(Row("morale", value: 1f, growth: 0.5f), Row("melee"), Row("staminaRegen", value: 20f, growth: 5f));

        CollectionAssert.AreEqual(new[]
        {
            "Aura: allies within 8 m regain morale", "It grows while he lives",
            "Aura: allies within 8 m deal 5% more melee damage",
            "Aura: allies within 8 m recover stamina 20% faster", "It grows while he lives",
        }, lines);
    }

    [TestMethod]
    public void APercentThatRoundsToNothing_GivesNoLine_ButAMoraleAuraDoesNotShowItsRate()
    {
        Assert.AreEqual(0, Lines(Row("melee", value: 0.3f)).Length);
        Assert.AreEqual(0, Lines(Row("charge", value: 0.4f)).Length);
        Assert.AreEqual(0, Lines(Row("staminaRegen", value: 0.1f)).Length);
        Assert.AreEqual(1, Lines(Row("morale", value: 0.2f)).Length, "a morale aura shows no number of its own, so a small rate is still an aura");
    }

    [TestMethod]
    public void TheKeys_AreTheirOwn_AndFollowThePatternOfTheOtherTraits()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Support);
        config.TraitOverrides["t"] = new TraitSet { Auras = new List<AuraRow> { Row("morale", growth: 1f), Row("melee"), Row("charge"), Row("staminaRegen") } };

        var ids = NewDescriber(config).TraitLines(Troop("t")).Select(l => l.GetID()).ToArray();

        CollectionAssert.AreEqual(new[]
        {
            "taom_troop_trait_aura_morale", "taom_troop_trait_aura_grows", "taom_troop_trait_aura_melee", "taom_troop_trait_aura_charge", "taom_troop_trait_aura_stamina",
        }, ids);
    }

    [TestMethod]
    public void ARallyAndAnAura_BothShow_TheRallyFirst()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f } };
        config.TraitOverrides["t"] = new TraitSet { Auras = new List<AuraRow> { Row("melee") } };

        var lines = NewDescriber(config).TraitLines(Troop("t")).Select(l => l.ToString()).ToArray();

        Assert.AreEqual(2, lines.Length);
        StringAssert.StartsWith(lines[0], "Rally:");
        StringAssert.StartsWith(lines[1], "Aura:");
    }

    [TestMethod]
    public void AConditionalAura_IsNeverShown_TheEncyclopediaIsOutsideABattle()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Support);
        config.FunctionConditionals[TroopRoleFunction.Support] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, new TraitSet { Auras = new List<AuraRow> { Row("melee") } }, null),
        };

        Assert.AreEqual(0, NewDescriber(config).TraitLines(Troop("t")).Count);
    }

    [TestMethod]
    public void ACulturesBannerAura_IsNotAnyTroopsLine()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Line);
        config.BannerAuras["c"] = AuraBuilder.Build(new[] { Row("melee") });

        Assert.AreEqual(0, NewDescriber(config).TraitLines(Troop("t")).Count);
    }

    [TestMethod]
    public void ATroopWithNoAura_HasNoAuraLine()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = new TraitSet { MissileWard = new ChanceRow { Chance = 0.2f } };

        Assert.IsFalse(NewDescriber(config).TraitLines(Troop("t")).Any(l => l.ToString().StartsWith("Aura")));
    }

    [TestMethod]
    public void TheRoleLine_ForASupportTroop_ReadsItsWeightAndSupport()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Support);

        Assert.AreEqual("Light Support", NewDescriber(config).RoleName(Troop("t"))!.ToString());
    }
}
