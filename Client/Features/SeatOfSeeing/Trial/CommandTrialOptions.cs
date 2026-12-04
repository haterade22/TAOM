using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TAOM.Core.Logging;
using TAOM.Features.MeshProbe;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The field trial's settings (build-spec section 12), from the UTF-8 key=value file that the environment variable <c>TAOM_COMMAND_TRIAL</c> names, which <see cref="FromEnvironment"/> reads once per process.</summary>
internal sealed class CommandTrialOptions
{
    internal const string EnvVar = "TAOM_COMMAND_TRIAL";
    internal const string DefaultScene = "battle_terrain_a";
    internal const float DefaultLiveLimitSeconds = 420f;

    /// <summary>The shortest and the longest fixed step, in milliseconds.</summary>
    internal const float MinFixedStepMs = 1f;
    internal const float MaxFixedStepMs = 50f;

    public string OutFolder { get; private set; } = "";
    public bool Quit { get; private set; }
    public string Scene { get; private set; } = DefaultScene;
    public float LiveLimitSeconds { get; private set; } = DefaultLiveLimitSeconds;

    /// <summary>The comma list of steps as written, or null for every step, read by <c>SeatTrialSteps.TryChoose</c>.</summary>
    public string? Steps { get; private set; }

    /// <summary>The battles of the duel step (#1670, #1678), one for each <c>duel</c> line in the file's order; a bad line keeps its place, with no armies and its problem. Empty when the file has none.</summary>
    public IReadOnlyList<DuelRow> Duels => _duels;

    /// <summary>The mission seconds every frame of a duel adds (<c>fixed_step_ms</c>), or 0 for the frame's own real time.</summary>
    public float FixedStepSeconds { get; private set; }

    /// <summary>False (<c>draw=0</c>) when a duel stops drawing its scene once the battle runs.</summary>
    public bool Draw { get; private set; } = true;

    /// <summary>The metamesh names of the mesh_probe step (#1676), or null when the <c>mesh_probe</c> key is missing, empty or holds a bad name, or a name is in both lists.</summary>
    public MeshProbeNames? MeshProbe { get; private set; }

    /// <summary>Why <see cref="MeshProbe"/> is null (a reason of <see cref="MeshProbeTrialRules"/>); null when the names are armed.</summary>
    public string? MeshProbeProblem { get; private set; }

    /// <summary>The copies and the minimum of levels of the mesh_probe step (keys <c>mesh_probe_levels</c> and <c>mesh_probe_min_levels</c>); the default value asks for neither.</summary>
    public MeshProbeLevelAsk MeshProbeLevels { get; private set; }

    private string? _meshProbePresent;
    private string? _meshProbeAbsent;
    private string? _meshProbeAllowDefault;
    private string? _meshProbeLevels;
    private string? _meshProbeMinLevels;
    private string? _fixedStep;
    private readonly List<DuelRow> _duels = new();

    /// <summary>The armed options, or null when the variable is unset, names no file, its file cannot be read, or it holds no absolute <c>out</c> folder.</summary>
    internal static CommandTrialOptions? FromEnvironment(IModLogger logger) =>
        Parse(Environment.GetEnvironmentVariable(EnvVar), File.Exists, File.ReadAllLines, logger);

    internal static CommandTrialOptions? Parse(string? path, Func<string, bool> exists, Func<string, string[]> readLines, IModLogger logger)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (!exists(path!))
        {
            logger.LogWarning($"[SeatTrial] not armed: no file at {path}");
            return null;
        }

        string[] lines;
        try
        {
            lines = readLines(path!);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            logger.LogWarning($"[SeatTrial] not armed: cannot read {path}: {ex.Message}");
            return null;
        }

