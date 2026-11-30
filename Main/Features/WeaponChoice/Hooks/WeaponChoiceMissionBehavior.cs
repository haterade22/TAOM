using System;
using System.Globalization;
using System.Threading;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.MountDespawn.Hooks;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// Polearms against a charge (#1666, docs/features/weapon-choice.md). Twice a second, in a field
/// battle, <see cref="ChargeWatcher"/> asks of every foot formation whether enemy melee cavalry
/// rides at it; every frame <see cref="ChargeOrders"/> works off the stat updates and wield orders
/// a change left. Sieges and sally-outs are left to the stat pass alone. A fresh instance is built
/// for every mission.
///
/// Type Other, not Logic: this class derives from MissionBehavior, and Logic makes vanilla add a
/// null to MissionLogics. An exception never takes the battle down: the first one ends every
/// charge state and stops the scan, while the queued stat updates still run so that no soldier
/// keeps a raised favour; a second one stops the behaviour. Both teardown paths call
/// <see cref="Finish"/>, which is safe to repeat. The check line is written for a mission that was
/// a field battle, never for a town or an arena.
///
/// Dropped from a co-op session (CoopMissionRoles: Unsafe): whether a wield order given on the
/// owning peer reaches the other peers' copies of the soldier is not known.
/// </summary>
public sealed class WeaponChoiceMissionBehavior : MissionBehavior
{
    private const float ScanIntervalSeconds = 0.5f;

    private static int _missionSerial;

    private readonly WeaponChoiceSettingsProvider _settings;
    private readonly ChargeBoard _board;
    private readonly IOutcomeLog _outcomes;
    private readonly IModLogger _logger;
    private readonly ChargeOrders _orders;
    private readonly ChargeWatcher _watcher;
    private readonly string _key;

    private float _accumulator;
    private bool _watching;
    private bool _armed;
    private bool _chargeSeenOn;
    private bool _faulted;
    private bool _stopped;
    private bool _finished;

    public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

    public WeaponChoiceMissionBehavior(WeaponChoiceSettingsProvider settings, ChargeBoard board, IOutcomeLog outcomes, IModLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _outcomes = outcomes ?? throw new ArgumentNullException(nameof(outcomes));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _orders = new ChargeOrders(agent => _watcher!.IsStillCharged(agent), _logger.LogWarning);
        _watcher = new ChargeWatcher(_board, _orders);
        _key = "m" + Interlocked.Increment(ref _missionSerial).ToString(CultureInfo.InvariantCulture);
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (_stopped || _finished)
            return;
        try
        {
            var mission = Mission;
            _orders.Drain(mission.CurrentTime, ordersAllowed: _watching && !_faulted);
            if (_faulted)
                return;
            if (dt > 0f && FiniteFloatValidator.IsFinite(dt))
                _accumulator += dt;
            if (!(_accumulator >= ScanIntervalSeconds))
                return;
            var step = _accumulator;
            _accumulator = 0f;
            var battle = mission.IsFieldBattle && MountDespawnMissionGate.IsEligible(mission);
            _armed |= battle;
            _watching = battle && _settings.IsChargeEnabled;
            _chargeSeenOn |= _watching;
            _watcher.Scan(mission, step, _watching);
        }
        catch (Exception ex)
        {
            OnFault(ex);
        }
    }

    private void OnFault(Exception ex)
    {
        _logger.LogError($"[WeaponChoice] {(_faulted ? "stopped" : "charge watch off")} for this mission after {ex.GetType().Name}: {ex.Message}");
        if (_faulted)
        {
            _stopped = true;
            _board.Clear();
            _orders.Clear();
            return;
        }
        _faulted = true;
        try
        {
            _watcher.ReleaseAll(Mission);
        }
        catch (Exception inner)
        {
            _stopped = true;
            _board.Clear();
            _orders.Clear();
            _outcomes.Swallowed("WeaponChoice", "ReleaseAll", inner);
        }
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

    private void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        _board.Clear();
        _orders.Clear();
        _watcher.Clear();
        if (!_armed)
            return;
        try
        {
            WeaponChoiceChecks.Charge(_outcomes, _key, _faulted, _chargeSeenOn,
                _watcher.Onsets, _orders.Orders, _orders.Sampled, _orders.Held);
        }
        catch (Exception ex)
        {
            _outcomes.Swallowed("WeaponChoice", "Finish", ex);
        }
    }
}
