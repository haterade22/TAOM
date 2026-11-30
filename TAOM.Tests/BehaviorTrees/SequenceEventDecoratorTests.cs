using BehaviorTrees;
using BehaviorTrees.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.BehaviorTrees;

/// <summary>
/// A <c>Sequence</c> whose child sits behind a closed event gate must subscribe the child's gate and wait.
/// It used to subscribe its own decorator, which is null on an undecorated parent and threw, which stopped the tree.
/// </summary>
[TestClass]
public class SequenceEventDecoratorTests
{
    private sealed class RecordingListener : BTListener
    {
        public int Subscribed;
        public RecordingListener(global::BehaviorTrees.BehaviorTree tree, IBTNotifiable notifies) : base(tree, notifies) { }
        public override void Subscribe() => Subscribed++;
        public override void UnSubscribe() { }
    }

    private sealed class ClosedGate : BTEventDecorator
    {
        public RecordingListener? Recorder;
        public override bool Evaluate() => false;
        public override void Notify(object[] data) { }
        public override void CreateListener() { Recorder = new RecordingListener(Tree, this); Listener = Recorder; }
    }

    private sealed class DoNothingTask : BTTask
    {
        public override BTTaskStatus Execute() => BTTaskStatus.FinishedWithTrue;
    }

    private sealed class GatedSequenceTree : global::BehaviorTrees.BehaviorTree
    {
        public ClosedGate Gate { get; } = new ClosedGate();
        public GatedSequenceTree() : base(10) { }

        public static GatedSequenceTree Build()
        {
            var tree = new GatedSequenceTree();
            StartBuildingTree(tree)
                .AddSequence("gated", tree.Gate).AddTask(new DoNothingTask()).Up()
                .Finish();
            return tree;
        }
    }

    [TestMethod]
    public void ChildBehindAClosedEventGate_SubscribesTheChildsGate_AndTheTreeKeepsRunning()
    {
        GatedSequenceTree tree = GatedSequenceTree.Build();

        tree.RunTree();

        Assert.IsTrue(tree.IsRunning, "the Sequence threw on its own (missing) decorator, which stops the tree");
        Assert.AreEqual(1, tree.Gate.Recorder!.Subscribed, "the waiting child's gate must be subscribed");
    }
}
