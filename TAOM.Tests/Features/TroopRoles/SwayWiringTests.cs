using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The engine side of morale sway (#1652 slices 5 and 6). The two morale models, the sway runner and the damage hook take an Agent, a Team or a Mission,
// which a test cannot build, so what they read, in what order and with which gate is pinned in source text. The decisions are SwayMathTests',
// SwayWalkerTests', SwayHooksTests' and SwayDamageServiceTests'. Each pin is the cheapest edit that would bring back the defect it names: a morale write
// through the model that cannot tell a loss from a gain, a scan of a team's agents each frame, an agent held across frames, a write that skips the gate.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayWiringTests
{
    private const string RunnerPath = "Main/Features/TroopRoles/Hooks/SwayRunner.cs";
    private const string TickerPath = "Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string SwayHooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Sway.cs";
    private const string MissionEndPath = "Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs";
    private const string CampaignModel = "Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs";
    private const string CustomModel = "Main/Features/CultureDoctrine/Models/TaomCustomBattleMoraleModel.cs";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature);
        Assert.IsTrue(start >= 0, "found " + signature);
        var arrow = source.IndexOf("=>", start);
        var brace = source.IndexOf("{", start);
        var expressionBodied = arrow >= 0 && (brace < 0 || arrow < brace);
        var end = expressionBodied ? source.IndexOf(";", arrow) : source.IndexOf("\n    }", start);
        Assert.IsTrue(end > start, "the end of " + signature);
        return source.Substring(start, end - start);
    }

    [DataTestMethod]
    [DataRow(CampaignModel)]
    [DataRow(CustomModel)]
    public void BothMoraleModels_OverrideThePerDeathMethod_WithOneExpressionOverBase(string path)
    {
        var source = Source(path);

        StringAssert.Contains(source, "public override (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) CalculateMaxMoraleChangeDueToAgentIncapacitated(Agent affectedAgent, AgentState affectedAgentState, Agent affectorAgent, in KillingBlow killingBlow)");
        StringAssert.Contains(source, "TroopRoleHooks.IncapacitatedMorale(base.CalculateMaxMoraleChangeDueToAgentIncapacitated(affectedAgent, affectedAgentState, affectorAgent, in killingBlow), affectedAgent, affectorAgent)");
    }

    [DataTestMethod]
    [DataRow(CampaignModel)]
    [DataRow(CustomModel)]
    public void BothMoraleModels_ScaleTheLossAndTheGainAtTheSeamThatKeepsThemApart_NotInTheOneThatDoesNot(string path)
    {
        var source = Source(path);
        var body = MethodBody(source, "CalculateMaxMoraleChangeDueToAgentIncapacitated(");

        var charBody = MethodBody(source, "override float CalculateMoraleChangeToCharacter(");
        StringAssert.Contains(charBody, "TroopRoleHooks.IsFearless(agent) ? 0f : base.CalculateMoraleChangeToCharacter(agent, maxMoraleChange)",
            "only the fearless gate lives here; sway never touches this seam");
        Assert.IsFalse(charBody.Contains("Sway") || charBody.Contains("_morale"), "sway stays on the per-death seam");
        Assert.IsFalse(Regex.IsMatch(body, @"\b(if|foreach|for|while|switch)\b"), "a model override is one expression (gamemodels.md rule 4)");
        Assert.IsFalse(body.Contains("_morale"), "the sway answers whether or not the Culture Doctrine is on, so it never goes through its service");
    }

    [TestMethod]
    public void TheSwayHook_NamesNoCultureDoctrineType()
    {
        var source = Source(SwayHooksPath);

        Assert.IsFalse(source.Contains("CultureDoctrine"));
        Assert.IsFalse(source.Contains("ICultureMoraleService"));
    }

    [TestMethod]
    public void TheSwayHook_GuardsANullKillerAndReadsAMountsRider_AndReadsTheDyingTeamsIndex()
    {
        var source = Source(SwayHooksPath);
        var body = MethodBody(source, "public static (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) IncapacitatedMorale(");

        StringAssert.Contains(body, "affector != null && affector.IsMount ? affector.RiderAgent?.Character : affector?.Character", "the engine gives a mount's kill to its rider");
        StringAssert.Contains(body, "affected?.Team?.TeamIndex ?? -1");
        StringAssert.Contains(body, "affected?.Character");
    }

    [TestMethod]
    public void TheSwayHook_AnswersTheEnginesTupleUntilTheGateIsOpen_BeforeAnyProfileRead()
    {
        var source = Source(SwayHooksPath);
        var body = MethodBody(source, "internal static (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) IncapacitatedOf(");

        Assert.IsTrue(Regex.IsMatch(body, @"runtime\s*==\s*null\s*\|\|\s*!runtime\.Live"), "the gate");
        Assert.IsTrue(body.IndexOf("runtime.Live") < body.IndexOf("ProfileOf("), "the gate comes before the cache");
        StringAssert.Contains(body, "Board.RatioOf(");
    }

    [TestMethod]
    public void TheRunner_DoesNothingAtAllWithoutASwayRow_BeforeItReadsTheEngine()
    {
        var source = Source(RunnerPath);
        var body = MethodBody(source, "public void Tick(Mission mission, float now)");

        Assert.IsTrue(body.IndexOf("HasAnySway") >= 0 || source.IndexOf("HasAnySway") >= 0);
        var run = source.IndexOf("private void Run(");
        Assert.IsTrue(source.IndexOf("HasAnySway") < run, "the data check is before the engine reads");
        StringAssert.Contains(body, "_disabled");
    }

    [TestMethod]
    public void TheRunner_WritesThroughTheGateOfAgentsThisPeerOwns_AndSkipsAPanickedOrRetreatingSoldier()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "DreadAgentGate.CanAffect(agent)");
        StringAssert.Contains(source, "IsPanicked");
        StringAssert.Contains(source, "IsRetreating");
        Assert.IsTrue(source.IndexOf("CanAffect(") < source.IndexOf("ChangeMorale("), "the gate precedes every write");
        Assert.AreEqual(2, Regex.Matches(source, @"\.ChangeMorale\(").Count, "one write for the drift and one for the chieftain's shake");
        Assert.IsFalse(source.Contains(".SetMorale(") || Regex.IsMatch(source, @"\.Morale\s*[-+]?="), "no other write");
    }

    [TestMethod]
    public void TheRunner_WalksByIndex_NeverScansATeam_AndNeverHoldsAnAgent()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "ActiveAgents");
        Assert.IsFalse(Regex.IsMatch(source, @"foreach\s*\(\s*(var|Agent)\s+\w+\s+in\b"), "no foreach over a team's agents");
        Assert.IsFalse(source.Contains("AllAgents") || source.Contains("GetNearby") || source.Contains("Mission.Agents"), "no mission-wide walk and no proximity query");
        Assert.IsTrue(Regex.IsMatch(source, @"\(uint\)\s*index\s*>=\s*\(uint\)\s*\w+\.Count"), "the index is checked against the count read in this frame");
        var fields = Regex.Matches(source, @"^\s*(private|internal|public|protected)\s+(?!static|const)[^(=;{]*\bAgent\b[^(=;{]*[;=]", RegexOptions.Multiline).Count;
        Assert.AreEqual(0, fields, "an agent is held for the length of one visit, never across frames (a deleted agent's index is reused)");
    }

    [TestMethod]
    public void TheRunner_PlansWithTheWalkersCap_AndTimesTheFramesThatTouchedASoldier()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "new SwayVisit[SwayWalker.MaxVisitsPerFrame]");
        StringAssert.Contains(source, "_walker.Plan(now, count, _counts, _visits)");
        StringAssert.Contains(source, "Stopwatch.GetTimestamp()");
        StringAssert.Contains(source, "Telemetry.NoteSwayFrame(");
        Assert.IsTrue(source.IndexOf("if (planned == 0)") >= 0 || source.IndexOf("if (n == 0)") >= 0, "a frame with nothing to visit is not timed");
    }

    [TestMethod]
    public void TheRunner_StartsTheChieftainPassOnlyWhenTheDataHasALeaderLoss_AndRecordsTheFallOnce()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "Board.IsLeaderDead(");
        StringAssert.Contains(source, "Board.RecordFall(");
        StringAssert.Contains(source, "HasAnyLeaderLoss");
        StringAssert.Contains(source, "_walker.StartLeaderPass(");
        Assert.IsTrue(source.IndexOf("RecordFall(") < source.IndexOf("StartLeaderPass("), "the rage clock starts before the pass is queued");
        Assert.IsTrue(source.IndexOf("HasAnyLeaderLoss") < source.IndexOf("StartLeaderPass("), "no pass for data that names no leader loss");
        StringAssert.Contains(source, "Service.FearFactor(");
        Assert.IsFalse(source.Contains("TroopRoleHooks.FearFactor"), "that hook counts a dread target: the chieftain's shake is not one");
    }

    [TestMethod]
    public void TheRunner_NamesNoCultureDoctrineType_AndNoNativeMoraleModel()
    {
        var source = Source(RunnerPath);

        Assert.IsFalse(source.Contains("CultureDoctrine") || source.Contains("ICultureMoraleService"));
        Assert.IsFalse(source.Contains("CalculateMoraleChangeToCharacter"), "the dread pulse calls it because its number has no sign; a drift is signed and needs no model");
    }

    [TestMethod]
    public void TheRunner_ReadsTheBoardRowOnce_ForTheSoldiersOwnTeam_AndAppliesTheFloorAndTheDataCeilingThroughTheMath()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "Board.Read(");
        StringAssert.Contains(source, "SwayMath.Drift(");
        StringAssert.Contains(source, "SwayMath.Apply(");
        StringAssert.Contains(source, "SwayMath.Shake(");
        StringAssert.Contains(source, "Resolver.DriftCeiling");
        Assert.IsFalse(source.Contains("InitialMorale"), "the rise stops at the data's ceiling, not at the soldier's own start (a winner could otherwise only restore what he lost)");
    }

    [TestMethod]
    public void TheRunner_StandsDownAfterAThrow_WithOneLogLine()
    {
        var source = Source(RunnerPath);

        Assert.IsTrue(Regex.IsMatch(source, @"catch\s*\(\s*Exception\s+ex\s*\)\s*\{\s*_disabled\s*=\s*true;"), "a throw ends the sway for the mission");
        StringAssert.Contains(source, "LogError(");
    }

    [TestMethod]
    public void TheTicker_RunsTheSwayFirstOnEveryFrame_BeforeItsOwnTwoHertzGate()
    {
        var source = Source(TickerPath);
        var tick = MethodBody(source, "public void Tick(Mission mission, float now)");

        StringAssert.Contains(source, "new SwayRunner(runtime)");
        Assert.IsTrue(tick.IndexOf("_sway.Tick(mission, now)") >= 0 && tick.IndexOf("_sway.Tick(mission, now)") < tick.IndexOf("now < _next"),
            "the drift is a per-frame walk under its own cap, not a 2 Hz job");
    }

    [TestMethod]
    public void TheMissionLogic_GainsNoLine_AllTheNewWorkIsInHelpers()
    {
        var source = Source(LogicPath);

        Assert.IsFalse(source.Contains("Sway"), "the logic sits at the entry point gate: the ticker calls the runner");
    }

    [TestMethod]
    public void TheDamageHook_ReadsTheRageOnlyForAProfileWhoseCultureRages_AndOnlyForAMeleeBlow()
    {
        var source = Source(HooksPath);
        var start = source.IndexOf("public static float ScaleDamage(");
        var body = source.Substring(start, source.IndexOf("public static bool? ChargeKnockdown(", start) - start);
        var sway = Source(SwayHooksPath);

        StringAssert.Contains(body, "RageOf(");
        StringAssert.Contains(body, "attackerProfile.Sway");
        StringAssert.Contains(body, "damage, out applied, rage, auraMelee, auraCharge, bane, mountWeak)");
        Assert.IsTrue(body.Contains("Service.ScaleDamage(attacker, victim, in blow, damage, out applied, rage, auraMelee, auraCharge, bane, mountWeak)"), "a profile with no rage and no rule takes the earlier path, with no rage to add");
        var rageOf = MethodBody(sway, "private static float RageOf(");
        Assert.IsTrue(rageOf.IndexOf("HasRage") >= 0 && rageOf.IndexOf("HasRage") < rageOf.IndexOf("RagePercentOf("), "the flag test comes first");
        StringAssert.Contains(rageOf, "collision.IsMissile");
        StringAssert.Contains(sway, "AttackerFormation?.Team");
    }

    [TestMethod]
    public void TheDamageHook_ReadsTheClockFromTheBoard_NeverFromTheEngine()
    {
        var source = Source(SwayHooksPath);
        var body = MethodBody(source, "internal static float RagePercentOf(");

        StringAssert.Contains(body, "Board.FellAt(");
        StringAssert.Contains(body, "Board.Now");
        Assert.IsFalse(body.Contains("Mission."), "a damage thread reads two volatile floats, not the mission");
    }

    [TestMethod]
    public void TheMissionEnd_ReadsWhetherTheDataHasASwayRow()
    {
        var source = Source(MissionEndPath);

        StringAssert.Contains(source, "snapshot.SwayConfigured = runtime.Resolver.HasAnySway");
    }

    [TestMethod]
    public void NoSwayCode_NamesACultureTroopOrRaceId()
    {
        var files = new[] { RunnerPath, SwayHooksPath, "Main/Features/TroopRoles/SwayConfigReader.cs", "Main/Features/TroopRoles/Domain/SwayMath.cs", "Main/Features/TroopRoles/Domain/SwayWalker.cs", "Main/Features/TroopRoles/Domain/SwayTrait.cs" };

        foreach (var file in files)
            Assert.IsFalse(Regex.IsMatch(Source(file), "\"(gundabad|orc|uruk|goblin|rohan|gondor|elves?|dwarves|isengard|mordor|empire|battania)[\\w]*\""), file);
        Assert.AreEqual(6, files.Count(f => Source(f).Length > 0));
    }

    [TestMethod]
    public void TheVisit_ReadsTheSoldierThroughTheGuard_BecauseTheListCanShrinkOffTheMainThread()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "var agent = SoldierAt(team.ActiveAgents, visit.Index);");
        StringAssert.Contains(source, "catch (ArgumentOutOfRangeException)");
        Assert.AreEqual(1, Regex.Matches(source, @"list\[index\]").Count, "one read of the list, inside the guard");
    }
}
