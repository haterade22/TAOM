using TAOM.Features.Stamina.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>What the probe's input component hands back to the engine: the event flags, the movement flags, and whether the toggle was added by this call.</summary>
internal readonly record struct BraceInput(uint Events, uint Movement, bool Toggled);

/// <summary>
/// What the brace probe does to one AI soldier's input (#1652 slice 10): a call adds the alternative weapon toggle when <see cref="ShouldToggle"/> says so (never while the wielded usage already is the
/// bracing one, which the toggle would switch off), and every call takes the move, attack and defend bits out of the movement flags, so the soldier stands. The attack, defend and block masks are
/// <see cref="StaminaInputRules"/>'s; the move mask is the engine's <c>Agent.MovementControlFlag.MoveMask</c> (v1.5.7 Agent.cs:396-424) and the toggle is
/// <c>Agent.EventControlFlag.ToggleAlternativeWeapon</c> (Agent.cs:240); BraceProbeInputRulesTests pins them against the enums. Pure bit arithmetic, for the engine's AI thread.
/// </summary>
internal static class BraceProbeInputRules
{
    internal const uint ToggleEvent = 0x400;
    internal const uint MoveMask = 0x3F;
    internal const uint AttackMask = StaminaInputRules.AttackMask;
    internal const uint DefendMask = StaminaInputRules.DefendMask;
    internal const uint DefendBlock = StaminaInputRules.DefendBlock;

    /// <summary>The most toggles one soldier is sent: the first, and two retries.</summary>
    internal const int MaxToggles = 3;

    /// <summary>The wait, in milliseconds, after a toggle before the next one is sent when the usage has not become the bracing one.</summary>
    internal const int RetryMilliseconds = 1000;

    /// <summary>
    /// True when the soldier is sent a toggle now: the usage is not the bracing one, and either none has been sent, or fewer than <see cref="MaxToggles"/> have been and the last was
    /// at least <see cref="RetryMilliseconds"/> ago, so a toggle that did not change the usage within a second is asked again.
    /// </summary>
    internal static bool ShouldToggle(int toggleCount, int millisecondsSinceToggle, bool usageIsBrace)
    {
        if (usageIsBrace)
            return false;
        return toggleCount <= 0 || (toggleCount < MaxToggles && millisecondsSinceToggle >= RetryMilliseconds);
    }

    internal static BraceInput Apply(uint events, uint movement, int toggleCount, int millisecondsSinceToggle, bool usageIsBrace)
    {
        var toggle = ShouldToggle(toggleCount, millisecondsSinceToggle, usageIsBrace);
        return new BraceInput(toggle ? events | ToggleEvent : events, StaminaInputRules.StripMovement(movement) & ~MoveMask, toggle);
    }
}
