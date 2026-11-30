using System;
using TAOM.Features.CultureDoctrine.Doctrines;
using TAOM.Features.CultureDoctrine.Domain;
using TAOM.Features.CultureDoctrine.Hooks.Behaviors;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.CultureDoctrine.Hooks.Tactics;

/// <summary>
/// The vanilla tactic lifecycle (<c>TacticDefensiveEngagement</c>, `TacticDefensiveEngagement.cs`)
/// written once, driven by a <see cref="DoctrinePlan"/>: formation split, battle-joined test,
/// formation-set change test, the pure <see cref="TacticPhaseMachine"/>, then the phase table
/// through <see cref="BehaviorWeightApplier"/>. A subclass supplies the plan, a pure weight
/// function over a <see cref="TeamQuerySnapshot"/>, and any per-apply positions.
///
/// <para>
/// Every member runs on the team-AI tick (`Team.Tick` -> `TeamAI.Tick`), where vanilla's
/// tactics run: the async AI thread in normal play, and the main thread during deployment
/// (`DeploymentMissionController.SetupAIOfEnemyTeam` calls `ResetTactic` and `Team.Tick(0)`)
/// and in fast-forward. Never concurrently with `OnMissionTick`, which `Mission.OnPreTick`
/// serialises through `WaitTickCompletion`. The rules that follow: the only state is what the
/// engine hands over plus immutable values from the constructor; no IoC, no settings, no logger;
/// every override body is wrapped, and a throw sets <see cref="Failed"/>, after which the weight
/// is 0 and the tick does nothing; formations keep the last-applied weights until the next
/// `MakeDecision` (at most 5 s), which then switches unconditionally because
/// `ResetTacticalPositions` returns false here, as in the six position-free vanilla tactics
/// (DefensiveLine, DefensiveRing and HoldChokePoint return true and re-check the 1.5x on the way
/// out). The status line reads <see cref="Status"/>.
/// </para>
///
/// <para>
/// Over ADR-002's 150 lines: this is the one place the vanilla tactic lifecycle exists in TAOM
/// (vanilla's are 180 to 370 lines each) and the eleven tactics on top are 9 to 50 lines. The
/// split code writes <c>TacticComponent</c>'s protected fields and cannot leave the class; the
/// decisions are in <see cref="TacticPhaseMachine"/>, <see cref="DoctrineWeights"/>,
/// <see cref="FormationSlots"/>, <see cref="VolleyControl"/> and <see cref="BehaviorWeightApplier"/>.
/// The horse stand's dismount order and its release (<see cref="RefreshStand"/>, <see cref="OnCancel"/>)
/// live here too, because they need the private formation seats and the snapshot; they are inert for
/// the tactics that never stand (<see cref="StandPolicy"/> stays null).
/// </para>
/// </summary>
public abstract class TaomTacticBase : TacticComponent
{
    private readonly DoctrinePlan _basePlan;
    private readonly float _multiplier;
    private readonly TacticPhaseMachine _machine = new TacticPhaseMachine();
    private readonly VolleyControl _volley = new VolleyControl();
    private Formation? _cavalry;
    private Formation? _secondInfantry;
    private Formation? _leftWing;
    private Formation? _rightWing;
    private Formation? _vanguard;
    private bool _joined;
    private bool _standing;
    private volatile bool _failed;
    private volatile DoctrinePlan _plan;
    private volatile string _status = "idle";
    private string _statusSuffix = "";

    protected TaomTacticBase(Team team, DoctrinePlan plan, float multiplier)
        : base(team)
    {
        _basePlan = plan ?? throw new ArgumentNullException(nameof(plan));
        _plan = plan;
        _multiplier = multiplier;
    }

    /// <summary>The plan this tactic runs now: its own, or the variant for a team that holds a routed foot vanguard
    /// (<see cref="DoctrinePlan.PlanFor"/>), chosen at every recount.</summary>
    public DoctrinePlan Plan => _plan;
    public bool Failed => _failed;
    public string Status => _status;

    /// <summary>The catalog's engagement distances, written once by the installer on the main
    /// thread in <c>EarlyStart</c> before the team ticks, then read on the team-AI tick and
    /// handed to every TAOM behaviour this tactic applies.</summary>
    public EngagementTunables Engagement { get; internal set; } = EngagementTunables.Default;

    /// <summary>Set once by the installer, on the main thread in <c>EarlyStart</c> before the team
    /// ticks, for an AI team whose culture opts into the horse stand with the switch on; null means
    /// this tactic never stands. Only the tactics on <c>BracedDefend</c> read it.</summary>
    internal HorseStandPolicy? StandPolicy { get; set; }

