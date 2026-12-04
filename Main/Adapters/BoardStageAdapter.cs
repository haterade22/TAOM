using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Adapters;

/// <summary>
/// The soldiers of a board match (<see cref="IBoardStageAdapter"/>). Each die of a strike is one soldier's act: he readies, he swings or looses, and at the moment it lands his victim
/// falls, flinches, parries, takes it on the shield or steps out of its way. Nothing here asks who wins. Mission scoped, ticked from the mission logic on the main thread.
/// </summary>
internal sealed class BoardStageAdapter : IBoardStageAdapter
{
    private const float ReadySeconds = 0.35f;
    private const float ImpactSeconds = 0.2f;
    private const float AimSeconds = 0.9f;
    private const float SpreadSeconds = 0.35f;
    private const float NextSwingSeconds = 0.12f;
    private const float ArrowSpeed = 42f;
    private const float MissMetres = 1.1f;
    private const float FleeMetres = 35f;
    private const float FleeSeconds = 4f;
    private const float RiderlessSeconds = 3f;
    private const float CrowdAngle = 0.6f;

    private readonly Mission _mission;
    private readonly BoardGeometry _geometry;
    private readonly IModLogger _logger;
    private readonly Dictionary<int, Squad> _squads = new();
    private readonly List<Act> _acts = new();
    private readonly Random _variety = new(1721);
    private float _now;
    private int _faults;
    private int _horsesDue;
    private int _horsesSent;
    private int _horsesKept;

    public BoardStageAdapter(Mission mission, BoardGeometry geometry, IModLogger logger)
    {
        _mission = mission;
        _geometry = geometry;
        _logger = logger;
    }

    public int Felled { get; private set; }

    public int ShotsShown { get; private set; }

    /// <summary>Puts a squad on the field. False when the troop is not in this game or no soldier of it could be spawned.</summary>
    public bool Spawn(Piece piece)
    {
        var character = FordsEngine.Character(piece.Stats.TroopId);
        var team = piece.Side == BoardSide.West ? _mission.PlayerTeam : _mission.PlayerEnemyTeam;
        if (character == null || team == null)
        {
            _logger.LogWarning($"[BoardIsSet] squad {piece.Id} '{piece.Stats.TroopId}' has no character or no team");
            return false;
        }

        var squad = new Squad(piece.Stats, piece.Side, piece.Hex, piece.Facing);
        for (var i = 0; i < piece.Stats.Figures; i++)
            if (SpawnFigure(character, team, squad, i) is { } figure)
                squad.Figures.Add(figure);
        _squads[piece.Id] = squad;
        return squad.Figures.Count > 0;
    }

    public void Exchange(Piece piece)
    {
        With(piece.Id, old =>
        {
            foreach (var figure in old.Standing.ToList())
                figure.Vanish(true);
        });
        Spawn(piece);
    }

    public void Tick(float dt)
    {
        if (!(dt > 0f) || !FiniteFloatValidator.IsFinite(dt))
            return;

        _now += dt;
        for (var i = 0; i < _acts.Count; i++)
        {
            if (_acts[i].At > _now)
                continue;

            var act = _acts[i];
            _acts.RemoveAt(i--);
            Safely(act.Run);
        }
    }

    public void Walk(int pieceId, Hex to, int facing, bool halt) => With(pieceId, squad =>
    {
        squad.Hex = to;
        squad.Facing = facing;
        foreach (var figure in squad.Standing)
            figure.WalkTo(PlaceOf(squad, figure), _geometry.AngleOf(facing), halt);
    });

    /// <summary>Asked every frame while a squad walks, so it loops and makes no closure.</summary>
    public bool HasArrived(int pieceId, bool halt)
    {
        if (!_squads.TryGetValue(pieceId, out var squad))
            return true;
        foreach (var figure in squad.Figures)
            if (figure.IsStanding && !figure.IsThere(halt))
                return false;
        return true;
    }

    public void Place(int pieceId, Hex at, int facing) => With(pieceId, squad =>
    {
        squad.Hex = at;
        squad.Facing = facing;
        foreach (var figure in squad.Standing)
        {
            var place = PlaceOf(squad, figure);
            figure.WalkTo(place, _geometry.AngleOf(facing), true);
            if (!figure.IsThere(true))
                figure.PutAt(place, _geometry.AngleOf(facing));
        }
    });

    public void Face(int pieceId, int facing) => With(pieceId, squad =>
    {
        squad.Facing = facing;
        foreach (var figure in squad.Standing)
            figure.WalkTo(PlaceOf(squad, figure), _geometry.AngleOf(facing), true);
    });

