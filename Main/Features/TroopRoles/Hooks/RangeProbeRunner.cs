using System;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine boundary of the #1680 range probe for longbowmen built after the gate (<see cref="RangeProbeQueue{TAgent}"/>). Ticked on the main thread
/// from <see cref="TeamBattleTicker.TickHits"/> on every live frame, whatever the mission's mode, because the queue is filled at every spawn while the
/// gate is live (a hideout is fought in Stealth); with no soldier waiting it returns on one count test. A throw stands the queue down for the mission (<see cref="RangeProbeQueue{TAgent}.StandDown"/>) after one log line, and
/// the check line then skips as before. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class RangeProbeRunner : IRangeProbeWorld<Agent>
{
    private readonly TroopRoleRuntime _runtime;

    public RangeProbeRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    public void Tick()
    {
        var queue = _runtime.RangeProbes;
        if (queue.Count == 0)
            return;
        try
        {
            queue.Tick(this);
        }
        catch (Exception ex)
        {
            queue.StandDown();
            _runtime.Logger.LogError($"[TroopRoles] the range probe stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    public bool Wanted => _runtime.Telemetry.WantsRangeProbe;

    public bool IsAlive(Agent agent) => AgentSlotIdentity.IsCurrentOccupant(agent) && agent.IsActive();

    public bool IsReady(Agent agent) => TroopRoleHooks.RangedInHand(agent);

    public void Probe(Agent agent) => TroopRoleHooks.ProbeRangeAfterGate(_runtime, agent);
}
