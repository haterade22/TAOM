using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.FactionUI.Resources;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>A binding or a brush that names nothing draws nothing and says nothing, so the panel's names are checked here.</summary>
[TestClass]
public class BoardHudPrefabTests
{
    private static readonly string Gui = RepoPaths.RepoPath("Main", "_Module", "GUI");

    [TestMethod]
    public void EveryBinding_NamesAMemberOfItsViewModel()
    {
        var failures = new List<string>();
        var bindings = 0;
        var pending = new Queue<(XmlElement Root, Type Vm, Type? Parent)>();
        pending.Enqueue(((XmlElement)Load("PreFabs/BoardIsSet/BoardHud.xml").SelectSingleNode("/Prefab/Window/Widget")!, typeof(BoardHudVM), null));
        while (pending.Count > 0)
        {
            var (root, vm, parent) = pending.Dequeue();
            var (found, count) = PrefabBindingWalker.Walk(root, vm, null, parent);
            failures.AddRange(found);
            bindings += count;
            foreach (var (template, list) in TemplatesUnder(root, vm))
                pending.Enqueue((template, list.GetGenericArguments()[0], list));
        }

        Assert.AreEqual("", string.Join("\n", failures));
        Assert.IsTrue(bindings > 80, $"only {bindings} bindings were walked");
    }

