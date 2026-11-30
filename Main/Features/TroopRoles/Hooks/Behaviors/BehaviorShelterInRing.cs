using TAOM.Features.CultureDoctrine.Hooks.Behaviors;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks.Behaviors;

/// <summary>
/// An AI formation of archers on foot goes into the middle of the ring its own side's spearmen have formed round it, in a tight block (#1652, the AI part of
/// slice 10; docs/features/troop-roles.md "The AI sets its spears"). It is a behaviour of its own, apart from <see cref="BehaviorSetSpears"/>, because the engine
/// picks the sergeant's order text and the F6 line by the behaviour's type name (<c>BehaviorComponent.GetBehaviorString</c>, <c>MissionOrderVM</c>): the archers
/// read "shelter inside the ring", not the spearmen's line. It weighs nothing until spearmen of the same team run a ring round this formation
/// (<see cref="BehaviorSetSpears.HostOf"/>), and then what a screen weighs, so a side in the all-out charge takes its archers with it. A formation that itself
/// rings other friends does not shelter. A square's order position is its front side (<c>SquareFormation.cs:157</c>), so half its depth ahead of the ring's
/// centre puts its middle on that centre. It keeps its own weight factor through <see cref="ResetBehavior"/>, as the spear behaviour does. Runs on the
/// formation's AI tick: one walk of the team's formations, no allocation. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class BehaviorShelterInRing : TaomBehaviorBase
{
    private BehaviorSetSpears? _host;

    public BehaviorShelterInRing(Formation formation)
        : base(formation)
    {
        WeightFactor = 1f;
        CalculateCurrentOrder();
    }

    /// <summary>The engine's tactics call this on every behaviour they do not name. The factor stays one: the behaviour's own weight is its switch.</summary>
    public override void ResetBehavior() => WeightFactor = 1f;

    protected override float Weigh()
    {
        _host = null;
        var runtime = TroopRoleHooks.Runtime;
        var formation = Formation;
        if (runtime == null || !runtime.Live || !formation.IsAIControlled || formation.CountOfUnits <= 0)
            return 0f;
        var query = formation.QuerySystem;
        if (!query.IsRangedFormation || query.IsCavalryFormation || query.IsRangedCavalryFormation)
            return 0f;
        var host = BehaviorSetSpears.HostOf(formation);
        if (host == null)
            return 0f;
        var own = formation.AI.GetBehavior<BehaviorSetSpears>();
        if (own != null && own.RingStands)
            return 0f;
        _host = host;
        return SpearBraceRules.ScreenWeight;
    }

    protected override void Plan()
    {
        var host = _host;
        if (host == null || !host.RingCentre.IsValid)
        {
            CurrentOrder = MovementOrder.MovementOrderMove(WallStances.Here(Formation));
            CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
            return;
        }
        var half = Formation.Depth * 0.5f;
        var middle = host.RingCentre;
        middle.SetVec2(host.RingCentre.AsVec2 + host.RingFacing * (half > 0f && half < 50f ? half : 0f));
        CurrentOrder = MovementOrder.MovementOrderMove(middle);
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtDirection(host.RingFacing);
    }

    protected override void Activate()
    {
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
        SetStatus("Sheltering");
    }

    /// <summary>A formation the player took back keeps the player's arrangement; the AI's goes back to a line.</summary>
    protected override void Canceled()
    {
        if (Formation.IsAIControlled)
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        _host = null;
        SetStatus("");
    }
}
