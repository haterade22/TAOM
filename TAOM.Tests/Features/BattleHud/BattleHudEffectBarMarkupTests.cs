using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Bannerlord.UIExtenderEx.Prefabs2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.CareerSystem.UI;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BattleHud;

[TestClass]
public class BattleHudEffectBarMarkupTests
{
    private static XmlElement Markup() => new BattleHudEffectBarPrefab().GetDocument().DocumentElement!;

    private static string MovieOf(Type extension) =>
        CustomAttributeData.GetCustomAttributes(extension).Single(a => a.AttributeType.Name == "PrefabExtensionAttribute")
            .ConstructorArguments[0].Value!.ToString()!;

    private static string XPathOf(Type extension) =>
        CustomAttributeData.GetCustomAttributes(extension).Single(a => a.AttributeType.Name == "PrefabExtensionAttribute")
            .ConstructorArguments[1].Value!.ToString()!;

    private static bool IsDataSourceProperty(Type owner, string name)
    {
        var prop = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        return prop != null && CustomAttributeData.GetCustomAttributes(prop)
            .Any(a => a.AttributeType == typeof(TaleWorlds.Library.DataSourceProperty));
    }

    [TestMethod]
    public void Prefab_DocumentParses_AndUsesCareerEnergyBarPrefabsContainerPath()
    {
        var patch = new BattleHudEffectBarPrefab();
        var root = patch.GetDocument().DocumentElement;

        Assert.IsNotNull(root);
        Assert.AreEqual("TaomBattleHudEffects", root!.GetAttribute("Id"));
        Assert.AreEqual(MovieOf(typeof(CareerEnergyBarPrefab)), MovieOf(typeof(BattleHudEffectBarPrefab)));
        Assert.AreEqual(XPathOf(typeof(CareerEnergyBarPrefab)), XPathOf(typeof(BattleHudEffectBarPrefab)));
        Assert.AreEqual(InsertType.Child, patch.Type);
        Assert.AreEqual(typeof(BattleHudEffectBarPrefab),
            typeof(BattleHudEffectBarPrefab).GetProperty(nameof(PrefabExtensionInsertPatch.Index))!.DeclaringType);

        var marginBottom = float.Parse(root.GetAttribute("MarginBottom"), CultureInfo.InvariantCulture);
        Assert.IsTrue(marginBottom >= 188f, "lowest row must clear the 160-unit circular HUD at MarginBottom 28");

        float Number(string attribute) => float.Parse(root.GetAttribute(attribute), CultureInfo.InvariantCulture);
        var lanceRow = new BattleHudMoveLanceRow().Attributes.Single(a => a.Name == "MarginRight").Value;
        Assert.IsTrue(float.Parse(lanceRow, CultureInfo.InvariantCulture) >= Number("MarginRight") + Number("SuggestedWidth"),
            "the couch and brace icons are as high as the lowest row: they must end left of it");
    }

    [TestMethod]
    public void Prefab_EveryBoundProperty_IsADataSourcePropertyOnTheMixinOrRowVm()
    {
        var root = Markup();
        var template = (XmlElement?)root.SelectSingleNode("descendant::ItemTemplate");
        Assert.IsNotNull(template, "the effect list has an ItemTemplate");

        var mixinBindings = new HashSet<string>(StringComparer.Ordinal);
        var rowBindings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in root.SelectNodes("descendant-or-self::*")!.OfType<XmlElement>())
        {
            var insideTemplate = element.SelectSingleNode("ancestor-or-self::ItemTemplate") != null;
            foreach (var attr in element.Attributes.OfType<XmlAttribute>())
            {
                string? name = null;
                if (attr.Value.StartsWith("@", StringComparison.Ordinal))
                    name = attr.Value.Substring(1);
                else if (attr.Value.StartsWith("{", StringComparison.Ordinal) && attr.Value.EndsWith("}", StringComparison.Ordinal))
                    name = attr.Value.Substring(1, attr.Value.Length - 2);
                if (name == null)
                    continue;
                (insideTemplate ? rowBindings : mixinBindings).Add(name);
            }
        }