    /// <summary>The stand's numbers, written with <see cref="StandPolicy"/>.</summary>
    internal HorseStandTunables StandTunables { get; set; } = HorseStandTunables.Default;

    /// <summary>True from the first Defend phase in which the gate passed until the tactic is
    /// cancelled (<see cref="RefreshStand"/> latches it; <see cref="OnCancel"/> ends it in full).
    /// Written on the team-AI thread; Fell Foes' archer rule also reads it on the main thread through
    /// <c>TeamTacticProbe.IsHorseStanding</c>, where a stale read costs one second.</summary>
    internal bool Standing => _standing;

    internal Formation? MainInfantry => _mainInfantry;
    internal Formation? SecondInfantry => _secondInfantry;
    internal Formation? Archers => _archers;
    internal Formation? Vanguard => _vanguard;

    /// <summary>Set in <see cref="BeforeApply"/> by a tactic whose infantry holds a position.</summary>
    internal WorldPosition DefensePosition { get; set; } = WorldPosition.Invalid;

    /// <summary>Set in <see cref="BeforeApply"/> by a wall holding a choke: the direction to face
    /// there. Zero (the default) keeps the wall facing its enemy.</summary>
    internal Vec2 DefenseFacing { get; set; }

    /// <summary>Set in <see cref="BeforeApply"/> by a wall holding an insurmountable choke: face the
    /// live enemy (vanilla's <c>FacingOrderLookAtEnemy</c>) instead of <see cref="DefenseFacing"/>.</summary>
    internal bool DefenseLookAtEnemy { get; set; }

    /// <summary>Set in <see cref="BeforeApply"/> by a wall holding a choke: the frontage to fill.
    /// Zero (the default) keeps the wall's own frontage.</summary>
    internal float DefenseWidth { get; set; }

    /// <summary>Set in <see cref="BeforeApply"/> by a tactic with a second infantry line.</summary>
    internal WorldPosition SecondLinePosition { get; set; } = WorldPosition.Invalid;

    /// <summary>Set in <see cref="BeforeApply"/> by a tactic that uses <c>BehaviorDefensiveRing</c>.</summary>
    internal TacticalPosition? RingPosition { get; set; }

    protected abstract float Weigh(in TeamQuerySnapshot snapshot);

    /// <summary>The factor a stand-capable wall puts on its weight (<see cref="HorseStand.StandEdge"/>
    /// while the gate passes), 1 for a team that never stands.</summary>
    protected float StandEdge(in TeamQuerySnapshot snapshot) =>
        StandPolicy == null ? 1f : HorseStand.WeightFactor(in snapshot, StandTunables);

    /// <summary>Starts the horse stand the first time the gate passes in a Defend phase and, once
    /// started, keeps the dismount ordered through Defend. The stand is a latch: the gate's flicker
    /// and the Defend/Engage flip do not end it, only <see cref="OnCancel"/> does. Returns true on
    /// the call that started it, so a tick can ask for a re-apply. Team-AI tick only.</summary>
    protected bool RefreshStand(TacticPhase phase)
    {
        var started = !_standing && phase == TacticPhase.Defend && StandPolicy != null
            && HorseStand.Applies(TakeSnapshot(), StandTunables);
        _standing |= started;
        if (_standing && phase == TacticPhase.Defend)
            DismountForStand();
        return started;
    }

    // One way: nothing here ever orders a Mount, so riders who got off stay off, and the horses stay on
    // the field (the AI only seeks a loose mount under a Mount riding order, HumanAIComponent.cs:267).
    // Idempotent: a formation ignores a riding order it already holds, so a repeat costs one compare per
    // seat. `Formation.SetRidingOrder` is what vanilla's SetFiringOrder is, an order setter called from
    // the AI tick (BehaviorGeneral.cs:90). Riders without a horse read as infantry
    // (`FormationQuerySystem.cs:440-445`, 5 s cache), so the seat's Holds() check fails, the recount
    // runs and vanilla's merge folds them into the wall (`TacticComponent.cs:347+`). Never the horse
    // archers (their seat is not in the list), and never a team that is the player's. The wall splits
    // (1/1/2/1 and 2/1/2/1) pass vanguard null, so a routed HeavyCavalry formation is no separate seat
    // here: seated as cavalry it is dismounted with the rest.
    private void DismountForStand()
    {
        if (StandPolicy == null || !StandPolicy.Dismount || Team.IsPlayerTeam)
            return;
        Dismount(_leftCavalry);
        Dismount(_rightCavalry);
        Dismount(_cavalry);
        // A unit added to a formation takes its riding order (Formation.cs:2322), so the wall that
        // absorbs the dismounted riders must hold the order too.
        Dismount(_mainInfantry);
        Dismount(_secondInfantry);
    }

