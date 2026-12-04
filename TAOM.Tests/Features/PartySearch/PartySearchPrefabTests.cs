using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.PartySearch;
using TAOM.Tests.Infrastructure;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;

namespace TAOM.Tests.Features.PartySearch;

[TestClass]
public class PartySearchPrefabTests
{
    private const string RowMarker = "<!-- TAOM party troop search (PartySearchRowMixin): reapply after a re-sync to vanilla -->";
    private const string ScreenMarker = "<!-- TAOM party troop search (PartySearchMixin): reapply after a re-sync to vanilla -->";
    private static int Constant(XmlDocument doc, string name)
    {
        var node = doc.SelectSingleNode("/Prefab/Constants/Constant[@Name='" + name + "']") as XmlElement;
        Assert.IsNotNull(node, name);
        return int.Parse(node!.GetAttribute("Value"), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static readonly string[] Tuples = { "PartyTroopTuple.xml", "PartyTroopTupleLeft.xml" };

    private static string PartyPath(string file) =>
        RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "Party", file);

    private static XmlDocument LoadPrefab(string file)
    {
        var doc = new XmlDocument { PreserveWhitespace = false };
        doc.Load(PartyPath(file));
        return doc;
    }

    [TestMethod]
    public void EachTupleRoot_BindsIsHiddenToTaomIsSearchHidden_WithMarker()
    {
        foreach (var file in Tuples)
        {
            var doc = LoadPrefab(file);
            var root = doc.SelectSingleNode("/Prefab/Window/PartyTroopTupleButtonWidget") as XmlElement;
            Assert.IsNotNull(root, file + ": missing PartyTroopTupleButtonWidget root");
            Assert.AreEqual("@TaomIsSearchHidden", root!.GetAttribute("IsHidden"), file);

            var text = File.ReadAllText(PartyPath(file));
            Assert.AreEqual(1, Regex.Matches(text, Regex.Escape(RowMarker)).Count, file);
        }
    }

    [TestMethod]
    public void PartyScreen_HasExactlyOneSearchInputPerSide_WithPlaceholderAndOffsetScrollPanels()
    {
        var doc = LoadPrefab("PartyScreen.xml");

        var leftInputs = doc.SelectNodes("//EditableTextWidget[@Text='@TaomLeftSearchText']")!.Cast<XmlElement>().ToList();
        Assert.AreEqual(1, leftInputs.Count, "expected one left search EditableTextWidget");
        Assert.AreEqual("@TaomSearchPlaceholderText", leftInputs[0].GetAttribute("DefaultSearchText"));
        Assert.IsNotNull(leftInputs[0].SelectSingleNode("ancestor::BrushWidget[@Id='OtherPartyPanel']"), "left input must live inside OtherPartyPanel");

        var rightInputs = doc.SelectNodes("//EditableTextWidget[@Text='@TaomRightSearchText']")!.Cast<XmlElement>().ToList();
        Assert.AreEqual(1, rightInputs.Count, "expected one right search EditableTextWidget");
        Assert.AreEqual("@TaomSearchPlaceholderText", rightInputs[0].GetAttribute("DefaultSearchText"));
        Assert.IsNotNull(rightInputs[0].SelectSingleNode("ancestor::BrushWidget[@Id='MainPartyPanel']"), "right input must live inside MainPartyPanel");

        // The lists start where the search box ends, so no row sits under a box.
        Assert.AreEqual(
            Constant(doc, "SidePanel.SearchBox.MarginTop") + Constant(doc, "SidePanel.SearchBox.Height"),
            Constant(doc, "SidePanel.ScrollablePanel.MarginTop"),
            "SidePanel.ScrollablePanel.MarginTop must equal SidePanel.SearchBox.MarginTop + SidePanel.SearchBox.Height");

        foreach (var id in new[] { "OtherPartyScrollablePanel", "OtherPartyScrollbar", "MainPartyScrollablePanel", "MainPartyScrollbar" })
        {
            var widget = doc.SelectSingleNode("//*[@Id='" + id + "']") as XmlElement;
            Assert.IsNotNull(widget, id);
            Assert.AreEqual("!SidePanel.ScrollablePanel.MarginTop", widget!.GetAttribute("MarginTop"), id);
        }

        var text = File.ReadAllText(PartyPath("PartyScreen.xml"));
        Assert.AreEqual(2, Regex.Matches(text, Regex.Escape(ScreenMarker)).Count);
    }

    [TestMethod]
    public void Mixins_CarryViewModelMixinAttribute_AndExpectedDataSourceProperties()
    {
        var rowType = typeof(PartySearchRowMixin);
        var rowAttr = rowType.GetCustomAttribute<ViewModelMixinAttribute>(inherit: false);
        Assert.IsNotNull(rowAttr);
        Assert.IsNull(rowAttr!.RefreshMethodName);
        Assert.AreEqual(typeof(BaseViewModelMixin<PartyCharacterVM>), rowType.BaseType);
        var rowProps = BoundProperties(rowType);
        CollectionAssert.AreEquivalent(new[] { "TaomIsSearchHidden" }, rowProps.Select(p => p.Name).ToArray());
        // Get-only: the widget's own IsHidden changes write back only through a public setter.
        var hidden = rowProps.Single();
        Assert.AreEqual(typeof(bool), hidden.PropertyType);
        Assert.IsNull(hidden.GetSetMethod(), "TaomIsSearchHidden must have no public setter");

        var screenType = typeof(PartySearchMixin);
        var screenAttr = screenType.GetCustomAttribute<ViewModelMixinAttribute>(inherit: false);
        Assert.IsNotNull(screenAttr);
        Assert.IsNull(screenAttr!.RefreshMethodName);
        Assert.AreEqual(typeof(BaseViewModelMixin<PartyVM>), screenType.BaseType);
        var screenProps = BoundProperties(screenType);
        CollectionAssert.AreEquivalent(
            new[] { "TaomLeftSearchText", "TaomRightSearchText", "TaomSearchPlaceholderText" },
            screenProps.Select(p => p.Name).ToArray());
        foreach (var p in screenProps)
            Assert.AreEqual(typeof(string), p.PropertyType, p.Name);
        // The two boxes write every keystroke back through a public setter; the placeholder is read only.
        Assert.IsNotNull(screenType.GetProperty("TaomLeftSearchText")!.GetSetMethod());
        Assert.IsNotNull(screenType.GetProperty("TaomRightSearchText")!.GetSetMethod());
        Assert.IsNull(screenType.GetProperty("TaomSearchPlaceholderText")!.GetSetMethod());
    }

    // Metadata only: on the reference stubs the DataSourceProperty constructor throws, so GetCustomAttributes would.
    private static PropertyInfo[] BoundProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.CustomAttributes.Any(a => a.AttributeType == typeof(DataSourceProperty)))
            .ToArray();
}
