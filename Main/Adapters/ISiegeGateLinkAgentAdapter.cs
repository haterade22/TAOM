using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Adapters;

public interface ISiegeGateLinkAgentAdapter
{
    object Identity { get; }
    GateSquadAgentState ReadState();
    bool IsAtSlot { get; }
    bool TryAssignSlot(GateSquadSlot slot);
    void Release();
}
