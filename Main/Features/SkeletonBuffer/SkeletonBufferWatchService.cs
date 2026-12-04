// Adapted from yotthani's VanillaTuning (MIT, (c) 2026 yotthani), frame-buffer-guard and frame-buffer-watch.
using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using CultureInfo = System.Globalization.CultureInfo;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// Reads the engine's two per-frame skeleton pools' fill during a mission, keeps each pool's peak, and writes one
/// <c>[SkeletonBuffer]</c> line when the mission ends, with each pool's guard overflow count beside its peak
/// (docs/features/skeleton-buffer-guard.md). When nothing guards pool 1 it also shows one on-screen warning at 90 percent,
/// because then the battle can freeze for good. Reads go through
/// <see cref="ISkeletonBufferMemoryAdapter"/>, which fails instead of crashing. One mission at a time: the state is
/// replaced by <see cref="Begin"/>. <see cref="BeginBudget"/>, <see cref="Begin"/>, <see cref="Tick"/> and
/// <see cref="End"/> run on the main thread from the mission behavior; <see cref="ReadPresentFillSummary"/> is called
/// from the stall watchdog's timer thread, and <see cref="OnAgentDeleted"/> runs on whichever thread native raises it
/// on (synchronized inside <see cref="HelmetFitBudget"/>). Nothing public throws.
/// </summary>
public sealed class SkeletonBufferWatchService : IFrameTableSnapshotProvider
{
    public const string HelmetBudgetCheckId = "taom.skeleton-buffer.helmet-budget";

    /// <summary>Pool 1's two buffers sit at [global] + 0x9D0, 0x128 bytes apart; the first int of each is its fill counter.</summary>
    internal const long BufferOffset = 0x9D0;
    internal const long BufferStride = 0x128;

    /// <summary>The second pool's two buffers follow at [global] + 0xC28, the same stride apart, with the same first-int fill counter.</summary>
    internal const long Pool2Offset = 0xC28;

    private readonly ISkeletonBufferGuardService _guard;
    private readonly ISkeletonBufferMemoryAdapter _memory;
    private readonly ISkeletonBufferEngineAdapter _engine;
    private readonly ISkeletonBufferSettingsProvider _settings;
    private readonly IDedicatedServerProvider _server;
    private readonly IModLogger _logger;
    private readonly HelmetFitBudget _budget;
    private readonly IOutcomeLog? _outcomes;

    private SkeletonBufferWatchState? _state;
    private SkeletonBufferTarget? _target;
    private volatile MissionBaseline? _snapshotBaseline;
    private int _overflowBaseline;
    private bool _baselineKnown;
    private int _pool2OverflowBaseline;
    private bool _pool2BaselineKnown;
    private int _tickCount;
    private int _missionSerial;
    private bool _faulted;

    public SkeletonBufferWatchService(ISkeletonBufferGuardService guard, ISkeletonBufferMemoryAdapter memory,
        ISkeletonBufferEngineAdapter engine, ISkeletonBufferSettingsProvider settings, IDedicatedServerProvider server,
        IModLogger logger, HelmetFitBudget? budget = null, IOutcomeLog? outcomes = null)
    {
        _guard = guard;
        _memory = memory;
        _engine = engine;
        _settings = settings;
        _server = server;
        _logger = logger;
        _budget = budget ?? new HelmetFitBudget();
        _outcomes = outcomes;
    }

    /// <summary>Starts the mission's helmet fit budget from the launch guard toggle (or trial override) before any behavior spawns soldiers.</summary>
    public void BeginBudget()
    {
        try
        {
            _budget.BeginMission(HelmetFitTrial.Override ?? _guard.GuardEnabledAtLaunch);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("SkeletonBuffer", "BeginBudget", ex);
        }
    }

    /// <summary>Returns a deleted soldier's helmet mesh count to the budget.</summary>
    public void OnAgentDeleted(int agentIndex)
    {
        try
        {
            _budget.OnAgentDeleted(agentIndex);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("SkeletonBuffer", "OnAgentDeleted", ex);
        }
    }

    /// <summary>Starts a mission's watch, or does nothing when the feature has no target or the setting is off.</summary>
    public void Begin()
    {
        _state = null;
        _target = null;
        _snapshotBaseline = null;
        _faulted = false;
        _baselineKnown = false;
        _pool2BaselineKnown = false;
        _tickCount = 0;
        _missionSerial++;
        try
        {
            var target = _guard.Target;
            if (target == null) return;   // the install line already said why
            if (!_settings.WatchEnabled)
            {
                _logger.LogInfo(SkeletonBufferLines.WatchOff());
                return;
            }

            _target = target;
            _state = new SkeletonBufferWatchState();
            if (target.Pool1CounterAddress != 0)
            {
                var counter = _memory.ReadInt32(target.Pool1CounterAddress);
                _baselineKnown = counter.HasValue;
                _overflowBaseline = counter ?? 0;
            }
            if (target.Pool2CounterAddress != 0)
            {
                var counter = _memory.ReadInt32(target.Pool2CounterAddress);
                _pool2BaselineKnown = counter.HasValue;
                _pool2OverflowBaseline = counter ?? 0;
            }
            _snapshotBaseline = new MissionBaseline(target, _baselineKnown, _overflowBaseline, _pool2BaselineKnown, _pool2OverflowBaseline);
        }
        catch (Exception ex)
        {
            _state = null;   // the watch is not running for this mission, and the line says so
            _target = null;
            Fault(SkeletonBufferLines.WatchStartFault(ex.GetType().Name, ex.Message));
        }
    }

