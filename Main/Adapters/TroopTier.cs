using TaleWorlds.Core;

namespace TAOM.Adapters;

/// <summary>
/// A troop's tier, read from the character alone. Safe on the engine's worker threads: <c>IsHero</c> and the level of
/// a character that is not a hero are plain field reads, with no campaign model in the way. The engine's tier is
/// clamp(ceil((level - 5) / 5), 0, max): <c>DefaultCharacterStatsModel.GetTier</c> (the campaign tier, whose max is
/// the stats model's <c>MaxCharacterTier</c>) and <c>BasicCharacterObject.GetBattleTier</c> (the same expression with
/// a max of 7). TAOM's <c>TaomCharacterStatsModel</c> raises the max to 10, so <see cref="Max"/> is 10. A hero is the
/// top tier (the maintainer's decision for Troop Roles): <c>GetTier</c> answers 0 for a hero and <c>GetBattleTier</c>
/// 7, and neither is wanted here. A character that is not there (a mount) is tier 0.
/// </summary>
public static class TroopTier
{
    public const int Max = 10;

    /// <summary>The engine's expression for a level, over integers: for a level above 5, ceil((level - 5) / 5) is (level - 1) / 5.</summary>
    public static int FromLevel(int level)
    {
        if (level <= 5)
            return 0;
        var tier = (level - 1) / 5;
        return tier > Max ? Max : tier;
    }

    public static int Of(BasicCharacterObject? character)
    {
        if (character == null)
            return 0;
        return character.IsHero ? Max : FromLevel(character.Level);
    }
}
