using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Adapters;

/// <summary>
/// <see cref="IMarshalOrderAdapter"/> over the current mission's player team (build-spec 5.1). A company is a <c>Formation.Index</c>, mapped back
/// through <c>Team.FormationsIncludingSpecialAndEmpty</c>, so a change of player team has to clear every stored company (the adapter
/// raises <see cref="PlayerTeamChanged"/>). Arrival reads values the engine caches: <c>Formation.CurrentPosition</c> (cached for a line, the
/// vanguard's live position for a column) and the order point.
/// </summary>
internal sealed class MarshalOrderAdapter : IMarshalOrderAdapter
{
    private readonly IModLogger _logger;
    private Mission? _mission;
    private OrderController? _controller;
    private Formation? _aimedAt;
    private int _sampled;
    private int _onTarget;
    private int _of;
    private readonly List<float> _rangeSpeeds = new();
    private Action<Agent>? _countRanged;
    private int _rangeUnits;

    private readonly TAOM.Features.MixedFormations.IFormationLayoutService _layout;

    public MarshalOrderAdapter(IModLogger logger, TAOM.Features.MixedFormations.IFormationLayoutService layout)
    {
        _logger = logger;
        _layout = layout;
    }

    /// <summary>The number the queue and the table know a company by: <c>Formation.Index</c>, a field of the player's team.</summary>
    internal static int CompanyOf(Formation formation) => formation.Index;

    public event Action<IReadOnlyList<int>>? DirectOrder;

    public event Action<IReadOnlyList<int>>? AdvanceGiven;

    public event Action? PlayerTeamChanged;

    public event Action<IReadOnlyList<int>, float, float, StanceKind, float>? MoveGiven;

    public double Now => Mission.Current?.CurrentTime ?? 0.0;

    public bool IsDeployment => Mission.Current?.Mode == MissionMode.Deployment;

    public void Attach()
    {
        var mission = Mission.Current;
        if (mission == null || _mission != null)
            return;
        _mission = mission;
        mission.Teams.OnPlayerTeamChanged += OnTeamChanged;
        Follow(mission.PlayerTeam);
    }

    public void Detach()
    {
        if (_mission != null)
            _mission.Teams.OnPlayerTeamChanged -= OnTeamChanged;
        _mission = null;
        if (_controller != null)
            _controller.OnOrderIssued -= OnOrderIssued;
        _controller = null;
    }

    public bool PlayerCommands
    {
        get
        {
            var team = Mission.Current?.PlayerTeam;
            return team != null && (team.IsPlayerGeneral || team.IsPlayerSergeant);
        }
    }

    public IReadOnlyList<int> SelectedCompanies()
    {
        var selected = _controller?.SelectedFormations;
        if (selected == null || selected.Count == 0)
            return Array.Empty<int>();
        var companies = new List<int>(selected.Count);
        foreach (var formation in selected)
            companies.Add(formation.Index);
        return companies;
    }

    public IReadOnlyList<int> OwnCompanies()
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        if (formations == null)
            return Array.Empty<int>();
        var companies = new List<int>();
        foreach (var formation in formations)
        {
            if (formation.CountOfUnits > 0)
                companies.Add(formation.Index);
        }

