using System;
using System.IO;
using TAOM.Core.Logging;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// The crash file, <c>Logs/lighten-the-host-saved.txt</c> beside the TAOM log and the battle-load marker
/// (the same cwd-relative folder <c>BattleLoadStallMarker</c> uses). Main thread only: the mission
/// tick, the mission end and the main menu.
/// </summary>
public sealed class LightenTheHostFileStore : ILightenTheHostStore
{
    private const string FileName = "lighten-the-host-saved.txt";

    private readonly IModLogger _logger;
    private readonly string _path;

    public LightenTheHostFileStore(IModLogger logger)
        : this(logger, Path.Combine("Logs", FileName)) { }

    /// <summary>Test seam. Internal so DryIoc sees one public constructor; TAOM.Tests reaches it through InternalsVisibleTo.</summary>
    internal LightenTheHostFileStore(IModLogger logger, string path)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _path = path;
    }

    public bool Save(string text)
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_path, text);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"{LightenTheHostRules.Tag} could not write {_path}: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public string? Load()
    {
        try
        {
            return File.Exists(_path) ? File.ReadAllText(_path) : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"{LightenTheHostRules.Tag} could not read {_path}: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"{LightenTheHostRules.Tag} could not remove {_path}: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
