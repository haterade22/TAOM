using System;

namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>What a click on one of Marshal's Word's panel entries asks for (build-spec 10): the same three presses the keys store.</summary>
internal enum PanelAction
{
    Fire,
    Word,
    Hold,
}

/// <summary>Where Marshal's Word's panel set goes in the base game's list of sets (build-spec 10).</summary>
internal static class MarshalPanelRules
{
    /// <summary><c>BannerlordConfig.OrderLayoutType</c> of the legacy layout: <c>DefaultVisualOrderProvider.GetOrders</c> builds the legacy sets when it is 1.</summary>
    internal const int LegacyLayout = 1;

    /// <summary>The index the new set goes at: before the legacy layout's trailing Return, which keeps F9 (GauntletOrderUIHandler.cs:489), and last in every other list.</summary>
    internal static int SetIndex(int layoutType, int setCount, bool lastIsReturn) =>
        layoutType == LegacyLayout && lastIsReturn && setCount > 0 ? setCount - 1 : Math.Max(0, setCount);

    /// <summary>
    /// How far, in pixels, a set's column of entries moves so that it ends above the bottom margin of the page. Vanilla's order bar anchors the column to the top of its
    /// set's row (OrderSetBar.xml:15-16), so the set added last, the tenth row of the default layout, put a four-entry column below the screen. Zero when the column fits,
    /// when the page or the column has no size yet, and when it is already above the top margin; never more than the room between the top margin and the column.
    /// </summary>
    internal static float ColumnShift(float top, float height, float pageHeight, float margin) =>
        ColumnShift(top, height, pageHeight, margin, margin);

    internal static float ColumnShift(float top, float height, float pageHeight, float topMargin, float bottomMargin)
    {
        if (!(pageHeight > 0f) || !(height > 0f) || float.IsNaN(top))
            return 0f;
        var overflow = top + height - (pageHeight - bottomMargin);
        var room = top - topMargin;
        return overflow > 0f && room > 0f ? -Math.Min(overflow, room) : 0f;
    }
}
