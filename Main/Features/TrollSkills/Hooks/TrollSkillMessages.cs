using System;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Features.TrollSkills.Hooks;

/// <summary>The player-facing lines of Troll Skills: each skill's name, and why a key press started nothing.</summary>
internal static class TrollSkillMessages
{
    internal static TextObject Name(TrollSkillKind kind) => kind switch
    {
        TrollSkillKind.Roar => new TextObject("{=taom_troll_skill_roar}Roar"),
        TrollSkillKind.SlamLeft => new TextObject("{=taom_troll_skill_slam_left}Left Fist Slam"),
        TrollSkillKind.SlamRight => new TextObject("{=taom_troll_skill_slam_right}Right Fist Slam"),
        _ => new TextObject("{=taom_troll_skill_slam_overhead}Ground Slam"),
    };

    /// <summary>A skill on cooldown, or one this troll has no clip for, says so; a busy troll and a switched-off feature stay silent.</summary>
    internal static void Refused(TrollSkillKind kind, TrollSkillReadiness readiness, float cooldownRemaining)
    {
        TextObject? line = readiness switch
        {
            TrollSkillReadiness.OnCooldown => new TextObject("{=taom_troll_skill_cooldown}{SKILL} is ready in {SECONDS} seconds.")
                .SetTextVariable("SECONDS", (int)Math.Ceiling(cooldownRemaining)),
            TrollSkillReadiness.NoClip => new TextObject("{=taom_troll_skill_no_clip}{SKILL} is not available to this troll."),
            _ => null,
        };
        if (line == null)
            return;

        line.SetTextVariable("SKILL", Name(kind));
        InformationManager.DisplayMessage(new InformationMessage(line.ToString()));
    }
}
