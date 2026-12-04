using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The unique tier on the pages (#1716): the red colour, the troop page's marker and marker colour (a Unique function or a Unique mark is drawn red, an assassin
// of a lower tier stays legendary), and the Unique row of the kingdom pages, which comes first and names the culture's unique roles and then the character names
// of its unique troops: the character's own name without its culture tag, the troop's role when the character is not loaded, one entry for one shown name.
// They build TextObjects, so they are tagged RequiresGame. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberUniqueTests
{
    private const string UniqueColor = "#FF3B2EFF";
    private const string LegendaryColor = "#FF8000FF";

    private static TroopRoleSubject Troop(string id) => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false);

    private static TroopRoleDescriber Describer(TroopRolesConfig config, ITroopNameAdapter? names = null) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()), names ?? Substitute.For<ITroopNameAdapter>());

    private static ITroopNameAdapter Names(params (string Id, string Name)[] names)
    {
        var adapter = Substitute.For<ITroopNameAdapter>();
        foreach (var (id, name) in names)
            adapter.NameOf(id).Returns(name);
        return adapter;
    }

    /// <summary>Culture "c": unique beast, legendary shock and legendary assassin; "u1" a unique heavy line troop, "u2" a unique bowman assassin, "u3" a unique bowman, "plain" an unlisted heavy line troop.</summary>
    private static TroopRolesConfig Config()
    {
        var config = OneTroop("u1", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Troops["u2"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["u3"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.SpecialtyTiers[TroopRoleTier.Unique] = 1.75f;
        config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f } };
        config.Assassins.Add("u2");
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(
                new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Beast] = TroopRoleTier.Unique, [TroopRoleFunction.Shock] = TroopRoleTier.Legendary },
                new Dictionary<TroopRoleWeight, TroopRoleTier>(), TroopRoleTier.Legendary),
        };
        foreach (var id in new[] { "u1", "u2", "u3" })
            config.UniqueTroopIds.Add(id);
        config.UniqueTroops["c"] = new List<string> { "u1", "u2", "u3" };
        return config;
    }

    [TestMethod]
    public void TierColor_Unique_IsTheRedThatReadsOnTheDarkPage_AndTheNameIsUnique()
    {
        Assert.AreEqual(UniqueColor, TroopRoleDescriber.TierColor(TroopRoleTier.Unique));
        var text = Describer(new TroopRolesConfig()).TierText(TroopRoleTier.Unique);
        Assert.AreEqual("Unique", text.ToString());
        Assert.AreEqual("taom_troop_tier_unique", text.GetID());
    }

    [TestMethod]
    public void TierMarker_AListedTroop_ReadsUniqueRole_InRed_AndTheCardsCodeIsRedToo()
    {
        var describer = Describer(Config());

        Assert.AreEqual("Unique role", describer.TierMarker(Troop("u1"))!.ToString());
        Assert.AreEqual(UniqueColor, describer.MarkerColor(Troop("u1")));
        Assert.AreEqual(UniqueColor, describer.RoleCodeColor(Troop("u1")));
        Assert.AreEqual("Unique: Melee Infantry", describer.TierLines(Troop("u1")).Single().ToString());
    }

    [TestMethod]
    public void TierMarker_AnUnlistedSiblingOfTheSameRole_IsNotMarked()
    {
        var describer = Describer(Config());

        Assert.IsNull(describer.TierMarker(Troop("plain")));
        Assert.AreEqual("#FFFFFFFF", describer.MarkerColor(Troop("plain")));
    }

    [TestMethod]
    public void MarkerColorAndAssassinLine_AMarkedUniqueTroop_AreRed_AndAnUnlistedOneTakesTheCulturesTier()
    {
        var config = Config();
        config.Assassins.Add("plain");
        var describer = Describer(config);

        Assert.AreEqual("Assassin, Unique role", describer.TierMarker(Troop("u2"))!.ToString());
        Assert.AreEqual(UniqueColor, describer.MarkerColor(Troop("u2")));
        Assert.AreEqual(UniqueColor, describer.AssassinCodeColor(Troop("u2")));
        Assert.AreEqual("Unique: Assassin", describer.AssassinLine(Troop("u2"))!.ToString());
        Assert.AreEqual("Assassin", describer.TierMarker(Troop("plain"))!.ToString());
        Assert.AreEqual(LegendaryColor, describer.MarkerColor(Troop("plain")));
        Assert.AreEqual(LegendaryColor, describer.AssassinCodeColor(Troop("plain")));
        Assert.AreEqual("Legendary: Assassin", describer.AssassinLine(Troop("plain"))!.ToString());
    }

    [TestMethod]
    public void MarkerColor_AnAssassinWhoseMarkIsUniqueButWhoseFunctionIsNot_IsRed_AndOneOfALowerTierStaysLegendary()
    {
        var config = Config();
        config.UniqueTroopIds.Remove("u2");
        config.Cultures["c"] = new CultureRow { Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier>(), new Dictionary<TroopRoleWeight, TroopRoleTier>(), TroopRoleTier.Unique) };
        var unique = Describer(config);

        Assert.AreEqual(UniqueColor, unique.MarkerColor(Troop("u2")), "the culture names the mark unique");

        config.Cultures["c"] = new CultureRow { Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier>(), new Dictionary<TroopRoleWeight, TroopRoleTier>(), TroopRoleTier.Rare) };
        var rare = Describer(config);

        Assert.AreEqual(LegendaryColor, rare.MarkerColor(Troop("u2")), "an assassin is drawn legendary whatever a lower tier says");
    }

    [TestMethod]
    public void SpecialtyLines_TheUniqueRowComesFirst_WithTheRolesThenTheNamesOfTheUniqueTroops()
    {
        var names = Names(("u1", "[Gondor] Heavy Guard"), ("u2", "[Gondor] Deadeye"), ("u3", "[Gondor] Long Watch"));

        var lines = Describer(Config(), names).SpecialtyLines("c");

        Assert.AreEqual(TroopRoleTier.Unique, lines[0].Tier);
        Assert.AreEqual(UniqueColor, lines[0].Color);
        Assert.AreEqual("Unique: Beast, Heavy Guard, Deadeye, Long Watch", lines[0].Text.ToString());
        Assert.AreEqual("Beast, Heavy Guard, Deadeye, Long Watch", lines[0].Roles.ToString());
        Assert.AreEqual(TroopRoleTier.Legendary, lines[1].Tier);
        Assert.AreEqual("Legendary: Shock Infantry, Assassin", lines[1].Text.ToString(), "the names go on the Unique row only");
    }

    [TestMethod]
    public void SpecialtyLines_AUniqueTroopWhoseCharacterIsNotLoaded_ShowsItsRoleOnce()
    {
        var names = Names(("u1", "[Gondor] Heavy Guard"));

        var lines = Describer(Config(), names).SpecialtyLines("c");

        Assert.AreEqual("Unique: Beast, Heavy Guard, Archer", lines[0].Text.ToString(), "u2 and u3 are both archers: one entry for the role, never two");
    }

    [TestMethod]
    public void SpecialtyLines_NoNameAdapterAnswer_FallsBackToTheRoleAndNeverRepeatsAListedRole()
    {
        var config = Config();
        config.Troops["u1"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Beast);

        var lines = Describer(config).SpecialtyLines("c");

        Assert.AreEqual("Unique: Beast, Archer", lines[0].Text.ToString(), "u1 is a beast and the row names Beast already");
    }

    [TestMethod]
    public void SpecialtyLines_TwoTroopsOfOneCultureWithTheSameShownName_GiveOneEntry()
    {
        var names = Names(("u1", "[Gondor] Guard"), ("u2", "[Gondor] Guard"), ("u3", "Guard"));

        var lines = Describer(Config(), names).SpecialtyLines("c");

        Assert.AreEqual("Unique: Beast, Guard", lines[0].Text.ToString());
    }

    [TestMethod]
    public void SpecialtyLines_ACultureWithOnlyUniqueTroops_HasAUniqueRowOfTheirNames()
    {
        var config = Config();
        config.Cultures["c"] = new CultureRow();

        var lines = Describer(config, Names(("u1", "A"), ("u2", "B"), ("u3", "C"))).SpecialtyLines("c");

        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("Unique: A, B, C", lines[0].Text.ToString());
    }

    [TestMethod]
    public void SpecialtyLines_ACultureWithNoUniqueTroopsAndNoUniqueRole_HasNoUniqueRow()
    {
        var config = Config();
        config.UniqueTroops.Clear();
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shock] = TroopRoleTier.Legendary }, new Dictionary<TroopRoleWeight, TroopRoleTier>()),
        };

        var lines = Describer(config).SpecialtyLines("c");

        CollectionAssert.AreEqual(new[] { TroopRoleTier.Legendary }, lines.Select(l => l.Tier).ToArray());
    }

    [TestMethod]
    public void SpecialtyLines_TheSwitchOff_IsEmpty_EvenWithUniqueTroops()
    {
        var describer = new TroopRoleDescriber(Resolver(Config()), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings { EnableTroopRoles = false }), Names(("u1", "A")));

        Assert.AreEqual(0, describer.SpecialtyLines("c").Count);
    }
}
