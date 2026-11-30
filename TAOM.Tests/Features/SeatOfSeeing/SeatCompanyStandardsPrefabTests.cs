using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Adapters;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>
/// The Seat's company standards: the prefab and its two view models agree, the prefab takes no mouse, the art is what every battle has loaded,
/// and the view, the adapter and the marker patch are wired the way docs/features/seat-of-seeing.md "Company standards" says. The decisions are in
/// <c>SeatBannerRules</c> (SeatBannerRulesTests).
/// </summary>
[TestClass]
public class SeatCompanyStandardsPrefabTests
{
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatCompanyStandards.xml";
    private const string BrushFilePath = "Main/_Module/GUI/Brushes/TAOMSeatStandards.xml";

    private static XmlDocument Load(string path)
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath(path.Split('/')));
        return doc;
    }

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ");

    private static string Source(string path) => Flat(RepoPaths.ReadSource(path, stripComments: true));

    private static IEnumerable<string> Properties(System.Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CustomAttributes.Any(a => a.AttributeType.Name == "DataSourceProperty"))
            .Select(p => p.Name);

    private static HashSet<string> ReferencedInScope(XmlElement element)
    {
        var names = new HashSet<string>();
        foreach (XmlAttribute attr in element.Attributes)
        {
            if (attr.Value.StartsWith("@"))
                names.Add(attr.Value.Substring(1));
            else if (attr.Name == "DataSource" && attr.Value.StartsWith("{"))
                names.Add(attr.Value.Trim('{', '}'));
        }

        foreach (var child in element.SelectNodes("Children/*")!.Cast<XmlElement>())
        {
            if (child.HasAttribute("DataSource"))
            {
                names.Add(child.GetAttribute("DataSource").Trim('{', '}'));
                continue;
            }

            foreach (var name in ReferencedInScope(child))
                names.Add(name);
        }

        return names;
    }

    private static List<string> Values(XmlDocument doc, string attribute) =>
        doc.SelectNodes("//@" + attribute)!.Cast<XmlAttribute>().Select(a => a.Value).Where(v => !v.StartsWith("@")).Distinct().ToList();

    [TestMethod]
    public void ThePrefab_IsNamedAsTheAdapterLoadsIt()
    {
        Assert.AreEqual("SeatCompanyStandards", Path.GetFileNameWithoutExtension(PrefabPath));
        StringAssert.Contains(Source("Client/Adapters/SeatBannerMarkers.cs"), "internal const string PrefabName = \"SeatCompanyStandards\";");
        Assert.IsNotNull(Load(PrefabPath).SelectSingleNode("/Prefab/Window"));
    }

    [TestMethod]
    public void EveryBoundName_IsAPropertyOfTheListTheStandardOrTheSigil()
    {
        var doc = Load(PrefabPath);
        var root = (XmlElement)doc.SelectSingleNode("/Prefab/Window/Widget")!;
        var item = (XmlElement)doc.SelectSingleNode("//ItemTemplate/Widget")!;

        var (rootFailures, rootCount) = PrefabBindingWalker.Walk(root, typeof(SeatBannersVM), null);
        var (itemFailures, itemCount) = PrefabBindingWalker.Walk(item, typeof(SeatBannerVM), null, typeof(SeatBannersVM));

        Assert.AreEqual(0, rootFailures.Count, string.Join("\n", rootFailures));
        Assert.AreEqual(0, itemFailures.Count, string.Join("\n", itemFailures));
        Assert.IsTrue(rootCount >= 2 && itemCount >= 10);
    }

    [TestMethod]
    public void EveryDataSourceProperty_IsBoundByThePrefab()
    {
        var doc = Load(PrefabPath);
        var rootRefs = ReferencedInScope((XmlElement)doc.SelectSingleNode("/Prefab/Window/Widget")!);
        var itemRefs = ReferencedInScope((XmlElement)doc.SelectSingleNode("//ItemTemplate/Widget")!);

        var deadRoot = Properties(typeof(SeatBannersVM)).Where(name => !rootRefs.Contains(name)).ToList();
        var deadItem = Properties(typeof(SeatBannerVM)).Where(name => !itemRefs.Contains(name)).ToList();

        Assert.AreEqual(0, deadRoot.Count, "dead SeatBannersVM properties: " + string.Join(", ", deadRoot));
        Assert.AreEqual(0, deadItem.Count, "dead SeatBannerVM properties: " + string.Join(", ", deadItem));
    }

    [TestMethod]
    public void ThePrefab_TakesNoMouse_SoTheSeatsClickShieldKeepsIt()
    {
        var doc = Load(PrefabPath);
        var accepting = doc.SelectNodes("//Window//*[not(@DoNotAcceptEvents='true') and not(self::Children) and not(self::ItemTemplate)]")!
            .Cast<XmlElement>().Select(e => e.Name).ToList();

        Assert.AreEqual(0, accepting.Count, "widgets that accept events: " + string.Join(", ", accepting));
        Assert.AreEqual(0, doc.SelectNodes("//@*[starts-with(name(), 'Command.')]")!.Count);
        Assert.AreEqual(0, doc.SelectNodes("//ButtonWidget")!.Count);
        StringAssert.Contains(Source("Client/Adapters/SeatBannerMarkers.cs"), "layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Invalid);");
    }

    [TestMethod]
    public void ThePrefab_ShowsNoTextButTheBoundCount()
    {
        var doc = Load(PrefabPath);

        Assert.AreEqual(0, doc.SelectNodes("//@Text")!.Count);
        CollectionAssert.AreEqual(new[] { "@Count" }, doc.SelectNodes("//@IntText")!.Cast<XmlAttribute>().Select(a => a.Value).ToArray());
    }

    [TestMethod]
    public void TheStandard_HangsBottomAligned_AndCentred_OnAnItemThatSpansTheScreen()
    {
        var item = (XmlElement)Load(PrefabPath).SelectSingleNode("//ItemTemplate/Widget")!;
        var standard = (XmlElement)item.SelectSingleNode("Children/Widget")!;

        Assert.AreEqual("StretchToParent", item.GetAttribute("WidthSizePolicy"));
        Assert.AreEqual("StretchToParent", item.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("@OffsetX", item.GetAttribute("ScaledPositionXOffset"));
        Assert.AreEqual("@OffsetY", item.GetAttribute("ScaledPositionYOffset"));
        Assert.AreEqual("Center", standard.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("Bottom", standard.GetAttribute("VerticalAlignment"), "SeatBannerRules.Place puts the item's bottom edge on the point");
        Assert.IsTrue(int.Parse(standard.GetAttribute("SuggestedHeight")) > int.Parse(standard.GetAttribute("SuggestedWidth")), "a standard is taller than wide");
    }

    [TestMethod]
    public void TheBorderBand_IsBoundOnThePlateTheCapsAndTheSigilSquare()
    {
        var doc = Load(PrefabPath);
        var banded = doc.SelectNodes("//*[@Color='@Band']")!.Cast<XmlElement>().ToList();

        Assert.AreEqual(4, banded.Count, "two crossbar caps, the plate and the sigil square");
        Assert.AreEqual(2, doc.SelectNodes("//*[@Sprite='clan_banner']")!.Count, "the plate and the cloth share the swallow-tailed shape");
    }

    // The sprites of a TAOMSpriteData category marked AlwaysLoad: in memory in every mission.
    private static HashSet<string> AlwaysLoadedTaomSprites()
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "TAOMSpriteData.xml"));
        var always = new HashSet<string>(doc.SelectNodes("//SpriteCategory[AlwaysLoad]/Name")!.Cast<XmlNode>().Select(n => n.InnerText.Trim()));
        return new HashSet<string>(doc.SelectNodes("//SpritePart")!.Cast<XmlNode>()
            .Where(part => always.Contains(part["CategoryName"]!.InnerText.Trim()))
            .Select(part => part["Name"]!.InnerText.Trim()));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EveryBrushAndSpriteTheStandardsName_IsLoadedInEveryMission()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var gui = Path.Combine(GameAssemblies.GameDir, "Modules", "Native", "GUI");
        var nativeMission = File.ReadAllText(Path.Combine(gui, "Brushes", "Mission.xml"));
        var taomSprites = AlwaysLoadedTaomSprites();
        var brushes = Load(BrushFilePath);
        var ownBrushes = new HashSet<string>(brushes.SelectNodes("/Brushes/Brush/@Name")!.Cast<XmlAttribute>().Select(a => a.Value));
        var doc = Load(PrefabPath);
        var brushSprites = Values(brushes, "Sprite");
        var prefabSprites = Values(doc, "Sprite").Where(n => n != "BlankWhiteSquare_9").ToList();

        Assert.IsTrue(taomSprites.Count > 100, "the AlwaysLoad scan of TAOMSpriteData found too few sprites");
        foreach (var brush in Values(doc, "Brush"))
            Assert.IsTrue(ownBrushes.Contains(brush), "brush " + brush);
        // The prefab's own art is TAOM's always-loaded sheet; the glyphs are the compass icons vanilla's formation markers draw in every battle.
        foreach (var sprite in prefabSprites)
            Assert.IsTrue(taomSprites.Contains(sprite), "sprite " + sprite);
        foreach (var sprite in brushSprites)
            Assert.IsTrue(nativeMission.Contains("Sprite=\"" + sprite + "\""), "sprite " + sprite);
        StringAssert.Contains(File.ReadAllText(Path.Combine(gui, "Prefabs", "Mission", "FormationMarker.xml")), "IconBrush=\"Compass.Type.Icons\"");
    }

    [TestMethod]
    public void TheStandardsBrushes_UseOnlyTheModulesAlwaysLoadedFonts()
    {
        var fonts = Values(Load(BrushFilePath), "Font");

        Assert.IsTrue(fonts.Count >= 1);
        foreach (var font in fonts)
            Assert.IsTrue(File.Exists(RepoPaths.RepoPath("Main", "_Module", "GUI", "Fonts", font + ".fnt")), "font " + font);
    }

    [TestMethod]
    public void TheView_IsADefaultView_ThatTicksTheMarkers_AndEndsThemOnBothTeardownPaths()
    {
        var view = Source("Client/Features/SeatOfSeeing/SeatBannersView.cs");

        StringAssert.Contains(view, "[DefaultView] public sealed class SeatBannersView : MissionView");
        StringAssert.Contains(view, "_markers.Tick(dt);");
        StringAssert.Contains(view, "public override void OnMissionScreenFinalize() { base.OnMissionScreenFinalize(); EndMarkers(); }");
        StringAssert.Contains(view, "public override void OnRemoveBehavior() { base.OnRemoveBehavior(); EndMarkers(); }");
    }

    [TestMethod]
    public void TheMarkers_RaiseTheFlagOnlyWhenShown_AndDropItWhenHidden()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");

        StringAssert.Contains(markers, "vm.IsShown = true; SeatBannerPresence.Set(true);");
        StringAssert.Contains(markers, "private void Hide() { SeatBannerPresence.Set(false);");
        StringAssert.Contains(markers, "if (!SeatPresence.IsSeated || _failed || (_layer == null && !Build())) { Hide(); return; }");
        StringAssert.Contains(markers, "internal void Finish() { _failed = true; SeatBannerPresence.Set(false);");
        StringAssert.Contains(markers, "vm.Items.Clear();");
        StringAssert.Contains(markers, "layer.ReleaseMovie(movie);");
        var view = Source("Client/Features/SeatOfSeeing/SeatBannersView.cs");
        StringAssert.Contains(view, "var markers = _markers; _markers = null;");
        StringAssert.Contains(view, "try { markers.Finish(); }");
    }

    [TestMethod]
    public void TheMarkers_CacheOneSigilPerBannerCode_AndReReadTheSourceOnASlowClock()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");

        StringAssert.Contains(markers, "if (!_sigils.TryGetValue(code, out var sigil)) { sigil = new BannerImageIdentifierVM(new Banner(code)); _sigils.Add(code, sigil); }");
        StringAssert.Contains(markers, "_sinceSigils = SeatBannerRules.AdvanceSigilClock(_sinceSigils, dt, SigilRereadSeconds, out var reread);");
        StringAssert.Contains(markers, "if (isNew || reread) item.Sigil = SigilFor(SigilOf(formation));");
        StringAssert.Contains(markers, "return SeatBannerRules.Sigil(captain, company, team, culture);");
    }

    [TestMethod]
    public void TheMarkers_WalkSpecialFormationsToo_SoGeneralAndBodyguardGetStandards()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");

        StringAssert.Contains(markers, "var formations = team.FormationsIncludingSpecialAndEmpty;");
    }

    [TestMethod]
    public void SigilOf_IsolatesEachSourceRead_SoAThrowingEarlierSourceFallsBackToTheNext()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");

        StringAssert.Contains(markers, "var captain = TryRead(() => formation.Captain?.Origin?.Banner?.BannerCode);");
        StringAssert.Contains(markers, "var company = TryRead(() => first?.Origin?.Banner?.BannerCode);");
        StringAssert.Contains(markers, "var team = TryRead(() => formation.Team?.Banner?.BannerCode);");
        StringAssert.Contains(markers, "var culture = TryRead(() => CharacterCulture.Of(first?.Character)?.Banner?.BannerCode);");
        Assert.IsNull(SeatBannerMarkers.TryRead<string>(() => throw new System.InvalidOperationException("boom")));
        Assert.AreEqual("fallback", SeatBannerMarkers.TryRead(() => "fallback"));
    }

    [TestMethod]
    public void Build_LoadsTheMovieBeforeAddingTheLayer_AndFinalizesVmOnFailure()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");
        var loadAt = markers.IndexOf("layer.LoadMovie(PrefabName, vm);", System.StringComparison.Ordinal);
        var addAt = markers.IndexOf("_screen.AddLayer(layer);", System.StringComparison.Ordinal);

        Assert.IsTrue(loadAt > 0 && addAt > loadAt);
        StringAssert.Contains(markers, "vm?.OnFinalize();");
    }

    [TestMethod]
    public void Build_ReleasesLoadedMovieAndClearsFieldBeforeFinalizingVm_WhenBuildFails()
    {
        var markers = Source("Client/Adapters/SeatBannerMarkers.cs");
        var buildAt = markers.IndexOf("private bool Build()", System.StringComparison.Ordinal);
        var build = markers.Substring(buildAt);
        var catchAt = build.IndexOf("catch (Exception ex)", System.StringComparison.Ordinal);
        var catchBlock = build.Substring(catchAt);
        var clearAt = catchBlock.IndexOf("_movie = null;", System.StringComparison.Ordinal);
        var releaseAt = catchBlock.IndexOf("layer.ReleaseMovie(movie);", System.StringComparison.Ordinal);
        var finalizeAt = catchBlock.IndexOf("vm?.OnFinalize();", System.StringComparison.Ordinal);

        Assert.IsTrue(clearAt > 0 && releaseAt > 0 && finalizeAt > releaseAt);
    }
}
