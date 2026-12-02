using System.Collections.Generic;
using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Adapters;

public interface ISiegeGateLinkMissionAdapter
{
    string SceneName { get; }
    float Time { get; }
    bool IsSiegeBattle { get; }
    bool IsClientOrReplay { get; }
    bool IsDeploymentFinished { get; }
    SiegeGateLinkState ReadGates();
    IReadOnlyList<ISiegeGateLinkAgentAdapter> ReadAttackers();
}