    // A remote co-op human's formation is not AI-controlled and keeps the orders its owner gave it.
    private static void Dismount(Formation? formation)
    {
        if (formation != null && formation.IsAIControlled)
            formation.SetRidingOrder(RidingOrder.RidingOrderDismount);
    }

    // The stand is over: every formation of the team still ordered to dismount, empty ones included,
    // goes back to Free. An emptied cavalry formation would otherwise keep the order and hand it to
    // reinforcements who join it (Formation.cs:2322). Free never remounts anyone: the AI seeks a
    // loose mount only under a Mount order (HumanAIComponent.cs:267).
    private void ReleaseDismount()
    {
        if (!_standing || StandPolicy == null || !StandPolicy.Dismount)
            return;
        var formations = FormationsIncludingEmpty;
        for (var i = 0; i < formations.Count; i++)
        {
            var formation = formations[i];
            if (formation.RidingOrder == RidingOrder.RidingOrderDismount && formation.IsAIControlled)
                formation.SetRidingOrder(RidingOrder.RidingOrderFree);
        }
    }

    /// <summary>Called from <see cref="OnCancel"/> when a started stand ends, so a tactic that holds
    /// stand state of its own (the wall's anchor) resets it. Team-AI tick only.</summary>
    protected virtual void OnStandEnded()
    {
    }

    /// <summary>Compute positions the phase table needs; called before every apply.</summary>
    protected virtual void BeforeApply(TacticPhase phase)
    {
    }

    /// <summary>Once a second while no phase change is due: return true to re-apply the current
    /// phase now (a position-holding tactic uses it when its high-ground race is lost).</summary>
    protected virtual bool OnPhaseTick(TacticPhase phase) => false;

    /// <summary>Appended to the status line after the phase name.</summary>
    protected virtual string StatusSuffix => "";

    protected override float GetTacticWeight()
    {
        if (_failed)
            return 0f;
        try
        {
            return Weigh(TakeSnapshot()) * _multiplier;
        }
        catch (Exception ex)
        {
            Fail(ex);
            return 0f;
        }
    }

