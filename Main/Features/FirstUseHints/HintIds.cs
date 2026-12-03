using System.Collections.Generic;

namespace TAOM.Features.FirstUseHints;

/// <summary>
/// The interface tour's hints (#882). Each id is three things at once: the <c>[Tutorial]</c> id of its step in
/// TAOM.Client, the variation of the two <c>str_campaign_tutorial_*</c> text rows, and the value saved when the hint is
/// completed. Never rename one: a save holds the old id. FirstUseHintsWiringTests pins the three together.
/// </summary>
public static class HintIds
{
    public const string CareerButton = "TaomCareerButtonHint";
    public const string CareerPage = "TaomCareerPageHint";
    public const string CareerAbility = "TaomCareerAbilityHint";

    /// <summary>The Career button's widget Id on both character pages; the highlight frame finds it by this Id.</summary>
    public const string CareerButtonWidgetId = "TaomCareerButton";

    public static readonly IReadOnlyList<string> All = new[] { CareerButton, CareerPage, CareerAbility };
}