        Assert.IsTrue(mixinBindings.Count > 0, "outer markup binds mixin properties");
        Assert.IsTrue(rowBindings.Count > 0, "ItemTemplate binds row properties");
        foreach (var name in mixinBindings)
            Assert.IsTrue(IsDataSourceProperty(typeof(MissionAgentStatusEffectBarMixin), name),
                $"outer binding {name} is not a [DataSourceProperty] on MissionAgentStatusEffectBarMixin");
        foreach (var name in rowBindings)
            Assert.IsTrue(IsDataSourceProperty(typeof(EffectBarRowVM), name),
                $"row binding {name} is not a [DataSourceProperty] on EffectBarRowVM");
        Assert.AreEqual(typeof(float), typeof(EffectBarRowVM).GetProperty(nameof(EffectBarRowVM.BarWidth))!.PropertyType,
            "SuggestedWidth writes back a boxed float (GauntletFloatWriteBackGateTests)");
    }

    [TestMethod]
    public void Prefab_EveryWidget_IgnoresEvents()
    {
        var widgets = Markup().SelectNodes("descendant-or-self::*")!.OfType<XmlElement>()
            .Where(e => e.Name != "Children" && e.Name != "ItemTemplate")
            .ToList();

        Assert.IsTrue(widgets.Count >= 8, "every visual element of the bar was checked");
        foreach (var widget in widgets)
            Assert.AreEqual("true", widget.GetAttribute("DoNotAcceptEvents"), $"{widget.Name} would accept clicks");
    }

    [TestMethod]
    public void Prefab_Icons_UseFactionImageWidgetAndTheApprovedFileNames()
    {
        var icons = Markup().SelectNodes("descendant::FactionImageWidget")!.OfType<XmlElement>().ToList();
        Assert.AreEqual(1, icons.Count);
        Assert.AreEqual("@ImageId", icons[0].GetAttribute("ImageId"));
        Assert.AreEqual("50", icons[0].GetAttribute("SuggestedWidth"));
        Assert.AreEqual("50", icons[0].GetAttribute("SuggestedHeight"));

        var expected = new[] { "effect_bleed", "effect_poison", "effect_sunder", "effect_slow", "effect_unsteady" };
        var actual = Enum.GetValues(typeof(HeldEffectKind)).Cast<HeldEffectKind>()
            .Select(EffectBarModel.ImageIdOf)
            .ToArray();
        CollectionAssert.AreEqual(expected, actual);

        var track = Markup().SelectNodes("descendant::Widget[@SuggestedWidth='190' and @SuggestedHeight='3']")!;
        Assert.AreEqual(1, track.Count, "track width in markup must match EffectBarModel.TrackWidth");
        Assert.AreEqual(190, EffectBarModel.TrackWidth);
    }

    [TestMethod]
    public void Mixin_HoldsNoMissionOrAgentHandle_AndLatchesOnThrow()
    {
        string[] handles = { "Agent", "Mission", "MissionWeapon", "MissionEquipment", "WeaponComponentData", "TaomSettings" };
        var fields = typeof(MissionAgentStatusEffectBarMixin)
            .GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        foreach (var field in fields)
            Assert.IsFalse(handles.Contains(field.FieldType.Name), $"{field.Name} holds a {field.FieldType.Name}");

        var source = RepoPaths.ReadSource("Client/Features/BattleHud/UI/MissionAgentStatusEffectBarMixin.cs", stripComments: true);
        StringAssert.Contains(source, "[ViewModelMixin(\"Tick\")]");
        StringAssert.Contains(source, "TroopRoleHooks.EffectsOnPlayer(_buffer)");
        StringAssert.Contains(source, "InformationManager.DisplayMessage(new InformationMessage(");
        StringAssert.Contains(source, "Outcomes.Swallowed(\"BattleHud\", \"MissionAgentStatusEffectBarMixin\", ex);");
        StringAssert.Contains(source, "_faulted = true;");
        Assert.IsFalse(source.Contains("OnPropertyChangedWithValue"), "UIExtenderEx mixins notify with OnPropertyChanged(name)");
    }

    [TestMethod]
    public void ModuleStrings_HasAnEnglishRowForEveryEffectBarKey()
    {
        var pattern = new Regex(@"""\{=(taom_effect_bar_[a-z0-9_]+)\}([^""]*)""");
        var sources = new[]
        {
            RepoPaths.ReadSource("Main/Features/BattleHud/UI/EffectBarModel.cs", stripComments: true),
            RepoPaths.ReadSource("Client/Features/BattleHud/UI/MissionAgentStatusEffectBarMixin.cs", stripComments: true),
            RepoPaths.ReadSource("Client/Features/BattleHud/UI/EffectBarRowVM.cs", stripComments: true),
        };

        var declared = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            foreach (Match match in pattern.Matches(source))
                declared[match.Groups[1].Value] = match.Groups[2].Value;
        }

        Assert.AreEqual(15, declared.Count, "5 names, 4 strength formats, 1 seconds format, 5 messages");

        var doc = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"));
        var rows = doc.Descendants("string")
            .Where(e => e.Attribute("id") != null && e.Attribute("text") != null)
            .ToDictionary(e => e.Attribute("id")!.Value, e => e.Attribute("text")!.Value, StringComparer.Ordinal);

        foreach (var pair in declared)
        {
            Assert.IsTrue(rows.TryGetValue(pair.Key, out var text), $"missing English row for {pair.Key} in taom_module_strings.xml");
            Assert.AreEqual($"{{={pair.Key}}}{pair.Value}", text, $"English row for {pair.Key} drifted from code default");
        }
    }
}
