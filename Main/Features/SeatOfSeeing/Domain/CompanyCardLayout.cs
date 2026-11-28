using System;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>The size of a card from the page width and the interface scale, and the room the strip takes at the bottom. All sizes are unscaled.</summary>
internal static class CompanyCardLayout
{
    internal const float NominalWidth = 110f;
    internal const float NominalHeight = 150f;
    internal const float MinWidth = 64f;
    internal const float Gap = 4f;
    internal const float SideMargin = 24f;

    /// <summary>The strip's distance from the bottom edge.</summary>
    internal const float StripMargin = 12f;

    /// <summary>Clear space above the strip, so what sits over it does not touch it.</summary>
    internal const float TopClearance = 8f;

    /// <summary>The card's width and height for <paramref name="count"/> cards: nominal, narrowed to fit the page, never under <see cref="MinWidth"/>.</summary>
    internal static (float Width, float Height) Size(float pageWidthPixels, float scale, int count)
    {
        var s = !float.IsNaN(scale) && !float.IsInfinity(scale) && scale > 0f ? scale : 1f;
        var width = NominalWidth;
        if (count > 0 && !float.IsNaN(pageWidthPixels) && !float.IsInfinity(pageWidthPixels))
        {
            var usable = pageWidthPixels / s - 2f * SideMargin;
            var fit = (usable - Gap * (count - 1)) / count;
            width = Math.Max(MinWidth, Math.Min(NominalWidth, fit));
        }

        return (width, width * NominalHeight / NominalWidth);
    }

    /// <summary>The dark bar over the portrait that holds the count and the strength bar.</summary>
    internal const float TopBarHeight = 16f;

    /// <summary>The row under the portrait that holds the role, the morale and the tier.</summary>
    internal const float BottomRowHeight = 28f;

    /// <summary>The portrait's height: what the card leaves between its top bar and its bottom row.</summary>
    internal static float PortraitHeight(float cardHeight) => Math.Max(0f, cardHeight - TopBarHeight - BottomRowHeight);

    /// <summary>The width over height of a character thumbnail, as the vanilla troop pictures use it (100 by 67).</summary>
    internal const float PortraitAspect = 1.5f;

    /// <summary>The portrait's width: the card's, or wider when the thumbnail at the portrait's height is wider, so it fills the card and is cropped at the sides.</summary>
    internal static float PortraitWidth(float cardWidth, float portraitHeight) => Math.Max(cardWidth, portraitHeight * PortraitAspect);

    /// <summary>The height of bottom space the strip takes while it shows.</summary>
    internal static float BottomReserve(float cardHeight, bool shown) => shown ? StripMargin + cardHeight + TopClearance : 0f;
}
