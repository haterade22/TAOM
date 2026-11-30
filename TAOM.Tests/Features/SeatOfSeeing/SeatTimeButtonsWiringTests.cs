using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Client.Features.SeatOfSeeing.TimeButtons;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>
/// The wiring of the Seat's time buttons: the prefab and its view model agree, and the layer, the adapter and the view are built the way the notes of
/// the Seat require. The layer and the adapter run only in a live mission, so these pins say which object asks which question; the decisions they call
/// have behaviour tests (SeatTimeButtonRulesTests, SeatTimeButtonsSessionTests).
/// </summary>
[TestClass]
public class SeatTimeButtonsWiringTests
{
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatTimeButtons.xml";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ");

    private static XmlDocument Prefab()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(PrefabPath.Split('/')));
        return doc;
    }

    private static IEnumerable<string> Properties() =>
        typeof(SeatTimeButtonsVM).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetCustomAttribute<DataSourceProperty>() != null).Select(p => p.Name);

    private static HashSet<string> Bound(XmlDocument doc) =>
        new HashSet<string>(doc.SelectNodes("//@*")!.Cast<XmlAttribute>().Where(a => a.Value.StartsWith("@")).Select(a => a.Value.Substring(1)));

    [TestMethod]
    public void ThePrefab_ParsesAndHasTheWindow() => Assert.IsNotNull(Prefab().SelectSingleNode("/Prefab/Window"));

    [TestMethod]
    public void EveryBoundName_IsAPropertyOfTheViewModel()
    {
        var known = new HashSet<string>(Properties());

        var missing = Bound(Prefab()).Where(name => !known.Contains(name)).ToList();

        Assert.AreEqual(0, missing.Count, "the prefab binds names the view model lacks: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryDataSourceProperty_IsBoundByThePrefab()
    {
        var bound = Bound(Prefab());

        var dead = Properties().Where(name => !bound.Contains(name)).ToList();

        Assert.AreEqual(0, dead.Count, "dead view model properties: " + string.Join(", ", dead));
    }

    [TestMethod]
    public void EveryCommand_IsAPublicMethodOfTheViewModel_AndEachButtonHasClickAndTwoHintCommands()
    {
        var doc = Prefab();
        var commands = doc.SelectNodes("//@*[starts-with(name(), 'Command.')]")!.Cast<XmlAttribute>().Select(a => a.Value).ToList();

        Assert.AreEqual(9, commands.Count);
        foreach (var name in commands.Distinct())
            Assert.IsNotNull(typeof(SeatTimeButtonsVM).GetMethod(name, BindingFlags.Public | BindingFlags.Instance), name);
        Assert.AreEqual(3, doc.SelectNodes("//ButtonWidget[@Command.Click]")!.Count);
    }

    [TestMethod]
    public void ThePrefab_OnlyTheStripAndItsThreeButtonsTakeEvents_SoNoGapOrLabelPassesAClick()
    {
        var doc = Prefab();
        var accepting = doc.SelectNodes("//Window//*[not(@DoNotAcceptEvents='true') and not(self::Children)]")!.Cast<XmlElement>().ToList();

        Assert.AreEqual(4, accepting.Count, "the strip and the buttons accept events: " + string.Join(", ", accepting.Select(e => e.Name)));
        Assert.AreEqual(1, accepting.Count(e => e.Name == "ListPanel"), "one parent covers the gaps and the label");
        Assert.IsTrue(accepting.Where(e => e.Name == "ButtonWidget").All(e => e.GetAttribute("DoNotPassEventsToChildren") == "true"));
    }

    [TestMethod]
    public void ThePrefab_NoButtonIsEverDisabled_SoAGreyedButtonStillCatchesThePointer()
    {
        var disabled = Prefab().SelectNodes("//ButtonWidget[@IsEnabled]")!.Count;

        Assert.AreEqual(0, disabled, "a disabled widget is skipped by the hit test: grey by look and let the session drop the click");
    }

    [TestMethod]
    public void ThePrefab_StripTopAndLevelVisibility_AreBoundToTheViewModel()
    {
        var doc = Prefab();

        Assert.AreEqual("@StripTop", doc.SelectSingleNode("//ListPanel")!.Attributes!["MarginTop"]!.Value);
        Assert.IsNotNull(doc.SelectSingleNode("//*[@IsVisible='@LevelShown']"));
    }

    [TestMethod]
    public void ThePrefab_TextsUseAFullLatinFont_NotTheNumbersOnlyBrush()
    {
        var brushes = Prefab().SelectNodes("//TextWidget/@Brush")!.Cast<XmlAttribute>().Select(a => a.Value).Distinct().ToList();

        CollectionAssert.AreEqual(new[] { "Tooltip.Text" }, brushes);
    }

    [TestMethod]
    public void ThePrefabsVisibleText_IsABoundPropertyOrAGlyph_NeverALocalisationKey()
    {
        var text = Prefab().SelectNodes("//@Text")!.Cast<XmlAttribute>().Select(a => a.Value).ToList();

        Assert.IsTrue(text.All(value => value.StartsWith("@") || value == "<<" || value == ">>"), string.Join(", ", text));
    }

    [TestMethod]
    public void TheLayer_ClaimsTheMouseByTheRule_AndRecordsTheHoverForTheEdgeScroll()
    {
        var layer = Flat(Source("Client/Adapters/SeatTimeButtonsLayer.cs"));

        StringAssert.Contains(layer, "internal sealed class SeatTimeButtonsLayer : GauntletLayer");
        StringAssert.Contains(layer, "var over = base.HitTest();");
        StringAssert.Contains(layer, "SeatPresence.SetPointerOverTimeButtons(over);");
        StringAssert.Contains(layer, "return _press.Claims(Utilities.EngineFrameNo, over, down);");
        Assert.IsFalse(layer.Contains("_buttonWasDown"), "the press state lives in the shared per-frame tracker");
        Assert.AreEqual(1, Regex.Matches(layer, @"override bool HitTest").Count);
    }

    [TestMethod]
    public void TheAdapter_PutsTheLayerAboveTheCardsLayer_WithTheMouseButtonsOnlyWhileClickable_NeverRemovingIt()
    {
        var adapter = Flat(Source("Client/Adapters/SeatTimeButtonsAdapter.cs"));
        var cards = Flat(Source("Client/Adapters/CompanyCardsAdapter.cs"));

        var cardsOrder = int.Parse(Regex.Match(cards, @"internal const int LayerOrder = (\d+);").Groups[1].Value);
        var order = int.Parse(Regex.Match(adapter, @"internal const int LayerOrder = (\d+);").Groups[1].Value);
        Assert.AreEqual(32, order);
        Assert.IsTrue(order > cardsOrder);
        StringAssert.Contains(adapter, "_layer.InputRestrictions.SetInputRestrictions(false, take ? InputUsageMask.MouseButtons : InputUsageMask.Invalid);");
        StringAssert.Contains(adapter, "UIResourceManager.WidgetFactory?.IsCustomType(PrefabName) != true");
        Assert.IsFalse(adapter.Contains("RemoveLayer"), "the screen finalizes its layers; removing one finalizes it for good");
        Assert.IsFalse(adapter.Contains("IsFocusLayer"), "a focus layer would take the keys and the mouse from the Seat");
    }

    [TestMethod]
    public void TheAdapter_ReadsThePauseFromTheMissionState_AsTheSeatsOwnTimeReadDoes()
    {
        var adapter = Flat(Source("Client/Adapters/SeatTimeButtonsAdapter.cs"));

        StringAssert.Contains(adapter, "MissionState.Current?.Paused ?? false");
        StringAssert.Contains(adapter, "BannerlordConfig.HideBattleUI");
        StringAssert.Contains(adapter, "SeatScreenAdapter.UiHiddenNow()");
    }

    [TestMethod]
    public void TheSessionsAndTheRules_NameNoEngineTypeOfTheSeat()
    {
        var session = Flat(Source("Client/Features/SeatOfSeeing/TimeButtons/SeatTimeButtonsSession.cs"));

        Assert.IsFalse(session.Contains("TaleWorlds.MountAndBlade"), "the session takes the adapter, never an engine type");
        StringAssert.Contains(session, "SeatPresence.RequestTime(key);");
    }

    [TestMethod]
    public void TheView_IsADefaultView_UnderTheEntryPointLimit_AndEndsTheSessionOnBothTeardownPaths()
    {
        var path = "Client/Features/SeatOfSeeing/TimeButtons/SeatTimeButtonsView.cs";
        var view = Flat(Source(path));

        StringAssert.Contains(view, "[DefaultView] public sealed class SeatTimeButtonsView : MissionView");
        Assert.IsTrue(File.ReadAllLines(RepoPaths.RepoPath(path.Split('/'))).Length < 70);
        Assert.AreEqual(2, Regex.Matches(view, @"EndSession\(\);").Count, "once from each teardown path");
        StringAssert.Contains(view, "_session?.Tick();");
    }

    [TestMethod]
    public void TheEdgeScroll_StandsStill_WhileThePointerIsOverATimeButton()
    {
        var screen = Flat(Source("Client/Adapters/SeatScreenAdapter.cs"));

        StringAssert.Contains(screen, "|| SeatPresence.PointerOverCard || SeatPresence.PointerOverTimeButtons)");
    }

    [TestMethod]
    public void ThePointerRead_CountsAPressOnATimeButtonAsOverAPanel()
    {
        var adapter = Flat(Source("Client/Adapters/SeatScreenAdapter.cs"));

        StringAssert.Contains(adapter, "var overPanel = SeatPanelYieldRule.PressOverPanel(_relay is { PointerOverTarget: true }, SeatPresence.PointerOverCard, SeatPresence.PointerOverTimeButtons);");
    }

    [TestMethod]
    public void TheHints_AreLocalisedKeysWithTheKeyAsAVariable()
    {
        var adapter = Source("Client/Adapters/SeatTimeButtonsAdapter.cs");

        foreach (var key in new[] { "taom_seat_time_button_slower", "taom_seat_time_button_pause", "taom_seat_time_button_faster",
            "taom_seat_time_button_paused", "taom_seat_time_button_level" })
            StringAssert.Contains(adapter, "{=" + key + "}");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EveryBrushTheButtonsName_ExistsInTheInstalledNativeGui()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var brushesDir = Path.Combine(GameAssemblies.GameDir, "Modules", "Native", "GUI", "Brushes");
        var all = string.Concat(Directory.GetFiles(brushesDir, "*.xml").Select(File.ReadAllText));
        var sprites = File.ReadAllText(Path.Combine(GameAssemblies.GameDir, "Modules", "Native", "GUI", "NativeSpriteData.xml"));
        var doc = Prefab();

        var brushNames = doc.SelectNodes("//@Brush")!.Cast<XmlAttribute>().Select(a => a.Value).Distinct().ToList();
        var spriteNames = doc.SelectNodes("//@Sprite")!.Cast<XmlAttribute>().Select(a => a.Value).Where(v => !v.StartsWith("@")).Distinct().ToList();

        Assert.IsTrue(brushNames.Count >= 1);
        foreach (var brush in brushNames)
            StringAssert.Contains(all, "<Brush Name=\"" + brush + "\"", "brush " + brush);
        foreach (var sprite in spriteNames.Where(n => n != "BlankWhiteSquare_9"))
            StringAssert.Contains(sprites, "<Name>" + sprite + "</Name>", "sprite " + sprite);
    }
}
