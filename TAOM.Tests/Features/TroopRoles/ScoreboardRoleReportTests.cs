using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Features.TroopRoles.Report;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using TaleWorlds.MountAndBlade.ViewModelCollection.Scoreboard;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ScoreboardRoleReportTests
{
    private static string GameDir()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        return string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
    }

    private static XmlDocument VanillaScoreboard()
    {
        var path = Path.Combine(GameDir(), "Modules", "Native", "GUI", "Prefabs", "Scoreboard", "SPScoreboard.xml");
        if (!File.Exists(path))
            Assert.Inconclusive(path + " is not installed on this machine.");
        var doc = new XmlDocument();
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { IgnoreComments = true }))
            doc.Load(reader);
        return doc;
    }

    private static XmlDocument LoadPrefab(string name)
    {
        var doc = new XmlDocument();
        doc.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "Scoreboard", name + ".xml"));
        return doc;
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void Anchors_ExistOnceInVanillaSPScoreboard()
    {
        var doc = VanillaScoreboard();
        foreach (var type in new[] { typeof(ScoreboardRoleReportButtonPrefab), typeof(ScoreboardRoleReportPanelPrefab) })
        {
            var attr = type.GetCustomAttribute<PrefabExtensionAttribute>()!;
            Assert.AreEqual("SPScoreboard", attr.Movie, type.Name);
            var nodes = doc.SelectNodes(attr.XPath!)!;
            Assert.AreEqual(1, nodes.Count, $"{type.Name}: expected 1 match for {attr.XPath}, got {nodes.Count}");
        }
    }

    [TestMethod]
    public void PanelIsLastChildOfMainContents_AndButtonIsLastChildOfControlButtonsPanel()
    {
        var panelAttr = typeof(ScoreboardRoleReportPanelPrefab).GetCustomAttribute<PrefabExtensionAttribute>()!;
        var panelPatch = new ScoreboardRoleReportPanelPrefab();
        Assert.AreEqual("SPScoreboard", panelAttr.Movie);
        Assert.AreEqual("descendant::Widget[@Id='MainContents']/Children", panelAttr.XPath);
        Assert.AreEqual(InsertType.Child, panelPatch.Type);
        Assert.AreEqual(int.MaxValue, panelPatch.Index);
        var panelRoot = panelPatch.GetDocument().DocumentElement!;
        Assert.AreEqual("@TaomRoleReportOpen", panelRoot.GetAttribute("IsVisible"), "a panel without its data source keeps the default, which is visible: the wrapper must hide it");
        Assert.AreEqual("true", panelRoot.GetAttribute("DoNotAcceptEvents"));
        var inner = (XmlElement)panelRoot.SelectSingleNode("Children/*")!;
        Assert.AreEqual("TaomRoleReport", inner.Name);
        Assert.AreEqual("{TaomRoleReport}", inner.GetAttribute("DataSource"));

        var buttonAttr = typeof(ScoreboardRoleReportButtonPrefab).GetCustomAttribute<PrefabExtensionAttribute>()!;
        var buttonPatch = new ScoreboardRoleReportButtonPrefab();
        Assert.AreEqual("SPScoreboard", buttonAttr.Movie);
        Assert.AreEqual("descendant::Widget[@Id='ControlButtonsPanel']/Children", buttonAttr.XPath);
        Assert.AreEqual(InsertType.Child, buttonPatch.Type);
        Assert.AreEqual(int.MaxValue, buttonPatch.Index);
    }

    [TestMethod]
    public void NewButton_DoesNotOverlapTheEnginesFourControlButtons()
    {
        var button = new ScoreboardRoleReportButtonPrefab().GetDocument().DocumentElement!;
        var center = float.Parse(button.GetAttribute("PositionXOffset"), CultureInfo.InvariantCulture);
        var width = float.Parse(button.GetAttribute("SuggestedWidth"), CultureInfo.InvariantCulture);
        var left = center - width * 0.5f;
        var right = center + width * 0.5f;

        Assert.AreEqual("Center", button.GetAttribute("HorizontalAlignment"));
        Assert.AreEqual("Center", button.GetAttribute("VerticalAlignment"));
        Assert.AreEqual("50", button.GetAttribute("SuggestedHeight"));
        Assert.AreEqual("@ShowScoreboard", button.GetAttribute("IsVisible"), "the engine shows the control panel without the board while the player is down");
        var inner = (XmlElement)button.SelectSingleNode("Children/ButtonWidget")!;
        Assert.AreEqual("ScoreboardControlButtonBrush", inner.GetAttribute("Brush"));
        Assert.AreEqual("@TaomRoleReportAvailable", inner.GetAttribute("IsVisible"));

        var engineButtons = new[] { (-265f, 60f), (-160f, 120f), (0f, 170f), (160f, 120f) };
        foreach (var (otherCenter, otherWidth) in engineButtons)
        {
            var otherLeft = otherCenter - otherWidth * 0.5f;
            var otherRight = otherCenter + otherWidth * 0.5f;
            var overlaps = left < otherRight && otherLeft < right;
            Assert.IsFalse(overlaps, $"button [{left}, {right}] overlaps engine button [{otherLeft}, {otherRight}]");
        }
    }

    [TestMethod]
    public void AnUnusedEffect_IsDimmedThroughItsBrush_AndTheBattlesEndRefreshesThroughIsOver()
    {
        var side = RepoPaths.ReadSource("Main/_Module/GUI/PreFabs/Scoreboard/TaomRoleReportSide.xml");
        StringAssert.Contains(side, "Brush.GlobalAlphaFactor=\"@IconAlpha\"");
        Assert.IsFalse(side.Contains(" AlphaFactor="), "a brush widget never reads Widget.AlphaFactor");

        var mixins = RepoPaths.ReadSource("Client/Features/TroopRoles/Report/ScoreboardRoleReportMixins.cs", stripComments: true);
        Assert.IsTrue(Regex.IsMatch(mixins, @"viewModel\.PropertyChangedWithBoolValue \+= \(_, change\) =>\s*\{\s*if \(change\.Value && change\.PropertyName == nameof\(ScoreboardBaseVM\.IsOver\)\)\s*OnRefresh\(\);\s*\};"),
            "the change of IsOver to true, and no other one, refreshes the report");
    }

    [TestMethod]
    public void PanelPrefab_CoversBoardWithOpaqueDarkGround_TakesMouse_AndUsesTintedRoleIcons()
    {
        var report = LoadPrefab("TaomRoleReport");
        var root = (XmlElement)report.SelectSingleNode("/Prefab/Window/Widget")!;
        Assert.AreEqual("165", root.GetAttribute("MarginTop"));
        Assert.AreEqual("125", root.GetAttribute("MarginBottom"));
        Assert.AreEqual("25", root.GetAttribute("MarginLeft"));
        Assert.AreEqual("25", root.GetAttribute("MarginRight"));
        Assert.AreEqual("BlankWhiteSquare_9", root.GetAttribute("Sprite"));
        Assert.AreEqual("#15110DFF", root.GetAttribute("Color"));
        Assert.AreNotEqual("true", root.GetAttribute("DoNotAcceptEvents"), "panel must take mouse events");

        var row = LoadPrefab("TaomRoleReportRow");
        var rowIcon = (XmlElement)row.SelectSingleNode("//FactionImageWidget")!;
        Assert.AreEqual("#E6CC8CFF", rowIcon.GetAttribute("Brush.GlobalColor"));
        Assert.AreEqual(0, row.SelectNodes("//TaomTroopRoleWidget")!.Count);
        Assert.AreEqual(0, LoadPrefab("TaomRoleReportSide").SelectNodes("//TaomTroopRoleWidget")!.Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EveryBindingInInsertsAndPrefabs_ResolvesOnBothScoreboardMixins()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));

        var spVmType = AccessTools.TypeByName("SandBox.ViewModelCollection.SPScoreboardVM");
        var spMixinType = typeof(RoleReportPanel).Assembly.GetType("TAOM.Features.TroopRoles.Report.SPScoreboardRoleReportMixin");
        Assert.IsNotNull(spVmType, "SPScoreboardVM must load from SandBox.ViewModelCollection");
        Assert.IsNotNull(spMixinType, "SPScoreboardRoleReportMixin must exist in TAOM.Client");

        var pairs = new[]
        {
            (Vm: typeof(CustomBattleScoreboardVM), Mixin: typeof(CustomBattleScoreboardRoleReportMixin)),
            (Vm: spVmType!, Mixin: spMixinType!),
        };

        var buttonRoot = new ScoreboardRoleReportButtonPrefab().GetDocument().DocumentElement!;
        var panelRoot = new ScoreboardRoleReportPanelPrefab().GetDocument().DocumentElement!;
        foreach (var (vm, mixin) in pairs)
        {
            var buttonWalk = PrefabBindingWalker.Walk(buttonRoot, vm, mixin, owner: mixin.Name + "/Button");
            Assert.AreEqual(0, buttonWalk.Failures.Count, string.Join("\n", buttonWalk.Failures));
            Assert.IsTrue(buttonWalk.Count >= 3);

            var panelWalk = PrefabBindingWalker.Walk(panelRoot, vm, mixin, owner: mixin.Name + "/Panel");
            Assert.AreEqual(0, panelWalk.Failures.Count, string.Join("\n", panelWalk.Failures));
            Assert.IsTrue(panelWalk.Count >= 2);
        }

        var reportWindow = (XmlElement)LoadPrefab("TaomRoleReport").SelectSingleNode("/Prefab/Window/Widget")!;
        var reportWalk = PrefabBindingWalker.Walk(reportWindow, typeof(RoleReportPanel), null, owner: "TaomRoleReport");
        Assert.AreEqual(0, reportWalk.Failures.Count, string.Join("\n", reportWalk.Failures));
        Assert.IsTrue(reportWalk.Count >= 2);

        var sideDoc = LoadPrefab("TaomRoleReportSide");
        var sideWindow = (XmlElement)sideDoc.SelectSingleNode("/Prefab/Window/*")!;
        var sideWalk = PrefabBindingWalker.Walk(sideWindow, typeof(RoleReportSideVM), null, owner: "TaomRoleReportSide");
        Assert.AreEqual(0, sideWalk.Failures.Count, string.Join("\n", sideWalk.Failures));
        Assert.IsTrue(sideWalk.Count >= 20);

        var markTemplate = (XmlElement)sideDoc.SelectSingleNode("//ListPanel[@DataSource='{Marks}']/ItemTemplate/*")!;
        var markWalk = PrefabBindingWalker.Walk(markTemplate, typeof(RoleReportMarkVM), null, typeof(RoleReportSideVM), owner: "TaomRoleReportSide/Marks");
        Assert.AreEqual(0, markWalk.Failures.Count, string.Join("\n", markWalk.Failures));
        Assert.IsTrue(markWalk.Count >= 5);

        var rowWindow = (XmlElement)LoadPrefab("TaomRoleReportRow").SelectSingleNode("/Prefab/Window/*")!;
        var rowWalk = PrefabBindingWalker.Walk(rowWindow, typeof(RoleReportRowVM), null, typeof(RoleReportSideVM), owner: "TaomRoleReportRow");
        Assert.AreEqual(0, rowWalk.Failures.Count, string.Join("\n", rowWalk.Failures));
        Assert.IsTrue(rowWalk.Count >= 10);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Panel_ClosedBuildsNothing_ThrottlesWhenOpen_KeepsRowsInPlace_AndShowsNoUsesWhenNotLive()
    {
        var settings = new TroopRoleSettingsProvider(new TaomSettings { EnableTroopRoles = true });
        var resolver = Resolver(new TroopRolesConfig());
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), settings);
        var runtime = new TroopRoleRuntime(resolver, new TroopRoleService(), settings, Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = true;
        runtime.Uses.Add(1, TroopRoleFunction.Berserker, EffectMark.Bleed);

        var coop = Substitute.For<ICoopSessionProvider>();
        coop.IsSessionActive.Returns(false);

        var boardVisible = true;
        var isOver = false;
        var isSimulation = false;
        var tick = 10_000;
        var builds = 0;
        var troops = new List<ReportTroop>
        {
            new ReportTroop(1, "Berserker", true, TroopRoleFunction.Berserker, TroopRoleWeight.Medium, false, 10, 8, 2, 0, 0),
            new ReportTroop(1, "Guard", true, TroopRoleFunction.Line, TroopRoleWeight.Heavy, false, 10, 2, 0, 0, 0),
        };

        var panel = new RoleReportPanel(
            () => boardVisible,
            () => isOver,
            () => isSimulation,
            into => into.AddRange(troops),
            settings,
            describer,
            runtime,
            coop,
            () => tick,
            (list, uses) =>
            {
                builds++;
                return BattleRoleReportBuilder.Build(list, uses);
            });

        Assert.IsTrue(panel.IsAvailable);
        Assert.IsFalse(panel.IsOpen);
        Assert.AreEqual("Roles", panel.ButtonText);
        for (var i = 0; i < 100; i++)
        {
            tick += 500;
            panel.Tick();
        }
        Assert.AreEqual(0, builds, "closed report builds nothing");

        panel.Toggle();
        Assert.IsTrue(panel.IsOpen);
        Assert.AreEqual("Troops", panel.ButtonText);
        Assert.AreEqual(1, builds, "opening builds once immediately");
        Assert.IsTrue(panel.Attackers.ShowEffects);
        Assert.IsFalse(panel.Attackers.ShowCoopNotice);
        Assert.AreEqual(2, panel.Attackers.RoleRows.Count);
        var firstRow = panel.Attackers.RoleRows[0];
        var secondRow = panel.Attackers.RoleRows[1];
        Assert.AreEqual("Berserker", firstRow.Name);
        Assert.AreEqual("Melee Infantry", secondRow.Name);

        tick += 999;
        panel.Tick();
        Assert.AreEqual(1, builds, "throttled under one second");

        // Raise Line's score above Berserker and add a new role: order stays fixed and new row appends to end.
        troops[1] = new ReportTroop(1, "Guard", true, TroopRoleFunction.Line, TroopRoleWeight.Heavy, false, 10, 40, 0, 0, 0);
        troops.Add(new ReportTroop(1, "Archer", true, TroopRoleFunction.Bowman, TroopRoleWeight.Light, false, 10, 50, 0, 0, 0));
        tick += 1;
        panel.Tick();
        Assert.AreEqual(2, builds);
        Assert.AreSame(firstRow, panel.Attackers.RoleRows[0], "existing row instance is kept in place");
        Assert.AreSame(secondRow, panel.Attackers.RoleRows[1], "existing row instance is kept in place");
        Assert.AreEqual("40", secondRow.KillsText, "numbers update in place");
        Assert.AreEqual("Archer", panel.Attackers.RoleRows[2].Name, "new row goes to the end of its block");

        // When IsOver becomes true, rows reorder by score while keeping the same instances.
        isOver = true;
        tick += 100;
        panel.Tick();
        Assert.AreEqual(3, builds);
        Assert.AreEqual("Archer", panel.Attackers.RoleRows[0].Name);
        Assert.AreSame(secondRow, panel.Attackers.RoleRows[1]);
        Assert.AreSame(firstRow, panel.Attackers.RoleRows[2]);

        coop.IsSessionActive.Returns(true);
        tick += 1000;
        panel.Tick();
        Assert.AreEqual(4, builds);
        Assert.AreEqual("1", firstRow.UsesText);
        Assert.IsTrue(panel.Attackers.ShowCoopNotice, "co-op notice shows under effect row only in a co-op session");

        // A runtime that is not live counts for no battle.
        runtime.Clear();
        tick += 1000;
        panel.Tick();
        Assert.AreEqual(5, builds);
        Assert.IsFalse(panel.Attackers.ShowEffects);
        Assert.IsFalse(panel.Attackers.ShowCoopNotice);
        Assert.AreEqual("", firstRow.UsesText);

        // Hidden board does not build.
        boardVisible = false;
        tick += 2000;
        panel.Tick();
        Assert.AreEqual(5, builds);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Panel_LateRowsKeepTheirPlace_AndAnOpenReportClosesWithTheRolesOff()
    {
        var options = new TaomSettings { EnableTroopRoles = true };
        var settings = new TroopRoleSettingsProvider(options);
        var resolver = Resolver(new TroopRolesConfig());
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), settings);
        var runtime = new TroopRoleRuntime(resolver, new TroopRoleService(), settings, Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        var tick = 10_000;
        var troops = new List<ReportTroop>
        {
            new ReportTroop(1, "[Mordor] Guard", true, TroopRoleFunction.Line, TroopRoleWeight.Heavy, false, 10, 5, 2, 0, 0),
            new ReportTroop(1, "Villager", false, TroopRoleFunction.Line, TroopRoleWeight.Light, false, 10, 0, 1, 0, 0),
        };
        var panel = new RoleReportPanel(() => true, () => false, () => true, into => into.AddRange(troops), settings, describer, runtime, null, () => tick);

        panel.Toggle();
        Assert.AreEqual("Guard", panel.Attackers.BestTroopName, "the card shows the name without the kingdom's tag");
        troops.Add(new ReportTroop(1, "Archer", true, TroopRoleFunction.Bowman, TroopRoleWeight.Light, false, 10, 50, 0, 0, 0));
        tick += 1000;
        panel.Tick();

        CollectionAssert.AreEqual(new[] { "Melee Infantry", "Archer", "No role" }, panel.Attackers.RoleRows.Select(r => r.Name).ToArray(), "a role that arrives late stands above No role");
        CollectionAssert.AreEqual(new[] { "Light", "Heavy" }, panel.Attackers.WeightRows.Select(r => r.Name).ToArray(), "a weight that arrives late takes its place");

        options.EnableTroopRoles = false;
        Assert.IsFalse(panel.IsAvailable);
        panel.Toggle();
        Assert.IsFalse(panel.IsOpen, "the report never stays over the board");
        panel.Toggle();
        Assert.IsFalse(panel.IsOpen, "and it does not open with the roles off");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Panel_WithoutMissionOrUses_HidesEffectsAndShowsBlankUses()
    {
        var settings = new TroopRoleSettingsProvider(new TaomSettings { EnableTroopRoles = true });
        var resolver = Resolver(new TroopRolesConfig());
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), settings);
        var runtime = new TroopRoleRuntime(resolver, new TroopRoleService(), settings, Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        var panel = new RoleReportPanel(
            () => true,
            () => false,
            () => true,
            into => into.Add(new ReportTroop(1, "Guard", true, TroopRoleFunction.Line, TroopRoleWeight.Heavy, false, 10, 5, 0, 0, 0)),
            settings,
            describer,
            runtime);

        panel.Toggle();

        Assert.IsFalse(panel.Attackers.ShowEffects);
        Assert.IsFalse(panel.Attackers.HasMostUsed);
        Assert.AreEqual("", panel.Attackers.RoleRows[0].UsesText);
        Assert.AreEqual("", panel.Attackers.WeightRows[0].UsesText);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Describer_EffectMarkName_CoversEveryMark_AndModuleStringsHoldAllThirteenReportKeys()
    {
        var describer = new TroopRoleDescriber(Resolver(new TroopRolesConfig()), new TroopRoleService(), new TroopRoleSettingsProvider());
        foreach (EffectMark mark in Enum.GetValues(typeof(EffectMark)))
        {
            var name = describer.EffectMarkName(mark);
            Assert.IsFalse(string.IsNullOrWhiteSpace(name), mark.ToString());
            Assert.IsFalse(name.Contains(":"), mark + " name should be only the label before the colon: " + name);
        }

        var rows = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"))
            .Descendants("string")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("text")!);
        foreach (var id in new[]
        {
            "taom_troop_role_report_roles", "taom_troop_role_report_troops", "taom_troop_role_report_best_role",
            "taom_troop_role_report_best_weight", "taom_troop_role_report_best_troop", "taom_troop_role_report_most_used",
            "taom_troop_role_report_weight", "taom_troop_role_report_no_role", "taom_troop_role_report_uses",
            "taom_troop_role_report_score", "taom_troop_role_report_uses_hint", "taom_troop_role_report_score_hint",
            "taom_troop_role_report_coop_notice",
        })
            Assert.IsTrue(rows.ContainsKey(id), "missing " + id + " in taom_module_strings.xml");
    }
}
