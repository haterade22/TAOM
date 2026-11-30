using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using Bannerlord.UIExtenderEx.Attributes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHudLook.UI;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.BattleHudLook;

/// <summary>
/// Pins for the order bar look. The pointer tint is a SetAttribute extension on the vanilla OrderSetBar movie; a path that stops
/// matching is a silent no-op. The marshal's column clamp (a TAOM branch that inserts into OrderSetBar) keys on
/// <c>descendant::Widget[@MarginLeft='115']</c>, so that attribute must still match once, and the sub-menu column keeps its place.
/// The button size is not read from the brush's declared size: the prefab constants read the sprite of the "Default" layer of
/// <c>Order.Item.Background.Square</c> (ConstantDefinition.GetValue: sprite width minus ExtendLeft and ExtendRight, same for height).
/// The override keeps that layer's vanilla 100 by 100 sprite and only hides it, so buttons stay 75 by 75 and the stone plate
/// (146 square) is a different layer that does not take part in the size.
/// </summary>
[TestClass]
public class OrderBarLookPinTests
{
    private static string GameDir()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        return string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
    }

    private static string Native(params string[] under) =>
        Path.Combine(new[] { GameDir(), "Modules", "Native", "GUI" }.Concat(under).ToArray());

    private static XmlDocument Vanilla(params string[] under)
    {
        var path = Native(under);
        if (!File.Exists(path)) Assert.Inconclusive(path + " is not installed on this machine.");
        var doc = new XmlDocument();
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { IgnoreComments = true }))
            doc.Load(reader);
        return doc;
    }

    private static int Matches(XmlDocument doc, string xpath) => doc.CreateNavigator()!.Select(xpath).Count;

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void PointerTint_TargetsOrderSetBar_AndMatchesTheVanillaPointerOnce()
    {
        var attr = typeof(OrderPointerTintPrefab).GetCustomAttribute<PrefabExtensionAttribute>()!;
        Assert.AreEqual("OrderSetBar", attr.Movie);
        var vanilla = Vanilla("Prefabs", "Order", "Bar", "OrderSetBar.xml");
        Assert.AreEqual(1, Matches(vanilla, attr.XPath!), "the pointer path must match the vanilla arrow once");
        var arrow = (XmlElement)vanilla.CreateNavigator()!.SelectSingleNode(attr.XPath!)!.UnderlyingObject!;
        Assert.AreEqual("30", arrow.GetAttribute("SuggestedWidth"), "the arrow is the 30 by 41 pointer");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void SubMenuColumn_StillMatchesTheMarginLeft115Path_Once()
    {
        var vanilla = Vanilla("Prefabs", "Order", "Bar", "OrderSetBar.xml");
        Assert.AreEqual(1, Matches(vanilla, "descendant::Widget[@MarginLeft='115']"));
        Assert.AreEqual(1, Matches(vanilla, "descendant::Widget[@MarginLeft='115']/Children"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void SeatRelayWidgetTypes_AreStillInTheVanillaOrderPrefabs()
    {
        Assert.IsTrue(Matches(Vanilla("Prefabs", "Order", "Bar", "OrderItemBar.xml"), "descendant::OrderItemButtonWidget") >= 1);
        Assert.IsTrue(Matches(Vanilla("Prefabs", "Order", "OrderTroopItem.xml"), "descendant::OrderTroopItemBrushWidget") >= 1);
    }

    private static XElement SquareOverride() =>
        XDocument.Load(RepoPath("Main", "_Module", "GUI", "Brushes", "TAOMBattleHud.Order.xml")).Root!.Elements("Brush")
            .Single(b => (string?)b.Attribute("OverrideBrush") == "Order.Item.Background.Square");

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void ButtonSizeLayer_IsLeftToTheVanilla100By100Sprite()
    {
        var layer = SquareOverride().Element("Layers")!.Elements("BrushLayer").Single(l => (string?)l.Attribute("Name") == "Default");
        foreach (var attribute in new[] { "Sprite", "ExtendLeft", "ExtendRight", "ExtendTop", "ExtendBottom" })
            Assert.IsNull(layer.Attribute(attribute), $"the Default layer must not set {attribute}: the size constants read it");
        Assert.AreEqual("true", (string?)layer.Attribute("IsHidden"), "the sizing layer is hidden, the plate is another layer");

        var vanillaLayer = Vanilla("Brushes", "Order.xml")
            .SelectNodes("/Brushes/Brush[@Name='Order.Item.Background.Square']/Layers/BrushLayer[@Name='Default']")!
            .Cast<XmlElement>().Single();
        Assert.AreEqual("Order\\OrderItem", vanillaLayer.GetAttribute("Sprite"));
        Assert.IsFalse(vanillaLayer.HasAttribute("ExtendLeft"));

        var sprite = Vanilla("NativeSpriteData.xml")
            .SelectNodes("//SpritePart[Name='Order\\OrderItem']")!
            .Cast<XmlElement>().Single();
        Assert.AreEqual("100", sprite["Width"]?.InnerText);
        Assert.AreEqual("100", sprite["Height"]?.InnerText);
    }

    [TestMethod]
    public void ButtonPlate_IsTheTaomStoneTile_OnTheHighlightLayer()
    {
        var layers = SquareOverride().Element("Layers")!.Elements("BrushLayer").ToDictionary(l => (string)l.Attribute("Name")!);
        Assert.AreEqual("Order\\SiegeItemBackground", (string?)layers["Highlight"].Attribute("Sprite"));
        Assert.AreEqual("Order\\SiegeItemBackground", (string?)layers["Glow"].Attribute("Sprite"));
        Assert.AreEqual("0", (string?)layers["Glow"].Attribute("AlphaFactor"), "the gold glow is off until a state asks for it");
    }
}
