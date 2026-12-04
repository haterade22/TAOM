using System;
using TAOM.Core.Logging;

namespace TAOM.Features.RaceAbilities.Hooks;

/// <summary>
/// Shared engine-boundary composition root for <see cref="RaceAbilityHooks"/>, <see cref="Sensor"/> and
/// <see cref="Visuals"/>. A singleton: <see cref="Clear"/> runs at every mission end from <c>HeroAbilityHost.Clear</c>.
/// Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class RaceAbilityRuntime
{
    public RaceAbilityRuntime(RaceAbilityService service, RaceAbilitySettingsProvider settings, IModLogger logger)
    {
        Service = service;
        Settings = settings;
        Logger = logger;
        Warn = logger.LogWarning;
        Sensor = new RaceAbilitySensor(this);
        Visuals = new RaceAbilityVisuals(this);
    }

    public RaceAbilityService Service { get; }

    public RaceAbilitySettingsProvider Settings { get; }

    public IModLogger Logger { get; }

    internal Action<string> Warn { get; }

    public RaceAbilitySensor Sensor { get; }

    public RaceAbilityVisuals Visuals { get; }

    public void Clear()
    {
        Sensor.Clear();
        Visuals.Clear();
    }
}