    public override void TickOccasionally()
    {
        if (!_failed)
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }
        // Mandatory: clears the team AI's first-tactic flag and stops machines at mission end.
        base.TickOccasionally();
    }

    // Another tactic takes the team: the archers get their firing order back, and a stand that
    // ordered a dismount lets go of it, and a started stand ends in full (OnStandEnded resets the
    // anchor too), so a later pick starts clean and evaluates the gate again.
    protected override void OnCancel()
    {
        try
        {
            _volley.Release();
            ReleaseDismount();
            if (_standing)
            {
                OnStandEnded();
                _standing = false;
            }
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        base.OnCancel();
    }

    private void Tick()
    {
        if (!AreFormationsCreated)
            return;
        var joined = _plan.AlwaysEngaged || HasBattleBeenJoined();
        var changed = CheckAndSetAvailableFormationsChanged();
        var phase = _machine.Step(changed, joined, IsTacticReapplyNeeded, _plan.AlwaysEngaged, out var recount);
        if (!phase.HasValue)
        {
            var current = _machine.Current;
            if (!current.HasValue)
                return;
            if (_plan.HasVolleyControl && _volley.Tick(_archers, _plan.Volley))
                _status = StatusLine(current.Value);
            if (!OnPhaseTick(current.Value))
            {
                // The anchor moves Marching to Arrived or Holding without a re-apply; the
                // first A/B showed "Marching" for 85 s on a wall that stood in ShieldWall.
                if (!ReferenceEquals(StatusSuffix, _statusSuffix) && StatusSuffix != _statusSuffix)
                    _status = StatusLine(current.Value);
                return;
            }
            phase = current;
        }
        else
        {
            _joined = joined;
            if (recount)
                ManageFormationCounts();
        }
        BeforeApply(phase.Value);
        Apply(phase.Value == TacticPhase.Engage ? _plan.Engage : _plan.Defend, phase.Value);
        IsTacticReapplyNeeded = false;
        _status = StatusLine(phase.Value);
    }

    private string StatusLine(TacticPhase phase)
    {
        var suffix = StatusSuffix;
        _statusSuffix = suffix;
        return phase + suffix + (_plan.HasVolleyControl ? ":" + _volley.Status : "");
    }

    /// <summary>
    /// The recount: the plan's split, then the slots. A plan with a foot-vanguard variant runs it only while a routed
    /// HeavyInfantry block holds troops (the plan is chosen first, so the split below is the chosen plan's); with none the
    /// plan is the tactic's own, as it was before the variant. The vanguard formation, mumak or foot, is left out of its
    /// class's consolidation so the routed troops stay a block of their own; an EMPTY one is not (see the doctrine doc).
    /// </summary>
    protected override void ManageFormationCounts()
    {
        var formations = FormationsIncludingEmpty;
        Formation? vanguard = null;
        _plan = _basePlan.PlanFor(_basePlan.Vanguarded != null && FormationSlots.VanguardOf(formations, FormationSlots.FootVanguardClass) != null);
        switch (_plan.Split)
        {
            case FormationSplit.OneOneOneOne:
                // TacticFrontalCavalryCharge.ManageFormationCounts: one block per class.
                ManageFormationCounts(1, 1, 1, 1);
                break;
            case FormationSplit.TwoOneTwoOne:
                ManageFormationCounts(2, 1, 2, 1);
                break;
            case FormationSplit.ThreeOneTwoOne:
                ManageFormationCounts(3, 1, 2, 1);
                break;
            case FormationSplit.OneOneTwoOneVanguard:
                // The HeavyCavalry formation is left out of the cavalry consolidation so the
                // routed troops (FormationRouting) stay a block of their own. An EMPTY one is
                // not: the engine's split takes any empty formation as a transfer target
                // before it asks the predicate (`TacticComponent.cs:229-259`), and a slot that
                // holds no vanguard is just the vanilla 1/1/2/1 with the weight already 0.
                vanguard = FormationSlots.VanguardOf(formations, FormationSlots.MumakVanguardClass);
                if (vanguard == null)
                {
                    ManageFormationCounts(1, 1, 2, 1);
                    break;
                }
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsInfantryFormation, 1);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsRangedFormation, 1);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsCavalryFormation && f != vanguard, 2);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsRangedCavalryFormation, 1);
                vanguard = FormationSlots.VanguardOf(formations, FormationSlots.MumakVanguardClass);
                break;
            case FormationSplit.OneOneTwoOneFootVanguard:
                vanguard = FormationSlots.VanguardOf(formations, FormationSlots.FootVanguardClass);
                if (vanguard == null)
                {
                    ManageFormationCounts(1, 1, 2, 1);
                    break;
                }
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsInfantryFormation && f != vanguard, 1);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsRangedFormation, 1);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsCavalryFormation, 2);
                SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsRangedCavalryFormation, 1);
                vanguard = FormationSlots.VanguardOf(formations, FormationSlots.FootVanguardClass);
                break;
            default:
                ManageFormationCounts(1, 1, 2, 1);
                break;
        }
        var slots = FormationSlots.Assign(formations, InfantrySlots(_plan.Split), _plan.Split == FormationSplit.OneOneOneOne, vanguard);
        _mainInfantry = slots.MainInfantry;
        _secondInfantry = slots.SecondInfantry;
        _leftWing = slots.LeftWing;
        _rightWing = slots.RightWing;
        _archers = slots.Archers;
        _leftCavalry = slots.LeftCavalry;
        _rightCavalry = slots.RightCavalry;
        _cavalry = slots.Cavalry;
        _rangedCavalry = slots.RangedCavalry;
        _vanguard = slots.Vanguard;
    }

    private static int InfantrySlots(FormationSplit split) =>
        split == FormationSplit.TwoOneTwoOne ? 2 : split == FormationSplit.ThreeOneTwoOne ? 3 : 1;

    // Vanilla's test, extended with every TAOM slot.
    protected override bool CheckAndSetAvailableFormationsChanged()
    {
        var count = Team.GetAIControlledFormationCount();
        if (count != _AIControlledFormationCount)
        {
            _AIControlledFormationCount = count;
            IsTacticReapplyNeeded = true;
            return true;
        }
        return !FormationSlots.Holds(_mainInfantry, q => q.IsInfantryFormation) || !FormationSlots.Holds(_secondInfantry, q => q.IsInfantryFormation)
            || !FormationSlots.Holds(_leftWing, q => q.IsInfantryFormation) || !FormationSlots.Holds(_rightWing, q => q.IsInfantryFormation)
            || !FormationSlots.Holds(_archers, q => q.IsRangedFormation)
            || !FormationSlots.Holds(_leftCavalry, q => q.IsCavalryFormation) || !FormationSlots.Holds(_rightCavalry, q => q.IsCavalryFormation)
            || !FormationSlots.Holds(_cavalry, q => q.IsCavalryFormation) || !FormationSlots.Holds(_rangedCavalry, q => q.IsRangedCavalryFormation)
            || !FormationSlots.Holds(_vanguard, q => true);
    }

    // Vanilla's test on the leading formation, with the plan's threshold and its doubling once joined.
    private bool HasBattleBeenJoined()
    {
        var lead = _plan.Split == FormationSplit.OneOneOneOne ? _cavalry : _mainInfantry;
        var enemy = lead?.CachedClosestEnemyFormation;
        if (enemy == null || lead!.AI.ActiveBehavior is BehaviorCharge || lead.AI.ActiveBehavior is BehaviorTacticalCharge || lead.AI.ActiveBehavior is BehaviorFootCharge)
            return true;
        var seconds = lead.CachedMedianPosition.AsVec2.Distance(enemy.Formation.CachedMedianPosition.AsVec2) / enemy.MovementSpeedMaximum;
        return seconds <= _plan.BattleJoinedSeconds + (_joined ? _plan.BattleJoinedSeconds : 0f);
    }

    private void Apply(PhasePlan plan, TacticPhase phase)
    {
        if (Team.IsPlayerTeam && !Team.IsPlayerGeneral && Team.IsPlayerSergeant)
            SoundTacticalHorn(phase == TacticPhase.Engage ? AttackHornSoundIndex : MoveHornSoundIndex);
        var formations = plan.Formations;
        for (var i = 0; i < formations.Count; i++)
        {
            var formation = FormationFor(formations[i].Role);
            if (formation != null)
                BehaviorWeightApplier.Apply(formation, formations[i], this);
        }
        // Every other formation with units gets vanilla's defaults, as every vanilla tactic
        // gives every formation (TacticDefensiveEngagement.Engage loops them all): a formation
        // the split left without a seat (a horse formation the class ratios read as foot, a
        // third infantry block before the split) otherwise keeps stale weights and stands on
        // BehaviorStop for the phase, which the first A/B showed for 30 s of Mordor's horse.
        var all = FormationsIncludingEmpty;
        for (var i = 0; i < all.Count; i++)
        {
            var formation = all[i];
            if (formation.CountOfUnits > 0 && !Seated(formation))
                BehaviorWeightApplier.ApplyDefaults(formation);
        }
        if (_plan.HasVolleyControl)
            _volley.Tick(_archers, _plan.Volley);
    }

    /// <summary>The seat this tactic gave a formation at its last recount, for the status
    /// line: M (main infantry), S (second line), L/R (wings), A (archers), LC/RC/C (cavalry),
    /// HA (horse archers), V (vanguard), or empty when the plan did not seat it.</summary>
    internal string SeatOf(Formation formation)
    {
        if (formation == _mainInfantry) return "M";
        if (formation == _secondInfantry) return "S";
        if (formation == _leftWing) return "L";
        if (formation == _rightWing) return "R";
        if (formation == _archers) return "A";
        if (formation == _leftCavalry) return "LC";
        if (formation == _rightCavalry) return "RC";
        if (formation == _cavalry) return "C";
        if (formation == _rangedCavalry) return "HA";
        if (formation == _vanguard) return "V";
        return "";
    }

    private bool Seated(Formation formation) =>
        formation == _mainInfantry || formation == _secondInfantry || formation == _leftWing || formation == _rightWing
        || formation == _archers || formation == _leftCavalry || formation == _rightCavalry || formation == _cavalry
        || formation == _rangedCavalry || formation == _vanguard;

    private Formation? FormationFor(FormationRole role)
    {
        switch (role)
        {
            case FormationRole.MainInfantry: return _mainInfantry;
            case FormationRole.SecondInfantry: return _secondInfantry;
            case FormationRole.LeftWing: return _leftWing;
            case FormationRole.RightWing: return _rightWing;
            case FormationRole.Archers: return _archers;
            case FormationRole.LeftCavalry: return _leftCavalry;
            case FormationRole.RightCavalry: return _rightCavalry;
            case FormationRole.Cavalry: return _cavalry;
            case FormationRole.RangedCavalry: return _rangedCavalry;
            case FormationRole.Vanguard: return _vanguard;
            default: return null;
        }
    }

    private TeamQuerySnapshot TakeSnapshot() =>
        TeamQuerySnapshotFactory.Take(Team, FormationsIncludingEmpty, CalculateNotEngagingTacticalAdvantage(Team.QuerySystem));

    private void Fail(Exception ex)
    {
        _failed = true;
        _status = "failed: " + ex.GetType().Name + ": " + ex.Message;
    }
}
