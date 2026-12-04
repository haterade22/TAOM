using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Core.Logging;
using TAOM.Features.AgentCapacity;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.LargeBattles;
using TAOM.Features.LightenTheHost;
using TAOM.Features.MissionPerf;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SkeletonBuffer;
using TAOM.Features.Stamina;
using TAOM.Features.Stamina.Domain;
using TAOM.Features.TroopRoles;
using TaleWorlds.MountAndBlade;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>What the process knows about the field trial (build-spec section 12): whether it is armed, how the run ended, and the script a mission gets.</summary>
internal static class CommandTrialRun
{
    private static ICommandTrialHost? _activeHost;
    private static IModLogger? _activeLogger;

    /// <summary>The armed options, or null (every player session).</summary>
    internal static CommandTrialOptions? Options { get; private set; }

    internal static bool IsArmed => Options != null;

    /// <summary>The battle the run is on, from 0. Used by multi-battle runs (the duel list, #1678, and both helmets steps together, #1728).</summary>
    internal static int Battle { get; private set; }

    private static IReadOnlyList<DuelRow> Rows => Options != null && RolesTrialRows.DuelNamedIn(Options.Steps) ? Options.Duels : Array.Empty<DuelRow>();

    private static IReadOnlyList<string> HelmetSteps => Options != null ? HelmetsTrialRows.OrderedNamedIn(Options.Steps) : Array.Empty<string>();

    /// <summary>How many battles the run fights in one game start: the duel step's list, both helmets steps, or 1.</summary>
    internal static int Battles => Math.Max(1, Math.Max(Rows.Count, HelmetSteps.Count));

    /// <summary>The row of the battle the run is on, or null when the duel step has none or another step is armed.</summary>
    internal static DuelRow? Duel => Battle < Rows.Count ? Rows[Battle] : null;

    /// <summary>The reason the battle the run is on ended (the first one set wins), or null while it runs. The autostart turns the last one into the done file.</summary>
    internal static string? Outcome { get; private set; }

    /// <summary>The step the script is on, for the status file.</summary>
    internal static string Step { get; private set; } = "none";

    internal static void Arm(CommandTrialOptions options)
    {
        Options = options;
        Battle = 0;
        var helmets = HelmetsTrialRows.NamedIn(options.Steps);
        StaminaSettingsProvider.TrialOn = StaminaTrialRows.NamedIn(options.Steps);
        TroopRoleSettingsProvider.TrialOff = RolesTrialRows.ThousandOffNamedIn(options.Steps);
        TroopRoleSettingsProvider.TrialOn = RolesTrialRows.NamedIn(options.Steps) && !TroopRoleSettingsProvider.TrialOff;
        LargeBattlesSettingsProvider.TrialOn = RolesTrialRows.ThousandNamedIn(options.Steps) || RolesTrialRows.FullNamedIn(options.Steps) || RolesTrialRows.WargFullNamedIn(options.Steps) || RolesTrialRows.ShowNamedIn(options.Steps) || FarCostTrialRows.NamedIn(options.Steps) || helmets;
        LargeBattlesSettingsProvider.TrialSlots = helmets ? HelmetsTrialRules.LargeBattleSlots : null;
        AgentCapacitySettingsProvider.TrialSelectedIndex = helmets ? HelmetsTrialRules.AgentCapacityIndex : null;
        BattleLoadDiagnosticsSettingsProvider.TrialProfile = RolesTrialRows.WargFullNamedIn(options.Steps);
        LightenTheHostSettingsProvider.TrialOff = FarCostTrialRows.NamedIn(options.Steps);
        ApplyBattleSwitches();
    }

    /// <summary>The trial's own settings of the latest mission, which a step changes through the host; null until a mission asks for them.</summary>
    internal static CommandTrialSettings? TrialSettings { get; private set; }

    /// <summary>The settings a mission's session gets: the trial's own when armed, else the plain provider itself.</summary>
    internal static ISeatSettingsProvider Settings(ISeatSettingsProvider plain) => IsArmed ? TrialSettings = new CommandTrialSettings() : plain;

    internal static void Finish(string reason)
    {
        Outcome ??= reason;
        UnpauseActiveHost();
    }

    /// <summary>Moves to the next battle of the list, once the last one's mission is closed: the next mission gets a script of its own. The run-wide switches <see cref="Arm"/> set stay as they are, and per-battle switches update for the new battle.</summary>
    internal static void NextBattle()
    {
        UnpauseActiveHost();
        _activeHost = null;
        _activeLogger = null;
        Battle++;
        Outcome = null;
        Step = "none";
        ApplyBattleSwitches();
    }

    private static void ApplyBattleSwitches()
    {
        var helmets = HelmetSteps;
        HelmetFitTrial.Override = Battle < helmets.Count ? helmets[Battle] == HelmetsTrialRows.Full : (bool?)null;
    }

