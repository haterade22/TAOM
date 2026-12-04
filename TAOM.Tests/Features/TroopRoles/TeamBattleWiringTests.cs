using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The engine side of the team battle board, the dynamic inputs and Last Stand (#1652 slice 3). The ticker, the mission logic and the morale
// models take a Mission, a Team or an Agent, which a test cannot build, so what they read and the order they do it in are pinned in
// source text. The decisions are TeamBattleMathTests', DynamicConditionTests' and DynamicServiceTests'. Each pin is the cheapest edit that
// would bring back the defect it names: a scan of the agents, a native call per blow, a write from the wrong thread.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TeamBattleWiringTests
{
    private const string TickerPath = "Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs";
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string RallyPath = "Main/Features/TroopRoles/Hooks/AuraPulse.cs";
    private const string MissionEndPath = "Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs";
    private const string BattleMoraleModelPath = "Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs";
    private const string CustomBattleMoraleModelPath = "Main/Features/CultureDoctrine/Models/TaomCustomBattleMoraleModel.cs";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    [TestMethod]
    public void Ticker_ReadsTheEnginesOwnCounts_AndEnumeratesNoAgent()
    {
        var source = Source(TickerPath);

        StringAssert.Contains(source, "ActiveAgents.Count");
        StringAssert.Contains(source, "GetRemovedAgentRatioForSide(");
        StringAssert.Contains(source, "NumberOfRemainingAttackerTroops");
        StringAssert.Contains(source, "NumberOfRemainingDefenderTroops");
        StringAssert.Contains(source, "IsEnemyOf(");
        Assert.IsFalse(Regex.IsMatch(source, @"foreach\s*\(\s*(var|Agent)\s+\w+\s+in\s+[\w\.]*(ActiveAgents|AllAgents|Agents)\b"), "the board counts a team by its list's length: it never walks the soldiers");
        Assert.IsFalse(source.Contains("GetNearby"), "no proximity query");
        Assert.IsFalse(source.Contains("MemberCount"), "QuerySystem.MemberCount is two seconds stale and leaves heroes out");
    }

    [TestMethod]
    public void Ticker_IsTheOnlyWriterOfTheBoardRows_AndAppliesThePendingLeaderDeaths()
    {
        var source = Source(TickerPath);

        StringAssert.Contains(source, "Board.Publish(");
        StringAssert.Contains(source, "Board.ApplyPending()");
        StringAssert.Contains(source, "Board.EndTick()");
        Assert.IsTrue(source.IndexOf("Board.ApplyPending()") < source.IndexOf("Board.Publish("), "a death marked since the last tick is applied before the rows are written");
    }

    [TestMethod]
    public void Ticker_RunsAtTwoHertz_NotEveryFrame()
    {
        var source = Source(TickerPath);

        StringAssert.Contains(source, "0.5f");
        Assert.IsTrue(Regex.IsMatch(source, @"if\s*\(\s*now\s*<\s*_next"), "a frame before the next due time returns at once");
    }

    [TestMethod]
    public void Logic_TicksTheBoard_OnlyWhileTheGateIsLive_AndInTheBattle()
    {
        var source = Source(LogicPath);

        Assert.IsTrue(Regex.IsMatch(source, @"_runtime\.Live\s*&&\s*Mission\.Mode\s*==\s*MissionMode\.Battle[\s\S]*?_board\.Tick\("), "the board ticks where the rally aura does");
    }

    [TestMethod]
    public void Logic_OnAgentRemoved_HandsTheAgentToTheBoardAndDoesNothingElse()
    {
        var source = Source(LogicPath);
        var start = source.IndexOf("override void OnAgentRemoved(");
        Assert.IsTrue(start >= 0, "the logic listens for removals");
        var body = source.Substring(start, source.IndexOf("\n    }", start) - start);

        StringAssert.Contains(body, "_board.NoteRemoved(affectedAgent, affectorAgent, agentState)");
        StringAssert.Contains(Source("Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs"), "if (state != AgentState.Killed && state != AgentState.Unconscious)", "a general who routs has not fallen");
        Assert.IsFalse(body.Contains("Publish(") || body.Contains("ApplyPending("), "the callback can run off the main thread");
    }

    [TestMethod]
    public void Ticker_NoteRemoved_OnlyMarksAPendingDeath_ItNeverWritesTheBoardRow()
    {
        var source = Source(TickerPath);
        var start = source.IndexOf("public void NoteRemoved(");
        Assert.IsTrue(start >= 0);
        var body = source.Substring(start, source.IndexOf("\n    }", start) - start);

        StringAssert.Contains(body, "_runtime.Live");
        StringAssert.Contains(body, "GeneralAgent");
        StringAssert.Contains(body, "Board.MarkLeaderDead(");
        Assert.IsFalse(body.Contains("Publish(") || body.Contains("ApplyPending("), "the callback can run off the main thread: it marks, the next tick applies");
    }

    [TestMethod]
    public void Runtime_Clear_ClearsTheBoard_ReadingNoAgent()
    {
        var source = Source(RuntimePath);
        var start = source.IndexOf("public void Clear()");
        var body = source.Substring(start, source.IndexOf("}", start) - start);

        StringAssert.Contains(body, "Board.Clear()");
        Assert.IsFalse(body.Contains("Agent"), "the teardown reads no agent");
    }

    [TestMethod]
    public void Logic_BothTeardownPaths_GoThroughTheOneFinish_ThatClearsTheRuntime()
    {
        var source = Source(LogicPath);

        Assert.IsTrue(Regex.IsMatch(source, @"OnEndMission\(\)\s*\{\s*Finish\(\);"));
        Assert.IsTrue(Regex.IsMatch(source, @"OnRemoveBehavior\(\)\s*\{\s*Finish\(\);"));
        Assert.IsTrue(Regex.IsMatch(source, @"finally\s*\{[^}]*_runtime\.Clear\(\)"), "the clear, which empties the board, is in the finally of Finish");
    }

    [TestMethod]
    public void MissionEnd_ReadsTheBoardCounts_BeforeTheClear()
    {
        var source = Source(MissionEndPath);

        StringAssert.Contains(source, "Board.Ticks");
        StringAssert.Contains(source, "Board.TeamsSeen");
        StringAssert.Contains(source, "Board.MaxRatio");
        StringAssert.Contains(source, "Board.LeaderDeaths");
    }

    [TestMethod]
    public void DamageHook_ReadsNoDynamicInput_UnlessAProfileHasADynamicRule()
    {
        var source = Source(HooksPath);
        var start = source.IndexOf("public static float ScaleDamage(");
        var body = source.Substring(start, source.IndexOf("public static bool? ChargeKnockdown(", start) - start);
        var guard = body.IndexOf("HasDynamic");

        Assert.IsTrue(guard >= 0, "the hook tests the flag");
        Assert.IsTrue(guard < body.IndexOf("AttackerInputs("), "the attacker's inputs are read after the flag");
        Assert.IsTrue(guard < body.IndexOf("VictimInputs("), "the victim's inputs are read after the flag");
        Assert.IsTrue(body.Contains("Service.ScaleDamage(attacker, victim, in blow, damage, out applied, rage, auraMelee, auraCharge, bane, mountWeak)"), "the profile without a rule takes the slice 1 path, unchanged but for the boosts it is handed");
    }

    [TestMethod]
    public void DamageHook_TakesTheInputsFromTheAttackInformation_NotFromTheEngine()
    {
        var source = Source(HooksPath);

        StringAssert.Contains(source, "attack.AttackerFormation");
        StringAssert.Contains(source, "attack.VictimFormation");
        StringAssert.Contains(source, "attack.AttackerHitPointRate");
        StringAssert.Contains(source, "attack.VictimHitPointRate");
        StringAssert.Contains(source, "attack.VictimAgentMovementVelocity");
        StringAssert.Contains(source, "ArrangementOrder.OrderEnum");
        StringAssert.Contains(source, "CountOfUnits");
        Assert.IsFalse(Regex.IsMatch(source, @"\.(GetNearby\w*|Teams|AllAgents|GetMorale|IsEnemyOf)\b"), "no scan and no native question per blow");
    }

    [TestMethod]
    public void NerveHook_ReadsTheNativeSpeedOnlyWhenARuleNeedsIt_AndWritesNothing()
    {
        var source = Source(HooksPath);
        var start = source.IndexOf("public static bool HoldsNerve(Agent");
        Assert.IsTrue(start >= 0);
        var body = source.Substring(start, source.IndexOf("internal static bool Nerve(", start) - start);

        Assert.IsTrue(body.IndexOf("DynamicNeeds.Speed") < body.IndexOf("SpeedOf("), "the native velocity is read behind the need flag");
        Assert.IsFalse(Regex.IsMatch(body, @"\.(SetMorale|ChangeMorale|Morale\s*=|StopRetreating|Panic)\b"), "the callback runs on a worker thread and writes only the interlocked count");
        Assert.IsTrue(body.IndexOf("CanHoldNerve") < body.IndexOf("InputsFor("), "a troop with no nerve trait costs one flag test");
    }

    [TestMethod]
    public void BothMoraleModels_AskTheTroopRolesBesideTheRaceAbility_InOneExpression()
    {
        foreach (var path in new[] { BattleMoraleModelPath, CustomBattleMoraleModelPath })
        {
            var source = Source(path);

            StringAssert.Contains(source, "!RaceAbilityHooks.HoldsNerve(agent) && !TroopRoleHooks.HoldsNerve(agent) && base.CanPanicDueToMorale(agent)");
            StringAssert.Contains(source, "using TAOM.Features.TroopRoles.Hooks;");
        }
    }

    [TestMethod]
    public void Rally_RecordsTheTimeOfItsSlowestFrame_NotOnlyItsLength()
    {
        var source = Source(RallyPath);

        Assert.IsTrue(Regex.IsMatch(source, @"if\s*\(\s*ticks\s*>\s*_slowestTicks\s*\)\s*\{[^}]*_slowestAt\s*=\s*now;"), "the time is kept with the length, in one block");
        StringAssert.Contains(source, "public void GateOpened(Mission mission, float now)");
        StringAssert.Contains(source, "_slowestAt - _openedAt");
    }

    [TestMethod]
    public void Logic_TellsTheRallyWhenTheGateOpened_AndTheMissionEndReadsTheSlowestAt()
    {
        var logic = Source(LogicPath);
        var end = Source(MissionEndPath);

        StringAssert.Contains(logic, "_pulse.GateOpened(Mission, _liveFrom)");
        StringAssert.Contains(end, "snapshot.RallySlowestAt = pulse.SlowestAtSeconds;");
    }
}