        return companies;
    }

    public bool IsControllable(int company)
    {
        var formation = FormationOf(company);
        return formation != null && formation.CountOfUnits > 0 && !formation.IsAIControlled;
    }

    public bool Arrived(int company)
    {
        var formation = FormationOf(company);
        // A line order sends only formations with undetached units (OrderController.cs:990-998), so a company with none keeps its old order point, and
        // standing on that old point must not read as an arrival no order caused: such a step falls to patience (5.4), unless a unit rejoins on the old point first.
        return formation != null && formation.OrderPositionIsValid && formation.CountOfUnitsWithoutDetachedOnes > 0
            && formation.CurrentPosition.Distance(formation.OrderPosition) <= MarshalTuning.ArrivalSlack;
    }

    public bool WalkUnderWay(int company)
    {
        var formation = FormationOf(company);
        return formation != null && formation.GetReadonlyMovementOrderReference().OrderEnum == MovementOrder.MovementOrderEnum.Move && !Arrived(company);
    }

    public bool OrderEnded(int company)
    {
        var formation = FormationOf(company);
        return formation == null || formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.AttackEntity;
    }

    public bool PayloadSpent(object payload)
    {
        var order = (MarshalOrderPayload)payload;
        if (order.Target != null)
            return order.Target.CountOfUnits <= 0;
        var side = Mission.Current?.PlayerTeam?.Side;
        return order.Orderable != null && (side == null || order.Orderable.GetOrder(side.Value) == OrderType.None);
    }

    public double RemainingDistance(int company, object? payload)
    {
        var formation = FormationOf(company);
        if (formation == null)
            return double.NaN;
        var order = payload as MarshalOrderPayload;
        if (order?.Type == OrderType.AttackEntity && order.TryPoint(out var x, out var y, out _))
            return formation.CurrentPosition.Distance(new Vec2(x, y));
        return formation.OrderPositionIsValid ? formation.CurrentPosition.Distance(formation.OrderPosition) : double.NaN;
    }

    public double Speed(int company) => FormationOf(company)?.CachedMovementSpeed ?? 1.0;

    public bool Issue(IReadOnlyList<int> companies, object payload)
    {
        var team = Mission.Current?.PlayerTeam;
        var master = team?.MasterOrderController;
        if (master == null)
            return false;

        var order = (MarshalOrderPayload)payload;
        if (order.IsMark)
            return Mark(companies, order.Target!);

        // The array prefix reads the widths key, and a queued drag must lay out with the key its player held (6.2). Main thread only: the
        // screen tick that writes the key and the mission tick that runs this are never concurrent.
        var keptWidths = MarshalHooks.KeepWidthsHeld;
        try
        {
            foreach (var company in companies)
            {
                var formation = FormationOf(company);
                if (formation != null && !master.SelectedFormations.Contains(formation) && master.IsFormationSelectable(formation))
                    master.SelectFormation(formation);
            }

            // SetOrderWithOrderableObject reads SelectedFormations[0] with no test (OrderController.cs:1010).
            if (master.SelectedFormations.Count == 0)
                return false;
            MissionThreadGuard.NoteCall("MarshalOrderAdapter.Issue", _logger.LogError);
            MarshalHooks.KeepWidthsHeld = order.KeepWidths;
            order.Apply(master);
            return true;
        }
        finally
        {
            MarshalHooks.KeepWidthsHeld = keptWidths;
            master.ClearSelectedFormations();
        }
    }

    // SetTargetFormation writes the target index of every soldier (Formation.cs:240-249) and moves no order, so a mark is the one thing a
    // charge does that this keeps. Patch31b re-points a running cavalry cycle from its postfix.
    private bool Mark(IReadOnlyList<int> companies, Formation target)
    {
        var marked = false;
        foreach (var company in companies)
        {
            var formation = FormationOf(company);
            if (formation == null || formation.CountOfUnits == 0 || formation.IsAIControlled)
                continue;
            MissionThreadGuard.NoteCall("MarshalOrderAdapter.Mark", _logger.LogError);
            formation.SetTargetFormation(target);
            marked = true;
        }

        return marked;
    }

    public IReadOnlyList<MarkSample> ReadMarks()
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        if (formations == null)
            return Array.Empty<MarkSample>();
        var samples = new List<MarkSample>();
        foreach (var formation in formations)
        {
            var target = formation.TargetFormation;
            if (target == null || formation.CountOfUnits == 0)
                continue;
            var order = formation.GetReadonlyMovementOrderReference().OrderEnum;
            if (order == MovementOrder.MovementOrderEnum.Charge || order == MovementOrder.MovementOrderEnum.Advance || order == MovementOrder.MovementOrderEnum.ChargeToTarget)
                continue;
            _sampled = 0;
            _onTarget = 0;
            _of = 0;
            _aimedAt = target;
            formation.ApplyActionOnEachUnit(Sample);
            var context = MarshalMarkRules.ContextOf(formation.QuerySystem.IsRangedFormationReadOnly, order == MovementOrder.MovementOrderEnum.Stop);
            samples.Add(new MarkSample(formation.Index, target.Index, _onTarget, _of, context));
        }

        return samples;
    }

    public IReadOnlyList<SquareRead> ReadSquares()
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        if (formations == null)
            return Array.Empty<SquareRead>();
        List<SquareRead>? reads = null;
        foreach (var formation in formations)
        {
            var arrangement = formation.Arrangement;
            if (formation.CountOfUnits == 0 || arrangement == null || arrangement.GetType() != typeof(SquareFormation))
                continue;
            var side = arrangement.Width;
            var laidOut = Mission.Current?.IsFieldBattle == true && _layout.FindLaidOutFormation(formation) != null;
            (reads ??= new List<SquareRead>()).Add(new SquareRead(formation.Index, side, MarshalSquareRules.UnitsAlongSide(side, formation.UnitDiameter, formation.Interval),
                arrangement.RankCount, formation.CountOfUnitsWithoutDetachedOnes, arrangement.PositionedUnitCount, laidOut));
        }

        return reads ?? (IReadOnlyList<SquareRead>)Array.Empty<SquareRead>();
    }

    public SpacingRead? ReadSpacing()
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        if (formations == null)
            return null;
        foreach (var formation in formations)
        {
            if (formation.CountOfUnits == 0 || formation.CalculateHasSignificantNumberOfMounted || !formation.HasAnyMountedUnit)
                continue;
            return SpacingOf(formation);
        }

        return null;
    }

    /// <summary>A company's four spacing limits as the engine answers them now, and the values it would answer as foot soldiers and as cavalry (Formation.cs:587-595, 3024-3057).</summary>
    internal static SpacingRead SpacingOf(Formation formation)
    {
        var spacing = formation.ArrangementOrder.GetUnitSpacing();
        var measured = new SpacingLimits(formation.MinimumDistance, formation.MaximumDistance, formation.MinimumInterval, formation.MaximumInterval);
        var infantry = new SpacingLimits(Formation.GetDefaultMinimumUnitDistance(false), Formation.GetDefaultUnitDistance(false, spacing),
            Formation.GetDefaultMinimumUnitInterval(false), Formation.GetDefaultUnitInterval(false, spacing));
        var cavalry = new SpacingLimits(Formation.GetDefaultMinimumUnitDistance(true), Formation.GetDefaultUnitDistance(true, spacing),
            Formation.GetDefaultMinimumUnitInterval(true), Formation.GetDefaultUnitInterval(true, spacing));
        var riders = (int)((formation.QuerySystem.CavalryUnitRatioReadOnly + formation.QuerySystem.RangedCavalryUnitRatioReadOnly) * formation.CountOfUnits + 0.5f);
        return new SpacingRead(formation.Index, formation.CountOfUnits, riders, measured, infantry, cavalry);
    }

    // At most MarkSampleMax soldiers; one native read each.
    private void Sample(Agent agent)
    {
        if (_sampled >= MarshalTuning.MarkSampleMax || !agent.IsHuman)
            return;
        _sampled++;
        var aim = agent.GetTargetAgent();
        if (aim == null)
            return;
        _of++;
        if ((aim.RiderAgent ?? aim).Formation == _aimedAt)
            _onTarget++;
    }

    public StanceKind StanceOf(object payload) => (payload as MarshalOrderPayload)?.Stance ?? StanceKind.None;

    public bool ClearsStance(object payload) => payload is MarshalOrderPayload order && MarshalOrderPayload.ClearsQueue(order.Type);

    public bool TryPoint(object payload, out float x, out float y, out float z) => ((MarshalOrderPayload)payload).TryPoint(out x, out y, out z);

    public RouteRead ReadRoute(int company)
    {
        var formation = FormationOf(company);
        if (formation == null || formation.CountOfUnits <= 0)
            return RouteRead.None(company);
        var here = formation.CurrentPosition;
        var position = new RoutePoint(here.x, here.y, formation.CachedMedianPosition.GetGroundVec3().z);
        var order = formation.OrderPositionIsValid ? formation.OrderGroundPosition : new Vec3(float.NaN, float.NaN, float.NaN, -1f);
        var target = formation.TargetFormation;
        var aimed = target != null && target.CountOfUnits > 0;
        var there = aimed ? target!.CurrentPosition : default;
        var targetPoint = aimed ? new RoutePoint(there.x, there.y, target!.CachedMedianPosition.GetGroundVec3().z) : default;
        var main = Mission.Current?.MainAgent;
        var alone = MarshalRouteRules.PlayerAlone(formation.CountOfUnits, main != null && main.IsPlayerControlled && ReferenceEquals(main.Formation, formation));
        return new RouteRead(company, position, WalkUnderWay(company), new RoutePoint(order.x, order.y, order.z), aimed, targetPoint, alone);
    }

    public RangeFront ReadRangeFront(int company)
    {
        var formation = FormationOf(company);
        if (formation == null || formation.CountOfUnits <= 0)
            return RangeFront.None(company);
        var here = formation.CurrentPosition;
        var facing = formation.Direction;
        return new RangeFront(company, new RoutePoint(here.x, here.y, formation.CachedMedianPosition.GetGroundVec3().z), facing.x, facing.y);
    }

    /// <remarks>
    /// The flat range is the engine's own, <c>Mission.GetMissileRange(speed, 0f)</c> (Mission.cs:1900-1903, native 0x6F46A0: the speed squared over
    /// 9.806 for a height difference of 0 or less, build-spec 651). The two reads at <see cref="MissileRangeRules.CheckHeightMetres"/> are for the
    /// in-game check, so the line shows what the engine answers for a shot from above and from below beside the arc's own vacuum maths, and so is the
    /// formation's own <c>MaximumMissileRange</c> (FormationQuerySystem.cs:448-463: the longest native <c>Agent.GetMissileRange</c> of its soldiers,
    /// which the Advance stands off by, MovementOrder.cs:1163).
    /// </remarks>
    public RangeCensus ReadRangeCensus(int company)
    {
        var formation = FormationOf(company);
        if (formation == null || formation.CountOfUnits <= 0)
            return default;
        _rangeUnits = 0;
        _rangeSpeeds.Clear();
        formation.ApplyActionOnEachUnit(_countRanged ??= CountRanged);
        if (_rangeSpeeds.Count == 0)
            return new RangeCensus(_rangeUnits, 0, 0f, 0f, 0f, 0f, 0f);
        _rangeSpeeds.Sort();
        var speed = _rangeSpeeds[_rangeSpeeds.Count / 2];
        const float check = MissileRangeRules.CheckHeightMetres;
        return new RangeCensus(_rangeUnits, _rangeSpeeds.Count, speed, Mission.GetMissileRange(speed, 0f), Mission.GetMissileRange(speed, check),
            Mission.GetMissileRange(speed, -check), formation.QuerySystem.MaximumMissileRangeReadOnly);
    }

    private void CountRanged(Agent agent)
    {
        _rangeUnits++;
        var speed = LaunchSpeed(agent);
        if (speed > 0f && !float.IsInfinity(speed))
            _rangeSpeeds.Add(speed);
    }

    /// <summary>
    /// The speed a shot leaves at: <c>Mission.OnAgentShootMissile</c> launches at the wielded launcher's <c>GetModifiedMissileSpeedForCurrentUsage</c>
    /// (Mission.cs:5016), and a bow or crossbow is a ranged usage that is not consumable while a throwing weapon is both (MissionWeapon.cs:493-496; an
    /// arrow is ammo, not ranged). A launcher counts only with ammo (<c>Agent.IsRangedCached</c>, Agent.cs:917), a throwing weapon only with some left.
    /// The multiplier is the stat model's <c>MissileSpeedMultiplier</c>, as <see cref="MarshalThrowerAdapter"/> reads it. Zero for a soldier with neither.
    /// </summary>
    private static float LaunchSpeed(Agent agent)
    {
        var launcher = agent.IsRangedCached;
        if (!launcher && !agent.HasThrownCached)
            return 0f;
        var equipment = agent.Equipment;
        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ExtraWeaponSlot; slot++)
        {
            var weapon = equipment[slot];
            if (weapon.IsEmpty)
                continue;
            var usage = weapon.GetRangedUsageIndex();
            if (usage < 0)
                continue;
            var consumable = weapon.GetWeaponComponentDataForUsage(usage).IsConsumable;
            if (launcher ? consumable : !consumable || weapon.Amount <= 0)
                continue;
            return weapon.GetModifiedMissileSpeedForUsage(usage) * agent.AgentDrivenProperties.MissileSpeedMultiplier;
        }

        return 0f;
    }

    public IReadOnlyList<MarchLeg> ReadMarch(IReadOnlyList<MarchTarget> targets)
    {
        var legs = new List<MarchLeg>(targets.Count);
        foreach (var target in targets)
        {
            var formation = FormationOf(target.Company);
            if (formation == null)
            {
                legs.Add(new MarchLeg(target.Company, float.NaN, 1f, 0f));
                continue;
            }

            // An emptied company is no longer ticked (Team.cs:616-622), so its position and its ETA never change: it leaves the march (6.4).
            if (formation.CountOfUnits == 0)
                continue;

            var order = formation.OrderPosition;
            legs.Add(new MarchLeg(target.Company, formation.CurrentPosition.Distance(order), formation.CachedMovementSpeed, TargetShift(formation, target)));
        }

        return legs;
    }

    // Charge, Stop and Retreat carry no position (MovementOrder.cs:178), hand an invalid one back (:552) and apply none (:690-691), and
    // Formation.SetPositioning ignores an invalid position (Formation.cs:862, 2485-2490), so the order point of a company given one of
    // them stays where it was. A company that left its Move, or that the AI took, therefore reports a shift over the limit (6.4).
    private static float TargetShift(Formation formation, MarchTarget target) =>
        formation.IsAIControlled || formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.Move ? float.MaxValue
            : formation.OrderPosition.Distance(new Vec2(target.X, target.Y));

    public void PublishPaces(IReadOnlyList<MarchPace> paces)
    {
        if (paces.Count == 0)
        {
            MarshalHooks.Paces = null;
            return;
        }

        var formations = new List<Formation>(paces.Count);
        var values = new List<float>(paces.Count);
        foreach (var pace in paces)
        {
            var formation = FormationOf(pace.Company);
            if (formation == null)
                continue;
            formations.Add(formation);
            values.Add(pace.Pace);
        }

        MarshalHooks.Paces = formations.Count == 0 ? null : new MarshalPaceTable(formations.ToArray(), values.ToArray());
    }

    private Formation? FormationOf(int company)
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        return formations != null && company >= 0 && company < formations.Count ? formations[company] : null;
    }

    private void OnTeamChanged(Team oldTeam, Team newTeam)
    {
        Follow(newTeam);
        PlayerTeamChanged?.Invoke();
    }

    private void Follow(Team? team)
    {
        if (_controller != null)
            _controller.OnOrderIssued -= OnOrderIssued;
        _controller = team?.PlayerOrderController;
        MarshalHooks.PlayerController = _controller;
        if (_controller != null)
            _controller.OnOrderIssued += OnOrderIssued;
    }

    private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> appliedFormations, OrderController orderController, params object[] delegateParams)
    {
        var direct = MarshalOrderPayload.ClearsQueue(orderType) ? DirectOrder : null;
        var advance = orderType == OrderType.Advance ? AdvanceGiven : null;
        var stance = MarshalHooks.StanceHeld;
        var moved = orderType == OrderType.Move && stance != StanceKind.None ? MoveGiven : null;
        if ((direct == null && advance == null && moved == null) || appliedFormations.Count == 0)
            return;
        var companies = new List<int>(appliedFormations.Count);
        foreach (var formation in appliedFormations)
            companies.Add(formation.Index);
        direct?.Invoke(companies);
        advance?.Invoke(companies);
        if (moved != null && delegateParams.Length > 0 && delegateParams[0] is WorldPosition point)
            moved(companies, point.AsVec2.x, point.AsVec2.y, stance, point.GetGroundZ());
    }
}