        var options = new CommandTrialOptions();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=');
            if (line.Length == 0 || line[0] == '#' || eq <= 0)
                continue;
            options.Set(line.Substring(0, eq).Trim().ToLowerInvariant(), line.Substring(eq + 1).Trim());
        }

        options.SettleDuel(logger);
        options.SettleMeshProbe(logger);

        if (options.OutFolder.Length == 0)
        {
            logger.LogWarning($"[SeatTrial] not armed: {path} has no out folder, and the done file needs one");
            return null;
        }

        if (!Path.IsPathRooted(options.OutFolder))
        {
            logger.LogWarning($"[SeatTrial] not armed: out must be an absolute folder, not '{options.OutFolder}'");
            return null;
        }

        return options;
    }

    private void Set(string key, string value)
    {
        switch (key)
        {
            case "out": OutFolder = value; break;
            case "quit": Quit = value == "1"; break;
            case "scene": Scene = value.Length > 0 ? value : Scene; break;
            case "live_limit_seconds": LiveLimitSeconds = Float(value, LiveLimitSeconds); break;
            case "steps": Steps = value.Length > 0 ? value : null; break;
            case "duel": _duels.Add(DuelTrialRules.Row(value)); break;
            case "fixed_step_ms": _fixedStep = value; break;
            case "draw": Draw = value != "0"; break;
            case "mesh_probe": _meshProbePresent = value; break;
            case "mesh_probe_absent": _meshProbeAbsent = value; break;
            case "mesh_probe_allow_default": _meshProbeAllowDefault = value; break;
            case "mesh_probe_levels": _meshProbeLevels = value; break;
            case "mesh_probe_min_levels": _meshProbeMinLevels = value; break;
        }
    }

    private void SettleDuel(IModLogger logger)
    {
        for (var i = 0; i < _duels.Count; i++)
        {
            if (_duels[i].Problem != null)
                logger.LogWarning("[SeatTrial] battle " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has no armies: " + _duels[i].Problem);
        }

        if (_fixedStep == null)
            return;
        if (float.TryParse(_fixedStep, NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && ms >= MinFixedStepMs && ms <= MaxFixedStepMs)
            FixedStepSeconds = ms / 1000f;
        else
            logger.LogWarning($"[SeatTrial] fixed_step_ms={_fixedStep} is not a number from {MinFixedStepMs} to {MaxFixedStepMs}, so the mission runs in real time");
    }

    private void SettleMeshProbe(IModLogger logger)
    {
        MeshProbeProblem = MeshProbeTrialRules.TryNames(_meshProbePresent, _meshProbeAbsent, out var names, _meshProbeAllowDefault);
        var levelsProblem = MeshProbeLevelRules.TryLevels(_meshProbeLevels, _meshProbeMinLevels, out var levels);
        MeshProbeProblem ??= levelsProblem;
        MeshProbe = MeshProbeProblem == null ? names : null;
        MeshProbeLevels = MeshProbeProblem == null ? levels : default;
        if (MeshProbeProblem != null && (_meshProbePresent != null || _meshProbeAbsent != null || _meshProbeAllowDefault != null || _meshProbeLevels != null || _meshProbeMinLevels != null))
            logger.LogWarning("[SeatTrial] no mesh probe armed: " + MeshProbeProblem);
    }

    private static float Float(string text, float fallback) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0f && value < 100000f ? value : fallback;

    public override string ToString() =>
        $"scene={Scene} live_limit={LiveLimitSeconds.ToString(CultureInfo.InvariantCulture)} steps={Steps ?? "all"} quit={Quit} out={OutFolder}"
        + (MeshProbe == null ? "" : $" mesh_probe={string.Join(",", MeshProbe.Present)} mesh_probe_absent={string.Join(",", MeshProbe.Absent)}")
        + (MeshProbe == null || MeshProbe.AllowDefault is not { Count: > 0 } ? "" : $" mesh_probe_allow_default={string.Join(",", MeshProbe.AllowDefault)}")
        + (MeshProbe == null || !MeshProbeLevels.Active ? "" : $" mesh_probe_levels={MeshProbeLevels.Levels.ToString(CultureInfo.InvariantCulture)} mesh_probe_min_levels={MeshProbeLevels.MinLevels.ToString(CultureInfo.InvariantCulture)}")
        + DuelText;

    private string DuelText =>
        (_duels.Count == 0 ? "" : " battles=" + _duels.Count.ToString(CultureInfo.InvariantCulture)
            + (_duels[0].Armies is { } d ? $" first={d.A}:{d.CountA.ToString(CultureInfo.InvariantCulture)},{d.B}:{d.CountB.ToString(CultureInfo.InvariantCulture)},a_side={d.ASide}" : ""))
        + (FixedStepSeconds > 0f ? " fixed_step_ms=" + (FixedStepSeconds * 1000f).ToString("F1", CultureInfo.InvariantCulture) : "")
        + (Draw ? "" : " draw=0");
}
