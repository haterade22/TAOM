using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHudLook.UI;

namespace TAOM.Tests.Features.BattleHudLook;

/// <summary>
/// Pins for the kill feed plate. Both extensions patch the vanilla SingleplayerKillfeed movie by path; a path that stops matching
/// is a silent no-op. The plate replaces <c>Color="@BackgroundColor"</c> on <c>BackgroundWidget</c>, so the edge must carry that
/// binding, and the item widget must still find its parts by id path under the background (no positional access).
/// </summary>
[TestClass]
public class KillFeedLookPinTests
{
    private static string GameDir()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        return string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
    }

    private static XmlDocument Vanilla()
    {
        var path = Path.Combine(GameDir(), "Modules", "Native", "GUI", "Prefabs", "Mission", "SingleplayerKillfeed.xml");
        if (!File.Exists(path)) Assert.Inconclusive(path + " is not installed on this machine.");
        var doc = new XmlDocument();
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { IgnoreComments = true }))
            doc.Load(reader);
        return doc;
    }

    private static PrefabExtensionAttribute Attr(Type t) => t.GetCustomAttribute<PrefabExtensionAttribute>()!;

    private static XmlNodeList Select(XmlDocument doc, string xpath) => doc.SelectNodes(xpath)!;

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void BothPaths_TargetTheKillfeedMovie_AndMatchTheBackgroundWidgetOnce()
    {
        foreach (var type in new[] { typeof(KillFeedPlatePrefab), typeof(KillFeedEdgePrefab) })
        {
            var attr = Attr(type);
            Assert.AreEqual("SingleplayerKillfeed", attr.Movie, type.Name);
            Assert.AreEqual(1, Select(Vanilla(), attr.XPath!).Count, type.Name + ": the path must match the vanilla background once");
        }
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheBackgroundWidget_IsTheBoundRowBackground_InsideTheGeneralFeedItem()
    {
        var node = (XmlElement)Select(Vanilla(), Attr(typeof(KillFeedPlatePrefab)).XPath!).Item(0)!;
        Assert.AreEqual("@BackgroundColor", node.GetAttribute("Color"), "the plate replaces this binding; the edge must carry it");
        Assert.AreEqual("SingleplayerGeneralKillFeedItemWidget", node.ParentNode!.ParentNode!.Name);
        Assert.IsNotNull(node.SelectSingleNode("Children/ListPanel[@Id='ItemContainer']"), "the item widget's id paths run through ItemContainer");
    }

    [TestMethod]
    public void TheEdge_InsertsFirstUnderTheBackground_WithTheSameBinding()
    {
        var edge = new KillFeedEdgePrefab();
        Assert.AreEqual("Child", edge.Type.ToString());
        Assert.AreEqual(0, edge.Index);
        var node = (XmlElement)edge.GetNodes().Single();
        Assert.AreEqual("@BackgroundColor", node.GetAttribute("Color"));
        Assert.AreEqual("4", node.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("true", node.GetAttribute("DoNotAcceptEvents"));
        Assert.AreEqual("Right", node.GetAttribute("HorizontalAlignment"));
    }

    [TestMethod]
    public void ThePlate_IsStone_OnTheNineSliceSquare()
    {
        var attrs = new KillFeedPlatePrefab().Attributes.ToDictionary(a => a.Name, a => a.Value);
        Assert.AreEqual("BlankWhiteSquare_9", attrs["Sprite"]);
        Assert.AreEqual("#15110DFF", attrs["Color"]);
    }
}
