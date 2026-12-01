using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Core.Infrastructure;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The role code on a card of the encyclopedia troop tree (#1671 B6): "MI", "SI", "A" for the mark, in the colour of the tier the kingdom gives
/// the role, with the same hover as the troop page. The words come from TroopRoleDescriber; the card's mixin and prefabs are pinned by name,
/// because Gauntlet drops an unknown binding without a word. The page the game loads for a troop is the themed one (FrontEndMovieService swaps
/// the movie), so both card templates are pinned, not only the tree node item. Tests that build TextObjects are tagged RequiresGame.
/// </summary>
[TestClass]
public class TroopRoleCodeTests
{
    private const string MixinPath = "Client/Features/TroopRoles/UI/EncyclopediaUnitRoleCodeMixin.cs";
    private const string TreeNodePath = "Main/_Module/GUI/PreFabs/Encyclopedia/EncyclopediaSubPages/EncyclopediaUnitTreeNodeItem.xml";
    private const string ThemedPagePath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml";
    private static readonly string[] CardPrefabPaths = { TreeNodePath, ThemedPagePath };

    private static readonly Dictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["line"] = "MI", ["shock"] = "SI", ["spear"] = "SP", ["pike"] = "PK", ["shieldbearer"] = "SB", ["guard"] = "G", ["berserker"] = "B",
        ["dual_wielder"] = "DW", ["skirmisher"] = "SK", ["bowman"] = "AR", ["longbowman"] = "LB", ["crossbowman"] = "XB", ["hybrid_archer"] = "HYA",
        ["shock_cavalry"] = "L", ["melee_cavalry"] = "CU", ["cataphract"] = "CT", ["outrider"] = "OR", ["horse_archer"] = "HA",
        ["mounted_skirmisher"] = "MS", ["beast_rider"] = "BR", ["beast"] = "BE", ["machinery"] = "MA", ["charioteer"] = "CH", ["support"] = "SU", ["commander"] = "CO",
        ["captain"] = "CP",
    };

    private static TroopRoleSubject Troop(string id, string culture = "c") => new TroopRoleSubject(id, culture, HumanRaceId, isHero: false);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config, TaomSettings? settings = null) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    private static TroopRolesConfig Cultured(TroopRoleFunction function, TroopRoleTier functionTier, TroopRoleTier assassinTier = TroopRoleTier.None, bool assassin = false)
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, function);
        config.SpecialtyTiers[TroopRoleTier.Uncommon] = 1.15f;
        config.SpecialtyTiers[TroopRoleTier.Rare] = 1.3f;
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        var functions = new Dictionary<TroopRoleFunction, TroopRoleTier>();
        if (functionTier != TroopRoleTier.None)
            functions[function] = functionTier;
        config.Cultures["c"] = new CultureRow { Specialties = new SpecialtyRow(functions, new Dictionary<TroopRoleWeight, TroopRoleTier>(), assassinTier) };
        if (assassin)
        {
            config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f, MissilePercent = 15f } };
            config.Assassins.Add("t");
        }
        return config;
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EveryFunction_HasAKeyedCode_FromTheBriefsTable()
    {
        var describer = NewDescriber(new TroopRolesConfig());
        var all = Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>().ToList();

        foreach (var function in all)
        {
            var key = TroopRoleNames.NameOf(function);
            Assert.IsNotNull(key, function + " has no data name");
            Assert.IsTrue(Codes.ContainsKey(key!), key + " is missing from the table of this test");
            var text = describer.RoleCodeText(function);
            Assert.AreEqual("taom_troop_role_code_" + key, text.GetID());
            Assert.AreEqual(Codes[key!], text.ToString());
        }
        Assert.AreEqual(Codes.Count, all.Count, "the table names a function the enum does not have");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinCodeText_IsKeyed_A()
    {
        var text = NewDescriber(new TroopRolesConfig()).AssassinCodeText();

        Assert.AreEqual("taom_troop_role_code_assassin", text.GetID());
        Assert.AreEqual("A", text.ToString());
    }

    [DataTestMethod]
    [TestCategory("RequiresGame")]
    [DataRow(TroopRoleTier.None, "#FFFFFFFF")]
    [DataRow(TroopRoleTier.Uncommon, "#6FD66AFF")]
    [DataRow(TroopRoleTier.Rare, "#C28BFFFF")]
    [DataRow(TroopRoleTier.Legendary, "#FF8000FF")]
    public void RoleCode_ReadsTheFunction_InTheColourOfItsTier(TroopRoleTier tier, string color)
    {
        var describer = NewDescriber(Cultured(TroopRoleFunction.Shock, tier));

        Assert.AreEqual("SI", describer.RoleCode(Troop("t"))!.ToString());
        Assert.AreEqual(color, describer.RoleCodeColor(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RoleCode_TheWeightsTierIsNotTheCodesTier()
    {
        var config = Cultured(TroopRoleFunction.Shock, TroopRoleTier.None);
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier>(), new Dictionary<TroopRoleWeight, TroopRoleTier> { [TroopRoleWeight.Heavy] = TroopRoleTier.Legendary }),
        };

        Assert.AreEqual("#FFFFFFFF", NewDescriber(config).RoleCodeColor(Troop("t")), "the code is the function's; the weight's tier shows in the hover");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RoleCode_ATroopWithNoRole_HasNoCodeAndNoMark()
    {
        var describer = NewDescriber(Cultured(TroopRoleFunction.Shock, TroopRoleTier.Rare));

        Assert.IsNull(describer.RoleCode(Troop("unknown")));
        Assert.IsNull(describer.AssassinCode(Troop("unknown")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RoleCode_TheSwitchOff_HasNoCodeAndNoMark()
    {
        var off = NewDescriber(Cultured(TroopRoleFunction.Shock, TroopRoleTier.Rare, assassin: true), new TaomSettings { EnableTroopRoles = false });

        Assert.IsNull(off.RoleCode(Troop("t")));
        Assert.IsNull(off.AssassinCode(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinLine_AMarkedTroop_SaysAssassin_WithTheTierTheKingdomGivesTheMark()
    {
        var plain = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, assassin: true));
        var tiered = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Rare, assassin: true));

        Assert.AreEqual("Assassin", plain.AssassinLine(Troop("t"))!.ToString());
        Assert.AreEqual("Rare: Assassin", tiered.AssassinLine(Troop("t"))!.ToString());
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinLine_AnUnmarkedTroop_HasNone()
    {
        var unmarked = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Rare));

        Assert.IsNull(unmarked.AssassinLine(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinLine_TheSwitchOff_HasNone()
    {
        var off = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Rare, assassin: true), new TaomSettings { EnableTroopRoles = false });

        Assert.IsNull(off.AssassinLine(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinCode_AMarkedTroop_ReadsA_InTheColourOfTheKingdomsAssassinTier()
    {
        var describer = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.Uncommon, TroopRoleTier.Rare, assassin: true));

        Assert.AreEqual("A", describer.AssassinCode(Troop("t"))!.ToString());
        Assert.AreEqual("#C28BFFFF", describer.AssassinCodeColor(Troop("t")));
        Assert.AreEqual("AR", describer.RoleCode(Troop("t"))!.ToString());
        Assert.AreEqual("#6FD66AFF", describer.RoleCodeColor(Troop("t")), "the two codes have their own colours");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinCode_AKingdomWithNoAssassinTier_IsWhite_AndAnUnmarkedTroopHasNone()
    {
        var marked = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, assassin: true));
        Assert.AreEqual("#FFFFFFFF", marked.AssassinCodeColor(Troop("t")));

        var unmarked = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Legendary));
        Assert.IsNull(unmarked.AssassinCode(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AssassinCodeColor_AnUnmarkedTroop_AndTheSwitchOff_AreNormalWhiteWhateverTheKingdomGivesTheMark()
    {
        var unmarked = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Legendary));
        Assert.AreEqual("#FFFFFFFF", unmarked.AssassinCodeColor(Troop("t")));

        var off = NewDescriber(Cultured(TroopRoleFunction.Bowman, TroopRoleTier.None, TroopRoleTier.Rare, assassin: true), new TaomSettings { EnableTroopRoles = false });
        Assert.AreEqual("#FFFFFFFF", off.AssassinCodeColor(Troop("t")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RoleCode_AHero_IsTheCaptainCode()
    {
        var describer = NewDescriber(Cultured(TroopRoleFunction.Shock, TroopRoleTier.None));

        Assert.AreEqual("CP", describer.RoleCode(new TroopRoleSubject("h", "c", HumanRaceId, isHero: true))!.ToString());
    }

    [TestMethod]
    public void Strings_EveryCodeHasAnEnglishRow()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"));
        var rows = doc.SelectNodes("//string")!.Cast<XmlElement>().ToDictionary(e => e.GetAttribute("id"), e => e.GetAttribute("text"));

        foreach (var pair in Codes.Concat(new[] { new KeyValuePair<string, string>("assassin", "A") }))
        {
            var key = "taom_troop_role_code_" + pair.Key;
            Assert.IsTrue(rows.ContainsKey(key), key + " has no English row");
            Assert.AreEqual("{=" + key + "}" + pair.Value, rows[key]);
        }
    }

    [TestMethod]
    public void Mixin_IsAViewModelMixinOnTheUnitVM_AndTakesTheWordsFromTheDescriber()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "[ViewModelMixin]");
        StringAssert.Contains(source, "internal sealed class EncyclopediaUnitRoleCodeMixin : BaseViewModelMixin<EncyclopediaUnitVM>");
        StringAssert.Contains(source, "AccessTools.Field(typeof(EncyclopediaUnitVM), \"_character\")");
        Assert.AreEqual(1, Regex.Matches(source, "IoC.Resolve").Count, "resolved once, in the constructor");
        StringAssert.Contains(source, "describer.RoleCode(");
        StringAssert.Contains(source, "describer.RoleCodeColor(");
        StringAssert.Contains(source, "describer.AssassinCode(");
        StringAssert.Contains(source, "describer.AssassinCodeColor(");
        StringAssert.Contains(source, "_describer.RoleName(");
        StringAssert.Contains(source, "_describer.AssassinLine(");
        StringAssert.Contains(source, "_describer.TierLines(");
        StringAssert.Contains(source, "_describer.TraitLines(");
        Assert.IsFalse(source.Contains("OnPropertyChangedWithValue(null"), "a null value throws in UIExtenderEx 2.13.3");
        Assert.IsTrue(Regex.IsMatch(source, @"catch \(Exception ex\)\s*\{\s*Outcomes\.Swallowed\(""TroopRoles"", ""EncyclopediaUnitRoleCodeMixin"", ex\);"), "a throw is counted, never lost");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Mixin_ExposesTheBoundProperties_EachADataSourceProperty()
    {
        var type = typeof(TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin);
        var names = type.GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttributes(typeof(TaleWorlds.Library.DataSourceProperty), false).Length > 0)
            .Select(p => p.Name).OrderBy(n => n).ToArray();

        CollectionAssert.AreEqual(new[] { "HasAssassinCode", "HasRoleCode", "RoleCode", "RoleCodeColor", "RoleCodeHint", "RoleCodeWidth", "AssassinCode", "AssassinCodeColor", "AssassinCodeWidth", "ShowTypeIcon" }.OrderBy(n => n).ToArray(), names);
    }

    private static XmlDocument Prefab(string path)
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(path.Split('/')));
        return doc;
    }

    [TestMethod]
    public void Prefab_TheCodeReplacesTheTypeIcon_AtTheTopLeft_WhenTheCardHasARole()
    {
        foreach (var path in CardPrefabPaths)
        {
            var doc = Prefab(path);
            var code = (XmlElement?)doc.SelectSingleNode("//TextWidget[@Text='@RoleCode']");
            var icon = (XmlElement?)doc.SelectSingleNode("//Widget[@DataSource='{TypeIconData}']");

            Assert.IsNotNull(code, path + ": the role code text");
            Assert.IsNotNull(icon, path + ": the engine's type icon");
            Assert.AreEqual("@HasRoleCode", ((XmlElement)code!.ParentNode!.ParentNode!).GetAttribute("IsVisible"), path + ": the code's holder is shown with a role");
            Assert.AreEqual("@RoleCodeColor", code.GetAttribute("Brush.FontColor"), path);
            var holder = (XmlElement)icon!.ParentNode!.ParentNode!;
            Assert.AreEqual("@ShowTypeIcon", holder.GetAttribute("IsVisible"), path + ": the engine's type icon stays for a card with no code");
            var outer = (XmlElement)code.ParentNode!.ParentNode!.ParentNode!.ParentNode!;
            Assert.AreEqual("Left", outer.GetAttribute("HorizontalAlignment"), path);
            Assert.AreEqual("Top", outer.GetAttribute("VerticalAlignment"), path);
        }
    }

    [TestMethod]
    public void Prefab_NoCardHasABareTypeIcon_ThatShowsBesideTheCode()
    {
        foreach (var path in CardPrefabPaths)
        {
            foreach (XmlElement icon in Prefab(path).SelectNodes("//Widget[@DataSource='{TypeIconData}']")!)
            {
                var holder = (XmlElement)icon.ParentNode!.ParentNode!;
                Assert.AreEqual("@ShowTypeIcon", holder.GetAttribute("IsVisible"), path + ": a {TypeIconData} widget outside the @ShowTypeIcon holder draws under the code");
            }
        }
    }

    [TestMethod]
    public void Prefab_TheAssassinCodeStandsBesideIt_InItsOwnColour_AndBothCarryTheHover()
    {
        foreach (var path in CardPrefabPaths)
        {
            var doc = Prefab(path);
            var mark = (XmlElement?)doc.SelectSingleNode("//TextWidget[@Text='@AssassinCode']");

            Assert.IsNotNull(mark, path);
            Assert.AreEqual("@AssassinCodeColor", mark!.GetAttribute("Brush.FontColor"), path);
            Assert.AreEqual("@HasAssassinCode", ((XmlElement)mark.ParentNode!.ParentNode!).GetAttribute("IsVisible"), path);
            var hints = doc.SelectNodes("//HintWidget[@DataSource='{RoleCodeHint}']")!;
            Assert.AreEqual(2, hints.Count, path + ": one hover on the role code and one on the mark");
            foreach (XmlElement hint in hints)
            {
                Assert.AreNotEqual("true", ((XmlElement)hint.ParentNode!.ParentNode!).GetAttribute("DoNotAcceptEvents"), path + ": a hint's parent must accept events (PrefabHintParentGateTests)");
                Assert.AreEqual("ExecuteBeginHint", hint.GetAttribute("Command.HoverBegin"), path);
            }
        }
    }

    [TestMethod]
    public void Prefab_TheCodeHoldersHaveAFixedWidthFromTheMixin()
    {
        foreach (var path in CardPrefabPaths)
        {
            var doc = Prefab(path);

            var roleHolder = (XmlElement)doc.SelectSingleNode("//Widget[@IsVisible='@HasRoleCode']")!;
            var assassinHolder = (XmlElement)doc.SelectSingleNode("//Widget[@IsVisible='@HasAssassinCode']")!;
            Assert.AreEqual("@RoleCodeWidth", roleHolder.GetAttribute("SuggestedWidth"), path);
            Assert.AreEqual("@AssassinCodeWidth", assassinHolder.GetAttribute("SuggestedWidth"), path);
            Assert.AreEqual("Fixed", roleHolder.GetAttribute("WidthSizePolicy"), path + ": the role code holder sets its width policy");
            Assert.AreEqual("Fixed", assassinHolder.GetAttribute("WidthSizePolicy"), path + ": the assassin code holder sets its width policy");
        }
    }

    [TestMethod]
    public void Prefab_TheTwoCardTemplatesHoldTheSameRoleCodeWidgets()
    {
        // No included prefab in this repo binds its parent's data source from inside an ItemTemplate, so the widgets are written in both templates.
        // This keeps the two copies from drifting: the same bindings, in the same shape, under the card button.
        string Shape(string path)
        {
            var holder = (XmlElement)Prefab(path).SelectSingleNode("//TextWidget[@Text='@RoleCode']")!.ParentNode!.ParentNode!.ParentNode!.ParentNode!;
            var bindings = holder.SelectNodes(".//*")!.Cast<XmlElement>()
                .Select(e => e.Name + ":" + string.Join(",", e.Attributes.Cast<XmlAttribute>()
                    .Where(a => a.Value.StartsWith("@") || a.Value.StartsWith("{") || a.Name == "Text")
                    .Select(a => a.Name + "=" + a.Value).OrderBy(s => s)));
            return string.Join("|", bindings);
        }

        Assert.AreEqual(Shape(TreeNodePath), Shape(ThemedPagePath), "the role code widgets of the two card templates differ");
    }

    [TestMethod]
    public void ThemedPage_KeepsItsOwnTypeIconSizeAndOffsets()
    {
        var doc = Prefab(ThemedPagePath);
        var holder = (XmlElement)doc.SelectSingleNode("//Widget[@IsVisible='@ShowTypeIcon']")!;

        Assert.AreEqual("24", holder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("24", holder.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("8", holder.GetAttribute("MarginLeft"));
        Assert.AreEqual("7", holder.GetAttribute("MarginTop"));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void CodeWidth_GrowsWithTheLettersOfTheCode()
    {
        Assert.IsTrue(TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin.WidthOf("HYA") > TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin.WidthOf("G"));
    }

    [TestMethod]
    public void Prefab_StillHasTheOtherCornerWidgets()
    {
        foreach (var path in CardPrefabPaths)
        {
            var doc = Prefab(path);

            Assert.IsNotNull(doc.SelectSingleNode("//Widget[@DataSource='{TierIconData}']"), path + ": the tier icon");
            Assert.IsNotNull(doc.SelectSingleNode("//Widget[@IsVisible='@HasSpecialResourceCost']"), path + ": the special-resource badge");
        }
    }
}
