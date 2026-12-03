using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Client.Features.MapWarmup;

/// <summary>Compiles the campaign map's warm-up list within per-frame and loading-window budgets on the main thread, once per process (#1714, docs/features/map-warmup.md).</summary>
internal sealed class MapWarmupService
{
    internal const string CheckId = "taom.mapwarmup.run";
    internal const double LoadingBudgetMs = 25.0;
    internal const double LoadingTotalCapMs = 350.0;
    internal const double MapBudgetMs = 3.0;
    internal const double HeavyEntryMs = 3.0;

    private readonly IMapWarmupHost _host;
    private readonly ICoopPresenceProvider _coopPresence;
    private readonly ICoopSessionProvider _coopSession;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;
    private enum Result { Pass, Fail, Skip }

    private IReadOnlyList<WarmupEntry>? _entries;
    private int _next;
    private int _prepared;
    private int _skipped;
    private int _frames;
    private double _elapsedMs;
    private double _loadingElapsedMs;
    private bool _finished;

    public MapWarmupService(
        IMapWarmupHost host,
        ICoopPresenceProvider coopPresence,
        ICoopSessionProvider coopSession,
        IModLogger logger,
        IOutcomeLog outcomes)
    {
        _host = host;
        _coopPresence = coopPresence;
        _coopSession = coopSession;
        _logger = logger;
        _outcomes = outcomes;
    }

    internal static MapWarmupService? ResolveOnce(Func<MapWarmupService> resolve, Func<IModLogger> logger)
    {
        try
        {
            return resolve();
        }
        catch (Exception ex)
        {
            LogErrorSafe(logger, "[MapWarmup] could not resolve the warm-up service; the warm-up is off: " + ex);
            return null;
        }
    }

    /// <summary>One application frame. Never throws.</summary>
    public void Tick()
    {
        if (_finished)
            return;
        try
        {
            if (_host.IsMapFrame && (!_coopPresence.IsCoopActive || _coopSession.IsSessionActive))
                TickMapFrame();
        }
        catch (Exception ex)
        {
            _finished = true;
            LogErrorSafe(() => _logger, "[MapWarmup] the warm-up stopped on a fault: " + ex);
            Finish(Result.Fail, "fault", "");
        }
    }

    private void TickMapFrame()
    {
        if (_entries == null)
        {
            _entries = WarmupListParser.Parse(_host.ReadList());
            if (_entries.Count == 0)
            {
                Finish(Result.Skip, "no-list", "");
                return;
            }
        }

        var loading = _host.IsLoadingWindowActive;
        if (loading)
        {
            if (_loadingElapsedMs >= LoadingTotalCapMs)
                return;
        }
        else if (!_host.IsCampaignTimeStopped)
        {
            Finish(Result.Pass, "time", "");
            return;
        }

        var start = _host.NowMs;
        var budget = loading ? Math.Min(LoadingBudgetMs, LoadingTotalCapMs - _loadingElapsedMs) : MapBudgetMs;
        _frames++;
        var preparedThisFrame = false;
        while (_next < _entries.Count && (!preparedThisFrame || _host.NowMs - start < budget))
        {
            var entry = _entries[_next++];
            if (!loading && entry.Ms >= HeavyEntryMs)
                continue;
            preparedThisFrame = true;

            try
            {
                if (_host.Prepare(entry) > 0)
                    _prepared++;
                else
                    _skipped++;
            }
            catch (TypeInitializationException ex)
            {
                _finished = true;
                var frameMs = _host.NowMs - start;
                _elapsedMs += frameMs;
                if (loading)
                    _loadingElapsedMs += frameMs;
                LogErrorSafe(() => _logger, $"[MapWarmup] preparing {entry} ran the static initialiser of {ex.TypeName}, which threw; the warm-up ends: {ex.InnerException}");
                Finish(Result.Fail, "static-init", " type=" + ex.TypeName);
                return;
            }
            catch (Exception)
            {
                // swallow-ok: a name the runtime refuses (an abstract or generic overload) costs that name only, and the line counts it as skipped.
                _skipped++;
            }
        }

        var elapsed = _host.NowMs - start;
        _elapsedMs += elapsed;
        if (loading)
            _loadingElapsedMs += elapsed;
        if (_next >= _entries.Count)
            Finish(Result.Pass, "done", "");
    }

    private static void LogErrorSafe(Func<IModLogger> logger, string message)
    {
        try
        {
            logger().LogError(message);
        }
        catch
        {
            // swallow-ok: the logger itself failed; this runs in the engine's application tick, which must not throw.
        }
    }

    private void Finish(Result result, string end, string extra)
    {
        _finished = true;
        var left = (_entries?.Count ?? 0) - _prepared - _skipped;
        var detail = string.Format(CultureInfo.InvariantCulture, "prepared={0} skipped={1} left={2} ms={3} frames={4} end={5}{6}",
            _prepared, _skipped, left, Math.Round(_elapsedMs), _frames, end, extra);
        if (result == Result.Pass)
            _outcomes.Pass(CheckId, "", detail);
        else if (result == Result.Fail)
            _outcomes.Fail(CheckId, "", detail);
        else
            _outcomes.Skip(CheckId, "", detail);
    }
}
