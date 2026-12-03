using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Features.TroopRoles.UI;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Library;

// The role on the encyclopedia troop page (#1649) reaches the screen through a UIExtenderEx mixin on EncyclopediaUnitPageVM and
// one widget in TAOMEncyclopediaUnitPage.xml. Nothing fails at build time if a binding name drifts: Gauntlet drops an unknown
// binding without a word. The words are TroopRoleDescriberTests'; this pins the names and the place.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleEncyclopediaWiringTests
{
    private const string MixinPath = "Client/Features/TroopRoles/UI/EncyclopediaTroopRoleMixin.cs";
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaUnitPage.xml";
    private static readonly string[] RoleProperties = { "HasTroopRole", "TroopRoleLabel", "TroopRoleText", "TroopRoleHint" };
    private static readonly string[] TierProperties = { "HasTroopRoleTier", "TroopRoleTierText", "TroopRoleTierColor", "TroopRoleHint" };
    private static readonly string[] Properties = RoleProperties.Union(TierProperties).ToArray();
    private static readonly string[] MarkProperties = { "HasTroopMarks", "TroopMarks" };

    private static XmlDocument Prefab()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(PrefabPath.Split('/')));
        return doc;
    }

    private static XmlElement RoleWidget() =>
        (XmlElement)Prefab().SelectSingleNode("//Widget[@IsVisible='@HasTroopRole']")!;

    private static XmlElement TierWidget() =>
        (XmlElement)Prefab().SelectSingleNode("//Widget[@IsVisible='@HasTroopRoleTier']")!;

    private static XmlElement MarksRow() =>
        (XmlElement)Prefab().SelectSingleNode("//Widget[@IsVisible='@HasTroopMarks']")!;

    private static string[] BindingsIn(XmlElement widget) =>
        Regex.Matches(widget.OuterXml, "(?:=\"@|=\"\\{)([A-Za-z]+)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n).ToArray();

    [TestMethod]
    public void Mixin_IsAViewModelMixinOnTheUnitPage_ReplayedAtRefreshValues()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "[ViewModelMixin(nameof(EncyclopediaUnitPageVM.RefreshValues))]");
        StringAssert.Contains(source, "internal sealed class EncyclopediaTroopRoleMixin : BaseViewModelMixin<EncyclopediaUnitPageVM>");
        StringAssert.Contains(source, "public EncyclopediaTroopRoleMixin(EncyclopediaUnitPageVM page) : base(page)");
        StringAssert.Contains(source, "_describer = TAOM.IoC.Resolve<TroopRoleDescriber>();");
    }

    [TestMethod]
    public void Mixin_ReadsTheTroopFromThePagesOwnObject_AndTheWordsFromTheDescriber()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "ViewModel?.Obj as BasicCharacterObject");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(source, "IoC.Resolve").Count, "resolved once, in the constructor, never per refresh or getter");
        StringAssert.Contains(source, "new TroopRoleSubject(character.StringId, CharacterCulture.IdOf(character), character.Race, character.IsHero, CharacterWeaponClasses.MaskOf(character))");
        StringAssert.Contains(source, "_describer.RoleName(troop.Value)");
        StringAssert.Contains(source, "_describer.TraitLines(troop.Value)");
        StringAssert.Contains(source, "_describer.MarkerColor(troop.Value)");
        StringAssert.Contains(source, "_describer.TierMarker(troop.Value)");
        StringAssert.Contains(source, "_describer.TierLines(troop.Value)");
    }

    [TestMethod]
    public void Mixin_TheHintStartsWithTheTierLines_ThenTheTraitLines()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "_describer.TierLines(troop.Value).Concat(_describer.TraitLines(troop.Value))");
    }

    [TestMethod]
    public void Mixin_TheTierColour_ComesFromTheDescriber_AndAHiddenRowStillHoldsOneGauntletCanParse()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "_tierColor = _describer.MarkerColor(troop.Value);", "the marker colour, which is the legendary colour for an assassin (#1670 slice 2)");
        Assert.AreEqual(2, Regex.Matches(source, @"_tierColor = TroopRoleDescriber\.TierColor\(TroopRoleTier\.None\);").Count,
            "the field and Hide: an empty string reaches Color.ConvertStringToColor, which cuts it by Substring and throws");
    }

    [TestMethod]
    public void Mixin_NotifiesWithOnPropertyChanged_NeverWithAValue()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        foreach (var name in Properties)
            StringAssert.Contains(source, "OnPropertyChanged(nameof(" + name + "));");
        Assert.IsFalse(source.Contains("OnPropertyChangedWithValue"), "UIExtenderEx 2.13.3 reads the value's type, so a null value throws (EncyclopediaTroopTreeMixin)");
    }

    [TestMethod]
    public void Mixin_AThrowHidesTheLine_AndIsCountedNotLost()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        Assert.IsTrue(Regex.IsMatch(source, @"catch \(Exception ex\)\s*\{\s*Outcomes\.Swallowed\(""TroopRoles"", ""EncyclopediaTroopRoleMixin"", ex\);\s*Hide\(\);"));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Mixin_ExposesExactlyTheNineBoundProperties_EachADataSourceProperty()
    {
        var properties = typeof(EncyclopediaTroopRoleMixin)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttribute<DataSourceProperty>() != null)
            .Select(p => p.Name)
            .OrderBy(n => n)
            .ToArray();

        Assert.AreEqual(7, Properties.Length);
        CollectionAssert.AreEqual(Properties.Union(MarkProperties).OrderBy(n => n).ToArray(), properties);
    }

    [TestMethod]
    public void Prefab_BindsEachMixinProperty_ByItsName()
    {
        var widget = RoleWidget();

        Assert.IsNotNull(widget, "the role widget is shown only while HasTroopRole");
        var xml = widget.OuterXml;
        StringAssert.Contains(xml, "Text=\"@TroopRoleLabel\"");
        StringAssert.Contains(xml, "Text=\"@TroopRoleText\"");
        StringAssert.Contains(xml, "DataSource=\"{TroopRoleHint}\"");
        StringAssert.Contains(xml, "Command.HoverBegin=\"ExecuteBeginHint\"");
        StringAssert.Contains(xml, "Command.HoverEnd=\"ExecuteEndHint\"");
    }

    [TestMethod]
    public void Prefab_EveryBindingInTheRoleWidget_IsAMixinProperty()
    {
        CollectionAssert.AreEqual(RoleProperties.OrderBy(n => n).ToArray(), BindingsIn(RoleWidget()));
    }

    [TestMethod]
    public void Prefab_TheTierRow_BindsItsTextItsColourAndTheSameHint()
    {
        var widget = TierWidget();

        Assert.IsNotNull(widget, "the tier row is shown only while HasTroopRoleTier");
        var text = (XmlElement)widget.SelectSingleNode("Children/TextWidget")!;
        Assert.AreEqual("@TroopRoleTierText", text.GetAttribute("Text"));
        Assert.AreEqual("@TroopRoleTierColor", text.GetAttribute("Brush.FontColor"));
        Assert.AreEqual("true", text.GetAttribute("DoNotAcceptEvents"));
        CollectionAssert.AreEqual(TierProperties.OrderBy(n => n).ToArray(), BindingsIn(widget));
    }

    [TestMethod]
    public void Prefab_TheTierRowsHintsParent_AcceptsEvents()
    {
        var widget = TierWidget();
        var hint = (XmlElement)widget.SelectSingleNode("Children/HintWidget")!;

        Assert.AreEqual("{TroopRoleHint}", hint.GetAttribute("DataSource"));
        Assert.AreEqual("ExecuteBeginHint", hint.GetAttribute("Command.HoverBegin"));
        Assert.AreEqual("ExecuteEndHint", hint.GetAttribute("Command.HoverEnd"));
        Assert.AreEqual("true", hint.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("", widget.GetAttribute("DoNotAcceptEvents"), "a hint whose parent refuses events never shows (PrefabHintParentGateTests)");
        Assert.AreEqual("StretchToParent", hint.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("StretchToParent", hint.GetAttribute("HeightSizePolicy"));
    }

    [TestMethod]
    public void Prefab_TheHintsParent_AcceptsEvents_AsThePropertyIconsHintsParentDoes()
    {
        var widget = RoleWidget();
        var hint = (XmlElement)widget.SelectSingleNode("Children/HintWidget")!;

        Assert.AreEqual("true", hint.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("", widget.GetAttribute("DoNotAcceptEvents"), "a hint whose parent refuses events never shows (PrefabHintParentGateTests)");
        Assert.AreEqual("StretchToParent", hint.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("StretchToParent", hint.GetAttribute("HeightSizePolicy"));
    }

    [TestMethod]
    public void Prefab_TheRoleThenTheTierSitBetweenThePropertyIconsAndTheEquipmentLists_InTheSameColumn()
    {
        var doc = Prefab();
        var widget = RoleWidget();
        var column = (XmlElement)widget.ParentNode!.ParentNode!;
        var siblings = column.SelectNodes("Children/*")!.Cast<XmlElement>().ToList();

        var index = siblings.IndexOf(widget);
        Assert.IsTrue(index > 0 && index < siblings.Count - 3);
        Assert.AreEqual("{PropertiesList}", siblings[index - 1].GetAttribute("DataSource"));
        Assert.AreEqual("@HasTroopRoleTier", siblings[index + 1].GetAttribute("IsVisible"));
        Assert.AreEqual("@HasTroopMarks", siblings[index + 2].GetAttribute("IsVisible"), "the marks row follows the tier row, so it sits under the role line when the tier row is hidden");
        Assert.AreEqual("{CurrentSelectedEquipmentSet}", siblings[index + 3].GetAttribute("DataSource"));
        Assert.IsNotNull(doc.SelectSingleNode("//Widget[@DataSource='{TroopTreeLayout}']"), "the troop tree's own widget is untouched");
    }

    [TestMethod]
    public void Describer_IsRegistered_AndTheContainerBuildsIt()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IRaceManager>());
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());

        new TroopRolesModule().RegisterServices(container);

        var describer = container.Resolve<TroopRoleDescriber>();
        Assert.AreSame(describer, container.Resolve<TroopRoleDescriber>());
        Assert.IsInstanceOfType(container.Resolve<TroopRoleRuntime>(), typeof(TroopRoleRuntime));
    }

    [TestMethod]
    public void Mixin_HoldsTheMarksInOneBindingList_AtMostSix_RefilledAtEachResolve()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "internal const int MaxMarks = 6;");
        StringAssert.Contains(source, "public MBBindingList<TroopMarkVM> TroopMarks");
        StringAssert.Contains(source, "foreach (var mark in _describer.Marks(troop.Value).Take(MaxMarks))");
        StringAssert.Contains(source, "_marks.Add(new TroopMarkVM(TroopMarkLook.IconOf(mark.Key), mark.Value));");
        StringAssert.Contains(source, "OnPropertyChanged(nameof(HasTroopMarks));");
        StringAssert.Contains(source, "OnPropertyChanged(nameof(TroopMarks));");
        Assert.AreEqual(2, Regex.Matches(source, @"_marks\.Clear\(\);").Count, "a refill and Hide: a troop with no role, or a throw, shows no marks");
        Assert.AreEqual(2, Regex.Matches(source, @"_hasMarks = ").Count, "the success path and Hide set the flag");
    }

    [TestMethod]
    public void Prefab_TheMarksRow_HoldsMarksOfFortyWithEightBetween_AndTakesNoHeightWhenHidden()
    {
        var row = MarksRow();

        Assert.IsNotNull(row, "the row is shown only while HasTroopMarks");
        var item = (XmlElement)row.SelectSingleNode("Children/ListPanel/ItemTemplate/Widget")!;
        var list = (XmlElement)row.SelectSingleNode("Children/ListPanel")!;
        Assert.AreEqual("Fixed", row.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("40", row.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("StretchToParent", row.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("{TroopMarks}", list.GetAttribute("DataSource"));
        Assert.AreEqual("Center", list.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("40", item.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("40", item.GetAttribute("SuggestedHeight"));
        Assert.AreEqual(8, int.Parse(item.GetAttribute("MarginLeft")) + int.Parse(item.GetAttribute("MarginRight")), "8 units between two marks");
    }

    [TestMethod]
    public void Prefab_EachMark_DrawsItsPicture_AndHasItsOwnHover()
    {
        var item = (XmlElement)MarksRow().SelectSingleNode("Children/ListPanel/ItemTemplate/Widget")!;
        var image = (XmlElement)item.SelectSingleNode("Children/FactionImageWidget")!;
        var hint = (XmlElement)item.SelectSingleNode("Children/HintWidget")!;

        Assert.AreEqual("@ImageId", image.GetAttribute("ImageId"));
        Assert.AreEqual("true", image.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("{Hint}", hint.GetAttribute("DataSource"));
        Assert.AreEqual("ExecuteBeginHint", hint.GetAttribute("Command.HoverBegin"));
        Assert.AreEqual("ExecuteEndHint", hint.GetAttribute("Command.HoverEnd"));
        Assert.AreEqual("true", hint.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("", item.GetAttribute("DoNotAcceptEvents"), "a hint whose parent refuses events never shows (PrefabHintParentGateTests)");
        Assert.AreEqual("Fixed", item.GetAttribute("WidthSizePolicy"), "the hint stretches inside a parent whose size does not come from its children");
    }

    [TestMethod]
    public void Prefab_TheMarksRow_BindsOnlyMixinPropertiesAndTheMarkVMs()
    {
        var names = BindingsIn(MarksRow());

        CollectionAssert.AreEqual(new[] { "Hint", "HasTroopMarks", "ImageId", "TroopMarks" }.OrderBy(n => n).ToArray(), names);
        var vm = RepoPaths.ReadSource("Client/Features/TroopRoles/UI/TroopMarkVM.cs", stripComments: true);
        StringAssert.Contains(vm, "public string ImageId { get; }");
        StringAssert.Contains(vm, "public HintViewModel? Hint { get; }");
    }
}
