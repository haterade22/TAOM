using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Client.Features.SeatOfSeeing.CompanyCards;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>
/// The wiring of the Company Cards strip: the prefab and its two view models agree, and the layer, the adapter and the view are built the way the
/// notes of the Seat require. The layer and the adapter run only in a live mission, so these pins say which object asks which question; the
/// decisions they call have behaviour tests (CompanyCardRulesTests, CompanyCardsSessionTests).
/// </summary>
[TestClass]
public class CompanyCardsWiringTests
{
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatCompanyCards.xml";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ");

    private static XmlDocument Prefab()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(PrefabPath.Split('/')));
        return doc;
    }

    private static HashSet<string> Bound(XmlDocument doc)
    {
        var names = new HashSet<string>();
        foreach (var attribute in doc.SelectNodes("//@*")!.Cast<XmlAttribute>())
            if (attribute.Value.StartsWith("@"))
                names.Add(attribute.Value.Substring(1));
        return names;
    }

    private static IEnumerable<string> Properties(System.Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetCustomAttribute<DataSourceProperty>() != null).Select(p => p.Name);

    [TestMethod]
    public void ThePrefab_ParsesAndHasTheWindow() => Assert.IsNotNull(Prefab().SelectSingleNode("/Prefab/Window"));

    [TestMethod]
    public void EveryBoundName_IsAPropertyOfTheStripTheCardOrThePortrait()
    {
        var known = new HashSet<string>(Properties(typeof(CompanyCardsVM)).Concat(Properties(typeof(CompanyCardVM)))
            .Concat(new[] { "AdditionalArgs", "Id", "TextureProviderName" }));

        var missing = Bound(Prefab()).Where(name => !known.Contains(name)).ToList();

        Assert.AreEqual(0, missing.Count, "the prefab binds names no view model has: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryDataSourceProperty_IsBoundByThePrefab()
    {
        var bound = Bound(Prefab());
        var doc = Prefab();
        var collections = doc.SelectNodes("//@DataSource")!.Cast<XmlAttribute>().Select(a => a.Value.Trim('{', '}')).ToList();

        var dead = Properties(typeof(CompanyCardsVM)).Concat(Properties(typeof(CompanyCardVM)))
            .Where(name => !bound.Contains(name) && !collections.Contains(name)).ToList();

        Assert.AreEqual(0, dead.Count, "dead view model properties: " + string.Join(", ", dead));
    }

    [TestMethod]
    public void EveryClickCommand_IsAPublicMethodOfTheCard()
    {
        var commands = Prefab().SelectNodes("//@*[starts-with(name(), 'Command.')]")!.Cast<XmlAttribute>().Select(a => a.Value).Distinct().ToList();

        Assert.AreEqual(1, commands.Count);
        Assert.IsNotNull(typeof(CompanyCardVM).GetMethod(commands[0], BindingFlags.Public | BindingFlags.Instance), commands[0]);
    }

    [TestMethod]
    public void ThePrefab_EveryWidgetButTheCardTakesNoEvents_SoOnlyACardHoldsTheMouse()
    {
        var doc = Prefab();
        var takers = doc.SelectNodes("//*[@Command.Click]")!.Count;
        var accepting = doc.SelectNodes("//Window//*[not(@DoNotAcceptEvents='true') and not(self::Children) and not(self::ItemTemplate)]")!.Cast<XmlElement>().ToList();

        Assert.AreEqual(1, takers);
        Assert.AreEqual(1, accepting.Count, "only the button accepts events: " + string.Join(", ", accepting.Select(e => e.Name)));
        Assert.AreEqual("ButtonWidget", accepting[0].Name);
        Assert.AreEqual("true", accepting[0].GetAttribute("DoNotPassEventsToChildren"));
    }

    [TestMethod]
    public void ThePrefabsVisibleTextIsABoundPropertyOrAGlyph_NeverALocalisationKey()
    {
        var text = Prefab().SelectNodes("//@Text")!.Cast<XmlAttribute>().Select(a => a.Value).ToList();

        Assert.IsTrue(text.All(value => value.StartsWith("@") || value == "+"), string.Join(", ", text));
    }

    [TestMethod]
    public void TheLayer_ClaimsTheMouseByTheRule_AndRecordsTheHoverForTheEdgeScroll()
    {
        var layer = Flat(Source("Client/Adapters/CompanyCardsLayer.cs"));

        StringAssert.Contains(layer, "internal sealed class CompanyCardsLayer : GauntletLayer");
        StringAssert.Contains(layer, "var over = base.HitTest();");
        StringAssert.Contains(layer, "SeatPresence.SetPointerOverCard(over);");
        StringAssert.Contains(layer, "return CompanyCardRules.Claims(over, down, _pressBeganOnStrip, released);");
        StringAssert.Contains(layer, "TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftMouseButton)");
        Assert.AreEqual(1, Regex.Matches(layer, @"override bool HitTest").Count);
    }

    [TestMethod]
    public void TheAdapter_FindsATroopAsABasicCharacter_SoACustomBattleGetsPortraits()
    {
        var adapter = Flat(Source("Client/Adapters/CompanyCardsAdapter.cs"));

        StringAssert.Contains(adapter, "GetObject<BasicCharacterObject>(troopId)");
        Assert.IsFalse(adapter.Contains("GetObject<CharacterObject>"), "a custom battle registers BasicCharacterObject only");
        Assert.IsFalse(adapter.Contains("TaleWorlds.CampaignSystem"), "the strip runs in custom battles, which have no campaign");
    }

    [TestMethod]
    public void TheAdapter_FollowsSoldiersAcrossTheSpecialFormations_AndCountsAsThePanelDoes()
    {
        var adapter = Flat(Source("Client/Adapters/CompanyCardsAdapter.cs"));

        StringAssert.Contains(adapter, "foreach (var formation in team.FormationsIncludingSpecialAndEmpty)");
        StringAssert.Contains(adapter, "CompanyCardRules.PanelCount(formation.CountOfUnits, formation.IsPlayerTroopInFormation)");
    }

    [TestMethod]
    public void TheAdapter_PutsTheLayerAboveTheSeatsCursorLayer_WithTheMouseButtonsOnlyWhileClickable_AndTheMouseHidden()
    {
        var adapter = Flat(Source("Client/Adapters/CompanyCardsAdapter.cs"));
        var screen = Flat(Source("Client/Adapters/SeatScreenAdapter.cs"));

        var cursorOrder = int.Parse(Regex.Match(screen, @"private const int CursorLayerOrder = (\d+);").Groups[1].Value);
        var layerOrder = int.Parse(Regex.Match(adapter, @"internal const int LayerOrder = (\d+);").Groups[1].Value);
        Assert.AreEqual(31, layerOrder);
        Assert.IsTrue(layerOrder > cursorOrder, "the strip is asked first, so a card wins the mouse buttons over the shield");
        StringAssert.Contains(adapter, "_layer.InputRestrictions.SetInputRestrictions(false, take ? InputUsageMask.MouseButtons : InputUsageMask.Invalid);");
        StringAssert.Contains(adapter, "UIResourceManager.WidgetFactory?.IsCustomType(PrefabName) != true");
        Assert.IsFalse(adapter.Contains("RemoveLayer"), "the screen finalizes its layers; removing one finalizes it for good");
    }

    [TestMethod]
    public void TheAdapter_GivesTheVanillaCardsBackWithVanillasOwnExpression_ThroughThePublicSetter()
    {
        var adapter = Flat(Source("Client/Adapters/CompanyCardsAdapter.cs"));

        StringAssert.Contains(adapter, "panel.IsTroopListShown = hide ? false : panel.IsToggleOrderShown && !panel.IsDeployment;");
        Assert.IsFalse(adapter.Contains("SetValue("), "no reflected write: the setter notifies the widget");
    }

    [TestMethod]
    public void TheSeatsPanelReads_AndTheCards_ShareOneFieldLookup()
    {
        var access = Flat(Source("Client/Adapters/OrderPanelAccess.cs"));
        var screen = Flat(Source("Client/Adapters/SeatScreenAdapter.cs"));

        StringAssert.Contains(access, "AccessTools.Field(typeof(GauntletOrderUIHandler), \"_dataSource\")");
        Assert.IsFalse(screen.Contains("\"_dataSource\""), "the field is found in one place");
        StringAssert.Contains(screen, "OrderPanelAccess.Of(_orderHandler)");
    }

    [TestMethod]
    public void TheView_IsADefaultView_UnderTheEntryPointLimit_AndEndsTheSessionOnBothTeardownPaths()
    {
        var path = "Client/Features/SeatOfSeeing/CompanyCards/CompanyCardsView.cs";
        var view = Flat(Source(path));

        StringAssert.Contains(view, "[DefaultView] public sealed class CompanyCardsView : MissionView");
        Assert.IsTrue(File.ReadAllLines(RepoPaths.RepoPath(path.Split('/'))).Length < 150);
        Assert.AreEqual(2, Regex.Matches(view, @"EndSession\(\);").Count, "once from each teardown path");
        StringAssert.Contains(view, "_session?.Tick();");
    }

    [TestMethod]
    public void TheEdgeScroll_StandsStill_WhileThePointerIsOverACard()
    {
        var screen = Flat(Source("Client/Adapters/SeatScreenAdapter.cs"));

        StringAssert.Contains(screen, "|| _relay is { PointerOverTarget: true } || SeatPresence.PointerOverCard || SeatPresence.PointerOverTimeButtons)");
    }

    [TestMethod]
    public void TheMarshalColumn_KeepsItsBottomMarginPlusTheStripsReserve()
    {
        var widget = Flat(Source("Client/Features/MarshalsWord/UI/TaomOrderColumnClampWidget.cs"));

        StringAssert.Contains(widget, "(BottomMargin + SeatPresence.CardsBottomReserve) * _scaleToUse");
        StringAssert.Contains(widget, "using TAOM.Features.SeatOfSeeing;");
    }

    [TestMethod]
    public void TheBattleActionBar_RisesAboveTheStrip_ThroughABoundBottomMargin()
    {
        var prefab = File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "BattleActionBar.xml"));

        StringAssert.Contains(prefab, "MarginBottom=\"@BottomMargin\"");
        Assert.IsFalse(prefab.Contains("MarginBottom=\"120\""), "the fixed margin is the view model's base");
    }

    [TestMethod]
    public void TheSessionsAndTheRules_NameNoSealedEngineTypeOfTheSeat()
    {
        var session = Flat(Source("Client/Features/SeatOfSeeing/CompanyCards/CompanyCardsSession.cs"));

        Assert.IsFalse(session.Contains("TaleWorlds.MountAndBlade"), "the session takes the adapter, never an engine type");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EveryBrushAndSpriteTheStripNames_ExistsInTheInstalledNativeGui()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var gui = Path.Combine(GameAssemblies.GameDir, "Modules", "Native", "GUI");
        var brushes = File.ReadAllText(Path.Combine(gui, "Brushes", "Order.xml"));
        var sprites = File.ReadAllText(Path.Combine(gui, "NativeSpriteData.xml"));
        var doc = Prefab();

        var brushNames = doc.SelectNodes("//@Brush")!.Cast<XmlAttribute>().Select(a => a.Value).Distinct().ToList();
        var spriteNames = doc.SelectNodes("//@Sprite")!.Cast<XmlAttribute>().Select(a => a.Value).Where(v => !v.StartsWith("@")).Distinct().ToList();

        Assert.IsTrue(brushNames.Count >= 4);
        foreach (var brush in brushNames)
            StringAssert.Contains(brushes, "<Brush Name=\"" + brush + "\"", "brush " + brush);
        foreach (var sprite in spriteNames.Where(n => n != "BlankWhiteSquare_9"))
            StringAssert.Contains(sprites, "<Name>" + sprite + "</Name>", "sprite " + sprite);
        for (var tier = 1; tier <= 7; tier++)
            StringAssert.Contains(sprites, "<Name>General\\TroopTierIcons\\icon_tier_" + tier + "</Name>");
    }
}
