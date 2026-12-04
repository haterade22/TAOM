using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Adapters;

/// <summary>
/// The vanilla clips the board acts with (Native action_types.xml), by weapon and by what the die came to. A clip is played only when the soldier's own action set has it, so a
/// race with a set of its own falls back to the next name in the list and then to no clip at all.
/// </summary>
internal static class BoardClips
{
    private static readonly Dictionary<string, ActionIndexCache> Cache = new(StringComparer.Ordinal);

    private static readonly string[] OneHanded = { "slashright_1h", "slashleft_1h", "overswing_1h" };
    private static readonly string[] TwoHanded = { "overswing_2h", "slashright_2h", "slashleft_2h" };
    private static readonly string[] OneHandedSpear = { "thrust_1h" };
    private static readonly string[] TwoHandedSpear = { "thrust_2h", "overswing_2h" };

    /// <summary>The ready clip, the release clip and the clip of a blow that was stopped, for one swing.</summary>
    public static (string[] Ready, string[] Release, string[] Blocked) Swing(WeaponFamily family, bool shield, bool mounted, int variety)
    {
        var swings = family switch
        {
            WeaponFamily.TwoHanded => TwoHanded,
            WeaponFamily.Polearm => shield || mounted ? OneHandedSpear : TwoHandedSpear,
            _ => OneHanded,
        };
        var swing = swings[variety % swings.Length];
        if (mounted)
            return (Names("act_ready_" + swing + "_horseback", "act_ready_" + swing), Names("act_release_" + swing + "_horseback", "act_release_" + swing),
                Names("act_blocked_" + swing + "_horseback", "act_blocked_" + swing));
        return (Names("act_ready_" + swing), Names("act_release_" + swing), Names("act_blocked_" + swing));
    }

    public static (string[] Ready, string[] Release) Shot(WeaponFamily family, bool shield, bool mounted) => family switch
    {
        WeaponFamily.Crossbow => (Names("act_ready_crossbow"), Names("act_release_crossbow")),
        WeaponFamily.Thrown => (Names(shield ? "act_ready_javelin_with_shield" : "act_ready_javelin", "act_ready_javelin"),
            Names(shield ? "act_release_javelin_with_shield" : "act_release_javelin", "act_release_javelin")),
        _ => (Names(mounted ? "act_ready_bow_horseback" : "act_ready_bow", "act_ready_bow"), Names(mounted ? "act_release_bow_horseback" : "act_release_bow", "act_release_bow")),
    };

    /// <summary>What a soldier does when the die against him came to this.</summary>
    public static string[] Reaction(BlowOutcome outcome, WeaponFamily ownWeapon, bool shield, int variety) => outcome switch
    {
        BlowOutcome.Critical => Names("act_strike_knock_back_chest_front", "act_strike_knock_back_abdomen_front", "act_strike_chest_front"),
        BlowOutcome.Hit => variety % 2 == 0 ? Names("act_strike_chest_front", "act_strike_abdomen_front") : Names("act_strike_abdomen_front", "act_strike_chest_front"),
        BlowOutcome.ShieldBlock or BlowOutcome.Ward => Names(variety % 2 == 0 ? "act_defend_shield_parry_heavy_up" : "act_defend_shield_parry_light_up", "act_defend_shield_parry_light_up"),
        BlowOutcome.Parry when shield => Names("act_defend_shield_parry_light_up"),
        BlowOutcome.Parry when ownWeapon is WeaponFamily.TwoHanded or WeaponFamily.Polearm => Names("act_defend_forward_2h_parry_light", "act_defend_up_2h_parry_light"),
        BlowOutcome.Parry => Names(variety % 2 == 0 ? "act_defend_right_1h_parry_light" : "act_defend_left_1h_parry_light", "act_defend_forward_1h_parry_light"),
        _ => variety % 2 == 0 ? Names("act_stagger_right", "act_stagger_backward") : Names("act_stagger_left", "act_stagger_backward"),
    };

    public static string[] Cheer(int variety) => Names($"act_cheering_high_0{1 + variety % 8}", "act_cheer_1");

    public static string[] Floored() => Names("act_stagger_backward_3", "act_stagger_backward_2", "act_stagger_backward");

    /// <summary>The first of the names the soldier's action set has a clip for; null when it has none.</summary>
    public static ActionIndexCache? Choose(Agent agent, IReadOnlyList<string> names)
    {
        foreach (var name in names)
        {
            if (!Cache.TryGetValue(name, out var action))
                Cache[name] = action = ActionIndexCache.Create(name);
            if (action != ActionIndexCache.act_none && MBActionSet.CheckActionAnimationClipExists(agent.ActionSet, action))
                return action;
        }

        return null;
    }

    private static string[] Names(params string[] names) => names;
}
