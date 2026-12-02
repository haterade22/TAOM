using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SiegeGateLink;
using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
public class SiegeGateLinkServiceTests
{
    private const string CheckId = "taom.siege-gate-link.inner-break";
    private ISiegeGateLinkMissionAdapter _mission = null!;
    private IModLogger _logger = null!;
    private IOutcomeLog _outcome = null!;
    private SiegeGateLinkService _service = null!;
    private List<FakeAgent> _agents = null!;
    private SiegeGateLinkState _gates;

    [TestInitialize]
    public void SetUp()
    {
        _mission = Substitute.For<ISiegeGateLinkMissionAdapter>();
        _logger = Substitute.For<IModLogger>();
        _outcome = Substitute.For<IOutcomeLog>();
        _mission.SceneName.Returns("helms");
        _mission.IsSiegeBattle.Returns(true);
        _mission.IsDeploymentFinished.Returns(true);
        _gates = new SiegeGateLinkState(true, true, true, false, false, 100f);
        _mission.ReadGates().Returns(_ => _gates);
        _agents = Enumerable.Range(1, 40).Select(distance => new FakeAgent(distance)).ToList();
        _mission.ReadAttackers().Returns(_ => _agents.AsEnumerable().Reverse().Cast<ISiegeGateLinkAgentAdapter>().ToArray());
        _service = new SiegeGateLinkService(_mission, _logger, _outcome, Wide());
    }

