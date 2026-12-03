using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Domain;

namespace TAOM.Features.SaveSlimming;

/// <summary>
/// <c>taom.save_probe</c> (#1713): writes a save on a chosen campaign day with nobody at the keyboard, or two saves of the same moment, one
/// with and one without the filter. It deletes its own marked files when they are measured, unless it was told to keep them.
/// </summary>
public sealed class SaveProbeService
{
    internal const string CompareCheckId = "taom.save-slimming.compare";

    /// <summary>The filter ships only when the serialization is at least this much shorter (#1713).</summary>
    internal const double WantedPercentShorter = 15.0;

    private const string Tag = "[SaveProbe]";

    private readonly ISaveProbeAdapter _saves;
    private readonly SaveSlimmingService _slimming;
    private readonly ISaveLoadDiagnosticsService _diagnostics;
    private readonly IOutcomeLog _outcomes;
    private readonly IModLogger _logger;
    private readonly List<Probe> _probes = new List<Probe>();

    private string? _latestBefore;
    private string? _activeSlotBefore;
    private bool _hasActiveSlotBefore;
    private int _compares;

    public SaveProbeService(
        ISaveProbeAdapter saves, SaveSlimmingService slimming, ISaveLoadDiagnosticsService diagnostics, IOutcomeLog outcomes,
        IModLogger logger)
    {
        _saves = saves;
        _slimming = slimming;
        _diagnostics = diagnostics;
        _outcomes = outcomes;
        _logger = logger;
    }

    /// <summary>A new campaign or a load: the probes of the last one are gone, its files stay.</summary>
    public void ResetForNewSession()
    {
        foreach (var save in _probes.SelectMany(p => p.Plan.Saves))
            _slimming.Withdraw(save.Name);
        _probes.Clear();
        _latestBefore = null;
        _activeSlotBefore = null;
        _hasActiveSlotBefore = false;
    }

    internal string Arm(SaveProbePlan plan)
    {
        if (_slimming.IsCoopLoaded)
            return "Refused: a co-op module is loaded, and its host owns the saves.";
        if (_saves.IsIronman)
            return "Refused: an Ironman campaign writes every save into its one file.";
        if (!_saves.IsMapStateActive)
            return "Refused: the campaign map is not the active state.";
        if (_saves.IsMapConversationActive)
            return "Refused: a map conversation is running.";
        if (_probes.SelectMany(p => p.Plan.Saves).Select(s => s.Name)
            .Intersect(plan.Saves.Select(s => s.Name), StringComparer.OrdinalIgnoreCase).Any())
            return "Refused: a probe with this name is waiting already.";

        var existing = _saves.SaveNames();
        foreach (var save in plan.Saves)
        {
            var collision = FindFile(existing, save.Name);
            if (collision != null && !IsMarkedProbe(collision))
                return $"Refused: '{collision}' exists without the probe marker and will not be overwritten.";
        }

        _probes.Add(new Probe(plan));
        var files = string.Join(", ", plan.Saves.Select(s => s.Name));
        _logger.LogInfo($"{Tag} armed day={plan.Day} files={files} keep={plan.Keep}");
        OnDay();
        return $"Saves on campaign day {plan.Day}: {files}. {(plan.Keep ? "The files stay; taom.save_probe delete removes marked probe files." : "The files are deleted when they are measured.")}";
    }

    /// <summary>Once each campaign day.</summary>
    public void OnDay()
    {
        if (!_saves.IsMapStateActive || _saves.IsMapConversationActive)
            return;

        var day = _saves.CampaignDay;
        foreach (var probe in _probes.Where(p => !p.Started && day >= p.Plan.Day).ToList())
        {
            probe.Started = true;
            if (!_hasActiveSlotBefore)
            {
                _activeSlotBefore = _saves.ActiveSaveSlot;
                _hasActiveSlotBefore = true;
            }

            if (_latestBefore == null && !string.IsNullOrEmpty(_saves.LatestSave) && !IsMarkedProbe(_saves.LatestSave))
                _latestBefore = _saves.LatestSave;

            StartNextSave(probe);
        }
    }

