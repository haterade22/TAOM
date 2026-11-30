using System;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Hears when a soldier may have taken a standard up (#1652 slice 7) and nominates him to the aura pulse, which checks that he carries one. The engine tells three ways:
/// <c>BannerBearerLogic.OnBannerBearerAgentUpdated(agent, true)</c> when it makes a man a bearer at deployment (<c>BannerBearerLogic.UpdateAgent</c>, line 757);
/// <c>Mission.OnItemPickUp(agent, item)</c> when a man picks a banner up from the ground, which is how a standard passes from a fallen bearer to the next man
/// (<c>Agent.cs:3571</c>, after the item is in his equipment); and the agent build of a reinforcement bearer, which the mission logic already warms. A bearer who
/// loses the standard raises no event: the pulse sees that he carries none and lets him go. A handler runs on whatever thread the engine raised the event from,
/// so it writes nothing but the nomination (<see cref="AuraSourceBook{TSource}.Nominate"/>, a thread-safe queue). Main thread to attach and detach. Boundary code,
/// game-tested (ADR-008).
/// </summary>
internal sealed class BannerBearerWatch
{
    private readonly Action<Agent> _nominate;
    private Mission? _mission;
    private BannerBearerLogic? _logic;

    public BannerBearerWatch(Action<Agent> nominate) => _nominate = nominate;

    /// <summary>Starts listening in this mission. A mission with no banner logic (it is in every field battle and siege) is listened to for pickups only.</summary>
    public void Attach(Mission mission)
    {
        Detach();
        _mission = mission;
        _logic = mission.GetMissionBehavior<BannerBearerLogic>();
        if (_logic != null)
            _logic.OnBannerBearerAgentUpdated += OnBearerUpdated;
        mission.OnItemPickUp += OnPickUp;
    }

    /// <summary>Stops listening; safe to call twice.</summary>
    public void Detach()
    {
        if (_logic != null)
            _logic.OnBannerBearerAgentUpdated -= OnBearerUpdated;
        if (_mission != null)
            _mission.OnItemPickUp -= OnPickUp;
        _logic = null;
        _mission = null;
    }

    private void OnBearerUpdated(Agent agent, bool willBecomeBannerBearer)
    {
        if (willBecomeBannerBearer && agent != null)
            _nominate(agent);
    }

    private void OnPickUp(Agent agent, SpawnedItemEntity item)
    {
        if (agent != null && item != null && BannerBearerLogic.IsBannerItem(item.WeaponCopy.Item))
            _nominate(agent);
    }
}
