using System;
using System.Threading;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// Counts of role effects landed by each side, role function and effect mark during a battle, for the battle board role report.
/// Allocated once with <see cref="Hooks.TroopRoleRuntime"/>; <see cref="Add"/> is lock-free and allocation-free so stun on the blow thread
/// and drained effects on the main thread share it safely.
/// </summary>
public sealed class RoleUseTable
{
    public const int Sides = 2;

    /// <summary>The number of <see cref="TroopRoleFunction"/> values.</summary>
    public static readonly int Roles = Enum.GetValues(typeof(TroopRoleFunction)).Length;

    /// <summary>The number of <see cref="EffectMark"/> values.</summary>
    public static readonly int Marks = Enum.GetValues(typeof(EffectMark)).Length;

    private readonly long[] _counts = new long[Sides * Roles * Marks];

    /// <summary>Adds one landed effect for <paramref name="side"/>, <paramref name="role"/> and <paramref name="mark"/>. Any thread.</summary>
    public void Add(int side, TroopRoleFunction role, EffectMark mark)
    {
        if ((uint)side >= Sides || (uint)role >= (uint)Roles || (uint)mark >= (uint)Marks)
            return;
        Interlocked.Increment(ref _counts[Slot(side, (int)role, (int)mark)]);
    }

    /// <summary>The count for one side, role and mark, or zero for an out-of-range index.</summary>
    public long Read(int side, TroopRoleFunction role, EffectMark mark)
    {
        if ((uint)side >= Sides || (uint)role >= (uint)Roles || (uint)mark >= (uint)Marks)
            return 0;
        return Interlocked.Read(ref _counts[Slot(side, (int)role, (int)mark)]);
    }

    /// <summary>The total count of <paramref name="mark"/> across all roles of <paramref name="side"/>.</summary>
    public long Total(int side, EffectMark mark)
    {
        if ((uint)side >= Sides || (uint)mark >= (uint)Marks)
            return 0;
        long sum = 0;
        var markIndex = (int)mark;
        for (var role = 0; role < Roles; role++)
            sum += Interlocked.Read(ref _counts[Slot(side, role, markIndex)]);
        return sum;
    }

    /// <summary>The total count of all marks landed by <paramref name="role"/> on <paramref name="side"/>.</summary>
    public long Total(int side, TroopRoleFunction role)
    {
        if ((uint)side >= Sides || (uint)role >= (uint)Roles)
            return 0;
        long sum = 0;
        var start = Slot(side, (int)role, 0);
        for (var mark = 0; mark < Marks; mark++)
            sum += Interlocked.Read(ref _counts[start + mark]);
        return sum;
    }

    /// <summary>Zeroes every slot, when a battle goes live.</summary>
    public void Clear() => Array.Clear(_counts, 0, _counts.Length);

    /// <summary>Reads a slot by integer indices; internal for tight loops in the report builder.</summary>
    internal long ReadAt(int side, int role, int mark)
    {
        if ((uint)side >= Sides || (uint)role >= (uint)Roles || (uint)mark >= (uint)Marks)
            return 0;
        return Interlocked.Read(ref _counts[Slot(side, role, mark)]);
    }

    private static int Slot(int side, int role, int mark) => ((side * Roles) + role) * Marks + mark;
}
