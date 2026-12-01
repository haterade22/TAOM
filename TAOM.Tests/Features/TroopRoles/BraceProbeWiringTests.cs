using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The brace probe's wiring (#1652 slice 10), pinned in source text where it needs the engine: the claim owner, the component that runs on the AI thread, the logic that owns the
/// probes and the host and script that drive them. The decisions are in the rules tests and the step tests.
/// </summary>
[TestClass]
public class BraceProbeWiringTests
{
    private const string Folder = "Client/Features/TroopRoles/Trial/";
    private const string ClaimsPath = "Main/Adapters/AiInputCallbackClaims.cs";

    private static string Code(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string Logic() => Code(Folder + "BraceProbeLogic.cs");

    private static string Soldiers() => Code(Folder + "BraceProbeSoldiers.cs");

    private static string BodyAfter(string code, string signature)
    {
        var start = code.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "no " + signature);
        var open = code.IndexOf('{', start);
        var depth = 0;
        for (var i = open; i < code.Length; i++)
        {
            if (code[i] == '{')
                depth++;
            else if (code[i] == '}' && --depth == 0)
                return code.Substring(open, i - open + 1);
        }

        Assert.Fail("unbalanced body of " + signature);
        return "";
    }

    // ---- the claim ----

    [TestMethod]
    public void TheProbe_HasItsOwnOwnerBitOfTheSharedAiInputFlag()
    {
        var claims = Code(ClaimsPath);

        StringAssert.Contains(claims, "internal const int MarshalsWord = 1;");
        StringAssert.Contains(claims, "internal const int Stamina = 2;");
        StringAssert.Contains(claims, "internal const int BraceProbe = 4;");
    }

    [TestMethod]
    public void TheLogic_ClaimsAndReleasesOnlyThroughTheClaimsType_UnderItsOwnBit()
    {
        var logic = Soldiers();

        StringAssert.Contains(logic, "AiInputCallbackClaims.Claim(agent, AiInputCallbackClaims.BraceProbe);");
        StringAssert.Contains(logic, "AiInputCallbackClaims.Release(agent, AiInputCallbackClaims.BraceProbe);");
        StringAssert.Contains(logic, "AiInputCallbackClaims.Forget(agent, AiInputCallbackClaims.BraceProbe);");
        StringAssert.Contains(logic, "AiInputCallbackClaims.DropOwner(AiInputCallbackClaims.BraceProbe);");
        Assert.IsFalse(logic.Contains("SetHasOnAiInputSetCallback"), "only AiInputCallbackClaims writes the shared flag");
        Assert.IsFalse(Regex.IsMatch(logic, @"AiInputCallbackClaims\.(MarshalsWord|Stamina)"), "the probe never touches another feature's claim");
    }

    [TestMethod]
    public void TheLogic_GivesEveryClaimBack_OnTheEndOnAFailureAndOnTheMissionsEnd()
    {
        var soldiers = Soldiers();
        var arm = BodyAfter(soldiers, "internal int Arm()");

        StringAssert.Contains(arm, "ReleaseAll()");
        StringAssert.Contains(arm, "throw;");
        StringAssert.Contains(BodyAfter(Logic(), "public override void OnMissionTick(float dt)"), "Soldiers.Disarm();");
        StringAssert.Contains(BodyAfter(Logic(), "public override void OnMissionTick(float dt)"), "if (_releaseRequested)");
        StringAssert.Contains(Logic(), "protected override void OnEndMission() => Soldiers.Abandon();");
        StringAssert.Contains(BodyAfter(soldiers, "internal void Abandon()"), "AiInputCallbackClaims.DropOwner(AiInputCallbackClaims.BraceProbe);");
        StringAssert.Contains(BodyAfter(soldiers, "private void ReleaseAll()"), "AiInputCallbackClaims.Release(agent, AiInputCallbackClaims.BraceProbe);");
    }

    [TestMethod]
    public void TheLogic_ReleasesAClaimOfAnAgentThatLeft_WithNoEngineCall()
    {
        var release = BodyAfter(Soldiers(), "private void ReleaseAll()");

        StringAssert.Contains(release, "AgentSlotIdentity.IsCurrentOccupant(agent)");
        Assert.IsTrue(release.IndexOf("Forget(", System.StringComparison.Ordinal) > release.IndexOf("IsCurrentOccupant", System.StringComparison.Ordinal));
    }

    // ---- the component, on the engine's AI thread ----

