using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The engine side of the mission conditions (#1652, slice 1). The reader takes a Mission and a Scene, which a test cannot
// build, so what it reads and the order the mission logic uses it in are pinned in source text; the decisions themselves are
// MissionConditionRulesTests'. Nothing fails at build time if the reader reads the wrong member or the logic reads the
// conditions after the cache was warmed.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MissionConditionsWiringTests
{
    private const string ReaderPath = "Main/Features/TroopRoles/Hooks/MissionConditionsReader.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs";
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string DescriberPath = "Main/Features/TroopRoles/TroopRoleDescriber.cs";

    [TestMethod]
    public void Reader_ReadsTheSceneTimeOfDay_NotTheEnginesIsDayTime()
    {
        var source = RepoPaths.ReadSource(ReaderPath, stripComments: true);

        StringAssert.Contains(source, "scene.TimeOfDay");
        // Scene.IsDayTime is floor(TimeOfDay) >= 2 and < 22, so 02:00 to 05:59 and 20:00 to 21:59 count as day.
        Assert.IsFalse(source.Contains("IsDayTime"), "the engine's day test counts 20:00 as day (and 02:00 to 06:00 too)");
    }

    [TestMethod]
    public void Reader_ReadsTheThreeWeatherDensities_FromTheScene()
    {
        var source = RepoPaths.ReadSource(ReaderPath, stripComments: true);

        StringAssert.Contains(source, "scene.GetRainDensity()");
        StringAssert.Contains(source, "scene.GetSnowDensity()");
        StringAssert.Contains(source, "scene.GetFog()");
    }

    [TestMethod]
    public void Reader_ReadsSiegeSceneNameAndTerrain_FromTheMission_AndAsksIfTheTerrainIsValidFirst()
    {
        var source = RepoPaths.ReadSource(ReaderPath, stripComments: true);

        StringAssert.Contains(source, "mission.IsSiegeBattle");
        StringAssert.Contains(source, "mission.SceneName");
        StringAssert.Contains(source, "mission.HasValidTerrainType");
        // Mission.TerrainType answers Water for an invalid terrain (Mission.cs:1079-1087): it is read only when the terrain is valid.
        Assert.IsTrue(Regex.IsMatch(source, @"hasValidTerrain\s*\?\s*mission\.TerrainType\s*:"), "TerrainType is read only behind HasValidTerrainType");
    }

    [TestMethod]
    public void Reader_OnlyConvertsTheEnginesValues_TheDecisionsArePure()
    {
        var source = RepoPaths.ReadSource(ReaderPath, stripComments: true);

        StringAssert.Contains(source, "MissionConditionRules.Read(");
        Assert.IsFalse(Regex.IsMatch(source, @"\bif\s*\("), "no decision in the reader: the rules are MissionConditionRules'");
    }

    [TestMethod]
    public void Reader_OnAThrow_LogsAWarningAndAnswersWithAMissionThatReadNothing()
    {
        var source = RepoPaths.ReadSource(ReaderPath, stripComments: true);

        StringAssert.Contains(source, "catch (Exception ex)");
        StringAssert.Contains(source, "logger.LogWarning(");
        StringAssert.Contains(source, "MissionConditionRules.Unread(");
    }

    [TestMethod]
    public void MissionLogic_ReadsAndSetsTheConditions_BeforeTheArmedLineTheWarmLoopAndTheLiveFlag()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        var gate = source.IndexOf("var eligible = mcm && rows && SignatureMissionGate.IsEligible(Mission);");
        var read = source.IndexOf("MissionConditionsReader.Read(Mission, _runtime.Resolver.Conditions, _runtime.Logger)");
        var set = source.IndexOf("_runtime.SetConditions(reading.Conditions);");
        var log = source.IndexOf("_runtime.Logger.LogInfo(reading.ToLogLine());");
        var armed = source.IndexOf("TroopRoleChecks.Armed(");
        var warm = source.IndexOf("foreach (var agent in Mission.AllAgents)");
        var live = source.IndexOf("_runtime.Live = true;");

        Assert.IsTrue(gate >= 0 && read > gate, "read after the gate says it is eligible");
        Assert.IsTrue(set > read && log > set, "set, then the line");
        Assert.IsTrue(armed > log, "the armed line carries the conditions");
        Assert.IsTrue(warm > armed && live > warm, "the cache is warmed under the conditions, and the gate opens last");
        Assert.IsTrue(armed < source.IndexOf("if (!eligible)"), "a closed mission still says why, and reads nothing");
    }

    [TestMethod]
    public void MissionLogic_ReadsTheConditionsOnlyForAnEligibleMission()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        Assert.IsTrue(Regex.IsMatch(source, @"eligible\s*\?\s*MissionConditionsReader\.Read\("), "a closed gate costs no native read");
    }

    [TestMethod]
    public void MissionLogic_PassesTheConditionsToTheArmedLine()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "_runtime.Resolver.RowCount, reading.Conditions);");
    }

    [TestMethod]
    public void Runtime_ResolvesEveryProfileUnderTheMissionsConditions()
    {
        var source = RepoPaths.ReadSource(RuntimePath, stripComments: true);

        StringAssert.Contains(source, "Resolver.ResolveHero(character.StringId, CharacterCulture.IdOf(character), character.Race, _generals.ContainsKey(character), Conditions)");
        StringAssert.Contains(source, "Resolver.Resolve(character.StringId, CharacterCulture.IdOf(character), character.Race, Conditions)");
    }

    [TestMethod]
    public void Runtime_SetConditionsClearsTheCache_AndClearResetsThemToNeutral()
    {
        var source = RepoPaths.ReadSource(RuntimePath, stripComments: true);

        var set = source.Substring(source.IndexOf("public void SetConditions("));
        Assert.IsTrue(set.IndexOf("_cache.Clear();", System.StringComparison.Ordinal) > set.IndexOf("_conditions =", System.StringComparison.Ordinal),
            "the cache is cleared after the new conditions are in place, so no profile built under the old ones outlives the change");
        var clear = source.Substring(source.IndexOf("public void Clear()"));
        Assert.IsTrue(clear.IndexOf("_conditions = ", System.StringComparison.Ordinal) > clear.IndexOf("Live = false;", System.StringComparison.Ordinal));
        StringAssert.Contains(clear, "MissionConditions.Neutral");
    }

    [TestMethod]
    public void Describer_ResolvesWithNeutralConditions_SoThePageShowsTheUnconditionalRole()
    {
        var source = RepoPaths.ReadSource(DescriberPath, stripComments: true);

        StringAssert.Contains(source, "_resolver.ResolveHero(troop.TroopId, troop.CultureId, troop.Race, isCommander: false, MissionConditions.Neutral)");
        StringAssert.Contains(source, "_resolver.Resolve(troop.TroopId, troop.CultureId, troop.Race, MissionConditions.Neutral)");
    }

    [TestMethod]
    public void Hooks_ReadTheBlowsDamageType_OffTheCollisionData()
    {
        var source = RepoPaths.ReadSource(HooksPath, stripComments: true);

        // AttackCollisionData.DamageType is an int of the DamageTypes enum (the decompile: AttackCollisionData.cs:112).
        StringAssert.Contains(source, "damageType: collision.DamageType");
    }

    [TestMethod]
    public void TheConditionsLine_IsWrittenOnce_AtTheGate_NotOnAHotPath()
    {
        Assert.AreEqual(1, Regex.Matches(RepoPaths.ReadSource(LogicPath, stripComments: true), @"ToLogLine\(\)").Count);
        Assert.IsFalse(RepoPaths.ReadSource(HooksPath, stripComments: true).Contains("ToLogLine"));
    }
}
