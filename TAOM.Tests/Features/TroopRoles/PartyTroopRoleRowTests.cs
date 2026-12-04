using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.UI;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// Wiring pins for the role code and effect marks on the party screen's troop and prisoner rows (#1722).
/// Both tuple clones include one shared sub-prefab beside <c>TaomPrisonerBanners</c>; the mixin clears
/// <c>PartyCharacterVM.TypeIconData</c> only when a non-hero row has a role code, and inherits all bound
/// properties from <see cref="TroopRoleCardMixin{TViewModel}"/>.
/// </summary>
[TestClass]
public class PartyTroopRoleRowTests
{
    private const string Marker = "<!-- TAOM #1722 troop role code and effect marks (TaomPartyTroopRole.xml): reapply after a re-sync to vanilla -->";
    private const string RolePrefabPath = "Main/_Module/GUI/PreFabs/Party/TaomPartyTroopRole.xml";
    private const string PartyMixinPath = "Client/Features/TroopRoles/UI/PartyTroopRoleCodeMixin.cs";
    private const string BaseMixinPath = "Client/Features/TroopRoles/UI/TroopRoleCardMixin.cs";
    private const string TreeNodePath = "Main/_Module/GUI/PreFabs/Encyclopedia/EncyclopediaSubPages/EncyclopediaUnitTreeNodeItem.xml";
    private const string ThemedPagePath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml";
    private static readonly string[] Tuples = { "PartyTroopTuple.xml", "PartyTroopTupleLeft.xml" };

