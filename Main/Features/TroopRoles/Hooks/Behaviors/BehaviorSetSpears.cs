using System;
using TAOM.Features.CultureDoctrine.Doctrines;
using TAOM.Features.CultureDoctrine.Hooks.Behaviors;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks.Behaviors;

/// <summary>
/// An AI formation of spearmen stands and squares up while horse ride at it, and goes to stand in front of the friendly archers the horse threaten (#1652, the
/// AI part of slice 10; docs/features/troop-roles.md "The AI sets its spears"). The engine's AI braces a spearman without a shield only when he stands still, and
/// the set-spear trait reads a still spearman too. Vanilla <c>BehaviorTacticalCharge</c> and <c>BehaviorAdvance</c> hold infantry five metres ahead of an inbound
/// charge, with no square and only against the closest enemy formation; <c>BehaviorDefend</c> never reads the cavalry query. Cavalry goes for the nearest enemy
/// formation (<c>Formation.CacheClosestEnemyFormation</c>), so spears behind the line are never charged: the screen puts them where the charge will come. The behaviour weighs
/// nothing until the formation is the AI's, on foot and a spear formation (<see cref="SpearBraceRules.IsSpearFormation"/>). Then, under a charge
/// (<see cref="EnemyScan"/>, the braced walls' own test, held three seconds after the signal ends), it holds the ground the charge found it on, in a square; and
/// with horse near a friendly ranged formation it can reach, it marches to a point between the two and stands in a line. It weighs nothing while a braced wall of
/// the Culture Doctrine is armed for the formation: that wall braces by itself, and one that holds a choke must never go square (<c>BraceDecision.Defend</c>). It sets its
/// own weight factor and keeps it through <see cref="ResetBehavior"/>, because every vanilla tactic zeroes the factors of the behaviours it does not name, so the
/// square works under every tactic, the all-out charge too (<see cref="SpearBraceRules.SetWeight"/>), and with the Culture Doctrine off. Everything runs on the formation's AI tick (twice a second, the async AI thread in play): a count
/// of the formation's own soldiers at most once in five seconds, and for a spear formation one walk of the enemy formations and one of its own team's. No
/// allocation after construction. Boundary code, game-tested (ADR-008): the decisions are <see cref="SpearBraceRules"/>'s.
/// </summary>
public sealed class BehaviorSetSpears : TaomBehaviorBase
{
    private readonly Action<Agent> _countOne;
    private float _lastChargeSignal = -1f;
    private float _countedAt = float.NegativeInfinity;
    private bool _spearFormation;
    private int _spears;
    private TroopRoleRuntime? _counting;
    private SpearBraceMode _mode;
    private SpearBraceMode _applied;
    private WorldPosition _ground = WorldPosition.Invalid;
    private Vec2 _screenPoint;
    private Vec2 _screenFacing;
    private WorldPosition _screenAnchor = WorldPosition.Invalid;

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
        _mode = SpearBraceMode.None;
        var runtime = TroopRoleHooks.Runtime;
        var formation = Formation;
        if (runtime == null || !runtime.Live || !formation.IsAIControlled || formation.CountOfUnits <= 0)
            return 0f;
        var query = formation.QuerySystem;
        if (query.IsCavalryFormation || query.IsRangedCavalryFormation)
            return 0f;
        if (WallIsArmed(formation.AI))
            return 0f;
        var now = Mission.Current.CurrentTime;
        if (SpearBraceRules.CountIsStale(now, _countedAt))
            Count(runtime, now);
        if (!_spearFormation)
            return 0f;
        EnemyScan.Pick(formation, Targets, in Engagement, _applied == SpearBraceMode.Set, out var charge);
        var charged = WallStances.Braced(charge, ref _lastChargeSignal);
        _mode = SpearBraceRules.ModeOf(true, charged, !charged && FindScreen(formation));
        return SpearBraceRules.WeightOf(_mode);
    }

    protected override void Plan()
    {
        if (_mode == SpearBraceMode.Screen && _screenAnchor.IsValid)
        {
            var point = _screenAnchor;
            point.SetVec2(_screenPoint);
            CurrentOrder = MovementOrder.MovementOrderMove(point);
            CurrentFacingOrder = FacingOrder.FacingOrderLookAtDirection(_screenFacing);
            return;
        }
        CurrentOrder = MovementOrder.MovementOrderMove(_ground.IsValid ? _ground : WallStances.Here(Formation));
        CurrentFacingOrder = FacingOrder.FacingOrderLookAtEnemy;
    }

    protected override void Activate()
    {
        _applied = SpearBraceMode.None;
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Apply();
    }

    /// <summary>The mode can change while the behaviour runs: a screen that is charged sets its spears, and a square whose charge has passed goes back to its screen.</summary>
    protected override void OnActiveTick() => Apply();

    protected override void Canceled()
    {
        _applied = SpearBraceMode.None;
        _ground = WorldPosition.Invalid;
        SetStatus("");
    }

    /// <summary>The arrangement, the held ground and the count of the mode that has just begun; nothing while the mode stays.</summary>
    private void Apply()
    {
        if (_mode == _applied || _mode == SpearBraceMode.None)
            return;
        _applied = _mode;
        if (_mode == SpearBraceMode.Set)
        {
            _ground = WallStances.Here(Formation);
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
            TroopRoleHooks.Runtime?.Telemetry.CountAiBrace();
            SetStatus("SpearsSet");
            return;
        }
        _ground = WorldPosition.Invalid;
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        TroopRoleHooks.Runtime?.Telemetry.CountAiScreen();
        SetStatus("Screening");
    }

    /// <summary>
    /// True while the formation's tactic has armed a braced wall of the Culture Doctrine (a weight factor above zero), running or not: this behaviour then keeps
    /// out, so it never takes the formation before the wall does.
    /// </summary>
    private static bool WallIsArmed(FormationAI ai)
    {
        var defend = ai.GetBehavior<BehaviorBracedDefend>();
        if (defend != null && defend.WeightFactor > 0f)
            return true;
        var advance = ai.GetBehavior<BehaviorBracedAdvance>();
        return advance != null && advance.WeightFactor > 0f;
    }

    /// <summary>
    /// The friendly ranged formation on foot of the spears' own team that enemy melee cavalry is nearest to, when the spears can reach it: fills the point to stand on and the facing.
    /// One walk of the team's formations and, for each ranged one, one of the enemy's. A formation with no such friends, or with no horse near them, screens nothing.
    /// </summary>
    private bool FindScreen(Formation formation)
    {
        var team = formation.Team;
        var ours = formation.CachedAveragePosition;
        var screening = _applied == SpearBraceMode.Screen;
        var best = float.MaxValue;
        var found = false;
        var friends = team.FormationsIncludingSpecialAndEmpty;
        for (var i = 0; i < friends.Count; i++)
        {
            var friend = friends[i];
            if (friend == formation || friend.CountOfUnits <= 0)
                continue;
            var friendQuery = friend.QuerySystem;
            if (!friendQuery.IsRangedFormation || friendQuery.IsRangedCavalryFormation)
                continue;
            var friendPosition = friend.CachedAveragePosition;
            var horse = NearestHorse(team, friendPosition, friend.CountOfUnits, out var horseDistance);
            if (horse == null || horseDistance >= best || !SpearBraceRules.ShouldScreen(horseDistance, ours.Distance(friendPosition), screening))
                continue;
            var horsePosition = horse.CachedAveragePosition;
            var anchor = friend.CachedMedianPosition;
            if (!anchor.IsValid || !SpearBraceRules.TryScreenPoint(friendPosition.x, friendPosition.y, horsePosition.x, horsePosition.y, out var x, out var y))
                continue;
            best = horseDistance;
            found = true;
            _screenPoint = new Vec2(x, y);
            _screenFacing = (horsePosition - friendPosition).Normalized();
            _screenAnchor = anchor;
        }
        return found;
    }

    /// <summary>The enemy melee cavalry formation nearest a point, of a size that matters against a body of <paramref name="friendCount"/>; null for none.</summary>
    private static Formation? NearestHorse(Team team, Vec2 point, int friendCount, out float distance)
    {
        distance = float.MaxValue;
        Formation? nearest = null;
        var teams = team.Mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var other = teams[t];
            if (other == team || !other.IsEnemyOf(team))
                continue;
            var formations = other.FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                var enemy = formations[i];
                if (enemy.CountOfUnits <= 0 || !enemy.QuerySystem.IsCavalryFormation || !CavalryThreat.IsSignificant(enemy.CountOfUnits, friendCount))
                    continue;
                var d = enemy.CachedAveragePosition.Distance(point);
                if (d < distance)
                {
                    distance = d;
                    nearest = enemy;
                }
            }
        }
        return nearest;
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