    [TestMethod]
    public void TheComponent_AnswersFromItsOwnFieldsAndTheRules_AndReadsNoAgent()
    {
        var component = Code(Folder + "BraceProbeInputComponent.cs");
        var callback = BodyAfter(component, "public override void OnAIInputSet(");

        StringAssert.Contains(callback, "BraceProbeInputRules.Apply(");
        StringAssert.Contains(callback, "_toggleCount");
        StringAssert.Contains(callback, "inputVector = Vec2.Zero;");
        Assert.IsFalse(Regex.IsMatch(callback, @"\bAgent\.(?!EventControlFlag|MovementControlFlag)|Equipment|WieldedWeapon|MBItem|GetCurrentActionType"), "the callback runs off the main thread: " + callback);
        StringAssert.Contains(component, "private volatile bool _armed;");
        StringAssert.Contains(component, "private volatile bool _usageIsBrace;");
        StringAssert.Contains(component, "private volatile int _toggleCount;");
        StringAssert.Contains(component, "Environment.TickCount");
    }

    [TestMethod]
    public void TheComponent_IsOnlyAddedByTheLogic_AndTheLogicSetsTheUsageBeforeItIsOnTheAgent()
    {
        var arm = BodyAfter(Soldiers(), "internal int Arm()");

        Assert.IsTrue(arm.IndexOf("component.Arm(", System.StringComparison.Ordinal) < arm.IndexOf("agent.AddComponent(component);", System.StringComparison.Ordinal), "the component knows the usage before the engine can call it");
        Assert.IsTrue(arm.IndexOf("agent.AddComponent(component);", System.StringComparison.Ordinal) < arm.IndexOf("AiInputCallbackClaims.Claim(", System.StringComparison.Ordinal));
        Assert.AreEqual(1, Regex.Matches(string.Join("\n", System.IO.Directory.GetFiles(RepoPaths.RepoPath("Client", "Features", "TroopRoles", "Trial"), "*.cs").Select(f => Code(Folder + System.IO.Path.GetFileName(f)))), @"new BraceProbeInputComponent\(").Count);
    }

    // ---- the engine reads, each the member the brief names ----

    [TestMethod]
    public void TheLogic_ReadsTheFiveFactsFromTheEnginesOwnMembers()
    {
        var read = BodyAfter(Soldiers(), "internal BraceLook Read()");

        StringAssert.Contains(read, "agent.CanPerformBraceCached");
        StringAssert.Contains(read, "agent.IsPassiveUsageConditionsAreMet");
        StringAssert.Contains(read, "agent.GetCurrentActionType(1) == Agent.ActionCodeType.PassiveUsage");
        StringAssert.Contains(read, "agent.GetCurrentActionType(0) == Agent.ActionCodeType.PassiveUsage");
        StringAssert.Contains(BodyAfter(Soldiers(), "private static bool UsageIsBrace(Agent agent)"), "MBItem.GetItemIsPassiveUsage(");
        StringAssert.Contains(BodyAfter(Soldiers(), "private static string? UsageName(Agent agent)"), "agent.WieldedWeapon");
        Assert.IsTrue(Regex.Matches(read, @"AgentSlotIdentity\.IsCurrentOccupant|IsLive\(").Count >= 1, "a held agent passes the slot check before each read");
    }

    [TestMethod]
    public void TheBlowCount_IsAMissionLogicsHit_AndTheMountHitsAreThePassiveOnes()
    {
        var hit = BodyAfter(Soldiers(), "internal void OnBlow(");

        StringAssert.Contains(Logic(), ": MissionLogic");
        StringAssert.Contains(Logic(), "Soldiers.OnBlow(affectedAgent, affectorAgent);");
        StringAssert.Contains(Logic(), "public override void OnAgentHit(");
        StringAssert.Contains(hit, "affectorAgent.IsDoingPassiveAttack");
        StringAssert.Contains(hit, "Interlocked.Increment(");
        StringAssert.Contains(hit, "IsEnemyOf(");
        StringAssert.Contains(hit, ".IsMount");
        StringAssert.Contains(hit, ".HasMount");
    }

    // ---- the host ----

    [TestMethod]
    public void ThePreRead_ComesBeforeTheComponentIsOnAnyAgent_AndTheUsageRefreshRunsEveryMissionTick()
    {
        var handler = Code(Folder + "CommandTrialScript.Brace.cs");
        Assert.IsTrue(handler.IndexOf("_host.BraceReadBeforeArm(", System.StringComparison.Ordinal) < handler.IndexOf("_host.BraceArm(", System.StringComparison.Ordinal), "the pre read is the first look at the armed moment");
        StringAssert.Contains(BodyAfter(Soldiers(), "internal BracePre ReadBeforeArm()"), "UsageIsBrace(agent)");
        StringAssert.Contains(BodyAfter(Soldiers(), "internal BracePre ReadBeforeArm()"), "agent.IsPassiveUsageConditionsAreMet");
        Assert.IsFalse(BodyAfter(Soldiers(), "internal BracePre ReadBeforeArm()").Contains("AddComponent"), "no component yet");
        StringAssert.Contains(BodyAfter(Logic(), "public override void OnMissionTick(float dt)"), "Soldiers.RefreshUsage();");
        StringAssert.Contains(BodyAfter(Soldiers(), "internal void RefreshUsage()"), "component.NoteUsage(");
        StringAssert.Contains(BodyAfter(Soldiers(), "internal BraceLook Read()"), "DistinctNames(names)");
    }

