using System;
using System.Collections.Generic;
using System.Diagnostics;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.SaveSlimming;

/// <summary>What the filter did to one save.</summary>
public sealed record FilteredSave(string Name, int LeftOut, int Kept, double Ms, double WarStateMs = 0);

/// <summary>One save whose empty links are left out while the engine serializes it.</summary>
public sealed class SlimmedSave
{
    internal SlimmedSave(string name, FilteredStances stances, double ms, double warStateMs = 0)
    {
        Name = name;
        Stances = stances;
        Ms = ms;
        WarStateMs = warStateMs;
    }

    internal string Name { get; }

    internal FilteredStances Stances { get; }

    internal double Ms { get; }

    internal double WarStateMs { get; }

    internal bool Ended { get; set; }
}

/// <summary>
/// Leaves the empty links between factions out of a save (#1713, docs/features/save-slimming.md). The live table is never changed: a copy
/// stands in its place only while the engine serializes. Every failure ends in an ordinary save and turns the filter off until the
/// game restarts.
/// </summary>
public sealed class SaveSlimmingService
{
    internal const string LoadCheckId = "taom.save-slimming.load";

    /// <summary>The metadata key of the war state. The engine reads only the keys it knows, so an older build ignores it.</summary>
    internal const string WarStateKey = "TAOM_WarState";

    /// <summary>The metadata key saying whether the filter ran in this save ("yes" or "no").</summary>
    internal const string FilteredKey = "TAOM_SaveFiltered";

    /// <summary>The metadata marker written only onto saves made by <c>taom.save_probe</c>.</summary>
    internal const string ProbeKey = "TAOM_SaveProbe";

    /// <summary>The switch for the whole build. It stays false until the game run of #1713 has proved the filter.</summary>
    internal static readonly bool FilterEverySaveInThisBuild = false;

    private const string Tag = "[SaveSlimming]";

    private readonly IStanceStoreAdapter _stances;
    private readonly ICoopPresenceProvider _coop;
    private readonly IOutcomeLog _outcomes;
    private readonly IModLogger _logger;
    private readonly Func<double> _clockMs;
    private readonly Dictionary<string, bool> _requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _probeSaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private (string Name, double Ms)? _lastWarState;
    private bool _off;
    private int _loads;

    public SaveSlimmingService(IStanceStoreAdapter stances, ICoopPresenceProvider coop, IOutcomeLog outcomes, IModLogger logger)
        : this(stances, coop, outcomes, logger, () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency)
    {
    }

    internal SaveSlimmingService(
        IStanceStoreAdapter stances, ICoopPresenceProvider coop, IOutcomeLog outcomes, IModLogger logger, Func<double> clockMs)
    {
        _stances = stances;
        _coop = coop;
        _outcomes = outcomes;
        _logger = logger;
        _clockMs = clockMs;
    }

    internal bool FilterEverySave { get; set; } = FilterEverySaveInThisBuild;

    /// <summary>What the filter did to the last save, or null when that save was an ordinary one.</summary>
    public FilteredSave? LastFiltered { get; private set; }

    /// <summary>A co-op module is loaded: its host owns the links and the saves, so nothing here runs.</summary>
    public bool IsCoopLoaded => _coop.IsCoopActive;

    /// <summary>Marks this save name as written by the save probe so its metadata carries <see cref="ProbeKey"/>.</summary>
    public void MarkProbe(string saveName) => _probeSaves.Add(saveName);

    /// <summary>True while this save name is an in-flight save requested by the save probe.</summary>
    public bool IsProbeSave(string saveName) => _probeSaves.Contains(saveName);

    /// <summary>Filters, or does not filter, the save with this name, whatever the build's switch says.</summary>
    public void Request(string saveName, bool filter) => _requests[saveName] = filter;

    public void Withdraw(string saveName)
    {
        _requests.Remove(saveName);
        _probeSaves.Remove(saveName);
    }

