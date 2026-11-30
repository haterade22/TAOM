using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.LightenTheHost.Hooks;

/// <summary>
/// Which missions Lighten the Host may lighten: single-player field battles, the campaign's and Custom
/// Battle's, in deployment or battle. An allowlist, like <c>MountDespawnMissionGate</c>: sieges,
/// hideouts, arenas, towns and multiplayer never qualify. Deployment counts so a field battle is
/// lightened before the fighting: its first wave is spawned by then.
/// </summary>
public static class LightenTheHostMissionGate
{
    public static bool IsEligible(Mission mission)
    {
        if (mission == null || GameNetwork.IsSessionActive || GameNetwork.IsDedicatedServer) return false;
        if (mission.Mode != MissionMode.Battle && mission.Mode != MissionMode.Deployment) return false;
        if (!mission.IsFieldBattle) return false;
        return mission.CombatType == Mission.MissionCombatType.Combat;
    }
}