    /// <summary>One reading. <paramref name="agentCount"/> is asked only on a new peak, threshold crossing or first refusal.</summary>
    public void Tick(Func<int> agentCount, double secondsIntoMission)
    {
        var state = _state;
        var target = _target;
        if (state == null || target == null) return;
        try
        {
            var pointer = TryReadPointer(target.GlobalAddress);
            if (pointer == null || pointer.Value == 0) return;

            var agents = new LazyAgentCount(agentCount);

            var fill = TryReadTable(pointer.Value, BufferOffset, BufferStride);
            if (fill != null)
            {
                ObservePool1Peak(state, fill.Value, secondsIntoMission, ref agents);
                LogThreshold("pool 1", state.ObservePool1Threshold(fill.Value), fill.Value, SkeletonBufferWatchState.Capacity, ref agents, secondsIntoMission);
                // The on-screen warning is pool 1's alone: pool 2 reaching 90 percent is a log note.
                if (!_server.IsDedicatedServer && state.TakeWarning(target.Pool1Guarded))
                    ShowWarningSafely(Math.Min(100, (int)state.PeakPercent));
            }
            if (target.Pool1CounterAddress != 0 && _baselineKnown)
                CheckFirstRefusal(state, 1, target.Pool1CounterAddress, _overflowBaseline, ref agents, secondsIntoMission);

            if (target.WatchPool2)
            {
                var fill2 = TryReadTable(pointer.Value, Pool2Offset, BufferStride);
                if (fill2 != null)
                {
                    state.ObservePool2(fill2.Value);
                    LogThreshold("pool 2", state.ObservePool2Threshold(fill2.Value), fill2.Value, SkeletonBufferWatchState.Pool2Capacity, ref agents, secondsIntoMission);
                }
                if (target.Pool2CounterAddress != 0 && _pool2BaselineKnown)
                    CheckFirstRefusal(state, 2, target.Pool2CounterAddress, _pool2OverflowBaseline, ref agents, secondsIntoMission);
            }

            if (target.WatchExtraTables && (_tickCount & 3) == 0)
            {
                var specs = SkeletonBufferWatchState.ExtraTables;
                for (var i = 0; i < specs.Length; i++)
                {
                    var spec = specs[i];
                    var extraFill = TryReadTable(pointer.Value, spec.Offset, spec.Stride);
                    if (extraFill == null) continue;
                    LogThreshold(spec.Name, state.ObserveExtra(i, extraFill.Value), extraFill.Value, spec.Capacity, ref agents, secondsIntoMission);
                }
            }
            _tickCount++;
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
        }
    }

