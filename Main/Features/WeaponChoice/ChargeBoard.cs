using System.Threading;

namespace TAOM.Features.WeaponChoice;

/// <summary>
/// Which formations enemy cavalry rides at now (#1666). The mission tick writes it on the main
/// thread; the stat pass reads it wherever <c>Agent.UpdateAgentProperties</c> runs, which can be
/// off the main thread. A write swaps in a new immutable snapshot, so a reader takes one reference
/// and never sees a half-written board. A snapshot belongs to one mission, by reference: a flag a
/// mission left behind (an end the behaviour never saw) answers false in the next one.
/// </summary>
public sealed class ChargeBoard
{
    public const int MaxTeams = 16;
    public const int MaxFormations = 16;

    private sealed class Snapshot
    {
        public Snapshot(object mission, bool[] flags)
        {
            Mission = mission;
            Flags = flags;
        }

        public object Mission { get; }
        public bool[] Flags { get; }
    }

    private Snapshot? _snapshot;

    /// <summary>True when the flag changed. Main thread only.</summary>
    public bool Set(object mission, int teamIndex, int formationIndex, bool charged)
    {
        if (mission == null || !InRange(teamIndex, formationIndex))
            return false;
        var current = Volatile.Read(ref _snapshot);
        var sameMission = current != null && ReferenceEquals(current.Mission, mission);
        var slot = teamIndex * MaxFormations + formationIndex;
        if ((sameMission && current!.Flags[slot]) == charged)
            return false;
        var flags = new bool[MaxTeams * MaxFormations];
        if (sameMission)
            current!.Flags.CopyTo(flags, 0);
        flags[slot] = charged;
        Volatile.Write(ref _snapshot, new Snapshot(mission, flags));
        return true;
    }

    public bool IsCharged(object? mission, int teamIndex, int formationIndex)
    {
        var current = Volatile.Read(ref _snapshot);
        return current != null && mission != null && ReferenceEquals(current.Mission, mission)
            && InRange(teamIndex, formationIndex) && current.Flags[teamIndex * MaxFormations + formationIndex];
    }

    public void Clear() => Volatile.Write(ref _snapshot, null);

    private static bool InRange(int teamIndex, int formationIndex)
        => teamIndex >= 0 && teamIndex < MaxTeams && formationIndex >= 0 && formationIndex < MaxFormations;
}
