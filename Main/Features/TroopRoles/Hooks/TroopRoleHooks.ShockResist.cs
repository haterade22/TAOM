using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The five resistances of #1652 slice 4, as the shared models and the dread pulse ask them. Each public hook takes the engine's agent, hands its character to an internal
/// twin and answers the engine's own number when the gate is shut, the troop has no resistance or the number is not one a percent may scale
/// (<see cref="TroopRoleService.ScaleResistance"/>). The agent asked is the victim: the engine asks a rider (a man on a horse) for his dismount
/// resistance and, when that does not unhorse him, his knockdown resistance, and a man on foot for knock-back and knockdown; it never asks a mount, which has no
/// character, so a mount takes no role resistance. Any thread may call them. A call costs one static read, one volatile flag, one cache read by reference and a
/// null test; with a resistance it adds one multiplication, and an Interlocked count when the value changed. They allocate nothing.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>GetKnockDownResistance of both TAOM stat models, after the race ability's step and before the career counter.</summary>
    public static float KnockDownResistance(Agent? agent, float resistance) => KnockDownOf(agent?.Character, resistance);

    /// <summary>GetKnockBackResistance of both TAOM stat models, after the race ability's step.</summary>
    public static float KnockBackResistance(Agent? agent, float resistance) => KnockBackOf(agent?.Character, resistance);

    /// <summary>GetDismountResistance of both TAOM stat models, after the race ability's step.</summary>
    public static float DismountResistance(Agent? agent, float resistance) => DismountOf(agent?.Character, resistance);

    /// <summary>CalculateStaggerThresholdDamage of both TAOM damage models, after the combat mechanics' step: the victim's threshold, raised by his stagger resistance.</summary>
    public static float StaggerThreshold(Agent? defender, float threshold) => StaggerOf(defender?.Character, threshold);

    internal static float KnockDownOf(BasicCharacterObject? character, float resistance)
    {
        var runtime = Runtime;
        var shock = runtime == null || !runtime.Live ? null : runtime.ProfileOf(character).Traits.ShockResist;
        return shock == null ? resistance : CountedKnock(runtime!, resistance, runtime!.Service.ScaleResistance(resistance, shock.KnockdownPercent));
    }

    internal static float KnockBackOf(BasicCharacterObject? character, float resistance)
    {
        var runtime = Runtime;
        var shock = runtime == null || !runtime.Live ? null : runtime.ProfileOf(character).Traits.ShockResist;
        return shock == null ? resistance : CountedKnock(runtime!, resistance, runtime!.Service.ScaleResistance(resistance, shock.KnockbackPercent));
    }

    internal static float DismountOf(BasicCharacterObject? character, float resistance)
    {
        var runtime = Runtime;
        var shock = runtime == null || !runtime.Live ? null : runtime.ProfileOf(character).Traits.ShockResist;
        return shock == null ? resistance : CountedKnock(runtime!, resistance, runtime!.Service.ScaleResistance(resistance, shock.DismountPercent));
    }

    internal static float StaggerOf(BasicCharacterObject? character, float threshold)
    {
        var runtime = Runtime;
        var shock = runtime == null || !runtime.Live ? null : runtime.ProfileOf(character).Traits.ShockResist;
        if (shock == null)
            return threshold;
        var scaled = runtime!.Service.ScaleStaggerThreshold(threshold, shock.StaggerPercent);
        if (scaled > threshold || scaled < threshold)
            runtime.Telemetry.CountStaggerResist();
        return scaled;
    }

    /// <summary>
    /// What every fear drain of TAOM multiplies its drain on <paramref name="agent"/> by: his role's fear factor (<see cref="FearFactor(BasicCharacterObject?)"/>)
    /// times his Unsteadied share when shaken, one while the gate is shut. Wired into <c>CareerTroopHooks.VictimFearFactor</c> by <see cref="TroopRolesModule"/>,
    /// so CareerSystem and DreadAura name no type of this feature.
    /// Vanilla's per-death morale loss is not scaled: the engine's morale model cannot tell a loss from a gain at that seam (docs/features/dread-aura.md).
    /// </summary>
    public static float FearFactor(Agent? agent)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || agent == null)
            return 1f;
        var role = FearFactor(agent.Character);
        var unsteady = runtime.EffectsLive ? runtime.Service.UnsteadyFearFactor(runtime.Effects.UnsteadyFearOf(agent.Index, agent)) : 1f;
        return role * unsteady;
    }

    /// <summary>The role's own fear factor for <paramref name="character"/>: one while the gate is shut or with no fear resistance, else one less his percent, held to 0 to 2.</summary>
    public static float FearFactor(BasicCharacterObject? character)
    {
        var runtime = Runtime;
        return runtime == null || !runtime.Live ? 1f : FearFactorOf(runtime, character);
    }

    private static float FearFactorOf(TroopRoleRuntime runtime, BasicCharacterObject? character)
    {
        var shock = runtime.ProfileOf(character).Traits.ShockResist;
        if (shock == null)
            return 1f;
        var factor = runtime.Service.FearFactor(shock.FearPercent);
        if (factor != 1f)
            runtime.Telemetry.CountFear();
        return factor;
    }

    /// <summary>The scaled value, counted when it differs from the engine's own. A value that is not a number never differs from itself, so it is not counted.</summary>
    private static float CountedKnock(TroopRoleRuntime runtime, float resistance, float scaled)
    {
        if (scaled > resistance || scaled < resistance)
            runtime.Telemetry.CountKnock();
        return scaled;
    }
}
