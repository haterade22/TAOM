using System;
using System.Threading;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The team battle board (#1652 slice 3): for each team, indexed by <c>Team.TeamIndex</c>, the numbers ratio, the removed shares and
/// two flags. The ticker (main thread, twice a second) writes a row; the damage hooks, the morale callbacks and anything else read it
/// on any thread. A write and a read are single <see cref="Volatile"/> accesses of a float or an int, with no lock, no allocation and
/// no engine call, so a read costs one array load. The row of one team is several fields, so a reader that races a write may see the
/// ratio of one tick beside the flag of the next; the values move slowly and no rule needs the pair to agree.
/// A team index travels in a 10-bit field above -1 (<c>CompressionMission.TeamCompressionInfo = new CompressionInfo.Integer(-1, 10)</c>,
/// CompressionMission.cs:166), so <see cref="Capacity"/> holds every index the engine can send; one beyond it is ignored.
/// A leader's death arrives from <c>OnAgentRemoved</c>, which the engine can call off the main thread, so
/// <see cref="MarkLeaderDead"/> only sets a pending flag with an interlocked write and the next <see cref="ApplyPending"/> applies it.
/// Holds no agent, so clearing it at a mission's end reads nothing from the engine.
/// </summary>
public sealed class TeamBattleBoard
{
    public const int Capacity = 1024;

    private readonly int[] _known = new int[Capacity];
    private readonly float[] _ratio = new float[Capacity];
    private readonly float[] _ownRemoved = new float[Capacity];
    private readonly float[] _enemyRemoved = new float[Capacity];
    private readonly int[] _winning = new int[Capacity];
    private readonly int[] _leaderDead = new int[Capacity];
    private readonly int[] _pendingLeader = new int[Capacity];
    private readonly float[] _fellAt = new float[Capacity];
    private readonly int[] _fellSet = new int[Capacity];
    private int _anyPending;
    private int _ticks;
    private int _teamsSeen;
    private int _leaderDeaths;
    private float _maxRatio;
    private float _now = float.NaN;

    /// <summary>Ticks of the ticker this mission. Written by the main thread.</summary>
    public int Ticks => Volatile.Read(ref _ticks);

    /// <summary>Teams published at least once this mission.</summary>
    public int TeamsSeen => Volatile.Read(ref _teamsSeen);

    /// <summary>Leader deaths applied this mission.</summary>
    public int LeaderDeaths => Volatile.Read(ref _leaderDeaths);

    /// <summary>The largest finite ratio any team showed on any tick; zero when none was.</summary>
    public float MaxRatio => Volatile.Read(ref _maxRatio);

    /// <summary>
    /// Writes a team's row. Main thread. Returns false, and writes nothing, for an index the board cannot hold. The shares are held to 0..1;
    /// a ratio that is not a number is stored as it is, which readers treat as no ratio.
    /// </summary>
    public bool Publish(int teamIndex, float ratio, float ownRemovedShare, float enemyRemovedShare, bool winning)
    {
        if ((uint)teamIndex >= Capacity)
            return false;
        Volatile.Write(ref _ratio[teamIndex], ratio);
        Volatile.Write(ref _ownRemoved[teamIndex], TeamBattleMath.Share(ownRemovedShare));
        Volatile.Write(ref _enemyRemoved[teamIndex], TeamBattleMath.Share(enemyRemovedShare));
        Volatile.Write(ref _winning[teamIndex], winning ? 1 : 0);
        if (Interlocked.Exchange(ref _known[teamIndex], 1) == 0)
            Interlocked.Increment(ref _teamsSeen);
        if (!float.IsNaN(ratio) && !float.IsInfinity(ratio) && ratio > _maxRatio)
            Volatile.Write(ref _maxRatio, ratio);
        return true;
    }

    /// <summary>Counts one run of the ticker.</summary>
    public void EndTick() => Interlocked.Increment(ref _ticks);

    /// <summary>A team's row; <see cref="TeamReading.Unknown"/> for an index out of range or a team not published. Any thread.</summary>
    public TeamReading Read(int teamIndex)
    {
        if ((uint)teamIndex >= Capacity)
            return TeamReading.Unknown;
        var leaderDead = Volatile.Read(ref _leaderDead[teamIndex]) != 0;
        if (Volatile.Read(ref _known[teamIndex]) == 0)
            return leaderDead ? new TeamReading(true, float.NaN, 0f, 0f, false, true) : TeamReading.Unknown;
        return new TeamReading(true, Volatile.Read(ref _ratio[teamIndex]), Volatile.Read(ref _ownRemoved[teamIndex]), Volatile.Read(ref _enemyRemoved[teamIndex]),
            Volatile.Read(ref _winning[teamIndex]) != 0, leaderDead);
    }

    /// <summary>
    /// A team's numbers ratio as the board holds it now, enemy soldiers over own (#1652 slice 4): NaN for a team not published, an index out of range, or a team with no soldiers.
    /// A read only, for any thread, as <see cref="Read"/> is; the command trial's outnumbered step reads the player's team with it.
    /// </summary>
    public float RatioOf(int teamIndex) => Read(teamIndex).Ratio;

    /// <summary>
    /// Records that a team's general has been removed. Any thread: one interlocked write each for the team's flag and the any-pending flag.
    /// The reading changes at the next <see cref="ApplyPending"/>. An index out of range is ignored.
    /// </summary>
    public void MarkLeaderDead(int teamIndex)
    {
        if ((uint)teamIndex >= Capacity)
            return;
        Interlocked.Exchange(ref _pendingLeader[teamIndex], 1);
        Interlocked.Exchange(ref _anyPending, 1);
    }

    /// <summary>
    /// Applies the marks made since the last call: each team marked becomes <c>LeaderDead</c>, once. Main thread. Returns how many were new.
    /// Costs one interlocked read when nothing is pending, and a pass over the table only after a death.
    /// </summary>
    public int ApplyPending()
    {
        if (Interlocked.Exchange(ref _anyPending, 0) == 0)
            return 0;
        var applied = 0;
        for (var i = 0; i < Capacity; i++)
        {
            if (Interlocked.Exchange(ref _pendingLeader[i], 0) == 0)
                continue;
            if (Interlocked.Exchange(ref _leaderDead[i], 1) == 0)
            {
                applied++;
                Interlocked.Increment(ref _leaderDeaths);
            }
        }
        return applied;
    }

    /// <summary>
    /// The mission time the sway runner last wrote (#1652 slice 6), on every frame of the battle: what a rage is read against on a damage thread.
    /// Not a number before the first frame and after <see cref="Clear"/>.
    /// </summary>
    public float Now => Volatile.Read(ref _now);

    /// <summary>Writes the mission time. Main thread, once a frame.</summary>
    public void SetNow(float now) => Volatile.Write(ref _now, now);

    /// <summary>
    /// Records the mission time at which a team's general was found fallen (#1652 slice 6), once: the first call wins and a later one changes nothing.
    /// Main thread. False for an index the board cannot hold, a time that is not a number and a team already recorded.
    /// </summary>
    public bool RecordFall(int teamIndex, float now)
    {
        if ((uint)teamIndex >= Capacity || float.IsNaN(now) || float.IsInfinity(now) || Volatile.Read(ref _fellSet[teamIndex]) != 0)
            return false;
        Volatile.Write(ref _fellAt[teamIndex], now);
        Interlocked.Exchange(ref _fellSet[teamIndex], 1);
        return true;
    }

    /// <summary>True once <see cref="ApplyPending"/> has applied the fall of a team's general: one volatile read. False for an index the board cannot hold. Any thread.</summary>
    public bool IsLeaderDead(int teamIndex) => (uint)teamIndex < Capacity && Volatile.Read(ref _leaderDead[teamIndex]) != 0;

    /// <summary>The mission time a team's general was found fallen; not a number while he stands, for an index out of range and before the board has been told. Any thread.</summary>
    public float FellAt(int teamIndex)
    {
        if ((uint)teamIndex >= Capacity || Volatile.Read(ref _fellSet[teamIndex]) == 0)
            return float.NaN;
        return Volatile.Read(ref _fellAt[teamIndex]);
    }

    /// <summary>Empties the board and its counts. Main thread, at a mission's end on both teardown paths. Reads nothing from the engine.</summary>
    public void Clear()
    {
        Array.Clear(_known, 0, Capacity);
        Array.Clear(_ratio, 0, Capacity);
        Array.Clear(_ownRemoved, 0, Capacity);
        Array.Clear(_enemyRemoved, 0, Capacity);
        Array.Clear(_winning, 0, Capacity);
        Array.Clear(_leaderDead, 0, Capacity);
        Array.Clear(_pendingLeader, 0, Capacity);
        Array.Clear(_fellAt, 0, Capacity);
        Array.Clear(_fellSet, 0, Capacity);
        Volatile.Write(ref _now, float.NaN);
        Volatile.Write(ref _anyPending, 0);
        Volatile.Write(ref _ticks, 0);
        Volatile.Write(ref _teamsSeen, 0);
        Volatile.Write(ref _leaderDeaths, 0);
        Volatile.Write(ref _maxRatio, 0f);
    }
}