    [DataTestMethod]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void TryActivate_OutsideScope_NeverReadsGatesOrAgents(bool listed, bool siege, bool client)
    {
        _mission.IsSiegeBattle.Returns(siege);
        _mission.IsClientOrReplay.Returns(client);
        Assert.IsFalse(_service.TryActivate(listed));
        _mission.ClearReceivedCalls();
        _service.Tick();
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_OuterFalls_AssignsNearestTwelveWithThreeFrontSlots()
    {
        Start();
        CollectionAssert.AreEquivalent(_agents.Take(12).ToArray(), AssignedAgents());
        Assert.AreEqual(3, AssignedAgents().Count(agent => agent.Slot!.Value.IsFront));
        Assert.AreEqual(9, AssignedAgents().Count(agent => !agent.Slot!.Value.IsFront));
        Assert.AreEqual(12, AssignedAgents().Select(agent => agent.Slot!.Value.Index).Distinct().Count());
        _logger.Received(1).LogInfo("[SiegeGateLink] helms: squad formed count=12 front=3 staging=9");
        _outcome.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_MemberDies_RefillsVacancyWithNearestRemainingAgent()
    {
        Start();
        _agents[0].State = _agents[0].State with { IsActive = false };
        TickAt(0.5f);
        CollectionAssert.AreEquivalent(_agents.Skip(1).Take(12).ToArray(), AssignedAgents());
        Assert.AreEqual(12, AssignedAgents().Select(agent => agent.Slot!.Value.Index).Distinct().Count());
    }

    [TestMethod]
    public void Tick_LiveMeleePoolShrinks_ReleasesMembersAboveNewShareCap()
    {
        Start();
        foreach (var agent in _agents.Skip(20)) agent.State = agent.State with { IsActive = false };
        TickAt(0.5f);
        Assert.AreEqual(7, AssignedAgents().Length);
        Assert.AreEqual(5, _agents.Take(12).Sum(agent => agent.ReleaseCount));
    }

    [TestMethod]
    public void Tick_SquadCapShrinks_RefreshesRetainedFrontSlotSpacing()
    {
        _agents.RemoveRange(3, 37);
        _service = new SiegeGateLinkService(_mission, _logger, _outcome,
            new SiegeGateLinkConfig { SquadShare = 1d, SquadMax = 3, SmallArmyMax = 3 });
        Start();
        _agents[2].State = _agents[2].State with { IsActive = false };

        TickAt(0.5f);

        Assert.AreEqual(2, AssignedAgents().Length);
        var laterals = AssignedAgents().Select(agent => agent.Slot!.Value.Lateral).OrderBy(value => value).ToArray();
        Assert.AreEqual(-0.4f, laterals[0], 0.001f);
        Assert.AreEqual(0.4f, laterals[1], 0.001f);
    }

    [TestMethod]
    public void Tick_NearestAgentCannotReachAnySlot_UsesNextClosest()
    {
        _agents[0].Reachable = _ => false;
        Start();
        Assert.IsTrue(_agents[0].AttemptedSlots.Count > 0);
        Assert.IsNull(_agents[0].Slot);
        CollectionAssert.AreEquivalent(_agents.Skip(1).Take(12).ToArray(), AssignedAgents());
    }

    [TestMethod]
    public void Tick_FirstSlotUnreachable_AttemptsAnotherSlotForAgent()
    {
        foreach (var agent in _agents) agent.Reachable = slot => slot.Index != 0;
        Start();
        Assert.IsTrue(AssignedAgents().Length > 0);
        Assert.IsFalse(AssignedAgents().Any(agent => agent.Slot!.Value.Index == 0));
        Assert.IsTrue(_agents[0].Slot.HasValue, "A nearest agent must be tried at a reachable slot.");
    }

    [DataTestMethod]
    [DataRow("fleeing")]
    [DataRow("formation-control")]
    [DataRow("agent-control")]
    public void Tick_OneMemberBecomesIneligible_OnlyThatMemberLeavesAndTheClockRuns(string change)
    {
        Start();
        var state = _agents[0].State;
        _agents[0].State = change switch
        {
            "fleeing" => state with { IsFleeing = true },
            "formation-control" => state with { IsFormationAIControlled = false },
            _ => state with { IsAIControlled = false },
        };
        TickAt(0.5f);
        Assert.AreEqual(1, _agents[0].ReleaseCount);
        Assert.IsTrue(_agents.Skip(1).All(agent => agent.ReleaseCount == 0));
        Assert.AreEqual(12, AssignedAgents().Length);
        TickAt(30f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=100");
    }

    [TestMethod]
    public void Tick_FrontMemberDies_ReplacedFromTheStagingRank()
    {
        Start();
        var front = AssignedAgents().First(agent => agent.Slot!.Value.Index == 1);
        var next = AssignedAgents().First(agent => agent.Slot!.Value.Index == 3);
        front.State = front.State with { IsActive = false };
        TickAt(0.5f);
        Assert.AreEqual(1, next.Slot!.Value.Index);
        Assert.AreEqual(0, next.ReleaseCount);
        Assert.AreEqual(3, AssignedAgents().Count(agent => agent.Slot!.Value.IsFront));
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_NothingReachable_BoundsThePathTestsPerPoll()
    {
        _agents = Enumerable.Range(1, 150).Select(distance => new FakeAgent(distance) { Reachable = _ => false }).ToList();
        Start();
        Assert.AreEqual(32, _agents.Sum(agent => agent.AttemptedSlots.Count));
        TickAt(0.5f);
        Assert.AreEqual(64, _agents.Sum(agent => agent.AttemptedSlots.Count));
        Assert.IsTrue(_agents.All(agent => agent.AttemptedSlots.Count <= 4), "a failed agent waits before its next try");
    }

    [TestMethod]
    public void Tick_NearestAgentsUnreachable_FartherAgentsStillFormTheSquad()
    {
        foreach (var agent in _agents.Take(8)) agent.Reachable = _ => false;
        Start();
        TickAt(0.5f);
        CollectionAssert.AreEquivalent(_agents.Skip(8).Take(12).ToArray(), AssignedAgents());
    }

    [TestMethod]
    public void Tick_WaveDiesAtTheInnerGate_NextWaveGetsASquad()
    {
        Start();
        var first = _agents;
        _agents = new List<FakeAgent>();
        foreach (var agent in first) agent.State = agent.State with { IsActive = false };
        TickAt(5f);
        TickAt(60f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        _agents = Enumerable.Range(1, 40).Select(distance => new FakeAgent(distance)).ToList();
        TickAt(61f);
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_AfterGiveUp_TriesAgainAfterAMinute()
    {
        Start();
        TickAt(30f);
        TickAt(89.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        TickAt(90f);
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [DataTestMethod]
    [DataRow("inner-destroyed")]
    [DataRow("inner-open")]
    [DataRow("outer-repaired")]
    [DataRow("inner-missing")]
    [DataRow("outer-missing")]
    [DataRow("authority-lost")]
    public void Tick_ReleaseTrigger_ReleasesEveryMemberAtOnce(string trigger)
    {
        Start();
        ApplyReleaseTrigger(trigger);
        TickAt(0.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        Assert.IsTrue(_agents.Take(12).All(agent => agent.ReleaseCount == 1));
        Assert.IsTrue(_agents.Skip(12).All(agent => agent.ReleaseCount == 0));
        _logger.Received(1).LogInfo(Arg.Is<string>(message =>
            message.StartsWith("[SiegeGateLink] helms: squad released reason=")));
    }

    [DataTestMethod]
    [DataRow("mission-end")]
    [DataRow("behavior-removed")]
    public void Stop_MissionLifecycle_ReleasesOnceAndStopsPolling(string reason)
    {
        Start();
        _service.Stop(reason);
        _service.Stop(reason);
        _mission.ClearReceivedCalls();
        TickAt(1f);
        Assert.AreEqual(0, AssignedAgents().Length);
        Assert.IsTrue(_agents.Take(12).All(agent => agent.ReleaseCount == 1));
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
        _logger.Received(1).LogInfo($"[SiegeGateLink] helms: squad released reason={reason}");
    }

    [TestMethod]
    public void Tick_GateDestroyedWhileActive_WritesPassWithFallTimeDurationAndCount()
    {
        Start(5f);
        _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f };
        TickAt(12f);
        TickAt(12.5f);
        _outcome.Received(1).Pass(CheckId, "helms", "scene=helms fall_t=5.0 break_s=7.0 squad=12");
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_InnerDestroyedAfterEveryMemberDies_DoesNotReportSquadSuccess()
    {
        Start(5f);
        foreach (var agent in _agents.Take(12)) agent.State = agent.State with { IsActive = false };
        _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f };

        TickAt(12f);

        _outcome.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_InnerDestroyedAfterOneMemberDies_ReportsOnlyElevenLiveMembers()
    {
        Start(5f);
        _agents[0].State = _agents[0].State with { IsActive = false };
        _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f };

        TickAt(12f);

        _outcome.Received(1).Pass(CheckId, "helms", "scene=helms fall_t=5.0 break_s=7.0 squad=11");
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_HitPointsFlatForLimit_ReleasesFailsAndLogsGiveUp()
    {
        Start();
        TickAt(29.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(30f);
        Assert.AreEqual(0, AssignedAgents().Length);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=100");
        _logger.Received(1).LogWarning(Arg.Is<string>(message =>
            message.Contains("[SiegeGateLink]") && message.Contains("no-progress")));
    }

    [TestMethod]
    public void Tick_HitPointsFall_RestartsNoProgressTimer()
    {
        Start();
        _gates = _gates with { InnerHitPoints = 90f };
        TickAt(20f);
        TickAt(49.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(50f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=90");
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_ConfiguredGiveUpLimit_UsesSetting()
    {
        _service = new SiegeGateLinkService(_mission, _logger, _outcome,
            new SiegeGateLinkConfig { GiveUpSeconds = 2d, SquadMax = 24, SmallArmyMax = 12 });
        Start();
        TickAt(1.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(2f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=100");
    }

    [TestMethod]
    public void Tick_NoAgentCanReachAnySlot_GivesUpAfterTenSeconds()
    {
        foreach (var agent in _agents) agent.Reachable = _ => false;
        Start();
        TickAt(9.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(10f);
        TickAt(10.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=unreachable hp=100");
        _outcome.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_ActiveSlotsBecomeUnreachable_ClearsFlagsAndGivesUpAfterTenSeconds()
    {
        Start();
        foreach (var agent in _agents) agent.Reachable = _ => false;
        TickAt(0.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        Assert.IsTrue(_agents.Take(12).All(agent => agent.ReleaseCount == 1));
        TickAt(10f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(10.5f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=unreachable hp=100");
    }

    [TestMethod]
    public void Tick_UnreachableSlotsRecoverBeforeLimit_StartsProgressClockAtFirstFormation()
    {
        foreach (var agent in _agents) agent.Reachable = _ => false;
        Start();
        TickAt(9f);
        foreach (var agent in _agents) agent.Reachable = _ => true;

        TickAt(9.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
        TickAt(39f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(39.5f);

        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=100");
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Tick_GiveUpOrSuccess_WaitsAndReArmsWhenTheOuterGateIsRepaired(bool success)
    {
        Start();
        if (success) _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f };
        TickAt(30f);
        _gates = _gates with { InnerDestroyed = false, InnerHitPoints = 100f };
        TickAt(30.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        _gates = _gates with { OuterDestroyed = false };
        TickAt(31f);
        _gates = _gates with { OuterDestroyed = true };
        TickAt(31.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
        _logger.Received(2).LogInfo("[SiegeGateLink] helms: squad formed count=12 front=3 staging=9");
    }

    [TestMethod]
    public void Tick_InnerOpensThenCloses_FormsAgainWithOriginalOuterFallTime()
    {
        Start(5f);
        _gates = _gates with { InnerOpen = true };
        TickAt(6f);
        Assert.AreEqual(0, AssignedAgents().Length);
        _gates = _gates with { InnerOpen = false };
        TickAt(7f);
        Assert.AreEqual(12, AssignedAgents().Length);
        _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f };
        TickAt(9f);
        _outcome.Received(1).Pass(CheckId, "helms", "scene=helms fall_t=5.0 break_s=2.0 squad=12");
    }

    [DataTestMethod]
    [DataRow("inner-gate-missing")]
    [DataRow("inner-open")]
    [DataRow("inner-destroyed")]
    [DataRow("no-eligible-agents")]
    [DataRow("squad-cap-zero")]
    [DataRow("invalid-hit-points")]
    public void Tick_CannotFormSquad_WritesOneSkipPerReason(string reason)
    {
        switch (reason)
        {
            case "inner-gate-missing": _gates = _gates with { HasInnerGate = false }; break;
            case "inner-open": _gates = _gates with { InnerOpen = true }; break;
            case "inner-destroyed": _gates = _gates with { InnerDestroyed = true }; break;
            case "no-eligible-agents":
                foreach (var agent in _agents) agent.State = agent.State with { IsDetached = true };
                break;
            case "squad-cap-zero": _agents.RemoveRange(2, 38); break;
            case "invalid-hit-points": _gates = _gates with { InnerHitPoints = float.NaN }; break;
        }
        Start();
        TickAt(0.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        _outcome.Received(1).Skip(CheckId, "helms", $"scene=helms reason={reason}");
        _outcome.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_InnerGateAppearsAfterSkip_FormsSquad()
    {
        _gates = _gates with { HasInnerGate = false };
        Start();
        _gates = _gates with { HasInnerGate = true };
        TickAt(0.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_OuterGateMissingOrIntact_DoesNotReadAttackers()
    {
        _gates = _gates with { HasOuterGate = false };
        Start();
        _gates = _gates with { HasOuterGate = true, OuterDestroyed = false };
        TickAt(0.5f);
        _mission.DidNotReceive().ReadAttackers();
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_LessThanHalfSecond_DoesNotReadGatesOrAgentsAgain()
    {
        Start();
        _mission.ClearReceivedCalls();
        TickAt(0.499f);
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
        TickAt(0.5f);
        _mission.Received(1).ReadGates();
        _mission.Received(1).ReadAttackers();
    }

    [TestMethod]
    public void Tick_DeploymentNotFinished_WaitsUntilDeploymentCompletes()
    {
        _mission.IsDeploymentFinished.Returns(false);
        Start();
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
        _mission.IsDeploymentFinished.Returns(true);
        TickAt(0.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Tick_NonFiniteTime_DoesNotReadGatesOrAgents(float time)
    {
        Assert.IsTrue(_service.TryActivate(true));
        _mission.ClearReceivedCalls();
        TickAt(time);
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
    }

    [DataTestMethod]
    [DataRow("gates")]
    [DataRow("attackers")]
    [DataRow("state")]
    [DataRow("assignment")]
    public void Tick_AdapterThrows_ReleasesEveryMemberAndStops(string fault)
    {
        Start();
        switch (fault)
        {
            case "gates": _mission.ReadGates().Returns(_ => throw new InvalidOperationException("test fault")); break;
            case "attackers": _mission.ReadAttackers().Returns(_ => throw new InvalidOperationException("test fault")); break;
            case "state": _agents[0].ThrowOnState = true; break;
            case "assignment": _agents[0].ThrowOnAssign = true; break;
        }
        TickAt(0.5f);
        Assert.AreEqual(0, AssignedAgents().Length);
        Assert.IsTrue(_agents.Take(12).All(agent => agent.ReleaseCount == 1));
        _logger.Received(1).LogError(Arg.Is<string>(message => message.Contains("test fault")));
        _mission.ClearReceivedCalls();
        TickAt(1f);
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
    }

    [TestMethod]
    public void Stop_OneReleaseThrows_StillAttemptsEveryOtherRelease()
    {
        Start();
        _agents[0].ThrowOnRelease = true;
        _service.Stop("mission-end");
        Assert.IsTrue(_agents.Take(12).All(agent => agent.ReleaseCount == 1));
        Assert.IsTrue(_agents.Skip(1).Take(11).All(agent => !agent.Slot.HasValue));
        _logger.Received().LogError(Arg.Is<string>(message => message.Contains("release fault")));
    }

    [TestMethod]
    public void Tick_FirstRecruitPartlyAssignsThenThrows_ReleasesCandidateAndStops()
    {
        _agents[0].ThrowAfterAssign = true;

        Start();

        Assert.AreEqual(0, AssignedAgents().Length);
        Assert.AreEqual(1, _agents[0].ReleaseCount);
        Assert.IsTrue(_agents.Skip(1).All(agent => agent.ReleaseCount == 0));
        _logger.Received(1).LogError(Arg.Is<string>(message => message.Contains("test fault")));
        _mission.ClearReceivedCalls();
        TickAt(0.5f);
        _mission.DidNotReceive().ReadGates();
        _mission.DidNotReceive().ReadAttackers();
    }

    [TestMethod]
    public void Tick_AgentThatAnotherSystemDirects_IsNotRecruitedButAMemberKeepsHisPlace()
    {
        _agents[0].State = _agents[0].State with { CanTakeOrders = false };
        Start();
        Assert.IsNull(_agents[0].Slot);
        foreach (var agent in _agents) agent.State = agent.State with { CanTakeOrders = false };
        TickAt(0.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
        Assert.IsTrue(_agents.All(agent => agent.ReleaseCount == 0));
    }

    [TestMethod]
    public void Tick_MemberTakenByAMachine_LeavesAlone()
    {
        Start();
        _agents[0].State = _agents[0].State with { IsDetached = true };
        TickAt(0.5f);
        Assert.AreEqual(1, _agents[0].ReleaseCount);
        Assert.AreEqual(1, _agents.Sum(agent => agent.ReleaseCount));
        Assert.AreEqual(12, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_FirstWaitingManCannotReachTheFront_TheNextOneGoes()
    {
        Start();
        var front = AssignedAgents().First(agent => agent.Slot!.Value.Index == 0);
        var blocked = AssignedAgents().First(agent => agent.Slot!.Value.Index == 3);
        var next = AssignedAgents().First(agent => agent.Slot!.Value.Index == 4);
        blocked.Reachable = slot => !slot.IsFront;
        front.State = front.State with { IsActive = false };
        TickAt(0.5f);
        Assert.AreEqual(0, next.Slot!.Value.Index);
        Assert.AreEqual(3, blocked.Slot!.Value.Index);
    }

    [TestMethod]
    public void Tick_SquadStillWalking_DoesNotCountAsNoProgress()
    {
        foreach (var agent in _agents) agent.AtSlot = false;
        Start();
        TickAt(60f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        foreach (var agent in _agents) agent.AtSlot = true;
        TickAt(61f);
        TickAt(90.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(91f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-progress hp=100");
    }

    [TestMethod]
    public void Tick_SquadNeverArrives_GivesUpAfterTwoMinutes()
    {
        foreach (var agent in _agents) agent.AtSlot = false;
        Start();
        TickAt(119.5f);
        Assert.AreEqual(12, AssignedAgents().Length);
        TickAt(120f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=no-arrival hp=100");
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_ShippedDefaults_SendSixFromASmallArmy()
    {
        _service = new SiegeGateLinkService(_mission, _logger, _outcome);
        Start();
        Assert.AreEqual(6, AssignedAgents().Length);
        Assert.AreEqual(3, AssignedAgents().Count(agent => agent.Slot!.Value.IsFront));
    }

    [TestMethod]
    public void Tick_OnlyMenInsideTheWallsAreFree_IsASkipNotAFailure()
    {
        foreach (var agent in _agents) agent.State = agent.State with { CanTakeOrders = false };
        Start();
        TickAt(30f);
        _outcome.Received(1).Skip(CheckId, "helms", "scene=helms reason=no-eligible-agents");
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_NoFrontSlotCanBeReached_GivesUpAfterTenSeconds()
    {
        foreach (var agent in _agents) agent.Reachable = slot => !slot.IsFront;
        Start();
        Assert.IsTrue(AssignedAgents().Length > 0);
        TickAt(9.5f);
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
        TickAt(10f);
        _outcome.Received(1).Fail(CheckId, "helms", "scene=helms reason=unreachable hp=100");
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_AllMembersLoseTheirSlotAtOnce_IsNoSkipInThatPoll()
    {
        foreach (var agent in _agents.Skip(12)) agent.State = agent.State with { CanTakeOrders = false };
        Start();
        var members = AssignedAgents();
        Assert.AreEqual(12, members.Length);
        foreach (var agent in _agents)
        {
            agent.Reachable = _ => false;
            agent.State = agent.State with { CanTakeOrders = false };
        }
        TickAt(0.5f);
        _outcome.DidNotReceiveWithAnyArgs().Skip(default!, default!, default!);
        Assert.AreEqual(0, AssignedAgents().Length);
    }

    [TestMethod]
    public void Tick_TheWholeSquadDies_EndsTheAttemptInThatPoll()
    {
        foreach (var agent in _agents.Skip(12)) agent.State = agent.State with { CanTakeOrders = false };
        foreach (var agent in _agents) agent.AtSlot = false;
        Start();
        foreach (var agent in _agents) agent.State = agent.State with { IsActive = false, CanTakeOrders = false };
        TickAt(120f);
        _outcome.Received(1).Skip(CheckId, "helms", "scene=helms reason=no-eligible-agents");
        _outcome.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    public void Tick_GateBrokenWhileOnlyTheStagingRankStands_IsNoPass()
    {
        foreach (var agent in _agents) agent.Reachable = slot => !slot.IsFront;
        Start();
        Assert.IsTrue(AssignedAgents().Length > 0);
        _mission.ReadGates().Returns(new SiegeGateLinkState(true, true, true, true, false, 0f));
        TickAt(5f);
        _outcome.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
        _outcome.Received(1).Skip(CheckId, "helms", "scene=helms reason=inner-destroyed");
    }

    private static SiegeGateLinkConfig Wide() => new SiegeGateLinkConfig { SquadMax = 24, SmallArmyMax = 12 };

    private void Start(float time = 0f)
    {
        Assert.IsTrue(_service.TryActivate(true));
        TickAt(time);
    }

    private void TickAt(float time)
    {
        _mission.Time.Returns(time);
        _service.Tick();
    }

    private FakeAgent[] AssignedAgents() => _agents.Where(agent => agent.Slot.HasValue).ToArray();

    private void ApplyReleaseTrigger(string trigger)
    {
        switch (trigger)
        {
            case "inner-destroyed": _gates = _gates with { InnerDestroyed = true, InnerHitPoints = 0f }; break;
            case "inner-open": _gates = _gates with { InnerOpen = true }; break;
            case "outer-repaired": _gates = _gates with { OuterDestroyed = false }; break;
            case "inner-missing": _gates = _gates with { HasInnerGate = false }; break;
            case "outer-missing": _gates = _gates with { HasOuterGate = false }; break;
            case "authority-lost": _mission.IsClientOrReplay.Returns(true); break;
            default: Assert.Fail($"Unknown release trigger: {trigger}"); break;
        }
    }

    private sealed class FakeAgent : ISiegeGateLinkAgentAdapter
    {
        public object Identity { get; } = new object();
        public GateSquadAgentState State { get; set; }
        public Func<GateSquadSlot, bool> Reachable { get; set; } = _ => true;
        public GateSquadSlot? Slot { get; private set; }
        public List<GateSquadSlot> AttemptedSlots { get; } = new List<GateSquadSlot>();
        public int ReleaseCount { get; private set; }
        public bool AtSlot { get; set; } = true;
        public bool IsAtSlot => Slot.HasValue && AtSlot;
        public bool ThrowOnState { get; set; }
        public bool ThrowOnAssign { get; set; }
        public bool ThrowAfterAssign { get; set; }
        public bool ThrowOnRelease { get; set; }

        public FakeAgent(int distance)
        {
            State = new GateSquadAgentState(true, true, true, true, true,
                false, false, false, false, false, true, distance * distance);
        }

        public GateSquadAgentState ReadState() => ThrowOnState
            ? throw new InvalidOperationException("test fault") : State;

        public bool TryAssignSlot(GateSquadSlot slot)
        {
            if (ThrowOnAssign) throw new InvalidOperationException("test fault");
            AttemptedSlots.Add(slot);
            if (!Reachable(slot)) return false;
            Slot = slot;
            if (ThrowAfterAssign) throw new InvalidOperationException("test fault");
            return true;
        }

        public void Release()
        {
            ReleaseCount++;
            if (ThrowOnRelease) throw new InvalidOperationException("release fault");
            Slot = null;
        }
    }
}