    [TestMethod]
    public void TheHost_EveryWriterNotesItsThreadSite_AndTheLineHoldsWithNoCharge()
    {
        var host = Code(Folder + "CommandTrialHost.Brace.cs");

        foreach (var writer in new[] { "BraceHoldLine", "BraceArm", "BraceDisarm" })
            StringAssert.Contains(BodyAfter(host, "public " + (writer == "BraceArm" ? "int " : "void ") + writer + "("), "NoteWrite(\"CommandTrialHost." + writer + "\");");
        var hold = BodyAfter(host, "public void BraceHoldLine()");
        StringAssert.Contains(hold, "MovementOrder.MovementOrderStop");
        StringAssert.Contains(hold, "ArrangementOrder.ArrangementOrderLine");
        StringAssert.Contains(hold, "FacingOrder.FacingOrderLookAtEnemy");
        Assert.IsFalse(hold.Contains("MovementOrderCharge"), "the line holds");
    }

    [TestMethod]
    public void TheHostsReleaseLater_WritesNoAgent_ItOnlyAsksTheLogicsTick()
    {
        var host = Code(Folder + "CommandTrialHost.Brace.cs");
        var later = BodyAfter(host, "public void BraceReleaseLater()");

        StringAssert.Contains(later, "_braceLogic?.RequestRelease();");
        Assert.IsFalse(Regex.IsMatch(later, @"AiInputCallbackClaims|RemoveComponent|SetMovementOrder"), later);
    }

    // ---- the script ----

    [TestMethod]
    public void TheScript_GivesTheClaimsBack_OnEveryFailurePath()
    {
        var script = Code("Client/Features/SeatOfSeeing/Trial/CommandTrialScript.cs");

        StringAssert.Contains(BodyAfter(script, "private void ReleaseAfterFailure()"), "_host.BraceReleaseLater();");
        StringAssert.Contains(BodyAfter(script, "private void Abort(Exception ex)"), "_host.BraceReleaseLater();");
    }

    [TestMethod]
    public void TheHandler_LogsEachLookAtInfo_ReadsOnlyAfterTheMissionTickMarker_AndIsRegistered()
    {
        var handler = Code(Folder + "CommandTrialScript.Brace.cs");
        var roles = Code(Folder + "CommandTrialScript.Roles.cs");

        StringAssert.Contains(handler, "_logger.LogInfo(BraceProbeTrialRules.LogLine(");
        StringAssert.Contains(roles, "into[RolesTrialRows.BraceProbe] = s => s.BraceProbe();");
        StringAssert.Contains(roles, "into[RolesTrialRows.BraceProbeSpear] = s => s.BraceProbe();");
        Assert.AreEqual(1, Regex.Matches(handler, @"IEnumerable<Verdict> BraceProbe\(").Count, "the spear step shares the handler, it is not a copy");
        foreach (var call in new[] { "_host.BraceHoldLine(", "_host.BraceChooseProbes(", "_host.BraceNearestRider(", "_host.BraceReadBeforeArm(", "_host.BraceArm(", "_host.BraceRead(", "_host.BraceDisarm(" })
        {
            foreach (var index in Enumerable.Range(0, handler.Length).Where(i => string.CompareOrdinal(handler, i, call, 0, call.Length) == 0))
            {
                var yields = Regex.Matches(handler.Substring(0, index), @"yield return (?!Verdict\.(?:Failed|Passed)\()([^;]*);");
                Assert.IsTrue(yields.Count > 0 && yields[yields.Count - 1].Groups[1].Value.Trim() == "Verdict.InMissionTick", call + " follows the mission tick marker");
            }
        }
    }

    [TestMethod]
    public void TheRun_LeavesTheRolesSwitchToTheRolesRows_BecauseTheProbeIsOneOfThem()
    {
        var run = Code("Client/Features/SeatOfSeeing/Trial/CommandTrialRun.cs");

        StringAssert.Contains(run, "TroopRoleSettingsProvider.TrialOn = RolesTrialRows.NamedIn(options.Steps) && !TroopRoleSettingsProvider.TrialOff;");
    }
}