    /// <summary>The engine ended one save. Queues the second save of a pair only when the first succeeded.</summary>
    public void OnSaveOver(bool succeeded, string? name)
    {
        var matched = false;
        foreach (var probe in _probes.Where(p => p.Started).ToList())
        {
            var mine = probe.ActiveSave != null && string.Equals(probe.ActiveSave, name, StringComparison.OrdinalIgnoreCase);
            if (!mine && (succeeded || !string.IsNullOrEmpty(name)))
                continue;

            matched = true;
            var current = probe.ActiveSave;
            probe.ActiveSave = null;
            if (current != null)
                _slimming.Withdraw(current);

            if (succeeded && current != null)
            {
                probe.Facts[current] = _diagnostics.LastSerialized is { } last
                    && string.Equals(last.Name, current, StringComparison.OrdinalIgnoreCase) ? last.Facts : null;
                if (_slimming.LastFiltered is { } filtered && string.Equals(filtered.Name, current, StringComparison.OrdinalIgnoreCase))
                    probe.Filtered = filtered;
                probe.NextIndex++;
                if (probe.NextIndex < probe.Plan.Saves.Count)
                {
                    StartNextSave(probe);
                    continue;
                }
            }

            Finish(probe, succeeded);
        }

        if (!matched && succeeded && !string.IsNullOrEmpty(name) && !IsMarkedProbe(name!))
            _latestBefore = name;
    }

    /// <summary>Deletes every probe-prefixed file that carries the probe's metadata marker; unmarked files are left untouched.</summary>
    public string DeleteFiles()
    {
        var prefixed = _saves.SaveNames().Where(SaveProbePlan.IsProbeFile).ToList();
        var marked = prefixed.Where(IsMarkedProbe).ToList();
        var unmarked = prefixed.Where(name => !IsMarkedProbe(name)).ToList();
        var deleted = DeleteVerified(marked, out var remaining);
        PointContinueAtThePlayersSave(remaining);
        var summary = $"Deleted {deleted} of {marked.Count} probe file(s).";
        return unmarked.Count == 0
            ? summary
            : $"{summary} Skipped {unmarked.Count} unmarked file(s): {string.Join(", ", unmarked)}.";
    }

    private void StartNextSave(Probe probe)
    {
        var save = probe.Plan.Saves[probe.NextIndex];
        if (!_saves.IsMapStateActive || _saves.IsMapConversationActive)
        {
            _logger.LogWarning($"{Tag} cannot save '{save.Name}' right now; the probe of day {probe.Plan.Day} ends");
            Finish(probe, succeeded: false);
            return;
        }

        var collision = FindFile(_saves.SaveNames(), save.Name);
        if (collision != null && !IsMarkedProbe(collision))
        {
            _logger.LogWarning($"{Tag} '{collision}' exists without the probe marker and will not be overwritten; the probe of day {probe.Plan.Day} ends");
            Finish(probe, succeeded: false);
            return;
        }

        _slimming.MarkProbe(save.Name);
        if (save.Filter is { } filter)
            _slimming.Request(save.Name, filter);
        probe.ActiveSave = save.Name;
        try
        {
            _saves.SaveAs(save.Name);
        }
        catch
        {
            probe.ActiveSave = null;
            Finish(probe, succeeded: false);
            throw;
        }
    }

    /// <summary>The engine points the Continue button at each save it writes, so a deleted probe file would leave the player with a dead button.</summary>
    private void PointContinueAtThePlayersSave(IReadOnlyList<string> remaining)
    {
        var latest = _saves.LatestSave;
        if (string.IsNullOrEmpty(latest))
            return;
        if (FindFile(remaining, latest) != null && !IsMarkedProbe(latest))
            return;

        var playerSaves = remaining.Where(name => !IsMarkedProbe(name)).ToList();
        var remembered = _latestBefore == null ? null : FindFile(playerSaves, _latestBefore);
        _saves.LatestSave = remembered ?? playerSaves.FirstOrDefault() ?? string.Empty;
    }