    private static string PartyPath(string file) => RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "Party", file);

    private static XmlDocument Prefab(string path)
    {
        var doc = new XmlDocument { PreserveWhitespace = false };
        doc.Load(RepoPaths.RepoPath(path.Split('/')));
        return doc;
    }

    private static XmlElement RoleRoot() => (XmlElement)Prefab(RolePrefabPath).SelectSingleNode("/Prefab/Window/Widget")!;

    private static XmlElement MarksHolder(XmlElement root) => (XmlElement)root.SelectSingleNode(".//Widget[@IsVisible='@HasRoleMarks']")!;

    [TestMethod]
    public void EachTuple_IncludesTheRolePrefabOnce_InsideThePortrait_BesideThePrisonerBanners()
    {
        foreach (var file in Tuples)
        {
            var fullPath = PartyPath(file);
            var doc = new XmlDocument { PreserveWhitespace = false };
            doc.Load(fullPath);
            var includes = doc.SelectNodes("//TaomPartyTroopRole")!.Cast<XmlElement>().ToList();
            Assert.AreEqual(1, includes.Count, file);

            var children = (XmlElement)includes[0].ParentNode!;
            Assert.AreEqual("Children", children.Name, file);
            var back = (XmlElement)children.ParentNode!;
            Assert.AreEqual("BrushWidget", back.Name, file);
            Assert.AreEqual("Party.TroopBack", back.GetAttribute("Brush"), file);

            var siblings = children.ChildNodes.OfType<XmlElement>().ToList();
            var typeIcon = siblings.FindIndex(e => e.GetAttribute("DataSource") == "{TypeIconData}");
            var banners = siblings.FindIndex(e => e.Name == "TaomPrisonerBanners");
            var role = siblings.IndexOf(includes[0]);
            Assert.IsTrue(typeIcon >= 0 && banners > typeIcon, file + ": prisoner banners stay after the type icon");
            Assert.AreEqual(banners + 1, role, file + ": the role prefab stands beside TaomPrisonerBanners");
            Assert.IsNull(doc.SelectSingleNode("//*[@IsVisible='@ShowTypeIcon']"), file + ": the vanilla type icon widget stays unwrapped");

            var text = File.ReadAllText(fullPath);
            StringAssert.Contains(text, Marker, file);
            Assert.AreEqual(1, Regex.Matches(text, Regex.Escape(Marker)).Count, file);
        }
    }

    [TestMethod]
    public void Prefab_PlacesTheRoleLettersAtTheTopLeft_WithFontSizeColourAndHover()
    {
        var root = RoleRoot();
        Assert.AreEqual("true", root.GetAttribute("DoNotAcceptEvents"), "the outer wrapper leaves portrait clicks alone");
        Assert.AreEqual("StretchToParent", root.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("StretchToParent", root.GetAttribute("HeightSizePolicy"));

        var code = (XmlElement?)root.SelectSingleNode(".//TextWidget[@Text='@RoleCode']");
        Assert.IsNotNull(code, "the role code text");
        Assert.AreEqual("TAOM.Encyclopedia.ListMutedCentered", code!.GetAttribute("Brush"));
        Assert.AreEqual("16", code.GetAttribute("Brush.FontSize"));
        Assert.AreEqual("@RoleCodeColor", code.GetAttribute("Brush.FontColor"));
        Assert.AreEqual("true", code.GetAttribute("DoNotAcceptEvents"));

        var holder = (XmlElement)code.ParentNode!.ParentNode!;
        Assert.AreEqual("@HasRoleCode", holder.GetAttribute("IsVisible"));
        Assert.AreEqual("Fixed", holder.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("Fixed", holder.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("@RoleCodeWidth", holder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("20", holder.GetAttribute("SuggestedHeight"));
        Assert.AreNotEqual("true", holder.GetAttribute("DoNotAcceptEvents"), "a hint's parent must accept events");

        var row = (XmlElement)holder.ParentNode!.ParentNode!;
        Assert.AreEqual("ListPanel", row.Name);
        Assert.AreEqual("CoverChildren", row.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("Fixed", row.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("20", row.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("Left", row.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("Top", row.GetAttribute("VerticalAlignment"));
        Assert.AreEqual("6", row.GetAttribute("PositionXOffset"));
        Assert.AreEqual("2", row.GetAttribute("PositionYOffset"));
        Assert.AreEqual("true", row.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("HorizontalLeftToRight", row.GetAttribute("StackLayout.LayoutMethod"));
    }

    [TestMethod]
    public void Prefab_PlacesTheAssassinLetterBehindTheRoleCode_WithItsOwnColourAndTheSharedHover()
    {
        var root = RoleRoot();
        var code = (XmlElement)root.SelectSingleNode(".//TextWidget[@Text='@RoleCode']")!;
        var assassin = (XmlElement?)root.SelectSingleNode(".//TextWidget[@Text='@AssassinCode']");
        Assert.IsNotNull(assassin, "the assassin code text");
        Assert.AreEqual("TAOM.Encyclopedia.ListMutedCentered", assassin!.GetAttribute("Brush"));
        Assert.AreEqual("16", assassin.GetAttribute("Brush.FontSize"));
        Assert.AreEqual("@AssassinCodeColor", assassin.GetAttribute("Brush.FontColor"));
        Assert.AreEqual("true", assassin.GetAttribute("DoNotAcceptEvents"));

        var roleHolder = (XmlElement)code.ParentNode!.ParentNode!;
        var assassinHolder = (XmlElement)assassin.ParentNode!.ParentNode!;
        Assert.AreEqual("@HasAssassinCode", assassinHolder.GetAttribute("IsVisible"));
        Assert.AreEqual("Fixed", assassinHolder.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("Fixed", assassinHolder.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("@AssassinCodeWidth", assassinHolder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("20", assassinHolder.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("4", assassinHolder.GetAttribute("MarginLeft"));
        Assert.AreSame(roleHolder.ParentNode, assassinHolder.ParentNode, "both letters share the top-left row");
        Assert.AreSame(assassinHolder, roleHolder.NextSibling, "the assassin letter stands right behind the role code");

        var hints = root.SelectNodes(".//HintWidget[@DataSource='{RoleCodeHint}']")!;
        Assert.AreEqual(2, hints.Count, "one hover on the role code and one on the assassin letter, none on the marks");
        foreach (XmlElement hint in hints)
        {
            Assert.AreNotEqual("true", ((XmlElement)hint.ParentNode!.ParentNode!).GetAttribute("DoNotAcceptEvents"));
            Assert.AreEqual("true", hint.GetAttribute("DoNotAcceptEvents"));
            Assert.AreEqual("ExecuteBeginHint", hint.GetAttribute("Command.HoverBegin"));
            Assert.AreEqual("ExecuteEndHint", hint.GetAttribute("Command.HoverEnd"));
        }
    }

    [TestMethod]
    public void Prefab_PlacesTheMarksAtTheLowerLeft_SizedFor18And2Apart_AndInert()
    {
        var root = RoleRoot();
        var holder = MarksHolder(root);
        Assert.IsNotNull(holder, "the marks row");
        Assert.AreEqual("Fixed", holder.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("Fixed", holder.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("@RoleMarksSmallWidth", holder.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("18", holder.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("Left", holder.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("Bottom", holder.GetAttribute("VerticalAlignment"));
        Assert.AreEqual("6", holder.GetAttribute("PositionXOffset"));
        Assert.AreEqual("-3", holder.GetAttribute("PositionYOffset"));
        Assert.IsNull(holder.SelectSingleNode("ancestor::ListPanel[.//TextWidget[@Text='@RoleCode']]"), "not inside the code row");

        var list = (XmlElement)holder.SelectSingleNode("Children/ListPanel")!;
        Assert.AreEqual("{RoleMarks}", list.GetAttribute("DataSource"));
        Assert.AreEqual("HorizontalLeftToRight", list.GetAttribute("StackLayout.LayoutMethod"));
        var image = (XmlElement)list.SelectSingleNode("ItemTemplate/FactionImageWidget")!;
        Assert.AreEqual("Fixed", image.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("Fixed", image.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("18", image.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("18", image.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("2", image.GetAttribute("MarginRight"));
        Assert.AreEqual("@ImageId", image.GetAttribute("ImageId"));

        Assert.AreEqual(0, holder.SelectNodes(".//HintWidget")!.Count, "the marks carry no hover of their own");
        foreach (var widget in new[] { holder }.Concat(holder.SelectNodes(".//*")!.Cast<XmlElement>()).Where(e => e.Name != "Children" && e.Name != "ItemTemplate"))
            Assert.AreEqual("true", widget.GetAttribute("DoNotAcceptEvents"), widget.Name + " in the marks tree must not accept events");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Prefab_EveryBinding_ResolvesToADataSourcePropertyOfTheMixin()
    {
        var root = RoleRoot();
        var (failures, count) = PrefabBindingWalker.Walk(root, typeof(PartyCharacterVM), typeof(PartyTroopRoleCodeMixin));
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        Assert.IsTrue(count >= 10, "the walk found only " + count + " bindings");

        var image = (XmlElement)root.SelectSingleNode(".//FactionImageWidget")!;
        var (itemFailures, itemCount) = PrefabBindingWalker.Walk(image, typeof(TroopMarkVM), null);
        Assert.AreEqual(0, itemFailures.Count, string.Join(Environment.NewLine, itemFailures));
        Assert.AreEqual(1, itemCount);

        var mixinProperties = new HashSet<string>(
            typeof(PartyTroopRoleCodeMixin).GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.GetCustomAttributes(typeof(DataSourceProperty), false).Length > 0)
                .Select(p => p.Name),
            StringComparer.Ordinal);
        foreach (XmlElement element in root.SelectNodes(".//*")!)
        {
            if (element.SelectSingleNode("ancestor-or-self::ItemTemplate") != null || element.Name == "HintWidget")
                continue;
            foreach (XmlAttribute attribute in element.Attributes)
            {
                if (attribute.Value.StartsWith("@", StringComparison.Ordinal))
                    Assert.IsTrue(mixinProperties.Contains(attribute.Value.Substring(1)), attribute.Value + " is not a [DataSourceProperty] on PartyTroopRoleCodeMixin");
                else if (attribute.Name == "DataSource" && attribute.Value.StartsWith("{", StringComparison.Ordinal))
                    Assert.IsTrue(mixinProperties.Contains(attribute.Value.Trim('{', '}')), attribute.Value + " is not a [DataSourceProperty] on PartyTroopRoleCodeMixin");
            }
        }
        Assert.IsTrue(mixinProperties.Contains("RoleCodeHint"));
    }

    /// <summary>Every engine prefab that draws the emptied weapon icon of a party row has the letters: the two tuples by their include, the two popups by a patch.</summary>
    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EachEnginePrefabThatDrawsTheWeaponIcon_HasTheRoleLettersInItsPortrait()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var folder = Path.Combine(GameAssemblies.GameDir, "Modules", "SandBox", "GUI", "Prefabs", "Party");
        var drawers = Directory.GetFiles(folder, "*.xml", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("{TypeIconData}")).Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(new[] { "PartyTroopRecruitItem", "PartyTroopTuple", "PartyTroopTupleLeft", "PartyTroopUpgradeItem" }, drawers);

        foreach (var patch in new[] { typeof(PartyUpgradeItemRolePrefab), typeof(PartyRecruitItemRolePrefab) })
        {
            var attribute = patch.GetCustomAttribute<PrefabExtensionAttribute>()!;
            var doc = new XmlDocument();
            doc.Load(Directory.GetFiles(folder, attribute.Movie + ".xml", SearchOption.AllDirectories).Single());
            var target = doc.SelectNodes(attribute.XPath!)!;
            Assert.AreEqual(1, target.Count, patch.Name);
            Assert.IsNotNull(target[0]!.SelectSingleNode("Widget[@DataSource='{TypeIconData}']"), patch.Name + ": the icon's own box");
            Assert.IsNotNull(target[0]!.SelectSingleNode("ancestor::*[@DataSource='{PartyCharacter}']"), patch.Name + ": the box binds the row's view model");
        }
        foreach (var document in new[] { new PartyUpgradeItemRolePrefab().GetDocument(), new PartyRecruitItemRolePrefab().GetDocument() })
        {
            Assert.AreEqual("TaomPartyTroopRole", document.DocumentElement!.Name);
            Assert.AreEqual(0, document.DocumentElement.Attributes.Count, "no DataSource: the include binds the row's view model");
        }
        Assert.IsTrue(File.Exists(PartyPath("TaomPartyTroopRole.xml")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Mixin_IsABarePartyCharacterMixin_BuiltOnTheSharedCardBase_WithAtMostFourMarks()
    {
        var type = typeof(PartyTroopRoleCodeMixin);
        var attribute = type.GetCustomAttribute<ViewModelMixinAttribute>(inherit: false);
        Assert.IsNotNull(attribute);
        Assert.IsNull(attribute!.RefreshMethodName, "the row is read once in the constructor");
        Assert.IsNull(type.GetMethod("OnRefresh", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly));
        Assert.AreEqual(typeof(TroopRoleCardMixin<PartyCharacterVM>), type.BaseType);
        Assert.IsTrue(typeof(TroopRoleCardMixin<>).IsAbstract);
        Assert.AreEqual(typeof(BaseViewModelMixin<PartyCharacterVM>), type.BaseType!.BaseType);
        Assert.AreEqual(4, TroopRoleCardMixin<PartyCharacterVM>.MaxMarks);
        Assert.AreEqual(80f, PartyTroopRoleCodeMixin.MarksWidth(4, 18f));
    }

    [TestMethod]
    public void Mixin_EmptiesTheWeaponIconOnlyWhenThereIsARoleCode()
    {
        var source = RepoPaths.ReadSource(PartyMixinPath, stripComments: true);
        StringAssert.Contains(source, "[ViewModelMixin]");
        StringAssert.Contains(source, "internal sealed class PartyTroopRoleCodeMixin : TroopRoleCardMixin<PartyCharacterVM>");
        StringAssert.Contains(source, "Outcomes.Swallowed(\"TroopRoles\", nameof(PartyTroopRoleCodeMixin), ex);");
        Assert.IsFalse(source.Contains("OnPropertyChanged"), "the row mixin never raises a refresh");

        var guardMatch = Regex.Match(source, @"if \(!HasRoleCode \|\| viewModel == null\)\s*return;");
        var guard = guardMatch.Success ? guardMatch.Index : -1;
        var clear = source.IndexOf("viewModel.TypeIconData = new StringItemWithHintVM(\"\", TextObject.GetEmpty());", StringComparison.Ordinal);
        Assert.IsTrue(guard >= 0 && clear > guard, "TypeIconData is emptied only after confirming HasRoleCode");
        Assert.AreEqual(1, Regex.Matches(source, "TypeIconData").Count, "TypeIconData is written at one guarded site");

        var baseSource = RepoPaths.ReadSource(BaseMixinPath, stripComments: true);
        var tooltipStart = baseSource.IndexOf("private List<TooltipProperty> BuildTooltip()", StringComparison.Ordinal);
        Assert.IsTrue(tooltipStart > 0);
        var beforeTooltip = baseSource.Substring(0, tooltipStart);
        StringAssert.Contains(beforeTooltip, "new BasicTooltipViewModel(BuildTooltip)");
        StringAssert.Contains(beforeTooltip, ".Take(MaxMarks)");
        foreach (var lazyCall in new[] { "RoleName(", "AssassinLine(", "TierLines(", "TraitLines(" })
            Assert.IsFalse(beforeTooltip.Contains(lazyCall), lazyCall + " must run lazily at hover, never per row");
    }

    /// <summary>A hero's row, read by the row's own flag or by its character, gives no character, so his row stays as the engine draws it.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ReadCharacter_GivesTheSoldier_AndNoHero()
    {
        var read = typeof(PartyTroopRoleCodeMixin).GetMethod("ReadCharacter", BindingFlags.NonPublic | BindingFlags.Static)!;
        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);
        static PartyCharacterVM Row(bool heroFlag, bool heroCharacter)
        {
            var character = (CharacterObject)FormatterServices.GetUninitializedObject(typeof(CharacterObject));
            if (heroCharacter)
                Set(character, "_heroObject", FormatterServices.GetUninitializedObject(typeof(Hero)));
            var row = (PartyCharacterVM)FormatterServices.GetUninitializedObject(typeof(PartyCharacterVM));
            Set(row, "_character", character);
            Set(row, "_isHero", heroFlag);
            return row;
        }

        var soldier = Row(heroFlag: false, heroCharacter: false);
        Assert.AreSame(soldier.Character, read.Invoke(null, new object[] { soldier }));
        Assert.IsNull(read.Invoke(null, new object[] { Row(heroFlag: true, heroCharacter: false) }));
        Assert.IsNull(read.Invoke(null, new object[] { Row(heroFlag: false, heroCharacter: true) }));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TreeCard_Bindings_AreUnchanged()
    {
        Assert.AreEqual(typeof(TroopRoleCardMixin<TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items.EncyclopediaUnitVM>), typeof(EncyclopediaUnitRoleCodeMixin).BaseType);

        foreach (var path in new[] { TreeNodePath, ThemedPagePath })
        {
            var doc = Prefab(path);
            Assert.IsNotNull(doc.SelectSingleNode("//TextWidget[@Text='@RoleCode' and @Brush.FontColor='@RoleCodeColor']"), path);
            Assert.IsNotNull(doc.SelectSingleNode("//TextWidget[@Text='@AssassinCode' and @Brush.FontColor='@AssassinCodeColor']"), path);
            Assert.IsNotNull(doc.SelectSingleNode("//Widget[@IsVisible='@ShowTypeIcon']"), path);
            Assert.IsNotNull(doc.SelectSingleNode("//ButtonWidget[@IsVisible='@HasRoleMarks']"), path);
        }
    }
}
