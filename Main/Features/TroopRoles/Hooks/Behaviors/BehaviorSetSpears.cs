using System;
using TAOM.Features.CultureDoctrine.Hooks.Behaviors;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks.Behaviors;

/// <summary>
/// An AI formation of spearmen stands and squares up while horse ride at it (#1652, the AI part of slice 10; docs/features/troop-roles.md "The AI sets its
/// spears"). The engine's AI braces a spearman without a shield only when he stands still, and the set-spear trait reads a still spearman too, but no vanilla
/// behaviour stops a formation for a charge (<c>BehaviorDefend.cs:50-85</c> never reads the cavalry query). This one weighs nothing until the formation is the
/// AI's, on foot, a spear formation (<see cref="SpearBraceRules.IsSpearFormation"/>) and under a charge (<see cref="EnemyScan"/>, the braced walls' own test, held
/// for three seconds after the signal ends); then it outweighs every other behaviour, holds the ground the charge found it on, in a square, and lets go when the
/// horse are gone. It weighs nothing while a braced wall of the Culture Doctrine runs the formation: that wall braces by itself, and one that holds a choke must
/// never go square (<c>BraceDecision.Defend</c>). It sets its own weight factor and keeps it through <see cref="ResetBehavior"/>, because every vanilla tactic zeroes the factors of the
/// behaviours it does not name, so it works under any tactic and with the Culture Doctrine off. Everything runs on the formation's AI tick (twice a second, the
/// async AI thread in play): one walk of the enemy formations, and a count of the formation's own soldiers only while a charge is on and at most once in five
/// seconds. No allocation after construction. Boundary code, game-tested (ADR-008): the decision is <see cref="SpearBraceRules"/>'s.
/// </summary>
public sealed class BehaviorSetSpears : TaomBehaviorBase
{
    private readonly Action<Agent> _countOne;
    private float _lastChargeSignal = -1f;
    private float _countedAt = float.NegativeInfinity;
    private bool _spearFormation;
    private bool _set;
    private int _spears;
    private TroopRoleRuntime? _counting;
    private WorldPosition _ground = WorldPosition.Invalid;

    public BehaviorSetSpears(Formation formation)
        : base(formation)
    {
        _countOne = CountOne;
        WeightFactor = 1f;
        CalculateCurrentOrder();
    }

    /// <summary>The engine's tactics call this on every behaviour they do not name. The factor stays one: the behaviour's own weight is its switch.</summary>
    public override void ResetBehavior() => WeightFactor = 1f;

    protected override float Weigh()
    {
        var runtime = TroopRoleHooks.Runtime;
        var formation = Formation;
        if (runtime == null || !runtime.Live || !formation.IsAIControlled || formation.CountOfUnits <= 0)
            return 0f;
        var query = formation.QuerySystem;
        if (query.IsCavalryFormation || query.IsRangedCavalryFormation)
            return 0f;
        var running = formation.AI.ActiveBehavior;
        if (running is BehaviorBracedDefend || running is BehaviorBracedAdvance)
            return 0f;
        EnemyScan.Pick(formation, Targets, in Engagement, _set, out var charge);
        if (!WallStances.Braced(charge, ref _lastChargeSignal))
            return 0f;
        var now = Mission.Current.CurrentTime;
        if (SpearBraceRules.CountIsStale(now, _countedAt))
            Count(runtime, now);
        return SpearBraceRules.Weight(true, true, true, _spearFormation, true);
    }

    protected override void Plan()
    {
        CurrentOrder = MovementOrder.MovementOrderMove(_ground.IsValid ? _ground : WallStances.Here(Formation));
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    protected override void Activate()
    {
        _set = true;
        _ground = WallStances.Here(Formation);
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        TroopRoleHooks.Runtime?.Telemetry.CountAiBrace();
        SetStatus("SpearsSet");
    }

    protected override void Canceled()
    {
        _set = false;
        _ground = WorldPosition.Invalid;
        SetStatus("");
    }

    private void Count(TroopRoleRuntime runtime, float now)
    {
        _spears = 0;
        _counting = runtime;
        Formation.ApplyActionOnEachUnit(_countOne);
        _counting = null;
        _countedAt = now;
        _spearFormation = SpearBraceRules.IsSpearFormation(_spears, Formation.CountOfUnits);
    }

    private void CountOne(Agent agent)
    {
        var character = agent?.Character;
        if (character != null && _counting != null && _counting.ProfileOf(character).Traits.SetSpear != null)
            _spears++;
    }
}
