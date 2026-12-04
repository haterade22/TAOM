using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Features.AgentCapacity;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.LightenTheHost;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;
using TAOM.Features.Stamina;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The field trial's process state (build-spec section 12): the script a mission gets, and every reason it gets none.</summary>
[TestClass]
public class CommandTrialRunTests
{
    private ListLogger _log = null!;
    private CommandTrialWorld _world = null!;
    private int _hostsBuilt;

    [TestInitialize]
    public void Setup()
    {
        CommandTrialRun.Reset();
        _log = new ListLogger();
        _world = new CommandTrialWorld();
        _hostsBuilt = 0;
    }

    [TestCleanup]
    public void Cleanup() => CommandTrialRun.Reset();

    private static void Arm(params string[] lines) =>
        CommandTrialRun.Arm(CommandTrialOptions.Parse("arm.txt", _ => true, _ => lines, new ListLogger())!);

    private CommandTrialScript? Script() => CommandTrialRun.Script(Host, _log);

    private ICommandTrialHost Host()
    {
        _hostsBuilt++;
        return _world;
    }

    [TestMethod]
    public void Settings_InAnUnarmedSession_IsThePlainProviderItself()
    {
        var plain = new FakeSeatSettings { Enabled = false, BeginBattlesInSeat = true };

        var given = CommandTrialRun.Settings(plain);

        Assert.AreSame(plain, given, "a player's session gets the saved values, not the trial's");
        Assert.IsFalse(given.Enabled);
        Assert.IsTrue(given.BeginBattlesInSeat);
    }

    [TestMethod]
    public void Settings_WhenArmed_AreTheTrialsOwn_WhateverThePlayerSaved()
    {
        Arm("out=C:\\runs");
        var plain = new FakeSeatSettings { Enabled = false, BeginBattlesInSeat = true, CursorWithPanel = false, KeepPanelOpen = false };

        var given = CommandTrialRun.Settings(plain);

        Assert.IsInstanceOfType(given, typeof(CommandTrialSettings));
        Assert.IsTrue(given.Enabled, "the Seat is on");
        Assert.IsFalse(given.BeginBattlesInSeat, "a saved Begin Battles in the Seat would turn the script's press into a leave");
        Assert.IsTrue(given.CursorWithPanel);
        Assert.IsTrue(given.KeepPanelOpen);
        Assert.IsFalse(given.EdgeScroll, "a pointer resting at a window edge would fly the view through every other step");
        Assert.AreEqual(1f, given.PanSpeed);
        Assert.AreEqual(0, plain.Reads, "nothing is read from, and nothing is written to, the saved values");
    }

    // ---- many battles in one run (#1678) ----

    [TestMethod]
    public void Battles_IsTheListOfTheDuelStep_AndOneForEveryOtherStep()
    {
        Assert.AreEqual(1, CommandTrialRun.Battles, "an unarmed session");
        Arm("out=C:\\runs", "steps=roles_duel", "duel=a,1,b,1", "duel=c,1,d,1", "duel=e,1,f,1");
        Assert.AreEqual(3, CommandTrialRun.Battles);

        CommandTrialRun.Reset();
        Arm("out=C:\\runs", "steps=roles_battle", "duel=a,1,b,1", "duel=c,1,d,1");
        Assert.AreEqual(1, CommandTrialRun.Battles, "no other step reads the list");
        Assert.IsNull(CommandTrialRun.Duel, "and no other step has a row of it");

        CommandTrialRun.Reset();
        Arm("out=C:\\runs", "steps=roles_duel");
        Assert.AreEqual(1, CommandTrialRun.Battles, "a duel step with no battle is one battle, which the launcher refuses");
        Assert.IsNull(CommandTrialRun.Duel);
    }