    public void Close(int attackerId, int targetId) => With(attackerId, targetId, (attackers, targets) =>
    {
        var reach = ReachOf(attackers.Stats);
        var crowd = new Dictionary<BoardFigure, int>();
        foreach (var figure in attackers.Standing)
        {
            if (VictimOf(targets, figure.Index) is not { } victim)
                return;

            var place = crowd.TryGetValue(victim, out var n) ? n : 0;
            crowd[victim] = place + 1;
            var back = Math.Atan2(figure.Position.y - victim.Position.y, figure.Position.x - victim.Position.x) + (place + 1) / 2 * CrowdAngle * (place % 2 == 0 ? 1 : -1);
            var spot = new GroundPoint(victim.Position.x + (float)Math.Cos(back) * reach, victim.Position.y + (float)Math.Sin(back) * reach);
            figure.Wield(attackers.Stats.Melee.Family);
            figure.WalkTo(spot, (float)(back + Math.PI), true);
        }

        foreach (var figure in targets.Standing)
            figure.Wield(targets.Stats.Melee.Family);
    });

    public void Strike(StrikeRolled strike) => With(strike.AttackerId, strike.TargetId, (attackers, targets) =>
    {
        var living = attackers.Standing.ToList();
        for (var i = 0; i < strike.Dice.Count && living.Count > 0; i++)
        {
            var die = strike.Dice[i];
            var figure = living[die.Figure % living.Count];
            var victim = VictimOf(targets, figure.Index);
            if (victim == null)
                break;

            var delay = (float)_variety.NextDouble() * SpreadSeconds + (i / Math.Max(1, living.Count)) * NextSwingSeconds;
            if (strike.Missile)
                Loose(attackers, figure, targets, victim, die, delay, strike.FiguresAfter);
            else
                Swing(attackers, figure, targets, victim, die, delay, strike.FiguresAfter);
        }

        In(strike.Missile ? BoardPlayback.MissileSeconds - 0.1f : BoardPlayback.MeleeSeconds - 0.1f, () => FallTo(strike.TargetId, strike.FiguresAfter));
    });

    public void Reform(int pieceId) => With(pieceId, squad =>
    {
        foreach (var figure in squad.Standing)
        {
            if (squad.Stats.Missile is { } missile)
                figure.Wield(missile.Family);
            figure.WalkTo(PlaceOf(squad, figure), _geometry.AngleOf(squad.Facing), true);
        }
    });

    public void FallTo(int pieceId, int figures) => With(pieceId, squad =>
    {
        foreach (var figure in squad.Standing.Reverse().Take(Math.Max(0, squad.Standing.Count() - figures)).ToList())
            Fell(null, figure, DamageTypes.Cut);
    });

    public void Brace(int pieceId) => With(pieceId, squad => squad.Standing.FirstOrDefault()?.Shout(false));

    public void Stagger(int pieceId) => With(pieceId, squad =>
    {
        foreach (var figure in squad.Standing.Where(f => !f.IsMounted))
            figure.Play(BoardClips.Floored(), 0);
    });

    public void Flee(int pieceId) => With(pieceId, squad =>
    {
        var home = _geometry.Axis + (squad.Side == BoardSide.West ? (float)Math.PI : 0f);
        foreach (var figure in squad.Standing.ToList())
        {
            figure.WalkTo(new GroundPoint(figure.Position.x + (float)Math.Cos(home) * FleeMetres, figure.Position.y + (float)Math.Sin(home) * FleeMetres), home, false);
            // The engine hides a mount at once whatever the fade asks (Agent.FadeOut, Agent.cs:4309), so a rider goes at once with it.
            In(FleeSeconds, () => figure.Vanish(atOnce: figure.IsMounted));
        }

        squad.GoneAt = _now + FleeSeconds;
    });

    public void Cheer(BoardSide side)
    {
        foreach (var figure in _squads.Values.Where(s => s.Side == side).SelectMany(s => s.Standing).ToList())
            In((float)_variety.NextDouble(), () =>
            {
                figure.Play(BoardClips.Cheer(_variety.Next(8)), 1);
                figure.Shout(true);
            });
    }

    public bool IsLeaving(int pieceId) => _squads.TryGetValue(pieceId, out var squad) && squad.GoneAt + 0.5f > _now;

    public int StandingOf(int pieceId) => _squads.TryGetValue(pieceId, out var squad) ? squad.Standing.Count() : 0;

