using System;
using BehaviorTrees;
using BehaviorTrees.Nodes;
using BehaviorTreeWrapper;
using BehaviorTreeWrapper.AbstractDecoratorsListeners;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.AdvancedCombat;

namespace TAOM.Tests.BehaviorTreeWrapper;

/// <summary>
/// The tick-listener list that <c>BehaviorTreeMissionLogic.OnMissionTick</c> walks every frame: one throwing listener
/// must not stop the mission tick, a listener subscribed twice fires once, and unsubscribing after mission end is safe.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BehaviorTreeMissionLogicTickListenerTests
{
    private BehaviorTreeMissionLogic _logic = null!;

    private sealed class StubTree : global::BehaviorTrees.BehaviorTree
    {
        public StubTree() : base(10) { }
    }

    private sealed class Notifiable : BTEventDecorator
    {
        public int Calls;
        public bool Throws;

        public override bool Evaluate() => true;
        public override void CreateListener() { }

        public override void Notify(object[] data)
        {
            Calls++;
            if (Throws) throw new InvalidOperationException("listener failed");
        }
    }

    private sealed class GateTree : global::BehaviorTrees.BehaviorTree
    {
        public GateTree() : base(10) { }

        public static GateTree Build(Notifiable gate)
        {
            var tree = new GateTree();
            StartBuildingTree(tree).AddSequence("gated", gate).AddTask(new NoopTask()).Up().Finish();
            return tree;
        }
    }

    private sealed class NoopTask : BTTask
    {
        public override BTTaskStatus Execute() => BTTaskStatus.FinishedWithTrue;
    }

    /// <summary>The gate is built into a real tree, so a completed notification can reach its parent and the tree.</summary>
    private static (Notifiable Gate, GateTree Tree) GateInATree(bool throws)
    {
        var gate = new Notifiable { Throws = throws };
        return (gate, GateTree.Build(gate));
    }

    [TestInitialize]
    public void Setup()
    {
        MissionThreadGuard.ResetForTests();
        MissionThreadGuard.MarkMainThread();
        _logic = new BehaviorTreeMissionLogic();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _logic.OnEndMissionInternal();
        MissionThreadGuard.ResetForTests();
    }

    private static BannerlordBTTickListener Tick(Notifiable notifiable) =>
        new BannerlordBTTickListener(0.0, notifiable.Tree, notifiable);

    [TestMethod]
    public void OnMissionTick_AThrowingTickListener_DoesNotStopTheOthers_OrEscape()
    {
        var (bad, _) = GateInATree(throws: true);
        var (good, goodTree) = GateInATree(throws: false);
        _logic.Subscribe(Tick(good));
        _logic.Subscribe(Tick(bad));

        _logic.OnMissionTick(0.1f);

        Assert.AreEqual(1, bad.Calls);
        Assert.AreEqual(1, good.Calls, "the listener behind the throwing one must still be notified");
        Assert.IsTrue(goodTree.ShouldRunNextTick, "the good listener must finish its notification, not throw on a tree-less gate");
    }

    [TestMethod]
    public void Subscribe_TheSameTickListenerTwice_NotifiesOncePerTick()
    {
        var (notifiable, _) = GateInATree(throws: false);
        BannerlordBTTickListener listener = Tick(notifiable);
        _logic.Subscribe(listener);
        _logic.Subscribe(listener);

        _logic.OnMissionTick(0.1f);

        Assert.AreEqual(1, notifiable.Calls);
    }

    [TestMethod]
    public void Subscribe_TheSameEventListenerTwice_IsListedOnce_AndOneUnSubscribeRemovesIt()
    {
        var listener = new BannerlordBTListener(SubscriptionPossibilities.OnAgentPanicked, new StubTree(), new Notifiable());
        _logic.Subscribe(listener);
        _logic.Subscribe(listener);

        Assert.AreEqual(1, _logic.GetAllListeners().Count);
        _logic.UnSubscribe(listener);
        Assert.AreEqual(0, _logic.GetAllListeners().Count);
    }

    [TestMethod]
    public void UnSubscribe_AfterTheMissionEnded_DoesNotThrow()
    {
        var listener = new BannerlordBTListener(SubscriptionPossibilities.OnAgentPanicked, new StubTree(), new Notifiable());
        _logic.Subscribe(listener);
        _logic.OnEndMissionInternal();

        _logic.UnSubscribe(listener);
    }
}
