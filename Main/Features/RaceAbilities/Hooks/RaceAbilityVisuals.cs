using System;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.RaceAbilities.Hooks;

/// <summary>
/// Visuals and voice lines for hero abilities (#1359): a coloured outline on the hero while an ability runs,
/// a spark burst on cast, and the cast war cry. Main thread only (#634). Every outline write goes through
/// <see cref="Paint"/>'s guard. The outline and the sparks catch their own failures and report once per battle,
/// so neither aborts a cast. ADR-008.
/// </summary>
public sealed class RaceAbilityVisuals
{
    internal const string BurstEffectName = "psys_game_sparkle_a";

    private readonly RaceAbilityRuntime _runtime;
    private int? _burstId;
    private bool _failureLogged;

    public RaceAbilityVisuals(RaceAbilityRuntime runtime) => _runtime = runtime;

    private bool Shown => _runtime.Settings.Glow && !BannerlordConfig.HideBattleUI;

    public void Burst(Agent agent)
    {
        try
        {
            if (!Shown)
                return;
            var id = _burstId ??= ResolveBurst();
            if (id < 0)
                return;
            var frame = MatrixFrame.Identity;
            frame.origin = agent.GetChestGlobalPosition();
            Mission.Current.Scene.CreateBurstParticle(id, frame);
        }
        catch (Exception ex)
        {
            ReportFailure(nameof(Burst), ex);
        }
    }

    public void Outline(Agent agent, uint? color)
    {
        MissionThreadGuard.NoteCall("RaceAbilityVisuals.Outline", _runtime.Warn);
        try
        {
            Paint(agent, Shown ? color : null, seeThrough: false);
        }
        catch (Exception ex)
        {
            ReportFailure(nameof(Outline), ex);
        }
    }

    internal static void WarCry(Agent agent, string cry)
    {
        SkinVoiceManager.SkinVoiceType? voice = cry switch
        {
            "Yell" => SkinVoiceManager.VoiceType.Yell,
            "Charge" => SkinVoiceManager.VoiceType.Charge,
            "Victory" => SkinVoiceManager.VoiceType.Victory,
            "Grunt" => SkinVoiceManager.VoiceType.Grunt,
            _ => null,
        };
        if (voice.HasValue)
            agent.MakeVoice(voice.Value, SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
    }

    public void Clear()
    {
        _failureLogged = false;
    }

    private static void Paint(Agent agent, uint? color, bool seeThrough)
    {
        if (!AgentSlotIdentity.IsCurrentOccupant(agent) || agent.State == AgentState.Deleted)
            return;
        var visuals = agent.AgentVisuals;
        if (visuals != null && visuals.IsValid())
            visuals.SetContourColor(color, seeThrough);
    }

    private int ResolveBurst()
    {
        var id = ParticleSystemManager.GetRuntimeIdByName(BurstEffectName);
        if (id < 0)
            _runtime.Logger.LogWarning($"[RaceAbilities] burst '{BurstEffectName}' is not a particle effect the engine knows; no sparks");
        return id;
    }

    private void ReportFailure(string site, Exception ex)
    {
        if (_failureLogged)
            return;
        _failureLogged = true;
        _runtime.Logger.LogError($"[RaceAbilities] visuals {site} threw {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
    }
}
