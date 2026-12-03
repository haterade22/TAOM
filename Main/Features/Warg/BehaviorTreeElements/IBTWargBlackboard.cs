using BehaviorTrees;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

public interface IBTWargBlackboard : IBTBlackboard
{
    BTBlackboardValue<Agent> AgentHitBy { get; set; }
    BTBlackboardValue<int> RageAttackAmount { get; set; }
    BTBlackboardValue<bool> FirstAttack { get; set; }

    /// <summary>When the rage began or last struck, in mission seconds; null = no rage.</summary>
    BTBlackboardValue<float?> RageAttackStartTime { get; set; }
}