    [TestMethod]
    public void NextBattle_MovesToTheNextRow_AndClearsTheOutcomeAndTheStep_SoTheNextMissionGetsAScript()
    {
        Arm("out=C:\\runs", "steps=roles_duel", "duel=a,1,b,1", "duel=c,2,d,2");
        Assert.AreEqual("a", CommandTrialRun.Duel!.A);
        Assert.IsNotNull(Script());
        CommandTrialRun.OnStep("roles_duel");
        CommandTrialRun.Finish("final");
        Assert.IsNull(Script(), "the battle is over");

        CommandTrialRun.NextBattle();

        Assert.AreEqual(1, CommandTrialRun.Battle);
        Assert.AreEqual("c", CommandTrialRun.Duel!.A);
        Assert.IsNull(CommandTrialRun.Outcome);
        Assert.AreEqual("none", CommandTrialRun.Step);
        Assert.IsNotNull(Script());
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn, "the roles stay on for the whole run");
    }

    [TestMethod]
    public void Arm_StartsAtTheFirstBattle()
    {
        Arm("out=C:\\runs", "steps=roles_duel", "duel=a,1,b,1", "duel=c,1,d,1");
        CommandTrialRun.NextBattle();

        Arm("out=C:\\runs", "steps=roles_duel", "duel=a,1,b,1", "duel=c,1,d,1");

        Assert.AreEqual(0, CommandTrialRun.Battle);
    }

    [TestMethod]
    public void Script_InAnUnarmedSession_IsNull_BuildsNoHost_AndWritesNothing()
    {
        Assert.IsNull(Script());

        Assert.AreEqual(0, _hostsBuilt);
        Assert.AreEqual(0, _log.Lines.Count);
        Assert.IsNull(CommandTrialRun.Outcome);
    }

    [TestMethod]
    public void Script_WhenArmed_BuildsOneHostAndOneScript_AndNamesTheStepsItWillRun()
    {
        Arm("out=E:/trial-out");

        var script = Script();

        Assert.IsNotNull(script);
        Assert.AreEqual(1, _hostsBuilt);
        StringAssert.Contains(_log.Lines.Single(), "script armed: steps=" + string.Join(",", SeatTrialSteps.All.Select(s => s.Name)));
        Assert.IsNull(CommandTrialRun.Outcome);
    }

    [TestMethod]
    public void Script_WhenArmedWithASubset_RunsOnlyThoseSteps()
    {
        Arm("out=E:/trial-out", "steps=enter,fly");

        Assert.IsNotNull(Script());

        StringAssert.EndsWith(_log.Lines.Single(), "steps=enter,fly");
    }

    [TestMethod]
    public void Script_ForALaterMissionAfterTheRunEnded_IsNull_BuildsNoHost_WhileTheRunningOneGetsAScript()
    {
        Arm("out=E:/trial-out");
        Assert.IsNotNull(Script(), "armed and still running");

        CommandTrialRun.Finish("final");

        Assert.IsNull(Script(), "the run has ended: a later mission is the player's");
        Assert.AreEqual(1, _hostsBuilt);
    }

    [TestMethod]
    public void Script_ForAStepListTheGameRefuses_EndsTheRunAsStartRefused_NamingTheStep()
    {
        Arm("out=E:/trial-out", "steps=enter,flye");

        Assert.IsNull(Script());

        Assert.AreEqual("start_refused", CommandTrialRun.Outcome);
        Assert.AreEqual(0, _hostsBuilt, "no host is built for a run that cannot start");
        StringAssert.Contains(_log.Errors.Single(), "flye");
    }

    [TestMethod]
    public void Script_WhenTheHostCannotBeBuilt_EndsTheRunAsScriptFailed_InsteadOfThrowingIntoTheMission()
    {
        Arm("out=E:/trial-out");

        var script = CommandTrialRun.Script(() => throw new InvalidOperationException("no screen"), _log);

        Assert.IsNull(script);
        Assert.AreEqual("script_failed", CommandTrialRun.Outcome);
        StringAssert.Contains(_log.Errors.Single(), "no screen");
    }

    [TestMethod]
    public void Script_WhenARefusalCameFirst_KeepsThatOutcome()
    {
        Arm("out=E:/trial-out");
        CommandTrialRun.Finish("never_live");

        Assert.IsNull(Script());

        Assert.AreEqual("never_live", CommandTrialRun.Outcome);
    }

    [TestMethod]
    public void TheScript_ItBuilds_ReportsEachStepAndFinalToTheRun()
    {
        Arm("out=E:/trial-out", "steps=refuse_in_deployment");
        var script = Script()!;

        _world.Run(script, 20f);

        Assert.AreEqual("final", CommandTrialRun.Outcome);
        Assert.AreEqual("refuse_in_deployment", CommandTrialRun.Step);
    }

    [TestMethod]
    public void Arm_ThenReset_IsUnarmedAgain()
    {
        Arm("out=E:/trial-out");
        Assert.IsTrue(CommandTrialRun.IsArmed);

        CommandTrialRun.Reset();

        Assert.IsFalse(CommandTrialRun.IsArmed);
        Assert.IsNull(CommandTrialRun.Options);
        Assert.AreEqual("none", CommandTrialRun.Step);
    }

    [TestMethod]
    public void Arm_WithAStaminaStep_TurnsTheSwitchOn()
    {
        Arm("out=E:/trial-out", "steps=stamina_gate,stamina_walk");

        Assert.IsTrue(StaminaSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Arm_WithoutOne_LeavesItOff()
    {
        Arm("out=E:/trial-out", "steps=enter,fly");
        Assert.IsFalse(StaminaSettingsProvider.TrialOn);

        Arm("out=E:/trial-out");
        Assert.IsFalse(StaminaSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Finish_KeepsTheSwitch_BecauseTheBattleStillRuns_AndCloseGivesItBack()
    {
        Arm("out=E:/trial-out", "steps=stamina_gate");

        CommandTrialRun.Finish("final");

        Assert.IsTrue(StaminaSettingsProvider.TrialOn, "the battle's last ticks and its end-of-mission lines read the trial's settings");
        Assert.AreEqual("final", CommandTrialRun.Outcome);

        CommandTrialRun.Close();

        Assert.IsFalse(StaminaSettingsProvider.TrialOn);
        Assert.AreEqual("final", CommandTrialRun.Outcome, "closing changes nothing else");
    }

    [TestMethod]
    public void Close_PutsTheEnginesFormationSpeedLimiterBack()
    {
        Arm("out=E:/trial-out", "steps=roles_slow");
        TaleWorlds.MountAndBlade.HumanAIComponent.FormationSpeedAdjustmentEnabled = false;

        CommandTrialRun.Close();

        Assert.IsTrue(TaleWorlds.MountAndBlade.HumanAIComponent.FormationSpeedAdjustmentEnabled, "a run that ends inside the charge without it never reaches the step's own restore");
    }

    [TestMethod]
    public void Reset_ClearsTheSwitch()
    {
        Arm("out=E:/trial-out", "steps=stamina_gate");

        CommandTrialRun.Reset();

        Assert.IsFalse(StaminaSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Arm_WithTheRolesStep_TurnsTheRolesSwitchOn_AndAnyOtherListLeavesItOff()
    {
        Arm("out=E:/trial-out", "steps=roles_battle");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsFalse(StaminaSettingsProvider.TrialOn, "the two switches are independent");

        Arm("out=E:/trial-out", "steps=enter,fly");
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);

        Arm("out=E:/trial-out");
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Finish_KeepsTheRolesSwitch_BecauseTheMissionEndWritesItsLines_AndCloseGivesItBack()
    {
        Arm("out=E:/trial-out", "steps=enter,roles_battle");

        CommandTrialRun.Finish("final");

        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn, "the check lines of the mission end read the settings the steps ran on");

        CommandTrialRun.Close();

        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);
        Assert.AreEqual("final", CommandTrialRun.Outcome, "closing changes nothing else");
    }

    [TestMethod]
    public void Reset_ClearsTheRolesSwitch()
    {
        Arm("out=E:/trial-out", "steps=roles_battle");

        CommandTrialRun.Reset();

        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Script_LogsTheRolesSwitch_OnlyForARolesRun()
    {
        Arm("out=E:/trial-out", "steps=roles_battle");
        Assert.IsNotNull(Script());
        StringAssert.EndsWith(_log.Lines.Single(), "steps=roles_battle roles_switch=on");

        CommandTrialRun.Reset();
        _log.Lines.Clear();
        Arm("out=E:/trial-out", "steps=enter,fly");
        Assert.IsNotNull(Script());
        Assert.IsFalse(_log.Lines.Single().Contains("roles_switch"));
    }

    [TestMethod]
    public void Script_LogsTheSwitch_OnlyForAStaminaRun()
    {
        Arm("out=E:/trial-out", "steps=stamina_gate");
        Assert.IsNotNull(Script());
        StringAssert.EndsWith(_log.Lines.Single(), "steps=stamina_gate stamina_switch=on");

        CommandTrialRun.Reset();
        _log.Lines.Clear();
        Arm("out=E:/trial-out", "steps=enter,fly");
        Assert.IsNotNull(Script());
        Assert.IsFalse(_log.Lines.Single().Contains("stamina_switch"));
    }

    [TestMethod]
    public void Script_ForAStaminaStepBesideAnother_IsRefused()
    {
        Arm("out=E:/trial-out", "steps=stamina_gate,enter");

        Assert.IsNull(Script());

        Assert.AreEqual("start_refused", CommandTrialRun.Outcome);
    }

    [TestMethod]
    public void Arm_WithAThousandStep_TurnsLargeBattlesOn_AndOnlyTheControlTurnsTheRolesOff()
    {
        Arm("out=E:/trial-out", "steps=roles_thousand");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOff);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);

        Arm("out=E:/trial-out", "steps=enter,roles_thousand_off");
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn, "the control runs with the roles off");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOff);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn, "both runs field the same armies");

        Arm("out=E:/trial-out", "steps=roles_full");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOff);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn, "the large battle needs the whole slot budget");

        Arm("out=E:/trial-out", "steps=roles_show");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn, "491 men are more than a small saved battle size");

        Arm("out=E:/trial-out", "steps=roles_battle");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOff);
        Assert.IsFalse(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn, "the battle of three hundred keeps the saved battle size");
    }

    [TestMethod]
    public void Arm_WithTheWargBattle_TurnsTheRolesLargeBattlesAndTheFullTickProfilerOn_AndNoOtherStepDoes()
    {
        Arm("out=E:/trial-out", "steps=warg_full");
        Assert.IsTrue(TroopRoleSettingsProvider.TrialOn);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn, "the whole field of the battle needs the slot budget");
        Assert.IsTrue(BattleLoadDiagnosticsSettingsProvider.TrialProfile);
        var provider = new BattleLoadDiagnosticsSettingsProvider();
        Assert.IsTrue(provider.TickProfilerEnabled, "the installer reads this at game start, after the arm");
        Assert.IsTrue(provider.HitchProbeEnabled);
        Assert.AreEqual(20, provider.TickProfilerTopN, "every behaviour of the tick has a name in the line");

        foreach (var step in new[] { "roles_full", "roles_thousand", "roles_battle", "warg_gaits", "enter" })
        {
            Arm("out=E:/trial-out", "steps=" + step);
            Assert.IsFalse(BattleLoadDiagnosticsSettingsProvider.TrialProfile, step + " measures with the settings the player has");
        }

        Arm("out=E:/trial-out");
        Assert.IsFalse(BattleLoadDiagnosticsSettingsProvider.TrialProfile);
    }

    [TestMethod]
    public void Close_AndReset_GiveTheTickProfilerSwitchBack_AndFinishKeepsIt()
    {
        Arm("out=E:/trial-out", "steps=warg_full");

        CommandTrialRun.Finish("final");

        Assert.IsTrue(BattleLoadDiagnosticsSettingsProvider.TrialProfile, "the mission is still open after the last step, and its end-of-mission lines read the profiler's state");

        CommandTrialRun.Close();
        Assert.IsFalse(BattleLoadDiagnosticsSettingsProvider.TrialProfile);

        Arm("out=E:/trial-out", "steps=warg_full");
        CommandTrialRun.Reset();
        Assert.IsFalse(BattleLoadDiagnosticsSettingsProvider.TrialProfile);
    }

    [TestMethod]
    public void Script_ForTheWargBattle_LogsTheFullProfilerInItsArmedLine()
    {
        Arm("out=E:/trial-out", "steps=warg_full");

        Assert.IsNotNull(Script());

        StringAssert.Contains(string.Join(" ", _log.Lines), "[SeatTrial] script armed: steps=warg_full roles_switch=on large_battles=on tick_profiler=full");
    }

    [TestMethod]
    public void Close_AndReset_GiveTheControlsSwitchesBack_AndFinishKeepsThem()
    {
        Arm("out=E:/trial-out", "steps=roles_thousand_off");

        CommandTrialRun.Finish("final");

        Assert.IsTrue(TroopRoleSettingsProvider.TrialOff, "the mission is still open after the last step");
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);

        CommandTrialRun.Close();

        Assert.IsFalse(TroopRoleSettingsProvider.TrialOff);
        Assert.IsFalse(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);

        Arm("out=E:/trial-out", "steps=roles_thousand_off");
        CommandTrialRun.Reset();

        Assert.IsFalse(TroopRoleSettingsProvider.TrialOff);
        Assert.IsFalse(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void Script_LogsTheSwitchesOfAThousandRun_OnForTheRolesStepAndOffForTheControl()
    {
        Arm("out=E:/trial-out", "steps=roles_thousand");
        Assert.IsNotNull(Script());
        StringAssert.EndsWith(_log.Lines.Single(), "steps=roles_thousand roles_switch=on large_battles=on");

        CommandTrialRun.Reset();
        _log.Lines.Clear();
        Arm("out=E:/trial-out", "steps=roles_thousand_off");
        Assert.IsNotNull(Script());
        StringAssert.EndsWith(_log.Lines.Single(), "steps=roles_thousand_off roles_switch=off large_battles=on");
    }

    [TestMethod]
    public void Arm_WithFarCost_TurnsLargeBattlesOnAndLightenTheHostOff_AndCloseAndResetClearBoth()
    {
        Arm("out=E:/trial-out", "steps=enter,far_cost");

        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);
        Assert.IsTrue(LightenTheHostSettingsProvider.TrialOff);
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);

        CommandTrialRun.Close();
        Assert.IsFalse(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);
        Assert.IsFalse(LightenTheHostSettingsProvider.TrialOff);

        Arm("out=E:/trial-out", "steps=enter,far_cost");
        CommandTrialRun.Reset();
        Assert.IsFalse(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);
        Assert.IsFalse(LightenTheHostSettingsProvider.TrialOff);
    }

    [TestMethod]
    public void Arm_WithHelmetsSteps_RaisesHostSizeLimitAndLargeBattlesSlots_AndFlipsHelmetFitOffBetweenBattles()
    {
        Arm("out=E:/trial-out", "steps=helmets_full_off,helmets_full");

        Assert.AreEqual(2, CommandTrialRun.Battles);
        Assert.AreEqual(HelmetsTrialRules.AgentCapacityIndex, AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.IsTrue(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialOn);
        Assert.AreEqual(HelmetsTrialRules.LargeBattleSlots, TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);
        Assert.AreEqual(false, HelmetFitTrial.Override, "battle 0 is helmets_full_off");

        CommandTrialRun.NextBattle();
        Assert.AreEqual(1, CommandTrialRun.Battle);
        Assert.AreEqual(true, HelmetFitTrial.Override, "battle 1 is helmets_full");
        Assert.AreEqual(HelmetsTrialRules.AgentCapacityIndex, AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.AreEqual(HelmetsTrialRules.LargeBattleSlots, TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);

        CommandTrialRun.Reset();
        Arm("out=E:/trial-out", "steps=helmets_full");
        Assert.AreEqual(1, CommandTrialRun.Battles);
        Assert.AreEqual(true, HelmetFitTrial.Override);
        Assert.AreEqual(HelmetsTrialRules.AgentCapacityIndex, AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.AreEqual(HelmetsTrialRules.LargeBattleSlots, TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);

        CommandTrialRun.Reset();
        Arm("out=E:/trial-out", "steps=enter,fly");
        Assert.IsNull(AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.IsNull(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);
        Assert.IsNull(HelmetFitTrial.Override);
    }

    [TestMethod]
    public void Script_ForBothHelmetsSteps_SlicesOneStepPerBattle_AndLogsSwitches()
    {
        Arm("out=E:/trial-out", "steps=helmets_full_off,helmets_full");

        Assert.IsNotNull(Script());
        StringAssert.Contains(_log.Lines.Single(), "steps=helmets_full_off large_battles=on large_battles_slots=3400 host_size_index=1 helmet_fit=off");

        _log.Lines.Clear();
        CommandTrialRun.NextBattle();
        Assert.IsNotNull(Script());
        var second = _log.Lines.Single();
        StringAssert.Contains(second, "steps=helmets_full large_battles=on large_battles_slots=3400 host_size_index=1 helmet_fit=on");
    }

    [TestMethod]
    public void Close_AndReset_ClearTheHelmetsTrialSwitches()
    {
        Arm("out=E:/trial-out", "steps=helmets_full_off");
        CommandTrialRun.Finish("final");
        Assert.AreEqual(false, HelmetFitTrial.Override);
        Assert.AreEqual(1, AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.AreEqual(3400, TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);

        CommandTrialRun.Close();
        Assert.IsNull(HelmetFitTrial.Override);
        Assert.IsNull(AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.IsNull(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);

        Arm("out=E:/trial-out", "steps=helmets_full");
        CommandTrialRun.Reset();
        Assert.IsNull(HelmetFitTrial.Override);
        Assert.IsNull(AgentCapacitySettingsProvider.TrialSelectedIndex);
        Assert.IsNull(TAOM.Features.LargeBattles.LargeBattlesSettingsProvider.TrialSlots);
    }

    [TestMethod]
    public void Finish_AndClose_UnpauseActiveHostOnce()
    {
        Arm("out=E:/trial-out", "steps=helmets_full");
        Assert.IsNotNull(Script());
        _world.HelmetsPauseBattle();
        Assert.IsTrue(_world.HelmetsBattlePaused);

        CommandTrialRun.Finish("live_limit");

        Assert.IsFalse(_world.HelmetsBattlePaused);
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls);

        CommandTrialRun.Close();
        Assert.AreEqual(1, _world.HelmetsUnpauseCalls, "undo is idempotent");

        CommandTrialRun.Reset();
        Arm("out=E:/trial-out", "steps=helmets_full");
        Assert.IsNotNull(Script());
        _world.HelmetsPauseBattle();
        Assert.IsTrue(_world.HelmetsBattlePaused);

        CommandTrialRun.Close();

        Assert.IsFalse(_world.HelmetsBattlePaused);
        Assert.AreEqual(2, _world.HelmetsUnpauseCalls);
    }
}
