using System;
using TAOM.Features.CultureDoctrine.Doctrines;
using TAOM.Features.CultureDoctrine.Hooks.Behaviors;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks.Behaviors;

/// <summary>
/// An AI formation of spearmen stands and squares up while horse ride at it, and guards the friendly archers the horse threaten (#1652, the AI part of slice 10;
/// docs/features/troop-roles.md "The AI sets its spears"). The engine's AI braces a spearman without a shield only when he stands still, and the set-spear trait
/// reads a still spearman too. Vanilla <c>BehaviorTacticalCharge</c> and <c>BehaviorAdvance</c> hold infantry five metres ahead of an inbound charge, with no
/// square and only against the closest enemy formation; <c>BehaviorDefend</c> never reads the cavalry query. Cavalry goes for the nearest enemy formation
/// (<c>Formation.CacheClosestEnemyFormation</c>), so spears behind the line are never charged: the guard puts them where the charge will come. The behaviour weighs
/// nothing until the formation is the AI's, on foot and a spear formation (<see cref="SpearBraceRules.IsSpearFormation"/>). Then, under a charge
/// (<see cref="EnemyScan"/>, the braced walls' own test, held three seconds after the signal ends), it holds the ground the charge found it on, in a square; and
/// with horse near a friendly ranged formation it can reach, it forms a ring round those friends when it has men enough to close one, sized and placed as the
/// engine's own <c>BehaviorDefensiveRing</c> does it (the friends' own copy of this behaviour takes them into its middle, in a tight block), and otherwise marches
/// to a point between the two and stands in a line. A charge at the friends sets the spears only once they hold that post (<see cref="SpearBraceRules.HoldsPost"/>):
/// the ring holds as it stands, and the line squares up where it is. Eight game runs of 2026-11-29 chose the ring over the line (docs/features/troop-roles.md).
/// It weighs nothing while a braced wall of the Culture Doctrine or the engine's own defensive ring is armed for the formation: that wall braces by itself, and
/// one that holds a choke must never go square (<c>BraceDecision.Defend</c>). It sets its own weight factor and keeps it through <see cref="ResetBehavior"/>,
/// because every vanilla tactic zeroes the factors of the behaviours it does not name, so the square works under every tactic, the all-out charge too
/// (<see cref="SpearBraceRules.SetWeight"/>), and with the Culture Doctrine off. Everything runs on the formation's AI tick (twice a second, the async AI thread in
/// play): a count of the formation's own soldiers at most once in five seconds, and for a spear formation one walk of the enemy formations and one of its own
/// team's; for an AI ranged formation on foot, one walk of its team's formations as well. No allocation after construction. Boundary code, game-tested
/// (ADR-008): the decisions are <see cref="SpearBraceRules"/>'s.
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
    private bool _screenCounted;
    private WorldPosition _ground = WorldPosition.Invalid;
    private Vec2 _screenPoint;
    private Vec2 _screenFacing;
    private WorldPosition _screenAnchor = WorldPosition.Invalid;
    private Formation? _ward;
    private BehaviorSetSpears? _host;
    private bool _ring;
    private WorldPosition _ringCentre = WorldPosition.Invalid;
    private Vec2 _ringFacing;
    private float _ringRadius;
    private int _ringSpears;
    private int _ringFriends;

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
        if (query.IsRangedFormation && !_ring && (_host = FindHost(formation)) != null)
        {
            _mode = SpearBraceMode.Shelter;
            return SpearBraceRules.WeightOf(_mode);
        }
        if (WallIsArmed(formation.AI))
            return 0f;
        var now = Mission.Current.CurrentTime;
        if (SpearBraceRules.CountIsStale(now, _countedAt))
            Count(runtime, now);
        if (!_spearFormation)
            return 0f;
        EnemyScan.Pick(formation, Targets, in Engagement, _applied == SpearBraceMode.Set, out var charge);
        var screen = FindScreen(formation, out var friendsCharged);
        if (!screen && !_ring)
            _ward = null;
        var atPost = SpearBraceRules.HoldsPost(_ring, _applied == SpearBraceMode.Screen || _applied == SpearBraceMode.Set, formation.CachedAveragePosition.Distance(_screenPoint));
        var charged = WallStances.Braced(charge || (friendsCharged && atPost), ref _lastChargeSignal);
        _mode = SpearBraceRules.ModeOf(true, charged, screen);
        return SpearBraceRules.WeightOf(_mode);
    }

    protected override void Plan()
    {
        if (_mode == SpearBraceMode.Shelter && _host != null && _host._ringCentre.IsValid)
        {
            var half = Formation.Depth * 0.5f;
            var middle = _host._ringCentre;
            middle.SetVec2(_host._ringCentre.AsVec2 + _host._ringFacing * (half > 0f && half < 50f ? half : 0f));
            CurrentOrder = MovementOrder.MovementOrderMove(middle);
            CurrentFacingOrder = FacingOrder.FacingOrderLookAtDirection(_host._ringFacing);
            return;
        }
        if (_ring && _ringCentre.IsValid)
        {
            var front = _ringCentre;
            front.SetVec2(_ringCentre.AsVec2 + _ringFacing * _ringRadius);
            CurrentOrder = MovementOrder.MovementOrderMove(front);
            CurrentFacingOrder = FacingOrder.FacingOrderLookAtDirection(_ringFacing);
            return;
        }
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
        if (_ring)
            Formation.SetFormOrder(FormOrder.FormOrderWide);
        _ring = false;
        _ringCentre = WorldPosition.Invalid;
        _screenCounted = false;
        _applied = SpearBraceMode.None;
        Formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        Apply();
    }

    /// <summary>The mode can change while the behaviour runs: a screen that is charged sets its spears, and a square whose charge has passed goes back to its screen.</summary>
    protected override void OnActiveTick()
    {
        KeepRing();
        Apply();
    }

    protected override void Canceled()
    {
        if (Formation.IsAIControlled)
        {
            if (_ring)
            {
                Formation.SetFormOrder(FormOrder.FormOrderWide);
                Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
            }
            else if (_applied == SpearBraceMode.Shelter)
            {
                Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
            }
        }
        _applied = SpearBraceMode.None;
        _screenCounted = false;
        _ground = WorldPosition.Invalid;
        _ward = null;
        _host = null;
        _ring = false;
        _ringCentre = WorldPosition.Invalid;
        SetStatus("");
    }

    /// <summary>The arrangement, the held ground and the count of the mode that has just begun; nothing while the mode stays.</summary>
    private void Apply()
    {
        if (_mode == _applied || _mode == SpearBraceMode.None)
            return;
        _applied = _mode;
        if (_mode == SpearBraceMode.Shelter)
        {
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
            SetStatus("Sheltering");
            return;
        }
        if (_mode == SpearBraceMode.Set)
        {
            TroopRoleHooks.Runtime?.Telemetry.CountAiBrace();
            SetStatus("SpearsSet");
            if (_ring)
                return;
            _ground = WallStances.Here(Formation);
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
            return;
        }
        _ground = WorldPosition.Invalid;
        if (!_screenCounted)
        {
            _screenCounted = true;
            TroopRoleHooks.Runtime?.Telemetry.CountAiScreen();
        }
        SetStatus("Screening");
        if (_ring)
            return;
        var ward = _ward;
        if (ward != null && TryRing(ward))
            return;
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
    }

    /// <summary>
    /// Forms the ring round <paramref name="ward"/> when the spearmen can close one: the Circle first, so its own spacing sizes the ring, as the engine's defensive
    /// ring reads it. The centre is where the friends stand now and the facing is toward the horse, both fixed while the ring stands. A circle's order position is
    /// its front rank, one radius ahead of its centre (<c>CircularFormation.cs:145</c>), so <see cref="Plan"/> orders the ring to the centre plus the facing times the radius.
    /// </summary>
    private bool TryRing(Formation ward)
    {
        Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderCircle);
        if (!SpearBraceRules.TryRingRadius(Formation.CountOfUnits, ward.CountOfUnits, ward.UnitDiameter, Formation.UnitDiameter, Formation.Interval, Formation.Distance, out var radius))
            return false;
        _ring = true;
        TroopRoleHooks.Runtime?.Telemetry.CountAiRing();
        _ringCentre = WallStances.Here(ward);
        _ringFacing = _screenFacing;
        SizeRing(radius, ward.CountOfUnits);
        return true;
    }

    /// <summary>Sizes the ring again when either count changes, as the engine's defensive ring does on each tick; a ring that can no longer close ends.</summary>
    private void KeepRing()
    {
        var ward = _ward;
        if (!_ring || (ward != null && Formation.CountOfUnits == _ringSpears && ward.CountOfUnits == _ringFriends))
            return;
        if (ward != null && SpearBraceRules.TryRingRadius(Formation.CountOfUnits, ward.CountOfUnits, ward.UnitDiameter, Formation.UnitDiameter, Formation.Interval, Formation.Distance, out var radius))
        {
            SizeRing(radius, ward.CountOfUnits);
            return;
        }
        _ring = false;
        _ringCentre = WorldPosition.Invalid;
        Formation.SetFormOrder(FormOrder.FormOrderWide);
        if (_applied == SpearBraceMode.Set)
        {
            _ground = WallStances.Here(Formation);
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderSquare);
        }
        else
        {
            Formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
        }
    }

    /// <summary>A circle's circumference is pi times its custom width (<c>FormOrder.cs:116</c>), so the width is the diameter.</summary>
    private void SizeRing(float radius, int friends)
    {
        _ringRadius = radius;
        _ringSpears = Formation.CountOfUnits;
        _ringFriends = friends;
        Formation.SetFormOrder(FormOrder.FormOrderCustom(radius * 2f));
    }

    /// <summary>
    /// True while the formation's tactic has armed a braced wall of the Culture Doctrine or the engine's own defensive ring (a weight factor above zero), running
    /// or not: this behaviour then keeps out, so it never takes the formation before the wall or the ring does.
    /// </summary>
    private static bool WallIsArmed(FormationAI ai)
    {
        var defend = ai.GetBehavior<BehaviorBracedDefend>();
        if (defend != null && defend.WeightFactor > 0f)
            return true;
        var advance = ai.GetBehavior<BehaviorBracedAdvance>();
        if (advance != null && advance.WeightFactor > 0f)
            return true;
        var ring = ai.GetBehavior<BehaviorDefensiveRing>();
        return ring != null && ring.WeightFactor > 0f;
    }

    /// <summary>
    /// The set-spears behaviour of a formation of the same team that runs a ring formed round this formation, or null. One walk of the team's
    /// formations with one look through each one's behaviour list; a team's formations tick one after another on one thread, so the read is of settled state.
    /// </summary>
    private static BehaviorSetSpears? FindHost(Formation formation)
    {
        var formations = formation.Team.FormationsIncludingSpecialAndEmpty;
        for (var i = 0; i < formations.Count; i++)
        {
            var other = formations[i];
            if (other == formation || other.CountOfUnits <= 0 || !other.IsAIControlled)
                continue;
            var host = other.AI.GetBehavior<BehaviorSetSpears>();
            if (host != null && host._ring && ReferenceEquals(host._ward, formation) && ReferenceEquals(other.AI.ActiveBehavior, host))
                return host;
        }
        return null;
    }

    /// <summary>
    /// The friendly ranged formation on foot of the spears' own team that enemy melee cavalry is nearest to, when the spears can reach it: fills the point to stand on and the facing,
    /// and says whether any enemy horse are on those friends or ride at them now. While a ring stands it looks at the friends inside it only, and keeps to them.
    /// One walk of the team's formations and, for each ranged one, one of the enemy's. A formation with no such friends, or with no horse near them, screens nothing.
    /// </summary>
    private bool FindScreen(Formation formation, out bool friendsCharged)
    {
        friendsCharged = false;
        var team = formation.Team;
        var ours = formation.CachedAveragePosition;
        var screening = _applied == SpearBraceMode.Screen || _ring;
        var best = float.MaxValue;
        var found = false;
        var friends = team.FormationsIncludingSpecialAndEmpty;
        for (var i = 0; i < friends.Count; i++)
        {
            var friend = friends[i];
            if (friend == formation || friend.CountOfUnits <= 0 || (_ring && friend != _ward))
                continue;
            var friendQuery = friend.QuerySystem;
            if (!friendQuery.IsRangedFormation || friendQuery.IsRangedCavalryFormation)
                continue;
            if (!_ring && FindHost(friend) is { } other && other != this)
                continue;
            var friendPosition = friend.CachedAveragePosition;
            var horse = NearestHorse(team, friendPosition, friend.CountOfUnits, out var horseDistance, out var horseCharging);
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
            _ward = friend;
            friendsCharged = horseCharging;
        }
        return found;
    }

    /// <summary>
    /// The enemy melee cavalry formation nearest a point, of a size that matters against a body of <paramref name="friendCount"/>; null for none. Also says whether
    /// any such formation is on the point or rides at it from within <see cref="SpearBraceRules.ThreatMetres"/>: the nearest may be riding away while another charges.
    /// </summary>
    private static Formation? NearestHorse(Team team, Vec2 point, int friendCount, out float distance, out bool charging)
    {
        distance = float.MaxValue;
        charging = false;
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
                var position = enemy.CachedAveragePosition;
                var d = position.Distance(point);
                if (CavalryThreat.IsOnUs(d) || (d <= SpearBraceRules.ThreatMetres && CavalryThreat.IsInbound(point, position, enemy.CachedCurrentVelocity)))
                    charging = true;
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
