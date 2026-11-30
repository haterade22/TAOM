using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// Writes a lightened battle's old values back, for the end of a battle and for the first main menu
/// after a crash mid-battle (the crash file). Each option is written only while it still holds the
/// battle's value (<see cref="LightenTheHostRules.RestoreValue"/>), the engine config is then saved, so
/// a lowered value that an options-screen save wrote to disk during the battle is overwritten, and the
/// crash file is cleared. An option that already holds its old value (a fresh launch reads the config
/// file, which never held the lowered value unless something saved it) needs no write; one the player
/// set to a third value is kept and named in the log line.
/// </summary>
public sealed class LightenTheHostRestorer
{
    private readonly IHostGraphicsOptionsAdapter _options;
    private readonly ILightenTheHostStore _store;
    private readonly IModLogger _logger;

    public LightenTheHostRestorer(IHostGraphicsOptionsAdapter options, ILightenTheHostStore store, IModLogger logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Restores <paramref name="changes"/> and logs one line; returns whether anything was written.</summary>
    public bool Restore(IReadOnlyList<HostGraphicsChange> changes, string reason, bool warn = false)
    {
        var writes = new List<HostGraphicsSetting>();
        var restored = new List<HostGraphicsChange>();
        var kept = new List<HostGraphicsOption>();
        foreach (var change in changes)
        {
            var now = _options.Read(change.Option);
            var value = LightenTheHostRules.RestoreValue(change, now);
            if (value == LightenTheHostRules.LeaveAsIs)
            {
                if (now != change.Before) kept.Add(change.Option);
                continue;
            }

            writes.Add(new HostGraphicsSetting(change.Option, value));
            restored.Add(new HostGraphicsChange(change.Option, now, value));
        }

        var saved = writes.Count == 0 || _options.Write(writes, persist: true);
        if (saved)
            _store.Clear();

        var line = LightenTheHostRules.DescribeRestored(reason, restored, kept, saved);
        if (warn) _logger.LogWarning(line);
        else _logger.LogInfo(line);
        return writes.Count > 0;
    }

    /// <summary>At start-up: a crash file left by a battle that never ended restores its old values.</summary>
    public void RecoverPrevious()
    {
        var text = _store.Load();
        if (text == null) return;

        var changes = LightenTheHostRules.Parse(text);
        Restore(changes, "the previous run ended during a lightened battle", warn: true);
    }
}
