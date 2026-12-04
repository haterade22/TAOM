using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Shows each blow from near, so that a person sees the parry, the shield and the fall that the dice gave. A melee is seen from the side of the two squads, a volley from behind the archers and
/// then at the target. It chooses the side where no other squad, no wood and no rock stands before the lens. No engine type, so it runs in a test.
/// </summary>
internal sealed class BoardStrikeCamera
{
    /// <summary>How much longer the match waits after a strike, so that the last soldier lies before the next order.</summary>
    internal const float LingerSeconds = 1.5f;

    internal const float SideMetres = 7f;
    internal const float BeastMetres = 9f;
    internal const float BehindMetres = 3.5f;
    internal const float TargetMetres = 7f;
    private const float FromLine = (float)(70.0 * Math.PI / 180.0);
    private const float Angle = 42f;
    private const float HoldSeconds = 3f;
    private const float CriticalSeconds = 5f;
    private const float AfterActionSeconds = 0.6f;
    private const float FlightSeconds = 1.2f;
    private const float ScreenMetres = 2.2f;

    private readonly Queue<(BoardShot Shot, float Seconds)> _next = new();
    private (int A, int B) _pair = (-1, -1);
    private float _left;
    private int _seen;
    private bool _right;

    /// <summary>The picture of now; null when no blow falls.</summary>
    public BoardShot? Shot { get; private set; }

    public void Step(BoardSession session, float dt)
    {
        _left -= dt > 0f ? dt : 0f;
        for (var i = session.Unread(ref _seen); i < session.Shown.Count; i++)
            Take(session, session.Shown[i]);

        if (_left > 0f)
            return;

        if (_next.Count > 0)
            (Shot, _left) = _next.Dequeue();
        else
            End();
    }

    private void Take(BoardSession session, BoardEvent shown)
    {
        if (shown is SquadMoved or TurnBegan or MatchEnded)
        {
            _left = Math.Min(_left, AfterActionSeconds);
            _next.Clear();
        }

        if (shown is not StrikeRolled strike || session.Match is not { } match || match.Find(strike.AttackerId) is not { } attacker || match.Find(strike.TargetId) is not { } target
            || session.WhereIs(attacker.Id) is not { } from || session.WhereIs(target.Id) is not { } to)
            return;

        var hold = strike.Dice.Any(d => d.Outcome == BlowOutcome.Critical) ? CriticalSeconds : HoldSeconds;
        var pair = (Math.Min(attacker.Id, target.Id), Math.Max(attacker.Id, target.Id));
        if (Shot != null && pair == _pair && !strike.Missile)
        {
            _left = Math.Max(_left, hold);
            return;
        }

        _pair = pair;
        _next.Clear();
        var others = match.Pieces.Where(p => p.OnBoard && p != attacker && p != target).Select(p => session.WhereIs(p.Id)).OfType<(float X, float Y, float Z)>().ToList();
        var screens = Centres(match.Grid, session.Geometry, HexKind.Wood, HexKind.Blocked);
        var line = Math.Atan2(to.Y - from.Y, to.X - from.X);
        if (strike.Missile)
        {
            var back = Spot(from, line + Math.PI, BehindMetres);
            var atTarget = FromTheSide(to, line, TargetMetres, 1.5f, IsBeast(target) ? 2.6f : 1.2f, others, screens);
            if (Before(back, from, Centres(match.Grid, session.Geometry, HexKind.Blocked)) > 0)
            {
                Shot = atTarget;
                _left = hold;
                return;
            }

            Shot = new BoardShot(back.X, back.Y, from.Z + 1.8f, to.X, to.Y, to.Z + 1.2f, Angle);
            _left = FlightSeconds;
            _next.Enqueue((atTarget, hold - FlightSeconds));
            return;
        }

        var middle = ((from.X + to.X) / 2f, (from.Y + to.Y) / 2f, (from.Z + to.Z) / 2f);
        var beast = IsBeast(attacker) || IsBeast(target);
        Shot = FromTheSide(middle, line, beast ? BeastMetres : SideMetres, beast ? 1.3f : 1.5f, beast ? 2.6f : 1.2f, others, screens);
        _left = hold;
    }

    private BoardShot FromTheSide((float X, float Y, float Z) at, double line, float metres, float height, float look, IReadOnlyList<(float X, float Y, float Z)> others,
        IReadOnlyList<GroundPoint> screens)
    {
        _right = !_right;
        var first = Spot(at, line + (_right ? -FromLine : FromLine), metres);
        var second = Spot(at, line + (_right ? FromLine : -FromLine), metres);
        var (roomFirst, roomSecond) = (Math.Min(metres, Room(first, others)), Math.Min(metres, Room(second, others)));
        var things = (Before(first, at, screens) + (roomFirst < metres ? 1 : 0)).CompareTo(Before(second, at, screens) + (roomSecond < metres ? 1 : 0));
        var stand = things > 0 || (things == 0 && roomSecond > roomFirst) ? second : first;
        return new BoardShot(stand.X, stand.Y, at.Z + height, at.X, at.Y, at.Z + look, Angle);
    }

    private static (float X, float Y) Spot((float X, float Y, float Z) at, double bearing, float metres) => (at.X + (float)Math.Cos(bearing) * metres, at.Y + (float)Math.Sin(bearing) * metres);

    private static float Room((float X, float Y) spot, IReadOnlyList<(float X, float Y, float Z)> others) =>
        others.Count == 0 ? float.MaxValue : others.Min(o => (float)Math.Sqrt((o.X - spot.X) * (o.X - spot.X) + (o.Y - spot.Y) * (o.Y - spot.Y)));

    private static IReadOnlyList<GroundPoint> Centres(BoardGrid grid, BoardGeometry? geometry, params HexKind[] kinds) =>
        geometry == null ? Array.Empty<GroundPoint>() : Enumerable.Range(0, grid.Count).Select(grid.HexAt).Where(h => kinds.Contains(grid.KindAt(h))).Select(geometry.CentreOf).ToList();

    /// <summary>How many hexes with bushes or rocks lie between the lens and what it looks at.</summary>
    private static int Before((float X, float Y) lens, (float X, float Y, float Z) at, IReadOnlyList<GroundPoint> screens)
    {
        float dx = at.X - lens.X, dy = at.Y - lens.Y, length = dx * dx + dy * dy;
        return screens.Count(s =>
        {
            var along = Math.Max(0f, Math.Min(1f, ((s.X - lens.X) * dx + (s.Y - lens.Y) * dy) / length));
            return s.DistanceSquaredTo(new GroundPoint(lens.X + dx * along, lens.Y + dy * along)) < ScreenMetres * ScreenMetres;
        });
    }

    private static bool IsBeast(Piece piece) => piece.Stats.Figures == 1;

    private void End()
    {
        Shot = null;
        _pair = (-1, -1);
        _left = 0f;
    }
}
