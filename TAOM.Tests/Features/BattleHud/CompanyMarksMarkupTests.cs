using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.BattleHud;

/// <summary>
/// The role picture and the marks on the engine's formation markers and order cards (#1722): the insert paths match the vanilla files once, the engine types read no child by its
/// place, every bound name exists, and the view model tells a widget only what changed. The look in the game is owed.
/// </summary>
[TestClass]
public class CompanyMarksMarkupTests
{
    private static XmlDocument Own(string name)
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "BattleHud", name + ".xml"));
        return doc;
    }

    private static XmlDocument Vanilla(params string[] under)
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var doc = new XmlDocument();
        doc.Load(Path.Combine(new[] { GameAssemblies.GameDir, "Modules", "Native", "GUI", "Prefabs" }.Concat(under).ToArray()));
        return doc;
    }

    private static PrefabExtensionAttribute Target(Type insert) => insert.GetCustomAttribute<PrefabExtensionAttribute>()!;

    private static IEnumerable<XmlElement> Pictures(XmlDocument doc) => doc.SelectNodes("//FactionImageWidget")!.Cast<XmlElement>();

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheMarkersInsert_IsInTheTeamSymbol_WhichTheEngineFindsByIds()
    {
        var target = Target(typeof(FormationMarkerMarksPrefab));
        var marker = Vanilla("Mission", "FormationMarker.xml");

        Assert.AreEqual("FormationMarker", target.Movie);
        Assert.AreEqual(1, marker.SelectNodes(target.XPath!)!.Count);
        var panel = (XmlElement)marker.SelectSingleNode("//FormationMarkerListPanel")!;
        Assert.AreEqual(@"PlacementList\TeamTypeWidget", panel.GetAttribute("TeamTypeMarker"));
        Assert.AreEqual(@"PlacementList\TeamTypeWidget\FormationTypeMarker", panel.GetAttribute("FormationTypeMarker"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheCardsInsert_IsInTheOneCardBody()
    {
        var target = Target(typeof(OrderTroopItemMarksPrefab));

        Assert.AreEqual("OrderTroopItem", target.Movie);
        Assert.AreEqual(1, Vanilla("Order", "OrderTroopItem.xml").SelectNodes(target.XPath!)!.Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EachInsert_NamesAPrefabOfTheModule_AndTheMarksOfItsMixin()
    {
        GameAssemblies.EnsureLoaded();
        foreach (var (markup, mixin) in new[]
        {
            (new FormationMarkerMarksPrefab().GetDocument(), typeof(FormationMarkerMarksMixin)),
            (new OrderTroopItemMarksPrefab().GetDocument(), typeof(OrderTroopItemMarksMixin)),
        })
        {
            var use = (XmlElement)markup.SelectSingleNode("//*[@DataSource]")!;
            Assert.IsNotNull(Own(use.Name).SelectSingleNode("/Prefab/Window"));
            var property = mixin.GetProperty(use.GetAttribute("DataSource").Trim('{', '}'))!;
            Assert.IsNotNull(property.GetCustomAttribute<DataSourceProperty>());
            Assert.AreEqual(typeof(CompanyMarksVM), property.PropertyType);
        }
    }

    [TestMethod]
    [DataRow("TaomCompanyMarksStrip")]
    [DataRow("TaomCompanyMarksColumn")]
    [TestCategory("RequiresGame")]
    public void EachPrefab_BindsEveryNameOfTheMarks_AndNoOther(string name)
    {
        GameAssemblies.EnsureLoaded();
        var doc = Own(name);
        var bound = doc.SelectNodes("//@*")!.Cast<XmlAttribute>().Where(a => a.Value.StartsWith("@")).Select(a => a.Value.Substring(1)).Distinct().ToArray();
        var known = typeof(CompanyMarksVM).GetProperties().Where(p => p.GetCustomAttribute<DataSourceProperty>() != null).Select(p => p.Name).ToArray();

        CollectionAssert.AreEquivalent(known, bound);
        Assert.AreEqual(1 + CompanyMarkCount.MaxMarks, Pictures(doc).Count());
    }

    [TestMethod]
    [DataRow("TaomCompanyMarksStrip")]
    [DataRow("TaomCompanyMarksColumn")]
    public void EachPrefab_TakesNoMouse_AndTintsTheRoleAlone(string name)
    {
        var doc = Own(name);

        Assert.AreEqual(0, doc.SelectNodes("//Window//*[not(@DoNotAcceptEvents='true') and not(self::Children)]")!.Count, "the order screen and the Seat keep the mouse");
        foreach (var picture in Pictures(doc))
            Assert.AreEqual(picture.GetAttribute("ImageId") == "@RoleIcon" ? "#E6CC8CFF" : "", picture.GetAttribute("Brush.GlobalColor"), "a mark has its own colour");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EachPicture_IsAFileOfTheModule()
    {
        GameAssemblies.EnsureLoaded();
        foreach (var id in CompanyMarkPictures.Ids)
            Assert.IsTrue(File.Exists(RepoPaths.RepoPath("Main", "_Module", "GUI", "SpriteData", "FactionMap", id + ".png")), id);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheMarks_TellOnlyWhatChanged_AndAHiddenMarkKeepsItsPicture()
    {
        GameAssemblies.EnsureLoaded();
        var marks = new CompanyMarksVM();
        var told = new List<string>();
        marks.PropertyChangedWithValue += (_, e) => told.Add(e.PropertyName);
        marks.PropertyChangedWithBoolValue += (_, e) => told.Add(e.PropertyName);

        marks.Show(Company(EffectMark.Slow, EffectMark.Bleed));
        CollectionAssert.AreEquivalent(new[] { "RoleIcon", "HasRole", "First", "HasFirst", "Second", "HasSecond", "IsShown" }, told);
        Assert.AreEqual("effect_bleed", marks.First);
        Assert.AreEqual("effect_slow", marks.Second);

        told.Clear();
        marks.Show(Company(EffectMark.Slow, EffectMark.Bleed));
        Assert.AreEqual(0, told.Count, "the same result");

        marks.Show(Company(EffectMark.Bleed));
        CollectionAssert.AreEqual(new[] { "HasSecond" }, told);
        Assert.AreEqual("effect_slow", marks.Second, "a hidden widget keeps its picture, so the next change loads nothing");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AnEmptyCompany_ShowsNothing_AndIsCountedAgainAtOnce()
    {
        GameAssemblies.EnsureLoaded();
        var marks = new CompanyMarksVM();
        marks.Show(Company(EffectMark.Slow));
        Assert.IsTrue(marks.IsShown && marks.IsCounted);

        marks.Empty();
        Assert.IsFalse(marks.IsShown || marks.IsCounted);

        marks.Show(Company(EffectMark.Slow));
        Assert.IsTrue(marks.IsShown);
        Assert.IsFalse(CompanyMarksVM.Of(null).IsShown, "a card without a company");
    }

    [TestMethod]
    public void TheCount_RunsInTheMissionsTick_WhereNoOtherThreadChangesACompany()
    {
        var view = RepoPaths.ReadSource("Client/Features/BattleHud/CompanyMarks/CompanyMarksView.cs", stripComments: true);

        StringAssert.Contains(view, "[DefaultView]");
        var tick = view.Substring(view.IndexOf("override void OnMissionTick(float dt)", System.StringComparison.Ordinal));
        StringAssert.Contains(tick.Substring(0, tick.IndexOf("\n    }", System.StringComparison.Ordinal)), "_counter.Tick(dt);");
        Assert.IsFalse(view.Contains("OnMissionScreenTick"), "the screen's tick overlaps Formation.Tick");
    }

    private static CompanyMarkCount Company(params EffectMark[] marks)
    {
        var count = new CompanyMarkCount();
        count.Begin();
        count.Add(new TroopMarkCard(TroopRoleFunction.Pike, "Pike", marks));
        count.End();
        return count;
    }
}