    /// <summary>Where a squad is drawn: the middle of its standing soldiers, for a label; null when none stands.</summary>
    public Vec3? MiddleOf(int pieceId)
    {
        if (!_squads.TryGetValue(pieceId, out var squad))
            return null;

        var sum = Vec3.Zero;
        var count = 0;
        foreach (var figure in squad.Standing)
        {
            sum += figure.Position;
            count++;
        }

        return count == 0 ? null : sum * (1f / count);
    }

    public void Clear()
    {
        if (_horsesDue > 0)
            _logger.LogInfo($"[BoardIsSet] riderless horses: due={_horsesDue} sent={_horsesSent} kept={_horsesKept} (the rest fell in the last {RiderlessSeconds} s)");
        _acts.Clear();
        _squads.Clear();
    }

    private void Swing(Squad attackers, BoardFigure figure, Squad targets, BoardFigure victim, DieResult die, float delay, int floor)
    {
        var variety = _variety.Next(6);
        var (ready, release, blocked) = BoardClips.Swing(attackers.Stats.Melee.Family, figure.HasShield, figure.IsMounted, variety);
        In(delay, () => figure.Play(ready, 1));
        In(delay + ReadySeconds, () => figure.Play(release, 1));
        In(delay + ReadySeconds + ImpactSeconds, () =>
        {
            if (die.Outcome is BlowOutcome.Parry or BlowOutcome.ShieldBlock)
                figure.Play(blocked, 1);
            Land(figure, targets, victim, die, variety, KindOf(attackers.Stats.Melee.Kind), floor);
        });
    }

    private void Loose(Squad attackers, BoardFigure figure, Squad targets, BoardFigure victim, DieResult die, float delay, int floor)
    {
        var variety = _variety.Next(6);
        var weapon = attackers.Stats.Missile!;
        var (ready, release) = BoardClips.Shot(weapon.Family, figure.HasShield, figure.IsMounted);
        figure.Wield(weapon.Family);
        In(delay, () => figure.Play(ready, 1));
        In(delay + AimSeconds, () =>
        {
            figure.Play(release, 1);
            var flight = Shoot(figure, victim, die.Outcome == BlowOutcome.Miss);
            In(flight, () => Land(figure, targets, victim, die, variety, KindOf(weapon.Kind), floor));
        });
    }

    /// <summary>The moment a die reaches its victim. Nobody falls once the squad is down to <paramref name="floor"/>: a swing that lands late finds the count already settled (run 20261203-132110).</summary>
    private void Land(BoardFigure figure, Squad targets, BoardFigure victim, DieResult die, int variety, DamageTypes kind, int floor)
    {
        var struck = victim.IsStanding ? victim : targets.Standing.FirstOrDefault();
        if (struck == null)
            return;

        if (die.Fells && targets.Standing.Count() > floor)
        {
            Fell(figure.Agent, struck, kind);
            return;
        }

        if (die.Wounds)
            struck.TakeBlow(figure.Agent, kind, false);
        if (!struck.IsMounted)
            struck.Play(BoardClips.Reaction(die.Outcome, targets.Stats.Melee.Family, struck.HasShield, variety), die.Outcome is BlowOutcome.Hit or BlowOutcome.Critical or BlowOutcome.Miss ? 0 : 1);
    }

    private void Fell(Agent? from, BoardFigure figure, DamageTypes kind)
    {
        var horse = figure.Mount;
        figure.TakeBlow(from, kind, true);
        Felled++;
        if (horse == null)
            return;
        _horsesDue++;
        In(RiderlessSeconds, () =>
        {
            if (BoardFigure.SendAway(horse))
                _horsesSent++;
            else
                _horsesKept++;
        });
    }

    /// <summary>Sends the arrow off and returns the seconds it flies. The engine's own hit does nothing: shooter and victim are neutral.</summary>
    private float Shoot(BoardFigure figure, BoardFigure victim, bool wide)
    {
        if (!figure.IsStanding || !victim.IsStanding)
            return 0f;

        var from = figure.Agent.GetEyeGlobalPosition();
        var to = victim.Agent.GetChestGlobalPosition();
        if (wide)
            to += new Vec3((float)(_variety.NextDouble() - 0.5) * 2f * MissMetres, (float)(_variety.NextDouble() - 0.5) * 2f * MissMetres, 0.6f);
        var item = figure.MissileItem();
        var distance = (to - from).Length;
        if (item == null || distance < 0.5f)
            return 0f;

        var flight = distance / ArrowSpeed;
        var direction = (to - from + Vec3.Up * (4.9f * flight * flight)).NormalizedCopy();
        var orientation = Mat3.Identity;
        orientation.f = direction;
        orientation.Orthonormalize();
        _mission.AddCustomMissile(figure.Agent, new MissionWeapon(item, null, null, 1), from + direction * 0.6f, direction, orientation, ArrowSpeed, ArrowSpeed, false, null);
        ShotsShown++;
        return flight;
    }

