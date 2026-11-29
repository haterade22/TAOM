using System;
using BehaviorTrees;
using TAOM.Core.Logging;

namespace BehaviorTreeWrapper.AbstractDecoratorsListeners;

public class BannerlordBTTickListener : BTListener
{
    public double SecondsTillEvent { get; }

    internal BannerlordBTTickListener(double secondsTillEvent, BehaviorTree tree, BTEventDecorator notifies)
        : base(tree, notifies)
    {
        SecondsTillEvent = secondsTillEvent;
    }

    /// <summary>Notifies, and counts a throw instead of letting it end the mission tick (as NotifyAll does).</summary>
    internal void TryNotify(object[] data)
    {
        try { Notify(data); }
        catch (Exception ex) { Outcomes.Swallowed("BehaviorTreeWrapper", "BannerlordBTTickListener.Notify", ex); }
    }

    public override void Subscribe()
    {
        base.Subscribe();
        BehaviorTreeBannerlordWrapper.Instance.Subscribe(this);
    }

    public override void UnSubscribe()
    {
        BehaviorTreeBannerlordWrapper.Instance.UnSubscribe(this);
    }
}
