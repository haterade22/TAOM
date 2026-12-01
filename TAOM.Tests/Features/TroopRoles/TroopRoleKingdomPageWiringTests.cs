using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.UI;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Library;

// The "Specialist roles" section of the encyclopedia kingdom page (#1670 slice 1b) reaches the screen through a UIExtenderEx mixin on
// EncyclopediaFactionPageVM and one ListPanel in TAOMEncyclopediaFactionPage.xml. Gauntlet drops an unknown binding without a word, so this
// pins the names and the place. The words are TroopRoleDescriberTierTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleKingdomPageWiringTests
{
    private const string MixinPath = "Client/Features/TroopRoles/UI/EncyclopediaKingdomSpecialtyMixin.cs";
    private const string RowPath = "Client/Features/TroopRoles/UI/TroopRoleSpecialtyRowVM.cs";
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMEncyclopediaFactionPage.xml";
    private static readonly string[] MixinProperties = { "HasTroopRoleSpecialties", "TroopRoleSpecialtiesTitle", "TroopRoleSpecialties" };
    private static readonly string[] RowProperties = { "Text", "Color" };

    private static XmlDocument Prefab()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(PrefabPath.Split('/')));
        return doc;
    }

    private static XmlElement Section(XmlDocument doc) =>
        (XmlElement)doc.SelectSingleNode("//ListPanel[@Id='TroopRoleSpecialties']")!;

    private static string[] Sorted(params string[][] names) => names.SelectMany(n => n).Distinct().OrderBy(n => n).ToArray();

    [TestMethod]
    public void Mixin_IsAViewModelMixinOnTheFactionPage_ReplayedAtRefresh()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "[ViewModelMixin(nameof(EncyclopediaFactionPageVM.Refresh))]");
        StringAssert.Contains(source, "internal sealed class EncyclopediaKingdomSpecialtyMixin : BaseViewModelMixin<EncyclopediaFactionPageVM>");
        StringAssert.Contains(source, "public EncyclopediaKingdomSpecialtyMixin(EncyclopediaFactionPageVM page) : base(page)");
        StringAssert.Contains(source, "_describer = TAOM.IoC.Resolve<TroopRoleDescriber>();");
        Assert.AreEqual(1, Regex.Matches(source, "IoC.Resolve").Count, "resolved once, in the constructor, never per refresh or getter");
    }

    [TestMethod]
    public void Mixin_ReadsTheCultureOfThePagesKingdom_AndTheRowsFromTheDescriber()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        StringAssert.Contains(source, "(ViewModel?.Obj as Kingdom)?.Culture?.StringId");
        StringAssert.Contains(source, "_describer.SpecialtyLines(cultureId)");
        StringAssert.Contains(source, "new TroopRoleSpecialtyRowVM(line.Text.ToString(), line.Color)");
        StringAssert.Contains(source, "_describer.SpecialtiesTitle()");
    }

    [TestMethod]
    public void Mixin_NotifiesWithOnPropertyChanged_NeverWithAValue()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        foreach (var name in MixinProperties)
            StringAssert.Contains(source, "OnPropertyChanged(nameof(" + name + "));");
        Assert.IsFalse(source.Contains("OnPropertyChangedWithValue"), "UIExtenderEx 2.13.3 reads the value's type, so a null value throws (EncyclopediaTroopTreeMixin)");
    }

    [TestMethod]
    public void Mixin_AThrowHidesTheSection_AndIsCountedNotLost()
    {
        var source = RepoPaths.ReadSource(MixinPath, stripComments: true);

        Assert.IsTrue(Regex.IsMatch(source, @"catch \(Exception ex\)\s*\{\s*Outcomes\.Swallowed\(""TroopRoles"", ""EncyclopediaKingdomSpecialtyMixin"", ex\);\s*Hide\(\);"));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void MixinAndRow_ExposeExactlyTheBoundProperties_EachADataSourceProperty()
    {
        string[] Bound(System.Type type) => type
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttribute<DataSourceProperty>() != null)
            .Select(p => p.Name)
            .OrderBy(n => n)
            .ToArray();

        CollectionAssert.AreEqual(Sorted(MixinProperties), Bound(typeof(EncyclopediaKingdomSpecialtyMixin)));
        CollectionAssert.AreEqual(Sorted(RowProperties), Bound(typeof(TroopRoleSpecialtyRowVM)));
    }

    [TestMethod]
    public void Row_IsAViewModelWithItsTextAndColour()
    {
        var source = RepoPaths.ReadSource(RowPath, stripComments: true);

        StringAssert.Contains(source, "internal sealed class TroopRoleSpecialtyRowVM : ViewModel");
        StringAssert.Contains(source, "public TroopRoleSpecialtyRowVM(string text, string color)");
    }

    [TestMethod]
    public void Prefab_TheSectionSitsInTheDescriptionList_BeforeTheDescription()
    {
        var doc = Prefab();
        var section = Section(doc);

        Assert.IsNotNull(section, "the section is the ListPanel with Id TroopRoleSpecialties");
        var list = (XmlElement)section.ParentNode!.ParentNode!;
        Assert.AreEqual("DescriptionList", list.GetAttribute("Id"));
        var siblings = list.SelectNodes("Children/*")!.Cast<XmlElement>().ToList();
        var index = siblings.IndexOf(section);
        Assert.IsTrue(index >= 0 && index < siblings.Count - 1);
        Assert.AreEqual("@InformationText", siblings[index + 1].GetAttribute("Text"), "the short list stays above the long lore in a 155 px scroll panel");
    }

    [TestMethod]
    public void Prefab_TheSectionIsHiddenWithNoSpecialty_AndBindsEachRowsTextAndColour()
    {
        var section = Section(Prefab());

        Assert.AreEqual("@HasTroopRoleSpecialties", section.GetAttribute("IsVisible"));
        var title = (XmlElement)section.SelectSingleNode("Children/TextWidget")!;
        Assert.AreEqual("@TroopRoleSpecialtiesTitle", title.GetAttribute("Text"));
        var rows = (XmlElement)section.SelectSingleNode("Children/ListPanel")!;
        Assert.AreEqual("{TroopRoleSpecialties}", rows.GetAttribute("DataSource"));
        var row = (XmlElement)rows.SelectSingleNode("ItemTemplate/TextWidget")!;
        Assert.AreEqual("@Text", row.GetAttribute("Text"));
        Assert.AreEqual("@Color", row.GetAttribute("Brush.FontColor"));
    }

    [TestMethod]
    public void Prefab_EveryBindingInTheSection_IsAMixinOrRowProperty()
    {
        var bound = Regex.Matches(Section(Prefab()).OuterXml, "(?:=\"@|=\"\\{)([A-Za-z]+)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n).ToArray();

        CollectionAssert.AreEqual(Sorted(MixinProperties, RowProperties), bound);
    }
}
