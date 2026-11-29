using System;
using BehaviorTrees;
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
        new BannerlordBTTickListener(0.0, new StubTree(), notifiable);

    [TestMethod]
    public void OnMissionTick_AThrowingTickListener_DoesNotStopTheOthers_OrEscape()
    {
        var bad = new Notifiable { Throws = true };
        var good = new Notifiable();
        _logic.Subscribe(Tick(good));
        _logic.Subscribe(Tick(bad));

        _logic.OnMissionTick(0.1f);

        Assert.AreEqual(1, bad.Calls);
        Assert.AreEqual(1, good.Calls, "the listener behind the throwing one must still be notified");
    }

    [TestMethod]
    public void Subscribe_TheSameTickListenerTwice_NotifiesOncePerTick()
    {
        var notifiable = new Notifiable();
        BannerlordBTTickListener listener = Tick(notifiable);
        _logic.Subscribe(listener);
        _logic.Subscribe(listener);

        _logic.OnMissionTick(0.1f);

        Assert.AreEqual(1, notifiable.Calls);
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
