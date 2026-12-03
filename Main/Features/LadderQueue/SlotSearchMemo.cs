using System;

namespace TAOM.Features.LadderQueue;

/// <summary>
/// The slot scores of one ladder queue search (#1693), one per thread because the queues tick on worker threads. A score
/// holds only between <see cref="BeginSearch"/> and <see cref="EndSearch"/>: the agent and the queue do not change there.
/// </summary>
public sealed class SlotSearchMemo
{
    [ThreadStatic] private static SlotSearchMemo? _ofThisThread;

    private Entry[] _entries = new Entry[256];
    private long _search;
    private bool _open;

    private struct Entry
    {
        public long Search;
        public float Score;
        public int ScoredSlot;
        public double EngineCalls;
    }

    /// <summary>The search open on this thread, or null.</summary>
    public static SlotSearchMemo? Open => _ofThisThread is { _open: true } memo ? memo : null;

    internal static long SearchesOnThisThread => _ofThisThread?._search ?? 0L;

    /// <summary>How many scoring calls the engine alone would have made. A double, because the count grows exponentially.</summary>
    public double EngineCalls { get; private set; }

    /// <summary>How many slots were really scored.</summary>
    public int SlotsScored { get; private set; }

    public static void BeginSearch()
    {
        var memo = _ofThisThread ??= new SlotSearchMemo();
        memo._search++;
        memo._open = true;
        memo.EngineCalls = 0d;
        memo.SlotsScored = 0;
    }

    /// <summary>Closes this thread's search and returns it, or null when none is open.</summary>
    public static SlotSearchMemo? EndSearch()
    {
        var memo = Open;
        if (memo != null)
            memo._open = false;
        return memo;
    }

    public bool TryGet(int slot, out float score, out int scoredSlot)
    {
        if (slot < 0 || slot >= _entries.Length || _entries[slot].Search != _search)
        {
            score = 0f;
            scoredSlot = 0;
            return false;
        }

        ref var entry = ref _entries[slot];
        score = entry.Score;
        scoredSlot = entry.ScoredSlot;
        EngineCalls += entry.EngineCalls;
        return true;
    }

    /// <summary>Notes one real scoring call and returns the mark that <see cref="Store"/> needs, never 0.</summary>
    public double StartScoring()
    {
        SlotsScored++;
        return ++EngineCalls;
    }

    public void Store(int slot, float score, int scoredSlot, double mark)
    {
        if (slot < 0)
            return;
        if (slot >= _entries.Length)
            Array.Resize(ref _entries, Math.Max(slot + 1, _entries.Length * 2));
        _entries[slot] = new Entry { Search = _search, Score = score, ScoredSlot = scoredSlot, EngineCalls = EngineCalls - mark + 1d };
    }
}