    /// <summary>Ends the mission: one peak line, once. Called from OnEndMission and from OnRemoveBehavior.</summary>
    public void End()
    {
        var state = _state;
        var target = _target;
        _state = null;
        _target = null;
        _snapshotBaseline = null;
        if (state == null || target == null) return;
        try
        {
            if (!state.HasSamples)
            {
                _logger.LogInfo(SkeletonBufferLines.NoReadings);
                return;
            }

            var overflows = OverflowsThisMission(target.Pool1CounterAddress, _baselineKnown, _overflowBaseline);
            var pool2Overflows = target.WatchPool2
                ? OverflowsThisMission(target.Pool2CounterAddress, _pool2BaselineKnown, _pool2OverflowBaseline)
                : null;
            var pool2Note = target.WatchPool2 ? GuardNote(target.Pool2Guarded, target.Pool2CounterAddress, pool2Overflows) : null;
            var line = SkeletonBufferLines.Peak(state, GuardNote(target.Pool1Guarded, target.Pool1CounterAddress, overflows), pool2Note);
            // A pool at 90 percent is a warning only while nothing guards it; a guarded pool's fill is a log note.
            var unguardedNearFull = (state.Pool1OverNinety && !target.Pool1Guarded) || (state.Pool2OverNinety && !target.Pool2Guarded);
            if (overflows > 0 || pool2Overflows > 0 || unguardedNearFull) _logger.LogWarning(line);
            else _logger.LogInfo(line);

            var extraLine = SkeletonBufferLines.ExtraTablesAndBudgetPeak(state, _budget.Enabled, _budget.FittedCount, _budget.RefusedCount, _budget.PeakUsedMeshes);
            if (extraLine != null)
            {
                if (state.AnyExtraOverNinety) _logger.LogWarning(extraLine);
                else _logger.LogInfo(extraLine);
            }

            RecordHelmetBudgetOutcome(overflows);
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchEndFault(ex.GetType().Name, ex.Message));
        }
    }

    /// <summary>Thread-safe on-demand snapshot of every watched table and guard refusal count for stall reports.</summary>
    public string? ReadPresentFillSummary()
    {
        try
        {
            var baseline = _snapshotBaseline;
            var target = baseline?.Target ?? _guard.Target;
            if (target == null) return null;

            var pointer = _memory.ReadInt64(target.GlobalAddress);
            if (pointer == null || pointer.Value == 0) return null;

            var readings = new List<(string Name, int? Fill, int Capacity)>
            {
                ("pool 1", TryReadTableQuiet(pointer.Value, BufferOffset, BufferStride), SkeletonBufferWatchState.Capacity),
            };
            if (target.WatchPool2)
                readings.Add(("pool 2", TryReadTableQuiet(pointer.Value, Pool2Offset, BufferStride), SkeletonBufferWatchState.Pool2Capacity));
            if (target.WatchExtraTables)
            {
                foreach (var spec in SkeletonBufferWatchState.ExtraTables)
                    readings.Add((spec.Name, TryReadTableQuiet(pointer.Value, spec.Offset, spec.Stride), spec.Capacity));
            }

            var pool1Guard = PresentGuardNote(target.Pool1Guarded, target.Pool1CounterAddress,
                baseline != null && baseline.Pool1BaselineKnown, baseline?.Pool1Baseline ?? 0);
            var pool2Guard = target.WatchPool2
                ? PresentGuardNote(target.Pool2Guarded, target.Pool2CounterAddress,
                    baseline != null && baseline.Pool2BaselineKnown, baseline?.Pool2Baseline ?? 0)
                : null;
            return SkeletonBufferLines.PresentFill(readings, pool1Guard, pool2Guard);
        }
        catch
        {
            return null;
        }
    }

    private long? TryReadPointer(long globalAddress)
    {
        try
        {
            return _memory.ReadInt64(globalAddress);
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
            return null;
        }
    }

    private void ObservePool1Peak(SkeletonBufferWatchState state, int fill, double secondsIntoMission, ref LazyAgentCount agents)
    {
        if (!state.IsNewPeak(fill)) return;
        state.RecordPeak(fill, secondsIntoMission, ReadAgentCountSafely(ref agents));
    }

    /// <summary>One table's fill: the larger of its two buffers' counters, or whichever one can be read; null when neither can or a read throws.</summary>
    private int? TryReadTable(long pointer, long offset, long stride)
    {
        try
        {
            return ReadTablePair(pointer, offset, stride);
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
            return null;
        }
    }

    private int? TryReadTableQuiet(long pointer, long offset, long stride)
    {
        try
        {
            return ReadTablePair(pointer, offset, stride);
        }
        catch
        {
            return null;
        }
    }

    private int? ReadTablePair(long pointer, long offset, long stride)
    {
        var first = _memory.ReadInt32(pointer + offset);
        var second = _memory.ReadInt32(pointer + offset + stride);
        if (first == null) return second;
        if (second == null) return first;
        return Math.Max(first.Value, second.Value);
    }

    private void ShowWarningSafely(int percent)
    {
        try
        {
            _engine.ShowWarning(percent);
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
        }
    }

    private void LogThreshold(string tableName, int threshold, int fill, int capacity, ref LazyAgentCount agents, double seconds)
    {
        if (threshold == 0) return;
        var count = ReadAgentCountSafely(ref agents);
        try
        {
            var line = SkeletonBufferLines.TableThreshold(tableName, threshold, fill, capacity, count, seconds);
            if (threshold >= 90) _logger.LogWarning(line);
            else _logger.LogInfo(line);
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
        }
    }

    private void CheckFirstRefusal(SkeletonBufferWatchState state, int pool, long counterAddress, int baseline,
        ref LazyAgentCount agents, double seconds)
    {
        if (state.HasLoggedFirstRefusal(pool)) return;
        try
        {
            var now = _memory.ReadInt32(counterAddress);
            if (!now.HasValue) return;
            var refusals = now.Value - baseline;
            if (refusals > 0 && state.TakeFirstRefusal(pool))
            {
                var count = ReadAgentCountSafely(ref agents);
                _logger.LogWarning(SkeletonBufferLines.GuardFirstRefusal(pool, refusals, count, seconds));
            }
        }
        catch (Exception ex)
        {
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
        }
    }

    private int ReadAgentCountSafely(ref LazyAgentCount agents)
    {
        var count = agents.ReadOrZero(out var ex);
        if (ex != null)
            Fault(SkeletonBufferLines.WatchReadFault(ex.GetType().Name, ex.Message));
        return count;
    }

    private void RecordHelmetBudgetOutcome(int? pool1Overflows)
    {
        if (_outcomes == null) return;
        var key = _missionSerial.ToString(CultureInfo.InvariantCulture);
        if (!_budget.Enabled)
        {
            _outcomes.Skip(HelmetBudgetCheckId, key, "reason=guard-off");
            return;
        }
        var refusals = pool1Overflows.HasValue
            ? pool1Overflows.Value.ToString(CultureInfo.InvariantCulture)
            : "na";
        var fitted = _budget.FittedCount;
        var notFitted = _budget.RefusedCount;
        var detail = string.Format(CultureInfo.InvariantCulture, "fitted={0} not_fitted={1} guard_refusals={2}", fitted, notFitted, refusals);
        if (pool1Overflows.HasValue && pool1Overflows.Value > 0)
        {
            _outcomes.Fail(HelmetBudgetCheckId, key, detail);
            return;
        }
        if (notFitted == 0)
        {
            _outcomes.Skip(HelmetBudgetCheckId, key,
                string.Format(CultureInfo.InvariantCulture, "reason=below-budget fitted={0} not_fitted=0 guard_refusals={1}", fitted, refusals));
            return;
        }
        if (!pool1Overflows.HasValue)
        {
            _outcomes.Skip(HelmetBudgetCheckId, key,
                string.Format(CultureInfo.InvariantCulture, "reason=guard-refusals-unknown fitted={0} not_fitted={1} guard_refusals=na", fitted, notFitted));
            return;
        }
        _outcomes.Pass(HelmetBudgetCheckId, key, detail);
    }

    private string PresentGuardNote(bool guarded, long counterAddress, bool baselineKnown, int baseline)
    {
        if (counterAddress == 0)
            return guarded ? SkeletonBufferLines.ForeignGuard : SkeletonBufferLines.NoGuard;
        int? now;
        try { now = _memory.ReadInt32(counterAddress); }
        catch { now = null; }
        if (!now.HasValue)
            return SkeletonBufferLines.OverflowUnreadable;
        if (baselineKnown)
            return SkeletonBufferLines.GuardOverflows(now.Value - baseline);
        return string.Format(CultureInfo.InvariantCulture, "guard overflows total: {0}", now.Value);
    }

    /// <summary>A counter's growth since <see cref="Begin"/>; null when TAOM has no counter there or it cannot be read.</summary>
    private int? OverflowsThisMission(long counterAddress, bool baselineKnown, int baseline)
    {
        if (counterAddress == 0 || !baselineKnown) return null;
        var now = _memory.ReadInt32(counterAddress);
        return now.HasValue ? now.Value - baseline : (int?)null;
    }

    private static string GuardNote(bool guarded, long counterAddress, int? overflows)
    {
        if (counterAddress != 0)
            return overflows.HasValue ? SkeletonBufferLines.GuardOverflows(overflows.Value) : SkeletonBufferLines.OverflowUnreadable;
        return guarded ? SkeletonBufferLines.ForeignGuard : SkeletonBufferLines.NoGuard;
    }

    /// <summary>One warning per mission, whichever step failed first.</summary>
    private void Fault(string line)
    {
        if (_faulted) return;
        _faulted = true;
        try { _logger.LogWarning(line); }
        catch { /* diagnostic only */ }
    }

    private struct LazyAgentCount
    {
        private readonly Func<int> _read;
        private int _value;
        private bool _loaded;

        internal LazyAgentCount(Func<int> read)
        {
            _read = read;
            _value = 0;
            _loaded = false;
        }

        internal int ReadOrZero(out Exception? error)
        {
            error = null;
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    _value = _read();
                }
                catch (Exception ex)
                {
                    _value = 0;
                    error = ex;
                }
            }
            return _value;
        }
    }

    private sealed class MissionBaseline
    {
        internal MissionBaseline(SkeletonBufferTarget target, bool pool1BaselineKnown, int pool1Baseline,
            bool pool2BaselineKnown, int pool2Baseline)
        {
            Target = target;
            Pool1BaselineKnown = pool1BaselineKnown;
            Pool1Baseline = pool1Baseline;
            Pool2BaselineKnown = pool2BaselineKnown;
            Pool2Baseline = pool2Baseline;
        }

        internal SkeletonBufferTarget Target { get; }
        internal bool Pool1BaselineKnown { get; }
        internal int Pool1Baseline { get; }
        internal bool Pool2BaselineKnown { get; }
        internal int Pool2Baseline { get; }
    }
}
