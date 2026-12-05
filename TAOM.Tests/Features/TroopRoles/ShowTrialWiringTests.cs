using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// Source-text wiring gates for roles_show: the launcher uses HeroFor, the host reads the effects as the bar does, turns the camera that the player sees and marks every agent write, and the driver gives the hero back after a failure.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShowTrialWiringTests
{
    private const string LauncherPath = "Client/Features/SeatOfSeeing/Trial/CommandTrialLauncher.cs";
    private const string HostPath = "Client/Features/TroopRoles/Trial/CommandTrialHost.Show.cs";
    private const string ScriptPath = "Client/Features/TroopRoles/Trial/CommandTrialScript.RolesShow.cs";
    private const string RolesScriptPath = "Client/Features/TroopRoles/Trial/CommandTrialScript.Roles.cs";

    [TestMethod]
    public void TheLauncher_UsesHeroForInsteadOfHardcodingStandardHero()
    {
        var launcher = RepoPaths.ReadSource(LauncherPath, stripComments: true);

        StringAssert.Contains(launcher, "SeatTrialRoster.HeroFor(_options.Steps)");
        Assert.IsFalse(launcher.Contains("GetObject<BasicCharacterObject>(SeatTrialRoster.Hero)"));
    }

    [TestMethod]
    public void TheHost_ReadsEffectsThroughTheBarsOwnCall_AndTheFocusFromTheEnginesOwnComponent()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "TroopRoleHooks.EffectsOnPlayer(into)");
        StringAssert.Contains(host, "_mission.GetMissionBehavior<MissionMainAgentController>()");
        StringAssert.Contains(host, "controller?.InteractionComponent?.CurrentFocusedObject as Agent");
        StringAssert.Contains(host, "new HeldEffect[HeldEffect.Kinds]");
        StringAssert.Contains(host, "var focused = FocusedMan(_mission.MainAgent);");
        StringAssert.Contains(host, "(TroopRoleHooks.EffectsOn(focused, _showFocusedEffects) > 0, TroopRoleHooks.FearOn(focused, out _, out _))");
        Assert.IsFalse(Regex.IsMatch(host, @"\.Index\b"), "never key or index on Agent.Index");
    }

    [TestMethod]
    public void TheLook_TurnsTheThirdPersonCamera_FromItsOwnPlace()
    {
        var look = BodyAfter("public void ShowLook(float now, float dt, bool enemiesOnly)");

        StringAssert.Contains(look, "var from = camera.Position;");
        StringAssert.Contains(look, "GetChestGlobalPosition()");
        StringAssert.Contains(look, "ShowTrialRules.ChooseLookTarget(");
        StringAssert.Contains(look, "ShowTrialRules.TurnToward(_screen.CameraBearing, -_screen.CameraElevation, wanted.Yaw, wanted.Pitch, dt)");
        StringAssert.Contains(look, "_adapter.WriteLook(yaw, pitch);");
        Assert.IsFalse(RepoPaths.ReadSource(HostPath, stripComments: true).Contains("CustomLookDir"), "the engine reads it in first person only");
    }

    [TestMethod]
    public void TheHandOver_GoesThroughTheSeatsAdapter_AndTheFlagFollowsIt()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);
        Assert.IsFalse(host.Contains(".Controller ="), "the adapter wakes him from the deployment's pause and cleans up after him");

        var begin = BodyAfter("public string? ShowBeginHeroFight()");
        InOrder(begin, "Hero.BeginFighting()", "return SeatFightRule.Reason(refusal);", "SeatPresence.SetHeroFightsOn(true);");
        var end = BodyAfter("public void ShowEndHeroFight()");
        InOrder(end, "Hero.EndFighting();", "finally", "SeatPresence.SetHeroFightsOn(false);");
    }

    [DataTestMethod]
    [DataRow("public void ShowHealHero(float health)", "ShowHealHero", "hero.Health = health;")]
    [DataRow("public string? ShowBeginHeroFight()", "ShowBeginHeroFight", "Hero.BeginFighting()")]
    [DataRow("public void ShowEndHeroFight()", "ShowEndHeroFight", "Hero.EndFighting();")]
    public void EveryAgentWrite_IsMarkedInItsOwnMethod_BeforeIt(string signature, string name, string write)
    {
        InOrder(BodyAfter(signature), "NoteWrite(\"CommandTrialHost." + name + "\");", write);
    }

    [TestMethod]
    public void TheFootFormation_AsksThePureRules_WithTheEnginesBorder()
    {
        InOrder(BodyAfter("public void ShowEnsureHeroFootFormation()"), "!ShowTrialRules.NeedsFootFormation((int?)hero.Formation?.FormationIndex, (int)FormationClass.NumberOfRegularFormations)",
            "ShowTrialRules.LoneFormation(formations.Select(f => ((int)f.FormationIndex, f.CountOfUnits)).ToList(), (int)FormationClass.NumberOfRegularFormations);", "if (lone >= 0)",
            "NoteWrite(\"CommandTrialHost.ShowEnsureHeroFootFormation\");", "hero.Formation = alone;", "alone.SetControlledByAI(false);", "alone.SetMovementOrder(MovementOrder.MovementOrderCharge);", "return;",
            "ShowTrialRules.LargestFootFormation(", "(int)FormationClass.NumberOfRegularFormations);", "if (best < 0)",
            "NoteWrite(\"CommandTrialHost.ShowEnsureHeroFootFormation\");", "hero.Formation = formations[best];");
    }

    [TestMethod]
    public void TheScript_RegistersTheHandler_AndKeepsEachWriteRightAfterTheMissionTickMarker()
    {
        StringAssert.Contains(RepoPaths.ReadSource(RolesScriptPath, stripComments: true), "into[RolesTrialRows.Show] = s => s.RolesShow();");

        var script = RepoPaths.ReadSource(ScriptPath, stripComments: true);
        var bodyStart = script.IndexOf("IEnumerable<Verdict> RolesShow()", StringComparison.Ordinal);
        var body = script.Substring(bodyStart, script.IndexOf("private ShowSummary WithSoldiersLeft(", StringComparison.Ordinal) - bodyStart);
        var writes = Regex.Matches(body, @"(?:_host\.(?:OpenPanel|ClosePanel|ChargeAll|ShowHealHero|ShowEnsureHeroFootFormation|ShowBeginHeroFight|ShowLook)|EndShowFight)\(");
        var offenders = new List<string>();
        foreach (Match call in writes)
        {
            var yields = Regex.Matches(body.Substring(0, call.Index), @"yield return (?!Verdict\.(?:Failed|Passed)\()([^;]*);");
            if (yields.Count == 0 || yields[yields.Count - 1].Groups[1].Value.Trim() != "Verdict.InMissionTick")
                offenders.Add(call.Value);
        }

        Assert.AreEqual(0, offenders.Count, string.Join(", ", offenders));
        Assert.IsTrue(writes.Count >= 9, "found " + writes.Count);
    }

    [TestMethod]
    public void AFailureAndAnAbort_OweTheHandBack_AndTheMissionTickPaysIt()
    {
        var driver = RepoPaths.ReadSource("Client/Features/SeatOfSeeing/Trial/CommandTrialScript.cs", stripComments: true);
        InOrder(After(driver, "private void ReleaseAfterFailure()"), "_showEndOwed = _showHeroFights;", "private void Report(");
        InOrder(After(driver, "private void Abort(Exception ex)"), "_showEndOwed = _showHeroFights;", "private static string Bit(");
        InOrder(After(driver, "internal void OnMissionTick()"), "if (_showEndOwed)", "EndShowFight();", "if (IsDone)", "private void FinishDeploymentWhenDue()");
    }

    private static string After(string source, string start)
    {
        var at = source.IndexOf(start, StringComparison.Ordinal);
        Assert.IsTrue(at >= 0, start);
        return source.Substring(at);
    }

    private static string BodyAfter(string signature)
    {
        var rest = After(RepoPaths.ReadSource(HostPath, stripComments: true), signature);
        var end = rest.IndexOf("\n    }", StringComparison.Ordinal);
        Assert.IsTrue(end > 0, signature);
        return rest.Substring(0, end);
    }

    private static void InOrder(string source, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var at = source.IndexOf(part, from, StringComparison.Ordinal);
            Assert.IsTrue(at >= 0, part + " is missing or out of order");
            from = at + part.Length;
        }
    }
}