    private BoardFigure? SpawnFigure(BasicCharacterObject character, Team team, Squad squad, int index)
    {
        try
        {
            var (forward, right) = SquadSlots.Of(squad.Stats, index);
            var place = _geometry.Beside(squad.Hex, squad.Facing, forward, right);
            var ground = new Vec3(place.X, place.Y, FordsEngine.GroundAt(_mission.Scene, place.X, place.Y), -1f);
            var angle = _geometry.AngleOf(squad.Facing);
            var direction = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
            var data = _mission.GetAgentBuildDataToSpawnTroop(new BasicBattleAgentOrigin(character), squad.Side == BoardSide.West, false, squad.Stats.Mounted, false, 0, -1, ground, direction)
                .Banner(team.Banner);
            var figure = new BoardFigure(_mission.SpawnTroopWithAgentBuildData(data, true, true), index);
            figure.Ready();
            figure.WalkTo(place, angle, true);
            return figure;
        }
        catch (Exception ex)
        {
            Fault($"spawning '{squad.Stats.TroopId}'", ex);
            return null;
        }
    }

    private GroundPoint PlaceOf(Squad squad, BoardFigure figure)
    {
        var (forward, right) = SquadSlots.Of(squad.Stats, figure.Index);
        return _geometry.Beside(squad.Hex, squad.Facing, forward, right);
    }

    private static BoardFigure? VictimOf(Squad targets, int attacker)
    {
        var standing = targets.Standing.ToList();
        if (standing.Count == 0)
            return null;

        var front = targets.Stats.Mounted ? 2 : 3;
        return standing[attacker % Math.Min(front, standing.Count)];
    }

    private static float ReachOf(PieceStats stats) =>
        stats.Melee.Family switch
        {
            WeaponFamily.Polearm => 2.1f,
            WeaponFamily.TwoHanded => 1.7f,
            _ => 1.4f,
        } + (stats.Mounted ? 0.9f : 0f) + (stats.DicePerFigure > 1 ? 0.8f : 0f);

    private static DamageTypes KindOf(DamageKind kind) => kind switch
    {
        DamageKind.Cut => DamageTypes.Cut,
        DamageKind.Pierce => DamageTypes.Pierce,
        _ => DamageTypes.Blunt,
    };

    private void In(float seconds, Action run) => _acts.Add(new Act(_now + Math.Max(0f, seconds), run));

    private void With(int pieceId, Action<Squad> act)
    {
        if (_squads.TryGetValue(pieceId, out var squad))
            Safely(() => act(squad));
    }

    private void With(int firstId, int secondId, Action<Squad, Squad> act)
    {
        if (_squads.TryGetValue(firstId, out var first) && _squads.TryGetValue(secondId, out var second))
            Safely(() => act(first, second));
    }

    private void Safely(Action act)
    {
        try
        {
            act();
        }
        catch (Exception ex)
        {
            Fault("an act", ex);
        }
    }

    private void Fault(string what, Exception ex)
    {
        if (++_faults <= 5)
            _logger.LogError($"[BoardIsSet] {what} failed ({ex.GetType().Name}: {ex.Message})\n{ex.StackTrace}");
    }

    private sealed class Squad
    {
        public Squad(PieceStats stats, BoardSide side, Hex hex, int facing)
        {
            Stats = stats;
            Side = side;
            Hex = hex;
            Facing = facing;
        }

        public PieceStats Stats { get; }

        public BoardSide Side { get; }

        public Hex Hex { get; set; }

        /// <summary>The moment the last of a squad that runs is out of sight; 0 for one that does not run.</summary>
        public float GoneAt { get; set; }

        public int Facing { get; set; }

        public List<BoardFigure> Figures { get; } = new();

        public IEnumerable<BoardFigure> Standing => Figures.Where(f => f.IsStanding);
    }

    private readonly struct Act
    {
        public Act(float at, Action run)
        {
            At = at;
            Run = run;
        }

        public float At { get; }

        public Action Run { get; }
    }
}
