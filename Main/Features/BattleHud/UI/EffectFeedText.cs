using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Localization;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Localised personal feed lines for lasting role effects started by the player (#1746).
/// Stun and Knockdown have immediate physical feedback and return null.
/// </summary>
public static class EffectFeedText
{
    /// <summary>Returns the keyed <see cref="TextObject"/> for <paramref name="mark"/>, or null for marks that write no feed line.</summary>
    public static TextObject? TextObjectOf(EffectMark mark) => mark switch
    {
        EffectMark.Bleed => new TextObject("{=taom_effect_feed_bleed}Bleed Delivered"),
        EffectMark.Puncture => new TextObject("{=taom_effect_feed_puncture}Puncture Delivered"),
        EffectMark.Poison => new TextObject("{=taom_effect_feed_poison}Poison Delivered"),
        EffectMark.Sunder => new TextObject("{=taom_effect_feed_sunder}Armour Dented"),
        EffectMark.Slow => new TextObject("{=taom_effect_feed_slow}Mount Slowed"),
        EffectMark.Suppress => new TextObject("{=taom_effect_feed_suppress}Suppressed"),
        EffectMark.Demoralize => new TextObject("{=taom_effect_feed_demoralize}Demoralised"),
        EffectMark.Unsteady => new TextObject("{=taom_effect_feed_unsteady}Unsteadied"),
        _ => null,
    };

    /// <summary>Builds the localised feed line for <paramref name="mark"/>, or null for <see cref="EffectMark.Stun"/> and <see cref="EffectMark.Knockdown"/>.</summary>
    public static string? LineOf(EffectMark mark) => TextObjectOf(mark)?.ToString();

    /// <summary>Returns the keyed <see cref="TextObject"/> for a leader's hearten pulse (#1760).</summary>
    public static TextObject HeartenedTextObject() => new TextObject("{=taom_effect_feed_heartened}Heartened");

    /// <summary>Builds the localised feed line for a leader's hearten pulse (#1760).</summary>
    public static string HeartenedLine() => HeartenedTextObject().ToString();
}
