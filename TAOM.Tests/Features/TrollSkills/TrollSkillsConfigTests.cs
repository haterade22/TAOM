using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TrollSkills;

namespace TAOM.Tests.Features.TrollSkills;

// The validating loader of troll_skills_config.json, the MCM-over-JSON merge, and the file shipped to players.
[TestClass]
public class TrollSkillsConfigTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\.."));

    private string _tempDir = null!;
    private IPathService _pathService = null!;
    private IModLogger _logger = null!;
    private TrollSkillsConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TrollSkills_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "troll_skills"));
        _pathService = Substitute.For<IPathService>();
        _pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TrollSkillsConfigProvider(_pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void WriteConfig(string json) => File.WriteAllText(Path.Combine(_tempDir, "troll_skills", "troll_skills_config.json"), json);

    // ---- the loader ----

    [TestMethod]
    public void MissingFile_GivesTheDefaults_AndWarns()
    {
        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(3f, c.Stomp.Radius, 0.0001f);
        Assert.AreEqual("act_troll_roar", c.Roar.Action);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void AFileThatDoesNotParse_GivesTheDefaults_AndLogsAnError()
    {
        WriteConfig("{ not json");

        Assert.AreEqual(60f, _sut.GetConfig().Roar.CooldownSeconds, 0.0001f);
        _logger.Received().LogError(Arg.Is<string>(s => s.Contains("Failed to parse")));
    }

    [TestMethod]
    public void AValidFile_RoundTrips_AndAListReplacesTheCompiledOne()
    {
        WriteConfig(@"{ ""enabled"": false, ""monsterIds"": [""hill_troll""], ""sharedCooldownSeconds"": 9,
            ""stomp"": { ""enabled"": false, ""impactProgress"": 0.5, ""radius"": 4, ""forwardOffset"": 1, ""damage"": 12, ""knockDown"": false, ""maxTargets"": 3 },
            ""roar"": { ""action"": ""act_troll_roar_2"", ""cooldownSeconds"": 90, ""fearMorale"": 10, ""staggerDamage"": 0 },
            ""slamLeft"": { ""action"": ""act_x"", ""sideOffset"": -1.5, ""damage"": 0 },
            ""ai"": { ""enabled"": false, ""slamMinEnemies"": 3 } }");

        var c = _sut.GetConfig();

        Assert.IsFalse(c.Enabled);
        CollectionAssert.AreEqual(new[] { "hill_troll" }, c.MonsterIds);
        Assert.AreEqual(9f, c.SharedCooldownSeconds, 0.0001f);
        Assert.IsFalse(c.Stomp.Enabled || c.Stomp.KnockDown);
        Assert.AreEqual(0.5f, c.Stomp.ImpactProgress, 0.0001f);
        Assert.AreEqual(12, c.Stomp.Damage);
        Assert.AreEqual(3, c.Stomp.MaxTargets);
        Assert.AreEqual("act_troll_roar_2", c.Roar.Action);
        Assert.AreEqual(0, c.Roar.StaggerDamage);
        Assert.AreEqual("act_x", c.SlamLeft.Action);
        Assert.AreEqual(-1.5f, c.SlamLeft.SideOffset, 0.0001f);
        Assert.AreEqual(3, c.Ai.SlamMinEnemies);
        Assert.AreEqual("act_troll_ground_slam_overhead", c.SlamOverhead.Action, "a section the file leaves out keeps its defaults");
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(@"""stomp"": { ""impactProgress"": 0 }", "stomp.impactProgress")]
    [DataRow(@"""stomp"": { ""impactProgress"": 1 }", "stomp.impactProgress")]
    [DataRow(@"""stomp"": { ""radius"": NaN }", "stomp.radius")]
    [DataRow(@"""stomp"": { ""radius"": 11 }", "stomp.radius")]
    [DataRow(@"""stomp"": { ""damage"": -1 }", "stomp.damage")]
    [DataRow(@"""stomp"": { ""action"": ""kick me"" }", "stomp.action")]
    [DataRow(@"""stomp"": { ""maxTargets"": -1 }", "stomp.maxTargets")]
    [DataRow(@"""roar"": { ""cooldownSeconds"": 1 }", "roar.cooldownSeconds")]
    [DataRow(@"""roar"": { ""fearMorale"": 101 }", "roar.fearMorale")]
    [DataRow(@"""roar"": { ""radius"": Infinity }", "roar.radius")]
    [DataRow(@"""roar"": { ""action"": ""Act Roar"" }", "roar.action")]
    [DataRow(@"""roar"": { ""action"": null }", "roar.action")]
    [DataRow(@"""slamOverhead"": { ""action"": ""troll_slam"" }", "slamOverhead.action")]
    [DataRow(@"""slamLeft"": { ""sideOffset"": 9 }", "slamLeft.sideOffset")]
    [DataRow(@"""slamRight"": { ""damage"": 501 }", "slamRight.damage")]
    [DataRow(@"""slamRight"": { ""impactProgress"": -0.1 }", "slamRight.impactProgress")]
    [DataRow(@"""ai"": { ""decisionIntervalSeconds"": 0 }", "ai.decisionIntervalSeconds")]
    [DataRow(@"""ai"": { ""slamMinEnemies"": 0 }", "ai.slamMinEnemies")]
    [DataRow(@"""sharedCooldownSeconds"": -1", "sharedCooldownSeconds")]
    [DataRow(@"""verticalReachMeters"": 0", "verticalReachMeters")]
    public void AValueOutsideItsRange_RevertsToItsDefault_AndWarns(string fragment, string field)
    {
        WriteConfig("{ " + fragment + " }");

        var c = _sut.GetConfig();
        var d = new TrollSkillsConfig();

        Assert.AreEqual(d.Stomp.ImpactProgress, c.Stomp.ImpactProgress, 0.0001f);
        Assert.AreEqual(d.Stomp.Radius, c.Stomp.Radius, 0.0001f);
        Assert.AreEqual(d.Stomp.Damage, c.Stomp.Damage);
        Assert.AreEqual(d.Stomp.MaxTargets, c.Stomp.MaxTargets);
        Assert.AreEqual(d.Stomp.Action, c.Stomp.Action);
        Assert.AreEqual(d.Roar.CooldownSeconds, c.Roar.CooldownSeconds, 0.0001f);
        Assert.AreEqual(d.Roar.FearMorale, c.Roar.FearMorale, 0.0001f);
        Assert.AreEqual(d.Roar.Radius, c.Roar.Radius, 0.0001f);
        Assert.AreEqual(d.Roar.Action, c.Roar.Action);
        Assert.AreEqual(d.SlamOverhead.Action, c.SlamOverhead.Action);
        Assert.AreEqual(d.SlamLeft.SideOffset, c.SlamLeft.SideOffset, 0.0001f);
        Assert.AreEqual(d.SlamRight.Damage, c.SlamRight.Damage);
        Assert.AreEqual(d.SlamRight.ImpactProgress, c.SlamRight.ImpactProgress, 0.0001f);
        Assert.AreEqual(d.Ai.DecisionIntervalSeconds, c.Ai.DecisionIntervalSeconds, 0.0001f);
        Assert.AreEqual(d.Ai.SlamMinEnemies, c.Ai.SlamMinEnemies);
        Assert.AreEqual(d.SharedCooldownSeconds, c.SharedCooldownSeconds, 0.0001f);
        Assert.AreEqual(d.VerticalReachMeters, c.VerticalReachMeters, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(field)));
    }

    [TestMethod]
    public void ANullSection_OrList_RevertsToItsDefaults_AndAnEmptyIdIsDropped()
    {
        WriteConfig(@"{ ""stomp"": null, ""roar"": null, ""slamLeft"": null, ""ai"": null, ""knockdownImmuneMonsterIds"": null, ""monsterIds"": [""cave_troll"", "" "", null] }");

        var c = _sut.GetConfig();

        Assert.AreEqual(3f, c.Stomp.Radius, 0.0001f);
        Assert.AreEqual("act_troll_roar", c.Roar.Action);
        Assert.AreEqual("act_troll_ground_slam_left", c.SlamLeft.Action);
        Assert.AreEqual(2, c.Ai.SlamMinEnemies);
        Assert.AreEqual(6, c.KnockdownImmuneMonsterIds.Count);
        CollectionAssert.AreEqual(new[] { "cave_troll" }, c.MonsterIds);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("stomp section is null")));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("monsterIds has an empty entry")));
    }

    // ---- MCM over JSON ----

    private static TrollSkillsSettingsProvider Settings(TrollSkillsConfig config, TaomSettings? mcm)
    {
        var provider = Substitute.For<ITrollSkillsConfigProvider>();
        provider.GetConfig().Returns(config);
        return mcm == null ? new TrollSkillsSettingsProvider(provider) : new TrollSkillsSettingsProvider(provider, mcm);
    }

    [TestMethod]
    public void WithoutMcm_TheJsonAnswers()
    {
        Assert.IsTrue(Settings(new TrollSkillsConfig(), null).SkillsEnabled);
        Assert.IsTrue(Settings(new TrollSkillsConfig(), null).StompEnabled);
        Assert.IsFalse(Settings(new TrollSkillsConfig { Enabled = false }, null).SkillsEnabled);
        Assert.IsFalse(Settings(new TrollSkillsConfig { Enabled = false }, null).StompEnabled);
    }

    [TestMethod]
    public void WithMcm_TheTwoTogglesDecide_AndALiveEditApplies()
    {
        var mcm = new TaomSettings();
        var sut = Settings(new TrollSkillsConfig { Enabled = false }, mcm);

        Assert.IsTrue(sut.SkillsEnabled && sut.StompEnabled, "MCM wins over the JSON's enabled");
        mcm.EnableTrollSkills = false;
        Assert.IsFalse(sut.SkillsEnabled);
        Assert.IsTrue(sut.StompEnabled, "the stomp has its own toggle");
        mcm.EnableTrollStomp = false;
        Assert.IsFalse(sut.StompEnabled);
    }

    [TestMethod]
    public void TheJsonsOwnStompSwitch_TurnsTheStompOff_WhateverMcmSays()
    {
        var config = new TrollSkillsConfig();
        config.Stomp.Enabled = false;

        Assert.IsFalse(Settings(config, new TaomSettings()).StompEnabled);
    }

    [TestMethod]
    public void McmDefaults_MatchTheCompiledJsonDefaults()
    {
        var mcm = new TaomSettings();
        var json = new TrollSkillsConfig();

        Assert.AreEqual(json.Enabled, mcm.EnableTrollSkills);
        Assert.AreEqual(json.Enabled && json.Stomp.Enabled, mcm.EnableTrollStomp);
    }

    // ---- the shipped file ----

    [TestMethod]
    public void TheShippedFile_MatchesTheCompiledDefaults_WithoutAWarning()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(Path.Combine(RepoRoot, @"Main\_Module\ModuleData"));
        var logger = Substitute.For<IModLogger>();
        var shipped = new TrollSkillsConfigProvider(pathService, logger).GetConfig();
        var compiled = new TrollSkillsConfig();

        Assert.AreEqual(Newtonsoft.Json.JsonConvert.SerializeObject(compiled), Newtonsoft.Json.JsonConvert.SerializeObject(shipped));
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }

    // The user's numbers, 2026-11-23: the stomp reaches about 3 m and floors everyone; the slams' and the stomp's impact marks
    // are the frames measured on the Blender finals over the clips' last frame.
    [TestMethod]
    public void TheShippedNumbers_AreTheMeasuredImpacts_AndTheThreeMetreStomp()
    {
        var c = new TrollSkillsConfig();

        Assert.AreEqual(3f, c.Stomp.Radius, 0.0001f);
        Assert.AreEqual("act_troll_stomp", c.Stomp.Action);
        Assert.IsTrue(c.Stomp.Uninterruptible);
        Assert.IsTrue(c.Stomp.KnockDown);
        Assert.AreEqual(0, c.Stomp.MaxTargets, "every enemy in the ring");
        Assert.AreEqual(44f / 103f, c.Stomp.ImpactProgress, 0.01f);
        Assert.AreEqual(48f / 81f, c.SlamOverhead.ImpactProgress, 0.01f);
        Assert.AreEqual(28f / 66f, c.SlamLeft.ImpactProgress, 0.01f);
        Assert.AreEqual(27f / 75f, c.SlamRight.ImpactProgress, 0.01f);
        Assert.IsTrue(c.SlamLeft.SideOffset < 0f && c.SlamRight.SideOffset > 0f, "the left fist lands left of the troll");
    }
}
