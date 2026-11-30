using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MarshalsWord.UI;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The clamp that keeps Marshal's Word's column of entries on the screen: the prefab patch that adds it and the widget's one call into the rule.</summary>
[TestClass]
public class MarshalColumnClampPrefabTests
{
    private const string NativeOrderSetBar = @"Modules\Native\GUI\Prefabs\Order\Bar\OrderSetBar.xml";

    private static readonly PrefabExtensionAttribute Attribute =
        typeof(MarshalColumnClampPrefab).GetCustomAttribute<PrefabExtensionAttribute>()!;

    [TestMethod]
    public void ThePatch_AddsTheClampAsTheLastChildOfTheColumn_ToTheOrderSetBarMovie()
    {
        var patch = new MarshalColumnClampPrefab();
        var node = patch.GetDocument().DocumentElement!;

        Assert.AreEqual("OrderSetBar", Attribute.Movie);
        Assert.IsTrue(Attribute.XPath.EndsWith("/Children"), "a Child insert goes into the Children element");
        Assert.AreEqual(InsertType.Child, patch.Type);
        Assert.AreEqual(int.MaxValue, patch.Index);
        Assert.AreEqual(nameof(TaomOrderColumnClampWidget), node.Name);
        Assert.AreEqual("0", node.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("0", node.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("true", node.GetAttribute("DoNotAcceptEvents"));
    }

    [TestMethod]
    public void TheWidget_MovesItsParentByTheRulesShift_FromTheColumnsOwnTopWithoutItsOffset()
    {
        var code = Regex.Replace(RepoPaths.ReadSource("Client/Features/MarshalsWord/UI/TaomOrderColumnClampWidget.cs", stripComments: true), @"\s+", " ");

        StringAssert.Contains(code, "var naturalTop = column.GlobalPosition.Y - offset;");
        StringAssert.Contains(code, "MarshalPanelRules.ColumnShift(naturalTop, column.Size.Y, EventManager.PageSize.Y, BottomMargin * _scaleToUse, (BottomMargin + SeatPresence.CardsBottomReserve) * _scaleToUse);");
        StringAssert.Contains(code, "column.ScaledPositionYOffset = shift;");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void ThePatchXPath_MatchesTheInstalledColumnExactlyOnce_AndItHoldsTheOrdersList()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var path = Path.Combine(GameAssemblies.GameDir, NativeOrderSetBar);
        if (!File.Exists(path))
            Assert.Inconclusive("OrderSetBar.xml not found at " + path);
        var doc = new XmlDocument();
        doc.Load(path);

        var matches = doc.SelectNodes(Attribute.XPath)!.OfType<XmlElement>().ToList();

        Assert.AreEqual(1, matches.Count, "a path that matches nothing is a silent no-op in game");
        var column = (XmlElement)matches[0].ParentNode!;
        Assert.AreEqual("@IsSelected", column.GetAttribute("IsVisible"));
        Assert.IsNotNull(matches[0].SelectSingleNode("ListPanel[@DataSource='{Orders}']"));
    }
}