    /// <summary>Starts the filter for this save. Null when the save goes on as the engine makes it. The swap is the last step, so a throw before it changes nothing.</summary>
    public SlimmedSave? Begin(string saveName)
    {
        LastFiltered = null;
        var warStateMs = _lastWarState is { } ws && string.Equals(ws.Name, saveName, StringComparison.OrdinalIgnoreCase) ? ws.Ms : 0.0;
        _lastWarState = null;
        try
        {
            if (!(_requests.TryGetValue(saveName, out var requested) ? requested : FilterEverySave) || !IsUsable())
                return null;

            var started = _clockMs();
            var stances = _stances.Filter(EmptyStanceRule.IsEmpty);
            if (stances == null)
                return null;

            var save = new SlimmedSave(saveName, stances, _clockMs() - started, warStateMs);
            _stances.Install(stances);
            return save;
        }
        catch (Exception ex)
        {
            TurnOff($"the links could not be filtered: {ex}");
            return null;
        }
    }

    /// <summary>Puts the original links back. Safe to repeat, because Harmony runs a finalizer again when another one throws.</summary>
    public void End(SlimmedSave? save, bool succeeded)
    {
        if (save == null || save.Ended)
            return;

        _stances.Restore(save.Stances);
        save.Ended = true;
        LastFiltered = new FilteredSave(save.Name, save.Stances.LeftOut, save.Stances.Kept, save.Ms, save.WarStateMs);
        _logger.LogInfo(FormattableString.Invariant(
            $"{Tag} save name='{save.Name}' left_out={save.Stances.LeftOut} kept={save.Stances.Kept} filter_ms={save.Ms:F0} ok={(succeeded ? "true" : "false")}"));
        if (!succeeded)
            TurnOff("a filtered save failed");
    }

    /// <summary>The war state to store in the metadata of this save, or null when neither the filter nor a probe needs it. Before <see cref="Begin"/>.</summary>
    public string? WarStateForSave(string saveName)
    {
        _lastWarState = null;
        try
        {
            if ((!FilterEverySave && !_requests.ContainsKey(saveName)) || !IsUsable())
                return null;

            var started = _clockMs();
            var state = _stances.ReadWarState().ToString();
            var ms = _clockMs() - started;
            _lastWarState = (saveName, ms);
            _logger.LogInfo(FormattableString.Invariant($"{Tag} save war_state name='{saveName}' ms={ms:F0} {state}"));
            return state;
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"{Tag} the war state could not be read for the save: {ex}");
            return null;
        }
    }

    /// <summary>
    /// After a load, on the game thread and before time runs: asks about every pair, which makes each link that is still missing, and
    /// compares the answers with the ones stored in the save.
    /// </summary>
    public void CheckLoaded(string? saved, string? filtered = null, string? saveName = null)
    {
        if (string.IsNullOrEmpty(saved) || IsCoopLoaded)
            return;

        try
        {
            var started = _clockMs();
            var before = _stances.LinkCount;
            var state = _stances.ReadWarState().ToString();
            var after = _stances.LinkCount;
            var ms = _clockMs() - started;
            var same = state == saved;
            var filteredText = string.Equals(filtered, "yes", StringComparison.OrdinalIgnoreCase) ? "yes" : "no";
            var nameLog = string.IsNullOrEmpty(saveName) ? string.Empty : $" name='{saveName}'";
            var fileDetail = string.IsNullOrEmpty(saveName) ? string.Empty : $" file={saveName}";
            _logger.LogInfo(FormattableString.Invariant(
                $"{Tag} load links={after} made_now={after - before} ms={ms:F0} filtered={filteredText}{nameLog} war_state {state} same_as_save={(same ? "yes" : "no")}"));
            var key = FormattableString.Invariant($"{++_loads}");
            if (same)
                _outcomes.Pass(LoadCheckId, key, $"filtered={filteredText}{fileDetail} links={after} {state}");
            else
                _outcomes.Fail(LoadCheckId, key, $"filtered={filteredText}{fileDetail} links={after} now={state.Replace(' ', ',')} saved={saved!.Replace(' ', ',')}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"{Tag} the war state could not be read after the load: {ex}");
        }
    }

    private bool IsUsable()
    {
        if (_off)
            return false;
        if (IsCoopLoaded)
            TurnOff("a co-op module is loaded");
        else if (_stances.Problem is { } problem)
            TurnOff(problem);
        return !_off;
    }

    private void TurnOff(string reason)
    {
        _off = true;
        _logger.LogWarning($"{Tag} off until the game restarts, saves are ordinary: {reason}");
    }
}
