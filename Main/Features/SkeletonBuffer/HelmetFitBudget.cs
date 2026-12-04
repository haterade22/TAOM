using System;
using System.Collections.Generic;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// Per-mission budget for <c>MetaMesh.UseHeadBoneFaceGenScaling</c> (#1728): each marked helmet mesh reserves
/// 28 entries in native pool 1 (65,536 entries). Keeping the sum of fitted helmet meshes across living soldiers
/// and corpses at or under 2,100 (58,800 entries, 90 %) stops pool 1 from overflowing in large battles.
/// Pure and thread-safe: called on the game thread at agent spawn and equipment refresh, and on whichever
/// thread native raises <c>OnAgentDeleted</c> on.
/// </summary>
public sealed class HelmetFitBudget
{
    /// <summary>2,100 x 28 = 58,800 places (90 % of pool 1's 65,536 places).</summary>
    public const int MaxFittedMeshes = 2100;

    private static readonly Func<Func<int>, int> InvokeCount = Invoke;

    private readonly object _sync = new();
    private readonly Dictionary<int, int> _agentMeshes = new();
    private readonly Dictionary<string, int> _itemMeshCounts = new(StringComparer.Ordinal);

    private int _usedMeshes;
    private int _peakUsedMeshes;
    private int _fittedCount;
    private int _refusedCount;
    private volatile bool _enabled;

    public bool Enabled => _enabled;

    public int UsedMeshes { get { lock (_sync) return _usedMeshes; } }

    public int PeakUsedMeshes { get { lock (_sync) return _peakUsedMeshes; } }

    public int FittedCount { get { lock (_sync) return _fittedCount; } }

    public int RefusedCount { get { lock (_sync) return _refusedCount; } }

    /// <summary>Starts a mission at zero with <paramref name="enabled"/> read from the launch Skeleton Buffer Guard setting or trial override.</summary>
    public void BeginMission(bool enabled)
    {
        lock (_sync)
        {
            _enabled = enabled;
            _agentMeshes.Clear();
            _usedMeshes = 0;
            _peakUsedMeshes = 0;
            _fittedCount = 0;
            _refusedCount = 0;
        }
    }

    /// <summary>
    /// Decides whether <paramref name="agentIndex"/> gets helmet facegen scaling. Heroes and the player always
    /// get it and still count toward the cap. A refresh replaces the agent's own count.
    /// </summary>
    public bool TryFit<TState>(int agentIndex, bool alwaysFit, string? itemId, TState state, Func<TState, int> countMeshes)
    {
        if (!_enabled)
            return true;

        lock (_sync)
        {
            if (!_enabled)
                return true;
            if (!string.IsNullOrEmpty(itemId) && _itemMeshCounts.TryGetValue(itemId!, out var cached))
                return ApplyFitLocked(agentIndex, alwaysFit, cached);
        }

        var meshes = ClampCount(countMeshes(state));
        lock (_sync)
        {
            if (!_enabled)
                return true;
            if (!string.IsNullOrEmpty(itemId))
                _itemMeshCounts[itemId!] = meshes;
            return ApplyFitLocked(agentIndex, alwaysFit, meshes);
        }
    }

    internal bool TryFit(int agentIndex, bool alwaysFit, string? itemId, Func<int> countMeshes) =>
        TryFit(agentIndex, alwaysFit, itemId, countMeshes, InvokeCount);

    /// <summary>Returns the mesh count held by a deleted soldier's body.</summary>
    public void OnAgentDeleted(int agentIndex)
    {
        if (!_enabled)
            return;

        lock (_sync)
        {
            if (!_agentMeshes.TryGetValue(agentIndex, out var held))
                return;
            _agentMeshes.Remove(agentIndex);
            _usedMeshes -= held;
        }
    }

    private bool ApplyFitLocked(int agentIndex, bool alwaysFit, int meshes)
    {
        var previous = _agentMeshes.TryGetValue(agentIndex, out var held) ? held : 0;
        var projected = _usedMeshes - previous + meshes;
        if (alwaysFit || projected <= MaxFittedMeshes)
        {
            _usedMeshes = projected;
            if (_usedMeshes > _peakUsedMeshes)
                _peakUsedMeshes = _usedMeshes;
            _agentMeshes[agentIndex] = meshes;
            _fittedCount++;
            return true;
        }

        if (previous > 0)
        {
            _usedMeshes -= previous;
            _agentMeshes.Remove(agentIndex);
        }

        _refusedCount++;
        return false;
    }

    private static int ClampCount(int raw) => raw > 0 ? raw : 1;

    private static int Invoke(Func<int> countMeshes) => countMeshes();
}
