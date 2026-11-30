using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CultureDoctrine;
using TAOM.Features.CultureDoctrine.Domain;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;

// A doctrine may route a troop into a formation by its role function, after the troop-id rows (#1649, docs/features/culture-doctrine.md,
// "Role formations"). CultureDoctrine never names Troop Roles: the function arrives as a string from a hook the Troop Roles module sets.

namespace TAOM.Tests.Features.CultureDoctrine;

[TestClass]
public class RoleFormationRoutingTests
{
    private const string ById = "a_troop_row";

    private static FormationRouting Routing() => new FormationRouting(
        new Dictionary<string, FormationClass> { [ById] = FormationClass.HeavyCavalry },
        new Dictionary<string, FormationClass> { ["shock"] = FormationClass.HeavyInfantry, ["berserker"] = FormationClass.HeavyInfantry });

    [TestMethod]
    public void Routing_ByFunction_AfterTroopId()
    {
        var routing = Routing();

        var byId = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, ById, "shock", RoutingScope.Full);
        var byFunction = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, "another_troop", "shock", RoutingScope.Full);
        var neither = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, "another_troop", "line", RoutingScope.Full);

        Assert.AreEqual(FormationClass.HeavyCavalry, byId, "the troop id row wins over the function row");
        Assert.AreEqual(FormationClass.HeavyInfantry, byFunction);
        Assert.AreEqual(FormationClass.Infantry, neither, "a function with no row keeps the engine's class");
    }

    [TestMethod]
    public void Routing_NoRoleFormations_AsToday()
    {
        var routing = new FormationRouting(new Dictionary<string, FormationClass> { [ById] = FormationClass.HeavyCavalry });

        Assert.IsFalse(routing.HasFunctionRoutes);
        foreach (var engine in new[] { FormationClass.Infantry, FormationClass.Ranged, FormationClass.Cavalry })
            foreach (var dismount in new[] { false, true })
                foreach (var id in new[] { ById, "other", null })
                {
                    var today = FormationRoutingRule.Apply(engine, dismount, routing, id);

                    Assert.AreEqual(today, FormationRoutingRule.Apply(engine, dismount, routing, id, "shock", RoutingScope.Full), "a function changes nothing without a function row");
                }
    }

    [TestMethod]
    public void Routing_NullOrEmptyFunction_KeepsTheEngineClass()
    {
        var routing = Routing();

        Assert.AreEqual(FormationClass.Infantry, FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, "x", null, RoutingScope.Full));
        Assert.AreEqual(FormationClass.Infantry, FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, "x", "", RoutingScope.Full));
    }

    [TestMethod]
    public void Routing_PlayerTeamUntouched()
    {
        var routing = Routing();

        var troopIdsOnly = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, "another_troop", "shock", RoutingScope.TroopIdsOnly);
        var idRowStillRoutes = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, ById, "shock", RoutingScope.TroopIdsOnly);
        var none = FormationRoutingRule.Apply(FormationClass.Infantry, false, routing, ById, "shock", RoutingScope.None);

        Assert.AreEqual(FormationClass.Infantry, troopIdsOnly, "the function row never regroups the player's own party");
        Assert.AreEqual(FormationClass.HeavyCavalry, idRowStillRoutes, "a troop id row routes the player's party as it did before this change");
        Assert.AreEqual(FormationClass.Infantry, none, "no scope at all gives the engine's class, which is what the engine's spawn model sees");
    }

    [TestMethod]
    public void Routing_DismountRuleStillAppliesToAFunctionRoutedClass()
    {
        var routing = new FormationRouting(
            new Dictionary<string, FormationClass>(),
            new Dictionary<string, FormationClass> { ["shock_cavalry"] = FormationClass.HeavyCavalry });

        var siege = FormationRoutingRule.Apply(FormationClass.Cavalry, true, routing, "x", "shock_cavalry", RoutingScope.Full);

        Assert.AreEqual(FormationClass.HeavyCavalry.DismountedClass(), siege);
    }

    [TestMethod]
    public void FormationRouting_Classes_CountsTheFunctionRoutedClassesToo()
    {
        var routing = Routing();

        CollectionAssert.AreEquivalent(new[] { FormationClass.HeavyCavalry, FormationClass.HeavyInfantry }, routing.Classes.ToArray());
    }

    [TestMethod]
    public void FormationRouting_OnlyFunctionRows_IsNotEmpty()
    {
        var routing = new FormationRouting(new Dictionary<string, FormationClass>(), new Dictionary<string, FormationClass> { ["shock"] = FormationClass.HeavyInfantry });

        Assert.IsFalse(routing.IsEmpty, "the roster install and the mission's subscription both ask this");
        Assert.IsTrue(routing.HasFunctionRoutes);
        Assert.IsTrue(routing.TryRouteFunction("shock", out var routed));
        Assert.AreEqual(FormationClass.HeavyInfantry, routed);
        Assert.IsFalse(routing.TryRouteFunction("line", out _));
        Assert.IsFalse(routing.TryRouteFunction(null, out _));
    }

    [TestMethod]
    public void FormationRouting_None_HasNoFunctionRows()
    {
        Assert.IsTrue(FormationRouting.None.IsEmpty);
        Assert.IsFalse(FormationRouting.None.HasFunctionRoutes);
    }

    [TestMethod]
    public void Scope_DefaultsToFull_AndEachThreadHasItsOwn()
    {
        Assert.AreEqual(RoutingScope.Full, FormationRoutingHooks.Scope);
        FormationRoutingHooks.Scope = RoutingScope.None;
        try
        {
            var other = (RoutingScope?)null;
            var thread = new Thread(() => other = FormationRoutingHooks.Scope);
            thread.Start();
            thread.Join();

            Assert.AreEqual(RoutingScope.Full, other, "a spawn on another thread is not narrowed by this thread's scope");
        }
        finally
        {
            FormationRoutingHooks.Scope = RoutingScope.Full;
        }
    }

    // ---- the doctrine file ----

    private string _tempDir = null!;
    private IModLogger _logger = null!;
    private CultureDoctrineConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_RoleFormations_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "culture_doctrine"));
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new CultureDoctrineConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private FormationRouting Load(string roleFormationsJson)
    {
        var json = "{ \"enabled\": true, \"doctrines\": { \"default\": { \"tactics\": [ { \"id\": \"Charge\" } ] }, "
                   + "\"some_culture\": { \"tactics\": [], \"roleFormations\": " + roleFormationsJson + " } } }";
        File.WriteAllText(Path.Combine(_tempDir, "culture_doctrine", "culture_doctrines.json"), json);
        return _sut.GetCatalog().Resolve("some_culture").Formations;
    }

    [TestMethod]
    public void Config_RoleFormations_AreReadAndFlagTheCatalog()
    {
        var routing = Load("{ \"shock\": \"HeavyInfantry\", \"berserker\": \"heavyinfantry\" }");

        Assert.IsTrue(routing.TryRouteFunction("shock", out var shock));
        Assert.AreEqual(FormationClass.HeavyInfantry, shock);
        Assert.IsTrue(routing.TryRouteFunction("berserker", out var berserker));
        Assert.AreEqual(FormationClass.HeavyInfantry, berserker, "a formation name is case-insensitive, as in formations");
        Assert.IsTrue(_sut.GetCatalog().HasFormationRouting, "the mission subscribes the troop-class override only when some doctrine routes");
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(m => m.Contains("roleFormations")));
    }

    [TestMethod]
    public void Config_BadRoleFormation_Rejected()
    {
        var routing = Load("{ \"shock\": \"Elephants\", \"berserker\": \"HeavyInfantry\" }");

        Assert.IsFalse(routing.TryRouteFunction("shock", out _), "the bad row is dropped");
        Assert.IsTrue(routing.TryRouteFunction("berserker", out _), "the valid row survives");
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("roleFormations['shock']") && m.Contains("Elephants")));
    }

    [TestMethod]
    public void Config_RoleFormationWithAnEmptyFunction_Rejected()
    {
        var routing = Load("{ \" \": \"HeavyInfantry\" }");

        Assert.IsTrue(routing.IsEmpty);
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("roleFormations") && m.Contains("empty function")));
    }

    [TestMethod]
    public void Config_RoleFormationsNull_IsNoRouting()
    {
        var routing = Load("null");

        Assert.IsTrue(routing.IsEmpty);
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(m => m.Contains("roleFormations")));
    }

    [TestMethod]
    public void Config_RoleFormationFunctionName_IsTrimmed()
    {
        var routing = Load("{ \" shock \": \"HeavyInfantry\" }");

        Assert.IsTrue(routing.TryRouteFunction("shock", out _), "an author's stray space is trimmed, as a troop id is");
    }

    // ---- the shipped doctrine file ----

    private static JObject Shipped() =>
        JObject.Parse(File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "culture_doctrine", "culture_doctrines.json")));

    [TestMethod]
    public void ShippedDoctrines_OnlyGundabadRowsHaveRoleFormations()
    {
        var doctrines = (JObject)Shipped()["doctrines"]!;

        var withRoleFormations = doctrines.Properties()
            .Where(p => p.Value is JObject row && row["roleFormations"] != null)
            .Select(p => p.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(new[] { "gundabad", "gundabad_raiders" }, withRoleFormations);
        foreach (var name in withRoleFormations)
        {
            var row = (JObject)doctrines[name]!["roleFormations"]!;
            CollectionAssert.AreEquivalent(new[] { "shock", "berserker" }, row.Properties().Select(p => p.Name).ToArray(), name);
            Assert.AreEqual("HeavyInfantry", (string?)row["shock"], name);
            Assert.AreEqual("HeavyInfantry", (string?)row["berserker"], name);
        }
    }

    [TestMethod]
    public void ShippedDoctrines_RoleFormationFunctions_AreRealTroopFunctions()
    {
        var doctrines = (JObject)Shipped()["doctrines"]!;

        var unknown = doctrines.Properties()
            .Where(p => p.Value is JObject row && row["roleFormations"] is JObject)
            .SelectMany(p => ((JObject)p.Value["roleFormations"]!).Properties().Select(f => f.Name))
            .Where(name => !TroopRoleNames.TryFunction(name, out _))
            .ToArray();

        Assert.AreEqual(0, unknown.Length, "a function nothing resolves routes nobody: " + string.Join(", ", unknown));
    }

    [TestMethod]
    public void ShippedDoctrines_LoadWithoutAWarning_AndGundabadRoutesItsShockTroops()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();

        var catalog = new CultureDoctrineConfigProvider(pathService, logger).GetCatalog();

        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        Assert.IsTrue(catalog.Resolve("gundabad").Formations.TryRouteFunction("shock", out var shock));
        Assert.AreEqual(FormationClass.HeavyInfantry, shock);
        Assert.IsFalse(catalog.Resolve("mordor").Formations.HasFunctionRoutes, "a doctrine that does not ask is untouched");
    }
}
