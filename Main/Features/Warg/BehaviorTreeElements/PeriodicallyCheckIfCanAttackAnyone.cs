using BehaviorTrees;
using BehaviorTreeWrapper.BlackBoardClasses;
using BehaviorTreeWrapper.Decorators;
using TAOM.Adapters;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

public class PeriodicallyCheckIfCanAttackAnyone : WaitNSecondsTickDecorator, IBTBannerlordBase
{
    BTBlackboardValue<Agent> _agent;
    // Passed in by WargBehaviorTree.BuildTree, which resolves it once per tree (once per warg per
    // mission), never per evaluation: the tree's root runs every mission tick. An instance field,
    // not a static, so a module reload can never keep a factory from a disposed container.
    private readonly IMissionAdapterFactory _adapterFactory;

    public PeriodicallyCheckIfCanAttackAnyone(IMissionAdapterFactory adapterFactory) : base(0.2)
    {
        _adapterFactory = adapterFactory;
    }
    public BTBlackboardValue<Agent> Agent { get => _agent; set => _agent = value; }
    public override bool Evaluate() => WargBiteScan.AnyLikelyBite(Agent.GetValue(), _adapterFactory);

    public override void Notify(object[] data) { }
}

public class CheckOnceIfCanAttackEnemy : BTReturnFalseDecorator, IBTBannerlordBase
{
    BTBlackboardValue<Agent> _agent;
    // Passed in by WargBehaviorTree.BuildTree, which resolves it once per tree (once per warg per
    // mission), never per evaluation: the tree's root runs every mission tick. An instance field,
    // not a static, so a module reload can never keep a factory from a disposed container.
    private readonly IMissionAdapterFactory _adapterFactory;

    public CheckOnceIfCanAttackEnemy(IMissionAdapterFactory adapterFactory)
    {
        _adapterFactory = adapterFactory;
    }

    public BTBlackboardValue<Agent> Agent { get => _agent; set => _agent = value; }

    public override bool Evaluate() => WargBiteScan.AnyLikelyBite(Agent.GetValue(), _adapterFactory);
}
