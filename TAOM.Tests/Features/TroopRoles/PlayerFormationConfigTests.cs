using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;

// The playerFormations block of troop_roles.json: which formation each function of the player's own troops forms up in
// (docs/features/troop-roles.md, "Formations by role"). An entry with an unknown function, a hero function or an unknown
// formation name is skipped with one warning at load, and the rest of the block still loads (config-providers.md).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PlayerFormationConfigTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_PlayerFormations_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig Load(string playerFormationsJson)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"playerFormations\": " + playerFormationsJson + " }");
        return _sut.GetConfig();
    }

    [TestMethod]
    public void Config_NoBlock_IsOffAndEmpty()
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ }");

        var formations = _sut.GetConfig().PlayerFormations;

        Assert.IsFalse(formations.Enabled);
        Assert.AreEqual(0, formations.Field.Count);
        Assert.AreEqual(0, formations.Siege.Count);
    }

    [TestMethod]
    public void Config_ValidBlock_ReadsBothTables()
    {
        var config = Load("{ \"enabled\": true, \"field\": { \"shock\": \"HeavyInfantry\", \"melee_cavalry\": \"cavalry\" }, \"siege\": { \"shock\": \"Infantry\" } }");

        var formations = config.PlayerFormations;

        Assert.IsTrue(formations.Enabled);
        Assert.AreEqual(FormationClass.HeavyInfantry, formations.Field[TroopRoleFunction.Shock]);
        Assert.AreEqual(FormationClass.Cavalry, formations.Field[TroopRoleFunction.MeleeCavalry], "a formation name is case-insensitive, as the doctrine file reads it");
        Assert.AreEqual(FormationClass.Infantry, formations.Siege[TroopRoleFunction.Shock]);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Config_UnknownFormationName_SkipsEntry()
    {
        var config = Load("{ \"enabled\": true, \"field\": { \"shock\": \"Elephants\", \"line\": \"Infantry\" } }");

        Assert.IsFalse(config.PlayerFormations.Field.ContainsKey(TroopRoleFunction.Shock), "the bad entry is dropped");
        Assert.AreEqual(FormationClass.Infantry, config.PlayerFormations.Field[TroopRoleFunction.Line], "the valid entry survives");
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("playerFormations") && s.Contains("shock") && s.Contains("Elephants")));
    }

    [TestMethod]
    public void Config_UnknownFunction_SkipsEntry()
    {
        var config = Load("{ \"enabled\": true, \"siege\": { \"pikeman\": \"Infantry\", \"line\": \"Infantry\" } }");

        Assert.AreEqual(1, config.PlayerFormations.Siege.Count);
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("pikeman") && s.Contains("not a troop function")));
    }

    [DataTestMethod]
    [DataRow("commander")]
    [DataRow("captain")]
    public void Config_HeroFunction_SkipsEntry(string heroFunction)
    {
        var config = Load("{ \"enabled\": true, \"field\": { \"" + heroFunction + "\": \"Infantry\" } }");

        Assert.AreEqual(0, config.PlayerFormations.Field.Count, "a hero never takes a slot, so a hero row would be dead data");
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Config_NonStringFormation_SkipsEntry()
    {
        var config = Load("{ \"enabled\": true, \"field\": { \"line\": 3 } }");

        Assert.AreEqual(0, config.PlayerFormations.Field.Count, "no integer reaches a FormationClass: 4 is both Skirmisher and the count of default formations");
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Config_UnknownMember_SkipsTheWholeBlock()
    {
        var config = Load("{ \"enabled\": true, \"feild\": { \"line\": \"Infantry\" }, \"field\": { \"line\": \"Infantry\" } }");

        Assert.IsFalse(config.PlayerFormations.Enabled, "a block with a typo'd member is not trusted half-way");
        Assert.AreEqual(0, config.PlayerFormations.Field.Count);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Config_BlockIsNotAnObject_SkipsTheWholeBlock()
    {
        var config = Load("[ 1, 2 ]");

        Assert.IsFalse(config.PlayerFormations.Enabled);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void Config_EnabledFalse_StillReadsTheTables()
    {
        var config = Load("{ \"enabled\": false, \"field\": { \"line\": \"Infantry\" } }");

        Assert.IsFalse(config.PlayerFormations.Enabled);
        Assert.AreEqual(1, config.PlayerFormations.Field.Count);
    }

    private static TroopRolesConfig Shipped()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();
        var config = new TroopRolesConfigProvider(pathService, logger).GetConfig();
        logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("playerFormations")));
        return config;
    }

    [TestMethod]
    public void ShippedConfig_EveryFunctionHasAFieldAndSiegeSlot()
    {
        var formations = Shipped().PlayerFormations;
        var troopFunctions = Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>()
            .Where(f => f != TroopRoleFunction.Commander && f != TroopRoleFunction.Captain && f != TroopRoleFunction.Beast && f != TroopRoleFunction.BeastRider)
            .ToList();
        Assert.IsFalse(formations.Field.ContainsKey(TroopRoleFunction.Beast) || formations.Siege.ContainsKey(TroopRoleFunction.Beast),
            "a beast has no slot row: a troll on foot goes to the infantry, so the engine's own class places it");
        Assert.AreEqual(FormationClass.HeavyCavalry, formations.Field[TroopRoleFunction.BeastRider], "a beast rider has a field row and no siege row");
        Assert.IsFalse(formations.Siege.ContainsKey(TroopRoleFunction.BeastRider), "in a siege the engine's dismounted class places a creature rider");
        Assert.IsTrue(formations.Enabled, "the shipped block is on");
        Assert.AreEqual(22, troopFunctions.Count, "a function added to the enum needs a slot row: update this count with it");

        var noField = troopFunctions.Where(f => !formations.Field.ContainsKey(f)).ToList();
        var noSiege = troopFunctions.Where(f => !formations.Siege.ContainsKey(f)).ToList();

        Assert.AreEqual(0, noField.Count, "no field slot for: " + string.Join(", ", noField));
        Assert.AreEqual(0, noSiege.Count, "no siege slot for: " + string.Join(", ", noSiege));
    }

    [TestMethod]
    public void ShippedConfig_FieldSlots_FollowThePlanOfTheMountedFormations()
    {
        var field = Shipped().PlayerFormations.Field;

        var expected = new (TroopRoleFunction Function, FormationClass Slot)[]
        {
            (TroopRoleFunction.Charioteer, FormationClass.HeavyCavalry),
            (TroopRoleFunction.Machinery, FormationClass.HeavyCavalry),
            (TroopRoleFunction.BeastRider, FormationClass.HeavyCavalry),
            (TroopRoleFunction.ShockCavalry, FormationClass.Cavalry),
            (TroopRoleFunction.Cataphract, FormationClass.Cavalry),
            (TroopRoleFunction.MeleeCavalry, FormationClass.Cavalry),
            (TroopRoleFunction.Outrider, FormationClass.Cavalry),
            (TroopRoleFunction.MountedSkirmisher, FormationClass.Cavalry),
            (TroopRoleFunction.HorseArcher, FormationClass.HorseArcher),
        };
        foreach (var (function, slot) in expected)
            Assert.AreEqual(slot, field[function], function.ToString());
    }

    [TestMethod]
    public void ShippedConfig_SiegeSlotsNameNoMountedFormation()
    {
        var siege = Shipped().PlayerFormations.Siege;

        var mounted = siege.Where(p => p.Value == FormationClass.Cavalry || p.Value == FormationClass.HorseArcher
                                       || p.Value == FormationClass.LightCavalry || p.Value == FormationClass.HeavyCavalry).ToList();

        Assert.AreEqual(0, mounted.Count, "a siege dismounts every rider (Mission.GetAgentTroopClass), so a mounted slot would stay empty");
    }
}
