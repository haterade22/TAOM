namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>When the enemy company under the cursor wears the hover outline (docs/features/hover-enemy-outline.md).</summary>
internal static class HoverOutlineRule
{
    /// <summary>The setting is on, at least one company of the player's is selected, and the cursor is over an enemy soldier.</summary>
    internal static bool Applies(bool enabled, int selectedCount, bool enemyUnderCursor) =>
        enabled && selectedCount > 0 && enemyUnderCursor;

    internal static bool Show(bool setting, bool pointerOverUi) => setting && !pointerOverUi;
}
