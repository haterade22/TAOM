using System;
using TaleWorlds.Core;

namespace TAOM.Features.DreadAura.Hooks;

/// <summary>
/// What code outside the feature shares with the dread pulse (#1652 slice 4), as a static seam so Dread Aura names no other feature, as
/// <c>StaminaHooks.RoleMultipliers</c> does for Stamina. <see cref="FearFactorOf"/> is set by the feature that owns troop roles and read by
/// <see cref="DreadPulseRunner"/> for each target it drains: the answer multiplies the drain, so a troop with a fear resistance loses less morale
/// and a weak one more. Unset, every target is drained as before. It scales the aura's pulse only: the signature strikes' and the hero abilities' fear
/// bursts (<see cref="MoraleShock"/>) and the engine's per-death morale loss are not scaled.
/// </summary>
public static class DreadFearHooks
{
    /// <summary>The largest factor a target's drain may be multiplied by: twice the drain.</summary>
    public const float MaxFactor = 2f;

    /// <summary>The factor for a target's character, from zero (no drain) to <see cref="MaxFactor"/>. Asked on the main thread, once per target per pulse.</summary>
    internal static Func<BasicCharacterObject?, float>? FearFactorOf { get; set; }

    /// <summary>
    /// The factor the hook gives this character, or one with no hook. An answer that no factor can be (not a number, below zero, above two) is a hook
    /// that is wrong, and the drain is left as it was.
    /// </summary>
    public static float FactorOf(BasicCharacterObject? character)
    {
        var hook = FearFactorOf;
        if (hook == null)
            return 1f;
        var factor = hook(character);
        return factor >= 0f && factor <= MaxFactor ? factor : 1f;
    }
}
