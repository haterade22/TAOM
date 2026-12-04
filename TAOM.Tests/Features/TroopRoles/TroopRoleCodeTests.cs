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
    private const string BaseMixinPath = "Client/Features/TroopRoles/UI/TroopRoleCardMixin.cs";
    private const string TreeNodePath = "Main/_Module/GUI/PreFabs/Encyclopedia/EncyclopediaSubPages/EncyclopediaUnitTreeNodeItem.xml";
    private const string ThemedPagePath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml";
    private static readonly string[] CardPrefabPaths = { TreeNodePath, ThemedPagePath };

    private static readonly Dictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["line"] = "MI", ["shock"] = "SI", ["spear"] = "SP", ["pike"] = "PK", ["shieldbearer"] = "SB", ["berserker"] = "B",
        ["dual_wielder"] = "DW", ["skirmisher"] = "SK", ["bowman"] = "AR", ["longbowman"] = "MK", ["crossbowman"] = "XB", ["hybrid_archer"] = "HYA",
        ["shock_cavalry"] = "SC", ["melee_cavalry"] = "MC", ["outrider"] = "OR", ["horse_archer"] = "HA",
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
        var baseSource = RepoPaths.ReadSource(BaseMixinPath, stripComments: true);

        StringAssert.Contains(source, "[ViewModelMixin]");
        StringAssert.Contains(source, "internal sealed class EncyclopediaUnitRoleCodeMixin : TroopRoleCardMixin<EncyclopediaUnitVM>");
        StringAssert.Contains(source, "AccessTools.Field(typeof(EncyclopediaUnitVM), \"_character\")");
        StringAssert.Contains(source, "nameof(EncyclopediaUnitRoleCodeMixin)");
        StringAssert.Contains(baseSource, "internal abstract class TroopRoleCardMixin<TViewModel> : BaseViewModelMixin<TViewModel>");
        Assert.AreEqual(1, Regex.Matches(baseSource, "IoC.Resolve").Count, "resolved once, in the constructor");
        StringAssert.Contains(baseSource, "describer.RoleCode(");
        StringAssert.Contains(baseSource, "describer.RoleCodeColor(");
        StringAssert.Contains(baseSource, "describer.AssassinCode(");
        StringAssert.Contains(baseSource, "describer.AssassinCodeColor(");
        StringAssert.Contains(baseSource, "_describer.RoleName(");
        StringAssert.Contains(baseSource, "_describer.AssassinLine(");
        StringAssert.Contains(baseSource, "_describer.TierLines(");
        StringAssert.Contains(baseSource, "_describer.TraitLines(");
        Assert.IsFalse(baseSource.Contains("OnPropertyChangedWithValue(null"), "a null value throws in UIExtenderEx 2.13.3");
        Assert.IsTrue(Regex.IsMatch(baseSource, @"catch \(Exception ex\)\s*\{\s*Outcomes\.Swallowed\(""TroopRoles"", _siteName, ex\);"), "a throw is counted, never lost");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Mixin_ExposesTheBoundProperties_EachADataSourceProperty()
    {
        var type = typeof(TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin);
        var names = type.GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
            .Where(p => p.GetCustomAttributes(typeof(TaleWorlds.Library.DataSourceProperty), false).Length > 0)
            .Select(p => p.Name).OrderBy(n => n).ToArray();

        CollectionAssert.AreEqual(new[] { "HasAssassinCode", "HasRoleCode", "RoleCode", "RoleCodeColor", "RoleCodeHint", "RoleCodeWidth", "AssassinCode", "AssassinCodeColor", "AssassinCodeWidth", "ShowTypeIcon", "HasRoleMarks", "RoleMarks", "RoleMarksWidth", "RoleMarksSmallWidth" }.OrderBy(n => n).ToArray(), names);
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
            Assert.AreEqual(3, hints.Count, path + ": one hover on the role code, one on the mark and one over the row of effect marks (#1722)");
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
        // The two cards have other sizes and offsets, so the widgets are written in both templates. This keeps the two copies from drifting: the same bindings, in the same shape, under the card button.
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

    private static XmlElement MarksHolder(XmlDocument doc) => (XmlElement)doc.SelectSingleNode("//ButtonWidget[@IsVisible='@HasRoleMarks']")!;

    [TestMethod]
    public void Mixin_BuildsTheMarksOnceInTheConstructor_FromTheKeysOnly_AtMostFour()
    {
        var source = RepoPaths.ReadSource(BaseMixinPath, stripComments: true);
        var start = source.IndexOf("protected TroopRoleCardMixin(", StringComparison.Ordinal);
        var constructor = source.Substring(start, source.IndexOf("[DataSourceProperty]", StringComparison.Ordinal) - start);

        StringAssert.Contains(source, "internal const int MaxMarks = 4;");
        StringAssert.Contains(constructor, "describer.Marks(troop).Select(pair => pair.Key).Take(MaxMarks)");
        StringAssert.Contains(constructor, "new TroopMarkVM(TroopMarkLook.IconOf(effect), null)");
        Assert.IsFalse(source.Contains("OnPropertyChanged"), "a card's list is built once and never refreshed");
        Assert.IsFalse(RepoPaths.ReadSource(MixinPath, stripComments: true).Contains("OnPropertyChanged"), "the unit mixin never refreshes either");
    }

    [TestMethod]
    public void Prefab_BothCardsHoldTheMarksRow_AtTheLowerLeft_WithAFixedSize()
    {
        foreach (var path in CardPrefabPaths)
        {
            var holder = MarksHolder(Prefab(path));

            Assert.IsNotNull(holder, path + ": the marks row");
            Assert.AreEqual("Left", holder.GetAttribute("HorizontalAlignment"), path);
            Assert.AreEqual("Bottom", holder.GetAttribute("VerticalAlignment"), path);
            Assert.AreEqual("ExecuteLink", holder.GetAttribute("Command.Click"), path + ": a click on the marks opens the troop, as a click beside them does");
            Assert.AreEqual("Fixed", holder.GetAttribute("WidthSizePolicy"), path + ": a hint widget stretched inside a cover-children parent fills the card (GauntletStretchInCoverRatchetTests)");
            Assert.AreEqual("Fixed", holder.GetAttribute("HeightSizePolicy"), path);
        }
    }

    [TestMethod]
    public void Prefab_TheInlineCardHoldsMarksOf24WithTwoBetween_UnderTheRoleCode_AndTheUpgradeIconStandsAboveThem()
    {
        var doc = Prefab(ThemedPagePath);
        var holder = MarksHolder(doc);
        var image = (XmlElement)holder.SelectSingleNode(".//FactionImageWidget")!;
        var upgrade = (XmlElement)doc.SelectSingleNode("//ButtonWidget[@IsVisible='@IsAlternativeUpgrade']")!;

        Assert.AreEqual("@RoleMarksWidth", holder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("24", image.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("24", image.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("2", image.GetAttribute("MarginRight"));
        Assert.AreEqual("@ImageId", image.GetAttribute("ImageId"));
        Assert.AreEqual("true", image.GetAttribute("DoNotAcceptEvents"));
        var codeRow = (XmlElement)doc.SelectSingleNode("//ListPanel[Children/Widget[@IsVisible='@HasRoleCode']]")!;
        Assert.AreEqual(codeRow.GetAttribute("MarginLeft"), holder.GetAttribute("MarginLeft"), "the marks stand in the corner under the role code (Mike, 2026-12-03)");
        Assert.AreEqual(holder.GetAttribute("MarginLeft"), upgrade.GetAttribute("MarginLeft"));
        Assert.AreEqual("Bottom", upgrade.GetAttribute("VerticalAlignment"));
        Assert.IsTrue(float.Parse(upgrade.GetAttribute("MarginBottom")) >= float.Parse(holder.GetAttribute("MarginBottom")) + float.Parse(holder.GetAttribute("SuggestedHeight")), "the alternative-upgrade icon of the same corner stands above the row");
        Assert.IsTrue(float.Parse(upgrade.GetAttribute("MarginBottom")) + float.Parse(upgrade.GetAttribute("SuggestedHeight")) <= 110 - 7 - 24, "and under the role code");
    }

    [TestMethod]
    public void Prefab_TheTreeNodeCardHoldsSmallerMarks_ForItsNarrowerButton()
    {
        var holder = MarksHolder(Prefab(TreeNodePath));
        var image = (XmlElement)holder.SelectSingleNode(".//FactionImageWidget")!;

        Assert.AreEqual("@RoleMarksSmallWidth", holder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("18", image.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("2", image.GetAttribute("MarginRight"));
        Assert.AreEqual("@ImageId", image.GetAttribute("ImageId"));
    }

    [TestMethod]
    public void Prefab_TheMarksRowHasOneHover_TheRoleCodesOwn_UnderAParentThatAcceptsEvents()
    {
        foreach (var path in CardPrefabPaths)
        {
            var holder = MarksHolder(Prefab(path));
            var hints = holder.SelectNodes(".//HintWidget")!;
            var list = (XmlElement)holder.SelectSingleNode("Children/ListPanel")!;

            Assert.AreEqual(1, hints.Count, path + ": one hover for the row");
            var hint = (XmlElement)hints[0]!;
            Assert.AreEqual("{RoleCodeHint}", hint.GetAttribute("DataSource"), path);
            Assert.AreEqual("ExecuteBeginHint", hint.GetAttribute("Command.HoverBegin"), path);
            Assert.AreEqual("ExecuteEndHint", hint.GetAttribute("Command.HoverEnd"), path);
            Assert.AreSame(holder, hint.ParentNode!.ParentNode, path);
            Assert.AreNotEqual("true", holder.GetAttribute("DoNotAcceptEvents"), path + ": a hint's parent must accept events (PrefabHintParentGateTests)");
            Assert.AreEqual("{RoleMarks}", list.GetAttribute("DataSource"), path);
            Assert.AreEqual("true", list.GetAttribute("DoNotAcceptEvents"), path + ": the pictures leave the hover to the hint");
        }
    }

    [TestMethod]
    public void Prefab_TheMarksRowTakesNoRoomWithoutMarks_AndIsNotInsideTheCodeRow()
    {
        foreach (var path in CardPrefabPaths)
        {
            var holder = MarksHolder(Prefab(path));

            Assert.AreEqual("@HasRoleMarks", holder.GetAttribute("IsVisible"), path);
            Assert.IsNull(holder.SelectSingleNode("ancestor::ListPanel[.//TextWidget[@Text='@RoleCode']]"), path + ": not inside the code row");
        }
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void MarksWidth_IsEachMarkAndTheTwoAfterIt_AndNothingForNone()
    {
        Assert.AreEqual(0f, TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin.MarksWidth(0, 24f));
        Assert.AreEqual(104f, TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin.MarksWidth(4, 24f));
        Assert.AreEqual(80f, TAOM.Features.TroopRoles.UI.EncyclopediaUnitRoleCodeMixin.MarksWidth(4, 18f));
    }
}
