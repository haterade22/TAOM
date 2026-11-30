using System;
using System.Collections.Generic;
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
/// Gate for the battle HUD look brush files (<c>Main/_Module/GUI/Brushes/TAOMBattleHud.*.xml</c>). They restyle vanilla brushes with
/// <c>OverrideBrush</c>. The engine (BrushFactory.LoadBrushFrom and LoadBrushFromFileAux) queues such a brush, and after the file
/// has loaded it copies the current brush of the target name into it (FillForOverride) and stores it back under that name. That
/// has four consequences this class pins: the target must exist when the file finishes loading (a miss asserts "Failed to find
/// brush for override"); a brush must not name both <c>OverrideBrush</c> and <c>BaseBrush</c> (assert); the brush needs its own
/// <c>Name</c> (a null name throws in the dictionary and drops the rest of the file) that is not the target's (the brush would
/// find itself and copy an empty brush into itself); and a sprite or font that is not loaded in a mission draws nothing.
/// </summary>
[TestClass]
public class HudBrushOverrideGateTests
{
    private static string GameDir()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        return string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
    }

    private static string[] HudFiles()
    {
        var dir = RepoPath("Main", "_Module", "GUI", "Brushes");
        var files = Directory.GetFiles(dir, "TAOMBattleHud.*.xml");
        Assert.IsTrue(files.Length > 0, "no TAOMBattleHud.*.xml brush file under " + dir);
        return files;
    }

    private static IEnumerable<XElement> BrushesOf(string file) =>
        XDocument.Load(file).Root!.Elements("Brush");

    private static string NativeGui(params string[] under) =>
        Path.Combine(new[] { GameDir(), "Modules", "Native", "GUI" }.Concat(under).ToArray());

    private static bool HasNative()
    {
        return Directory.Exists(NativeGui("Brushes"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EveryOverrideTarget_ExistsInANativeBrushFile()
    {
        if (!HasNative()) Assert.Inconclusive("No Native brushes under " + NativeGui("Brushes"));
        var native = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(NativeGui("Brushes"), "*.xml"))
            foreach (var b in BrushesOf(file))
                if (b.Attribute("Name") != null) native.Add((string)b.Attribute("Name")!);
        Assert.IsTrue(native.Count > 100, "Native brushes not read");

        var overrides = HudFiles().SelectMany(BrushesOf).Where(b => b.Attribute("OverrideBrush") != null).ToList();
        Assert.IsTrue(overrides.Count > 0, "the HUD files declare no OverrideBrush");
        foreach (var b in overrides)
        {
            var target = (string)b.Attribute("OverrideBrush")!;
            Assert.IsTrue(native.Contains(target), $"OverrideBrush target '{target}' is not a Native brush; the engine would assert at load");
        }
    }

    [TestMethod]
    public void NoBrush_NamesBothOverrideBrushAndBaseBrush()
    {
        foreach (var b in HudFiles().SelectMany(BrushesOf))
            Assert.IsFalse(b.Attribute("OverrideBrush") != null && b.Attribute("BaseBrush") != null,
                $"brush '{(string?)b.Attribute("Name")}' names both OverrideBrush and BaseBrush; the engine asserts");
    }

    [TestMethod]
    public void EveryOverrideBrush_HasAUniqueNameThatIsNotItsTarget()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in HudFiles().SelectMany(BrushesOf).Where(b => b.Attribute("OverrideBrush") != null))
        {
            var name = (string?)b.Attribute("Name");
            var target = (string)b.Attribute("OverrideBrush")!;
            Assert.IsFalse(string.IsNullOrEmpty(name), $"the override of '{target}' has no Name; a null key throws and the file stops loading");
            Assert.AreNotEqual(target, name, "an override named like its target would copy itself");
            Assert.IsTrue(seen.Add(name!), $"two overrides are named '{name}'");
        }
    }

    [TestMethod]
    public void EveryOverrideTarget_IsOverriddenOnceAcrossTheHudFiles()
    {
        var targets = HudFiles().SelectMany(BrushesOf).Select(b => (string?)b.Attribute("OverrideBrush")).Where(t => t != null).ToList();
        CollectionAssert.AreEquivalent(targets.Distinct().ToList(), targets, "a target is overridden twice; the chain order is the file order, keep one entry");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void NoOverride_RepeatsAnAnimationNameOfItsTarget()
    {
        if (!HasNative()) Assert.Inconclusive("No Native brushes under " + NativeGui("Brushes"));
        // Brush.AddAnimation uses Dictionary.Add: an override animation named like one the copied target already holds throws at load.
        var nativeAnimations = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var nativeBase = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(NativeGui("Brushes"), "*.xml"))
            foreach (var b in BrushesOf(file))
                if (b.Attribute("Name") != null)
                {
                    var name = (string)b.Attribute("Name")!;
                    nativeAnimations[name] = b.Descendants("Animation")
                        .Select(a => (string?)a.Attribute("Name")).Where(n => n != null).Select(n => n!).ToHashSet(StringComparer.Ordinal);
                    nativeBase[name] = (string?)b.Attribute("BaseBrush");
                }
        foreach (var b in HudFiles().SelectMany(BrushesOf).Where(b => b.Attribute("OverrideBrush") != null))
        {
            var target = (string)b.Attribute("OverrideBrush")!;
            Assert.IsTrue(nativeAnimations.ContainsKey(target), $"OverrideBrush target '{target}' is not a Native brush; the engine would assert at load");
            var held = new HashSet<string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            string? current = target;
            while (current != null && visited.Add(current) && nativeAnimations.TryGetValue(current, out var anims))
            {
                held.UnionWith(anims);
                nativeBase.TryGetValue(current, out current);
            }
            foreach (var a in b.Descendants("Animation"))
                Assert.IsFalse(held.Contains((string)a.Attribute("Name")!), $"override of '{target}' repeats animation '{(string)a.Attribute("Name")!}'; the engine would throw");
        }
    }

    private static Dictionary<string, string> SpriteCategories(string spriteData, HashSet<string> alwaysLoad)
    {
        var root = XDocument.Load(spriteData).Root!;
        foreach (var c in root.Descendants("SpriteCategory").Where(c => c.Element("AlwaysLoad") != null))
            alwaysLoad.Add((string)c.Element("Name")!);
        var partCategory = root.Descendants("SpritePart")
            .ToDictionary(p => (string)p.Element("Name")!, p => (string)p.Element("CategoryName")!, StringComparer.Ordinal);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var sprites = root.Element("Sprites");
        if (sprites != null)
            foreach (var s in sprites.Elements())
            {
                var name = (string?)s.Element("Name");
                var part = (string?)s.Element("SpritePartName");
                if (name != null && part != null && partCategory.TryGetValue(part, out var cat)) result[name] = cat;
            }
        // A part with no Sprites entry is addressable only through one; the entry map above is what a brush resolves.
        return result;
    }

    private static (Dictionary<string, string> Map, HashSet<string> AlwaysLoaded) SpriteMap(out HashSet<string> taomAlways, out HashSet<string> nativeAlways)
    {
        taomAlways = new HashSet<string>(StringComparer.Ordinal);
        nativeAlways = new HashSet<string>(StringComparer.Ordinal);
        var map = SpriteCategories(NativeGui("NativeSpriteData.xml"), nativeAlways);
        foreach (var kv in SpriteCategories(RepoPath("Main", "_Module", "GUI", "TAOMSpriteData.xml"), taomAlways)) map[kv.Key] = kv.Value; // TAOM wins
        return (map, new HashSet<string>(taomAlways.Concat(nativeAlways)));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EverySprite_IsLoadedInAMission()
    {
        if (!File.Exists(NativeGui("NativeSpriteData.xml"))) Assert.Inconclusive("No NativeSpriteData.xml");
        var (map, _) = SpriteMap(out var taomAlways, out var nativeAlways);
        Assert.IsTrue(taomAlways.Contains("ui_taom"), "ui_taom must be AlwaysLoad");
        Assert.IsTrue(nativeAlways.Contains("ui_group1"), "ui_group1 must be AlwaysLoad");

        var problems = new List<string>();
        void CheckSprite(string source, string? sprite, bool allowOrder)
        {
            if (string.IsNullOrEmpty(sprite) || "{@!*".IndexOf(sprite![0]) >= 0) return;
            if (!map.TryGetValue(sprite!, out var cat)) { problems.Add($"{source}: sprite '{sprite}' is not defined"); return; }
            bool ok = cat == "ui_taom" || cat == "ui_group1" || (allowOrder && cat == "ui_order");
            if (!ok) problems.Add($"{source}: sprite '{sprite}' is in category '{cat}', not loaded in a mission");
        }
        foreach (var file in HudFiles())
        {
            // ui_order is loaded by the order handler (MissionGauntletSingleplayerOrderUIHandler), so only Order brush files may use it.
            bool orderFile = Path.GetFileName(file).StartsWith("TAOMBattleHud.Order", StringComparison.Ordinal);
            foreach (var layer in XDocument.Load(file).Descendants("BrushLayer"))
                CheckSprite(Path.GetFileName(file), (string?)layer.Attribute("Sprite"), orderFile);
        }

        GameAssemblies.EnsureLoaded();
        Type[] clientTypes;
        try { clientTypes = typeof(OrderPointerTintPrefab).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { clientTypes = ex.Types.Where(t => t != null).Cast<Type>().ToArray(); }

        var extensions = clientTypes
            .Where(t => !t.IsAbstract
                && t.Namespace != null && t.Namespace.StartsWith("TAOM.Features.BattleHudLook", StringComparison.Ordinal)
                && t.IsDefined(typeof(PrefabExtensionAttribute), false))
            .ToList();
        Assert.IsTrue(extensions.Count > 0, "no BattleHudLook prefab extensions found");
        int extensionSprites = 0;
        foreach (var type in extensions)
        {
            bool orderMovie = type.GetCustomAttributes<PrefabExtensionAttribute>(false)
                .All(a => a.Movie.StartsWith("Order", StringComparison.Ordinal));
            var instance = Activator.CreateInstance(type, nonPublic: true)!;
            if (instance is PrefabExtensionSetAttributePatch setAttr)
                foreach (var a in setAttr.Attributes)
                    if (a.Name == "Sprite")
                    {
                        extensionSprites++;
                        CheckSprite(type.Name, a.Value, orderMovie);
                    }
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!method.GetCustomAttributes(false).Any(a => a.GetType().Name.StartsWith("PrefabExtensionXml", StringComparison.Ordinal)))
                    continue;
                var result = method.Invoke(instance, null);
                var nodes = result is XmlNode single ? new[] { single } : result as IEnumerable<XmlNode>;
                if (nodes == null) continue;
                foreach (var node in nodes)
                    foreach (XmlElement el in node.SelectNodes("descendant-or-self::*[@Sprite]")!)
                    {
                        extensionSprites++;
                        CheckSprite(type.Name, el.GetAttribute("Sprite"), orderMovie);
                    }
            }
        }
        Assert.IsTrue(extensionSprites > 0, "no Sprite attributes found in BattleHudLook prefab extensions");
        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void EveryFont_IsOneOfTaomsFontFiles()
    {
        var fonts = Directory.GetFiles(RepoPath("Main", "_Module", "GUI", "Fonts"), "*.fnt")
            .Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
        Assert.IsTrue(fonts.Contains("minionpro"), "TAOM font folder not read");
        foreach (var file in HudFiles())
            foreach (var e in XDocument.Load(file).Descendants())
            {
                var font = (string?)e.Attribute("Font");
                if (font != null)
                    Assert.IsTrue(fonts.Contains(font), $"{Path.GetFileName(file)}: font '{font}' is not in GUI/Fonts");
            }
    }
}