    /// <summary>Gives back what the run held for the whole process, when the autostart writes the done file. The stamina and roles switches stay on until then: the mission is still open after the last step, and its last ticks and end-of-mission lines must read the settings its steps ran on. The engine's formation speed limiter goes back to its default: a run that ends while roles_slow has it off never reaches the step's own restore.</summary>
    internal static void Close()
    {
        UnpauseActiveHost();
        _activeHost = null;
        _activeLogger = null;
        StaminaSettingsProvider.TrialOn = false;
        TroopRoleSettingsProvider.TrialOn = false;
        TroopRoleSettingsProvider.TrialOff = false;
        LargeBattlesSettingsProvider.TrialOn = false;
        LargeBattlesSettingsProvider.TrialSlots = null;
        AgentCapacitySettingsProvider.TrialSelectedIndex = null;
        BattleLoadDiagnosticsSettingsProvider.TrialProfile = false;
        LightenTheHostSettingsProvider.TrialOff = false;
        HelmetFitTrial.Override = null;
        HumanAIComponent.FormationSpeedAdjustmentEnabled = true;
    }

    internal static void OnStep(string step) => Step = step;

    /// <summary>The script for a mission, or null when the trial is not armed or its run has ended; a refused step list ends the run as <c>start_refused</c> and a throwing setup as <c>script_failed</c>, never as a throw into the mission's first tick.</summary>
    internal static CommandTrialScript? Script(Func<ICommandTrialHost> makeHost, IModLogger logger)
    {
        var options = Options;
        if (options == null || Outcome != null)
            return null;

        try
        {
            if (!SeatTrialSteps.TryChoose(options.Steps, out var steps, out var error))
            {
                logger.LogError($"[SeatTrial] the steps cannot run: {error}");
                Finish("start_refused");
                return null;
            }

            var helmets = HelmetSteps;
            if (helmets.Count > 1)
            {
                var active = Battle < helmets.Count ? helmets[Battle] : null;
                steps = steps.Where(s => !HelmetsTrialRows.IsHelmetsStep(s.Name) || s.Name == active).ToList();
            }

            var host = makeHost();
            _activeHost = host;
            _activeLogger = logger;
            logger.LogInfo("[SeatTrial] script armed: steps=" + string.Join(",", steps.Select(s => s.Name)) + (StaminaSettingsProvider.TrialOn ? " stamina_switch=on" : "") + (TroopRoleSettingsProvider.TrialOn ? " roles_switch=on" : "") + (TroopRoleSettingsProvider.TrialOff ? " roles_switch=off" : "") + (LargeBattlesSettingsProvider.TrialOn ? " large_battles=on" : "") + (LargeBattlesSettingsProvider.TrialSlots.HasValue ? " large_battles_slots=" + LargeBattlesSettingsProvider.TrialSlots.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "") + (AgentCapacitySettingsProvider.TrialSelectedIndex.HasValue ? " host_size_index=" + AgentCapacitySettingsProvider.TrialSelectedIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "") + (HelmetFitTrial.Override.HasValue ? (HelmetFitTrial.Override.Value ? " helmet_fit=on" : " helmet_fit=off") : "") + (BattleLoadDiagnosticsSettingsProvider.TrialProfile ? " tick_profiler=full" : ""));
            return new CommandTrialScript(host, steps, logger, Finish, OnStep);
        }
        catch (Exception ex)
        {
            logger.LogError($"[SeatTrial] the script could not start: {ex}");
            Finish("script_failed");
            return null;
        }
    }

    /// <summary>Clears everything, for a test.</summary>
    internal static void Reset()
    {
        _activeHost = null;
        _activeLogger = null;
        Options = null;
        Battle = 0;
        Outcome = null;
        Step = "none";
        TrialSettings = null;
        StaminaSettingsProvider.TrialOn = false;
        TroopRoleSettingsProvider.TrialOn = false;
        TroopRoleSettingsProvider.TrialOff = false;
        LargeBattlesSettingsProvider.TrialOn = false;
        LargeBattlesSettingsProvider.TrialSlots = null;
        AgentCapacitySettingsProvider.TrialSelectedIndex = null;
        BattleLoadDiagnosticsSettingsProvider.TrialProfile = false;
        LightenTheHostSettingsProvider.TrialOff = false;
        HelmetFitTrial.Override = null;
    }

    private static void UnpauseActiveHost()
    {
        var host = _activeHost;
        if (host == null)
            return;
        try
        {
            host.HelmetsUnpauseBattle();
        }
        catch (Exception ex)
        {
            _activeLogger?.LogError($"[SeatTrial] helmets pause restore failed: {ex}");
        }
    }
}
