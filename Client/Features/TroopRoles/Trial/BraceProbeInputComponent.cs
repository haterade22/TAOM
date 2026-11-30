using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The brace probe's AI input (#1652 slice 10): while armed, it adds the alternative weapon toggle to the AI soldier's input unless the wielded usage already is the bracing one, and asks
/// again when a second later the usage still is not (at most <see cref="BraceProbeInputRules.MaxToggles"/> toggles in all, <see cref="BraceProbeInputRules.ShouldToggle"/>), and strips his
/// move, attack and defend input, so that the counts show whether the engine keeps an AI soldier braced. The engine calls <see cref="OnAIInputSet"/> from the agent's AI
/// tick once the soldier's AI input callback is on (<c>AiInputCallbackClaims</c>), a thread that is not the main one: the callback reads the flags the main thread wrote (the usage, refreshed each
/// mission tick by <see cref="NoteUsage"/>) and the two numbers it writes itself, calls nothing on the agent and does only bit arithmetic and a clock read. Test code for the command trial, not a feature.
/// </summary>
internal sealed class BraceProbeInputComponent : AgentComponent
{
    private volatile bool _armed;
    private volatile bool _usageIsBrace;
    private volatile int _toggleCount;
    private volatile bool _called;
    private int _lastToggleMilliseconds;

    internal BraceProbeInputComponent(Agent agent)
        : base(agent)
    {
    }

    internal Agent Owner => Agent;

    /// <summary>True once the engine has called the callback while armed.</summary>
    internal bool Called => _called;

    /// <summary>How many toggles the callback has added, the retries included.</summary>
    internal int ToggleCount => _toggleCount;

    /// <summary>Main thread, before the component is on the agent: whether the wielded usage is the bracing one now, so the toggle is not added to switch it off.</summary>
    internal void Arm(bool usageIsBrace)
    {
        _usageIsBrace = usageIsBrace;
        _armed = true;
    }

    /// <summary>Main thread, each mission tick while armed: whether the wielded usage is the bracing one now, so a retry is not sent once a toggle worked.</summary>
    internal void NoteUsage(bool usageIsBrace) => _usageIsBrace = usageIsBrace;

    internal void Disarm() => _armed = false;

    public override void OnAIInputSet(ref Agent.EventControlFlag eventFlag, ref Agent.MovementControlFlag movementFlag, ref Vec2 inputVector)
    {
        if (!_armed)
            return;
        _called = true;
        var sent = _toggleCount;
        var result = BraceProbeInputRules.Apply((uint)eventFlag, (uint)movementFlag, sent, Environment.TickCount - _lastToggleMilliseconds, _usageIsBrace);
        if (result.Toggled)
        {
            _lastToggleMilliseconds = Environment.TickCount;
            _toggleCount = sent + 1;
        }

        eventFlag = (Agent.EventControlFlag)result.Events;
        movementFlag = (Agent.MovementControlFlag)result.Movement;
        inputVector = Vec2.Zero;
    }
}