    private void Finish(Probe probe, bool succeeded)
    {
        _probes.Remove(probe);
        foreach (var save in probe.Plan.Saves)
            _slimming.Withdraw(save.Name);

        if (!succeeded)
            _logger.LogWarning($"{Tag} a save failed; the probe of day {probe.Plan.Day} ends");
        if (probe.Plan.Compare)
            Compare(probe);

        if (!probe.Plan.Keep)
        {
            var existing = _saves.SaveNames();
            var toDelete = probe.Plan.Saves
                .Select(s => FindFile(existing, s.Name))
                .Where(n => n != null && IsMarkedProbe(n!))
                .Select(n => n!)
                .ToList();
            DeleteVerified(toDelete, out var remaining);
            PointContinueAtThePlayersSave(remaining);
        }

        if (_hasActiveSlotBefore)
        {
            _saves.ActiveSaveSlot = _activeSlotBefore;
            if (!_probes.Any(p => p.Started))
            {
                _hasActiveSlotBefore = false;
                _activeSlotBefore = null;
            }
        }

        _logger.LogInfo($"{Tag} done day={probe.Plan.Day} files={string.Join(",", probe.Plan.Saves.Select(s => s.Name))} kept={probe.Plan.Keep}");
    }

    private void Compare(Probe probe)
    {
        probe.Facts.TryGetValue(probe.Plan.Saves[0].Name, out var full);
        probe.Facts.TryGetValue(probe.Plan.Saves[1].Name, out var slim);
        var key = FormattableString.Invariant($"{probe.Plan.Saves[0].Name}:d{CurrentDayOrPlan(probe.Plan.Day)}:{++_compares}");
        if (full == null || slim == null || probe.Filtered == null)
        {
            _outcomes.Fail(CompareCheckId, key, $"full_saved={full != null} slim_saved={slim != null} filter_ran={probe.Filtered != null}");
            return;
        }

        var slimMs = slim.SerializeMs + probe.Filtered.Ms + probe.Filtered.WarStateMs;
        var shorter = full.SerializeMs > 0 ? 100.0 * (full.SerializeMs - slimMs) / full.SerializeMs : 0.0;
        var fewer = full.Objects - slim.Objects;
        var detail = FormattableString.Invariant(
            $"full_ms={full.SerializeMs:F0} slim_ms={slimMs:F0} shorter_percent={shorter:F1} objects_fewer={fewer} left_out={probe.Filtered.LeftOut} ")
            + FormattableString.Invariant($"full_mb={Mb(full):F2} slim_mb={Mb(slim):F2}");
        _logger.LogInfo($"{Tag} compare {detail}");
        if (shorter >= WantedPercentShorter && fewer == probe.Filtered.LeftOut && fewer > 0)
            _outcomes.Pass(CompareCheckId, key, detail);
        else
            _outcomes.Fail(CompareCheckId, key, detail);
    }

    private int CurrentDayOrPlan(int planDay)
    {
        var day = _saves.CampaignDay;
        return !double.IsNaN(day) && !double.IsInfinity(day) && day >= 0.0 && day <= int.MaxValue ? (int)day : planDay;
    }

    private bool IsMarkedProbe(string name) =>
        string.Equals(_saves.SaveEntry(name, SaveSlimmingService.ProbeKey), "yes", StringComparison.OrdinalIgnoreCase);

    private static string? FindFile(IReadOnlyList<string> files, string name) =>
        files.FirstOrDefault(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));

    private static double Mb(SaveSerializedFacts facts) =>
        (facts.HeaderBytes + facts.ObjectBytes + facts.ContainerBytes + facts.StringBytes) / 1000000.0;

    private int DeleteVerified(IReadOnlyList<string> names, out IReadOnlyList<string> remaining)
    {
        foreach (var name in names)
            _saves.Delete(name);

        remaining = _saves.SaveNames();
        var present = new HashSet<string>(remaining, StringComparer.OrdinalIgnoreCase);
        var deleted = 0;
        foreach (var name in names)
        {
            if (present.Contains(name))
                _logger.LogWarning($"{Tag} the file '{name}' was not deleted");
            else
                deleted++;
        }

        return deleted;
    }

    private sealed class Probe
    {
        internal Probe(SaveProbePlan plan) => Plan = plan;

        internal SaveProbePlan Plan { get; }

        internal Dictionary<string, SaveSerializedFacts?> Facts { get; } = new Dictionary<string, SaveSerializedFacts?>(StringComparer.OrdinalIgnoreCase);

        internal FilteredSave? Filtered { get; set; }

        internal bool Started { get; set; }

        internal int NextIndex { get; set; }

        internal string? ActiveSave { get; set; }
    }
}
