using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What one visit does to the soldier it names.</summary>
public enum SwayVisitKind : byte
{
    /// <summary>The slow drift of morale by the state of the battle.</summary>
    Drift,

    /// <summary>The one-shot pass after a team's general has fallen.</summary>
    Leader,
}

/// <summary>One soldier to visit this frame: the position of his team in the mission's team list and his index in that team's active agents.</summary>
public readonly struct SwayVisit
{
    public SwayVisit(int team, int index, SwayVisitKind kind, float elapsed)
    {
        Team = team;
        Index = index;
        Kind = kind;
        Elapsed = elapsed;
    }

    public int Team { get; }

    public int Index { get; }

    public SwayVisitKind Kind { get; }

    /// <summary>For a drift visit, the seconds since the team's last pass started, at most <see cref="SwayMath.MaxElapsedSeconds"/>. Zero for a leader visit.</summary>
    public float Elapsed { get; }
}

/// <summary>
/// Which soldiers the sway touches on a frame (#1652 slices 5 and 6). A drift pass starts for each team once every <see cref="IntervalSeconds"/> and
/// visits each soldier of the team once, in order; a leader pass is the same walk, started once for a team by the mission's first sight of its general's
/// fall. Both take their visits from one budget of <see cref="MaxVisitsPerFrame"/> a frame over all teams, and the team served first changes every
/// frame, so no team starves. The walker holds counts and cursors, never an agent: the caller hands it each team's soldier count afresh every frame,
/// a cursor past a team that has shrunk simply ends the pass, and a soldier is looked up only in the frame he is named in. Touches no engine type.
/// Main thread only.
/// </summary>
public sealed class SwayWalker
{
    /// <summary>Seconds between the starts of two drift passes over one team.</summary>
    public const float IntervalSeconds = 2f;

    /// <summary>The most soldiers visited in one frame, over every team together.</summary>
    public const int MaxVisitsPerFrame = 64;

    /// <summary>The most teams the walker keeps state for; a mission has a handful.</summary>
    public const int MaxTeams = 64;

    private float[] _passStart = new float[8];
    private float[] _passElapsed = new float[8];
    private int[] _driftCursor = new int[8];
    private bool[] _driftActive = new bool[8];
    private int[] _leaderCursor = new int[8];
    private bool[] _leaderActive = new bool[8];
    private bool[] _leaderStarted = new bool[8];
    private bool[] _seen = new bool[8];
    private int _rotate;

    /// <summary>
    /// Starts the one leader pass of a team (by its position in the mission's team list). False for a team that already had one, running or
    /// done, and for a position the walker cannot keep.
    /// </summary>
    public bool StartLeaderPass(int team)
    {
        if ((uint)team >= MaxTeams)
            return false;
        Fit(team + 1);
        if (_leaderStarted[team])
            return false;
        _leaderStarted[team] = true;
        _leaderActive[team] = true;
        _leaderCursor[team] = 0;
        return true;
    }

    /// <summary>
    /// Fills <paramref name="visits"/> with the soldiers to visit this frame, at most <see cref="MaxVisitsPerFrame"/> (and no more than the buffer
    /// holds), and returns how many. <paramref name="counts"/> holds each team's current soldier count. A time that is not a number plans nothing.
    /// </summary>
    public int Plan(float now, int teamCount, int[] counts, SwayVisit[] visits)
    {
        if (teamCount <= 0 || float.IsNaN(now) || float.IsInfinity(now))
            return 0;
        var teams = Math.Min(teamCount, MaxTeams);
        Fit(teams);
        var budget = Math.Min(MaxVisitsPerFrame, visits.Length);
        var planned = 0;
        var first = _rotate % teams;
        _rotate = (_rotate + 1) % teams;
        for (var k = 0; k < teams && planned < budget; k++)
        {
            var team = (first + k) % teams;
            var count = counts[team];
            if (_leaderActive[team])
                planned = WalkLeader(team, count, visits, planned, budget);
            if (planned >= budget)
                break;
            planned = Drift(team, count, now, visits, planned, budget);
        }
        return planned;
    }

    private int WalkLeader(int team, int count, SwayVisit[] visits, int planned, int budget)
    {
        while (planned < budget && _leaderCursor[team] < count)
            visits[planned++] = new SwayVisit(team, _leaderCursor[team]++, SwayVisitKind.Leader, 0f);
        if (_leaderCursor[team] >= count)
            _leaderActive[team] = false;
        return planned;
    }

    private int Drift(int team, int count, float now, SwayVisit[] visits, int planned, int budget)
    {
        if (!_seen[team])
        {
            _seen[team] = true;
            _passStart[team] = now;
            return planned;
        }
        if (!_driftActive[team])
        {
            var since = now - _passStart[team];
            if (!(since >= IntervalSeconds))
                return planned;
            _driftActive[team] = true;
            _driftCursor[team] = 0;
            _passElapsed[team] = Math.Min(since, SwayMath.MaxElapsedSeconds);
            _passStart[team] = now;
        }
        while (planned < budget && _driftCursor[team] < count)
            visits[planned++] = new SwayVisit(team, _driftCursor[team]++, SwayVisitKind.Drift, _passElapsed[team]);
        if (_driftCursor[team] >= count)
            _driftActive[team] = false;
        return planned;
    }

    private void Fit(int teams)
    {
        if (teams <= _passStart.Length)
            return;
        var size = Math.Max(teams, _passStart.Length * 2);
        Array.Resize(ref _passStart, size);
        Array.Resize(ref _passElapsed, size);
        Array.Resize(ref _driftCursor, size);
        Array.Resize(ref _driftActive, size);
        Array.Resize(ref _leaderCursor, size);
        Array.Resize(ref _leaderActive, size);
        Array.Resize(ref _leaderStarted, size);
        Array.Resize(ref _seen, size);
    }
}
