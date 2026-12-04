using System;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.SignatureStrikes.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Mission boundary for the troop roles (#1649): opens the gate, warms the profile cache, runs the rally aura and closes
/// the gate again, and asks one stat update of each marksman already on the field once the gate is open (#1649). The damage, stamina and marksman traits act through the models and hooks that read the profiles
/// (<see cref="TroopRoleHooks"/>); the rally aura and the auras of #1652 slice 7 are the traits this behavior applies itself, through
/// <see cref="AuraPulse"/>, which writes the morale of the allied soldiers this peer owns (co-op role AgentOwner, by
/// the invariant <c>DreadAgentGate.CanAffect</c> holds: an AI controller and a morale component). A hero is warmed as a
/// captain when he is built, and the engine names a side's general (Team.GeneralAgent, set by
/// GeneralsAndCaptainsAssignmentLogic when the side has spawned) in OnBattleSideSpawned, where the runtime upgrades him
/// to a commander and the rally aura takes him on as a source if his new profile has one. MUST be <c>: MissionLogic</c>
/// (rca-looter-battle-nre-2026-05-24.md). The gate (the MCM switch, a row to read, and the signature strikes' mission
/// rule: combat outside arenas and tournaments, no multiplayer) is decided on the first tick, because
/// OnBehaviorInitialize never runs for a behavior a feature module adds (#606). Soldiers built after that tick are
/// warmed as they arrive, on the main thread; a miss that comes later is resolved by the model that asked, which is
/// safe from any thread. The gate also reads the mission's static conditions once (<see cref="MissionConditionsReader"/>, #1652) and
/// hands them to the runtime before the cache is warmed, so no profile is built without them. The cache and the flag are cleared on both teardown paths. The check lines (#1649, TroopRoleChecks):
/// the armed line on the first tick, the others once at the end, written before the clear and only when the gate was open.
/// Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class TroopRolesMissionLogic : MissionLogic
{
    private readonly TroopRoleRuntime _runtime;
    private readonly AuraPulse _pulse;
    private readonly TeamBattleTicker _board;
    private readonly IOutcomeLog _outcomes;
    private bool _decided;
    private bool _finished;
    private float _liveFrom;
    private float _lastLiveTick;

    public TroopRolesMissionLogic(TroopRoleRuntime runtime, IOutcomeLog outcomes)
    {
        _runtime = runtime;
        _outcomes = outcomes;
        _pulse = new AuraPulse(runtime);
        _board = new TeamBattleTicker(runtime);
    }

    /// <summary>Decides the gate on the first tick. While it is open the waiting hits are taken whatever the mode (a hideout assault is fought in Stealth); the auras and the board run only while the battle is on (not in deployment, when no morale is moving).</summary>
    public override void OnMissionTick(float dt)
    {
        MissionThreadGuard.MarkMainThread();
        if (!_decided)
        {
            _decided = true;
            Decide();
        }
        if (_runtime.Live)
            _board.TickHits(_lastLiveTick = Mission.CurrentTime);
        if (_runtime.Live && Mission.Mode == MissionMode.Battle)
        {
            _pulse.Tick(Mission, Mission.CurrentTime);
            _board.Tick(Mission, Mission.CurrentTime);
        }
    }

    private void Decide()
    {
        try
        {
            Open();
        }
        catch (Exception ex)
        {
            _pulse.Clear();
            _runtime.Clear();
            _runtime.Logger.LogError($"[TroopRoles] gate failed, no troop has a role this mission: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    private void Open()
    {
        var mcm = _runtime.Settings.Enabled;
        var rows = _runtime.Resolver.HasAnyRows;
        var eligible = mcm && rows && SignatureMissionGate.IsEligible(Mission);
        _runtime.Logger.LogInfo($"[TroopRoles] mission gate: eligible={eligible} MCM={mcm} rows={rows} combatType={Mission?.CombatType}");
        var reading = eligible ? MissionConditionsReader.Read(Mission, _runtime.Resolver.Conditions, _runtime.Logger) : default;
        if (eligible)
        {
            _runtime.SetConditions(reading.Conditions);
            _runtime.Logger.LogInfo(reading.ToLogLine());
        }
        TroopRoleChecks.Armed(_outcomes, _runtime.Telemetry.BeginMission(), mcm, rows, eligible, _runtime.Resolver.RowCount, reading.Conditions);
        if (!eligible)
            return;
        foreach (var agent in Mission.AllAgents)
            Warm(agent);
        _liveFrom = _lastLiveTick = Mission.CurrentTime;
        _pulse.GateOpened(Mission, _liveFrom);
        _runtime.GoLive();
        TroopRoleHooks.RefreshMarksmen(Mission.AllAgents);
    }

    public override void OnBattleSideSpawned(BattleSideEnum side)
    {
        base.OnBattleSideSpawned(side);
        foreach (var team in Mission.GetTeamsOfSide(side))
        {
            var general = team.GeneralAgent;
            _runtime.NameGeneral(general?.Character);
            if (_runtime.Live)
                _pulse.TryRegister(general, Mission.CurrentTime);
        }
    }

    public override void OnAgentBuild(Agent agent, Banner banner)
    {
        base.OnAgentBuild(agent, banner);
        if (_runtime.Live)
            Warm(agent);
    }

    private void Warm(Agent agent)
    {
        if (agent == null || !agent.IsHuman)
            return;
        _runtime.Warm(agent);
        _pulse.TryRegister(agent, Mission.CurrentTime);
    }

    /// <summary>A removal can come off the main thread (#634): the board only marks a general's death for its next tick (#1652).</summary>
    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        GuardedRemoval.Run("TroopRoles", "TroopRolesMissionLogic.OnAgentRemoved",
            () => { base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow); _board.NoteRemoved(affectedAgent, affectorAgent, agentState); });
    }

    protected override void OnEndMission()
    {
        Finish();
        base.OnEndMission();
    }

    public override void OnRemoveBehavior()
    {
        Finish();
        base.OnRemoveBehavior();
    }

    /// <summary>True while the gate is open: the command trial's roles step reads it (#1649).</summary>
    internal bool IsLive => _runtime.Live;

    /// <summary>The counts so far, gathered as the mission end gathers them. Main thread.</summary>
    internal TroopRoleSnapshot ReadSnapshot() => TroopRoleMissionEnd.Read(_runtime, _pulse, _lastLiveTick - _liveFrom);

    /// <summary>Both teardown paths run it; the second does nothing. The check lines are written before the state they read is cleared.</summary>
    private void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        try
        {
            if (_runtime.Live)
                TroopRoleMissionEnd.Write(_outcomes, _runtime, _pulse, _lastLiveTick - _liveFrom);
        }
        catch (Exception ex)
        {
            _runtime.Logger.LogError($"[TroopRoles] the mission end failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _pulse.Clear();
            _board.Clear();
            _runtime.Clear();
        }
    }
}