    [TestMethod]
    public void EveryBoardBrush_IsDefinedAndUsed()
    {
        var prefab = File.ReadAllText(Path.Combine(Gui, "PreFabs/BoardIsSet/BoardHud.xml"));
        var used = Regex.Matches(prefab, "Brush=\"(TAOM\\.Board\\.[A-Za-z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n, StringComparer.Ordinal);
        var defined = Load("Brushes/TAOMBoardIsSet.xml").SelectNodes("/Brushes/Brush")!.Cast<XmlElement>().Select(b => b.GetAttribute("Name")).OrderBy(n => n, StringComparer.Ordinal);

        CollectionAssert.AreEqual(defined.ToList(), used.ToList());
    }

    [TestMethod]
    public void EveryButton_IsTheOnlyThingThatTakesTheMouse()
    {
        var takers = Load("PreFabs/BoardIsSet/BoardHud.xml").SelectNodes("/Prefab/Window//*")!.Cast<XmlElement>()
            .Where(e => e.HasAttribute("WidthSizePolicy") && e.GetAttribute("DoNotAcceptEvents") != "true")
            .Where(e => e.Name is not ("ButtonWidget" or "ScrollablePanel" or "ScrollbarWidget") && !e.GetAttribute("Id").StartsWith("Offer", StringComparison.Ordinal))
            .Select(e => e.OuterXml.Substring(0, Math.Min(160, e.OuterXml.Length)));

        Assert.AreEqual("", string.Join("\n", takers));
    }

    [TestMethod]
    public void EveryRoleAndEffect_HasItsMark()
    {
        var marks = ShippedRoster.ByCulture.Values.SelectMany(squads => squads).Select(BoardPalette.RoleSprite)
            .Concat(Enum.GetValues(typeof(BoardEffect)).Cast<BoardEffect>().Select(BoardPalette.EffectSprite)).Append(BoardPalette.StunSprite).Distinct().ToList();
        var inGroup = FrontEndSpriteCatalog.SpritesForGroup(FrontEndImageGroups.BoardIsSet);

        var missing = marks.Where(m => !inGroup.Contains(m) || !File.Exists(Path.Combine(Gui, "FactionUI", "RuntimeSprites", m + ".png")));

        Assert.AreEqual("", string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryPrefabBoardSprite_IsInCatalogAndExists()
    {
        var prefab = File.ReadAllText(Path.Combine(Gui, "PreFabs/BoardIsSet/BoardHud.xml"));
        var runtime = Path.Combine(Gui, "FactionUI", "RuntimeSprites");
        var inGroup = FrontEndSpriteCatalog.SpritesForGroup(FrontEndImageGroups.BoardIsSet);
        var sprites = Regex.Matches(prefab, "Sprite=\"(bd_[A-Za-z0-9_]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();

        var missing = sprites.Where(name =>
        {
            var isNine = name.EndsWith("_9", StringComparison.Ordinal);
            var baseName = isNine ? name.Substring(0, name.Length - 2) : name;
            return !inGroup.Contains(baseName)
                || !File.Exists(Path.Combine(runtime, baseName + ".png"))
                || (isNine && !File.Exists(Path.Combine(runtime, baseName + ".nine")));
        }).ToList();

        Assert.IsTrue(sprites.Count > 0);
        Assert.AreEqual("", string.Join(", ", missing));
    }

    /// <summary>
    /// The board's role marks are copies of the faction map's role art (SpriteData/FactionMap), so a change to that art must reach both. Every role a troop on the
    /// board can have gets its mark; the four that cannot muster (PieceFactory.CanMuster) have none.
    /// </summary>
    [TestMethod]
    public void EveryRoleMark_IsTheFactionMapsArt_ForEveryRoleThatCanMuster()
    {
        var art = Path.Combine(Gui, "SpriteData", "FactionMap");
        var runtime = Path.Combine(Gui, "FactionUI", "RuntimeSprites");
        var cannotMuster = new[] { "captain", "charioteer", "commander", "machinery" };
        var inGroup = FrontEndSpriteCatalog.SpritesForGroup(FrontEndImageGroups.BoardIsSet);
        var roles = Directory.GetFiles(art, "role_*.png").Select(f => Path.GetFileNameWithoutExtension(f).Substring("role_".Length)).ToList();

        var wrong = roles.Where(r => !cannotMuster.Contains(r)).Where(r => !inGroup.Contains("bd_role_" + r)
                || !File.Exists(Path.Combine(runtime, "bd_role_" + r + ".png"))
                || !File.ReadAllBytes(Path.Combine(runtime, "bd_role_" + r + ".png")).SequenceEqual(File.ReadAllBytes(Path.Combine(art, "role_" + r + ".png"))))
            .Concat(Directory.GetFiles(runtime, "bd_role_*.png").Select(f => Path.GetFileNameWithoutExtension(f).Substring("bd_role_".Length)).Where(r => !roles.Contains(r)));

        Assert.IsTrue(roles.Count > 0);
        Assert.AreEqual("", string.Join(", ", wrong));
    }

    /// <summary>The item templates under <paramref name="root"/> but not under another template, with the list each is filled from.</summary>
    private static IEnumerable<(XmlElement Template, Type List)> TemplatesUnder(XmlElement root, Type vm)
    {
        var own = root.GetAttribute("DataSource");
        var scope = own.Length == 0 ? vm : vm.GetProperty(own.Trim('{', '}'))!.PropertyType;
        foreach (XmlElement child in root.ChildNodes.OfType<XmlElement>())
        {
            if (child.Name == "ItemTemplate")
                yield return ((XmlElement)child.SelectSingleNode("*")!, scope);
            else if (child.Name == "Children")
                foreach (var found in child.ChildNodes.OfType<XmlElement>().SelectMany(c => TemplatesUnder(c, scope)))
                    yield return found;
        }
    }

    [TestMethod]
    public void BandSizes_MatchTheViewModelConstants()
    {
        var prefab = Load("PreFabs/BoardIsSet/BoardHud.xml");
        var fills = prefab.SelectNodes("//Widget[@SuggestedWidth='@WorthFillWidth']")!.Cast<XmlElement>().ToList();
        var band = (XmlElement)prefab.SelectSingleNode("//Widget[@DataSource='{Band}']")!;

        Assert.AreEqual(2, fills.Count, "one worth bar per side");
        foreach (var fill in fills)
            Assert.AreEqual(BoardBandSideVM.WorthBarWidth, float.Parse(((XmlElement)fill.ParentNode!.ParentNode!).GetAttribute("SuggestedWidth"), System.Globalization.CultureInfo.InvariantCulture), "the worth fill scales against its track");
        Assert.AreEqual(BoardHudVM.PlateMinTop - 12f, float.Parse(band.GetAttribute("SuggestedHeight"), System.Globalization.CultureInfo.InvariantCulture), "the plates clear the band by 12 px");
    }

    [TestMethod]
    public void EveryPlateStateMark_IsInCatalogAndExists()
    {
        var inGroup = FrontEndSpriteCatalog.SpritesForGroup(FrontEndImageGroups.BoardIsSet);
        var runtime = Path.Combine(Gui, "FactionUI", "RuntimeSprites");

        var missing = BoardPalette.PlateStateSprites
            .Where(m => !inGroup.Contains(m) || !File.Exists(Path.Combine(runtime, m + ".png")))
            .ToList();

        Assert.AreEqual("", string.Join(", ", missing));
    }

    [TestMethod]
    public void PlateSizesAndColors_MatchTheDesign()
    {
        var raw = File.ReadAllText(Path.Combine(Gui, "PreFabs/BoardIsSet/BoardHud.xml"));
        Assert.IsFalse(raw.Contains("#7FB4E8"), "old West colour must be replaced everywhere in BoardHud.xml");
        Assert.IsFalse(raw.Contains("#E0705C"), "old East colour must be replaced everywhere in BoardHud.xml");

        var prefab = Load("PreFabs/BoardIsSet/BoardHud.xml");
        var plates = (XmlElement)prefab.SelectSingleNode("//Widget[@DataSource='{Plates}']")!;
        var templateRoot = (XmlElement)plates.SelectSingleNode("ItemTemplate/Widget")!;
        Assert.AreEqual(BoardPlateVM.Width, float.Parse(templateRoot.GetAttribute("SuggestedWidth"), System.Globalization.CultureInfo.InvariantCulture));
        Assert.AreEqual(BoardPlateVM.Height, float.Parse(templateRoot.GetAttribute("SuggestedHeight"), System.Globalization.CultureInfo.InvariantCulture));

        var healthFill = (XmlElement)templateRoot.SelectSingleNode(".//Widget[@SuggestedWidth='@HealthWidth']")!;
        var track = (XmlElement)healthFill.ParentNode!.ParentNode!;
        Assert.AreEqual(BoardPlateVM.BarWidth, float.Parse(track.GetAttribute("SuggestedWidth"), System.Globalization.CultureInfo.InvariantCulture));

        var countText = (XmlElement)templateRoot.SelectSingleNode(".//TextWidget[@Text='@CountText']")!;
        var brush = (XmlElement)Load("Brushes/TAOMBoardIsSet.xml").SelectSingleNode($"/Brushes/Brush[@Name='{countText.GetAttribute("Brush")}']")!;
        Assert.IsTrue(int.Parse(brush.GetAttribute("FontSize"), System.Globalization.CultureInfo.InvariantCulture) >= 18, "plate count must be at least 18 px");
        Assert.AreEqual(BoardPalette.Text, ((XmlElement)brush.SelectSingleNode("Styles/Style[@Name='Default']")!).GetAttribute("FontColor"), "the binding overwrites the brush colour, so the two must agree");
        Assert.AreEqual(BoardPalette.Text, ((XmlElement)templateRoot.SelectSingleNode(".//Widget[@Sprite='bd_plate_chosen_collar_9']")!).GetAttribute("Color"), "the chosen collar is cream");
        Assert.AreEqual(BoardPalette.Nerve, ((XmlElement)templateRoot.SelectSingleNode(".//Widget[@Sprite='bd_plate_shaken_edge']")!).GetAttribute("Color"), "the cracked edge is the nerve colour");

        var plateXml = plates.OuterXml;
        foreach (var gold in new[] { "#D6B266", "#F0CE80", "#E6CC8C", "#D9B25E", "#AD8849", "#C49B52" })
            Assert.IsFalse(plateXml.Contains(gold), $"gold {gold} must not appear on the plate");
    }

    private static XmlDocument Load(string path)
    {
        var document = new XmlDocument();
        document.Load(Path.Combine(Gui, path));
        return document;
    }
}
