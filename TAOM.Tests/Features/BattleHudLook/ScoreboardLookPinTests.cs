using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHudLook.UI;
using TAOM.Tests.Migration;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.BattleHudLook;

/// <summary>
/// Pins for the power bar and Tab board look. The extensions patch the vanilla SPScoreboard movie by path; a path that stops
/// matching is a silent no-op. The outer power bar box takes its size from the brush <c>Scoreboard.PowerLevelComparer.Background</c>
/// (a prefab constant), the Seat's time buttons sit under it, and the Long Defeat HUD is top centre: no extension may set a size,
/// margin or alignment on it, and no TAOM brush may override that brush.
/// </summary>
[TestClass]
public class ScoreboardLookPinTests
{
    private static readonly Type[] Setters =
    {
        typeof(ScoreboardBarPlatePrefab), typeof(ScoreboardBarFrameHiddenPrefab),
        typeof(ScoreboardAttackerBannerFramePrefab), typeof(ScoreboardDefenderBannerFramePrefab),
    };

    private static readonly Type[] Inserts = { typeof(ScoreboardBarTrimPrefab), typeof(ScoreboardBoardOverlayPrefab) };

    private static string GameDir()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        return string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
    }

    private static XmlDocument Vanilla()
    {
        var path = Path.Combine(GameDir(), "Modules", "Native", "GUI", "Prefabs", "Scoreboard", "SPScoreboard.xml");
        if (!File.Exists(path)) Assert.Inconclusive(path + " is not installed on this machine.");
        var doc = new XmlDocument();
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { IgnoreComments = true }))
            doc.Load(reader);
        return doc;
    }

    private static PrefabExtensionAttribute Attr(Type t) => t.GetCustomAttribute<PrefabExtensionAttribute>()!;

    private static XmlElement One(XmlDocument doc, string xpath)
    {
        var nodes = doc.SelectNodes(xpath)!;
        Assert.AreEqual(1, nodes.Count, "the path must match the vanilla file once: " + xpath);
        return (XmlElement)nodes[0]!;
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EveryPath_TargetsSPScoreboard_AndMatchesTheVanillaFileOnce()
    {
        var doc = Vanilla();
        foreach (var type in Setters.Concat(Inserts))
        {
            var attr = Attr(type);
            Assert.AreEqual("SPScoreboard", attr.Movie, type.Name);
            One(doc, attr.XPath!);
        }
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void ThePowerBarBox_KeepsItsConstantSize_AndNoExtensionTouchesItsLayout()
    {
        var box = One(Vanilla(), ScoreboardLookPaths.PowerBarBox);
        Assert.AreEqual("!Scoreboard.PowerLevelComparer.Background.Width", box.GetAttribute("SuggestedWidth"));
        Assert.AreEqual("!Scoreboard.PowerLevelComparer.Background.Height", box.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("Center", box.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("Top", box.GetAttribute("VerticalAlignment"));

        var forbidden = new[]
        {
            "SuggestedWidth", "SuggestedHeight", "WidthSizePolicy", "HeightSizePolicy", "HorizontalAlignment", "VerticalAlignment",
            "MarginLeft", "MarginRight", "MarginTop", "MarginBottom", "PositionXOffset", "PositionYOffset", "MinWidth", "MinHeight",
        };
        GameAssemblies.EnsureLoaded();
        Type[] clientTypes;
        try { clientTypes = typeof(ScoreboardBarPlatePrefab).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { clientTypes = ex.Types.Where(t => t != null).Cast<Type>().ToArray(); }

        var targeting = clientTypes
            .Where(t => !t.IsAbstract && t.GetCustomAttributes<PrefabExtensionAttribute>(false)
                .Any(a => a.Movie == ScoreboardLookPaths.Movie && a.XPath == ScoreboardLookPaths.PowerBarBox))
            .ToList();
        CollectionAssert.Contains(targeting, typeof(ScoreboardBarPlatePrefab));
        foreach (var type in targeting)
        {
            var patch = Activator.CreateInstance(type, nonPublic: true) as PrefabExtensionSetAttributePatch;
            Assert.IsNotNull(patch, $"{type.Name} targets PowerBarBox and must be a SetAttribute patch");
            var layoutAttributes = patch!.Attributes.Select(a => a.Name).Intersect(forbidden, StringComparer.Ordinal).ToList();
            Assert.AreEqual(0, layoutAttributes.Count,
                $"{type.Name} sets layout attribute(s) on PowerBarBox: {string.Join(", ", layoutAttributes)}");
        }
    }

    [TestMethod]
    public void NoHudBrushFile_OverridesTheBrushThatSizesThePowerBar()
    {
        var overridden = Directory.GetFiles(RepoPath("Main", "_Module", "GUI", "Brushes"), "TAOMBattleHud.*.xml")
            .SelectMany(f => XDocument.Load(f).Root!.Elements("Brush"))
            .Select(b => (string?)b.Attribute("OverrideBrush"))
            .ToList();
        CollectionAssert.DoesNotContain(overridden, "Scoreboard.PowerLevelComparer.Background");
        CollectionAssert.DoesNotContain(overridden, "PowerLevelComparer.LeftBar.Battle");
        CollectionAssert.DoesNotContain(overridden, "PowerLevelComparer.RightBar.Battle");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheTrim_SitsAfterTheComparerAndBeforeTheFrame()
    {
        var children = One(Vanilla(), ScoreboardLookPaths.PowerBarChildren).ChildNodes.Cast<XmlNode>().ToList();
        Assert.AreEqual("PowerLevelComparer", children[0].Name);
        Assert.AreEqual("power_bar_frame_9", ((XmlElement)children[1]).GetAttribute("Sprite"));
        var trim = new ScoreboardBarTrimPrefab();
        Assert.AreEqual(1, trim.Index);
        Assert.AreEqual("Child", trim.Type.ToString());
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheBoardOverlay_SitsInsideMainContents_AboveTheHighscoreBar()
    {
        var children = One(Vanilla(), ScoreboardLookPaths.BoardChildren).ChildNodes.Cast<XmlNode>().ToList();
        Assert.AreEqual("highscore_bar_9", ((XmlElement)children[0]).GetAttribute("Sprite"));
        var overlay = new ScoreboardBoardOverlayPrefab();
        Assert.AreEqual(1, overlay.Index);
        Assert.IsTrue(children.Count > overlay.Index, "the index must be inside the vanilla children");
    }

    [TestMethod]
    public void InsertedWidgets_AcceptNoEvents()
    {
        foreach (var nodes in new[] { new ScoreboardBarTrimPrefab().GetNodes(), new ScoreboardBoardOverlayPrefab().GetNodes() })
            foreach (var node in nodes.Cast<XmlElement>())
                Assert.AreEqual("true", node.GetAttribute("DoNotAcceptEvents"), node.GetAttribute("Id"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheBannerBoxes_AreTheTwoOliveSquares_AndKeepTheirBannerMargin()
    {
        var doc = Vanilla();
        foreach (var path in new[] { ScoreboardLookPaths.AttackerBannerBox, ScoreboardLookPaths.DefenderBannerBox })
        {
            var box = One(doc, path);
            var image = (XmlElement)box.SelectSingleNode("Children/ImageIdentifierWidget")!;
            Assert.AreEqual("2", image.GetAttribute("MarginLeft"), "the gold shows as a 2 px frame around the banner");
        }
    }
}
