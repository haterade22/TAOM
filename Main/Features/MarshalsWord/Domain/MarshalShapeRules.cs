namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>The arrangements the keep-the-shape rule tells apart: a width that means a size (Column, Circle, Square, Skein) or a stretch (Line).</summary>
public enum ArrayShape { Line, Column, Circle, Square, Skein }

/// <summary>
/// Keep the shape (docs/features/marshals-word.md): which companies keep their own width on a dragged line, and when one company alone
/// is laid out by the solver instead of vanilla. Pure rules, no engine types.
/// </summary>
internal static class MarshalShapeRules
{
    /// <summary>A column keeps its width always (a custom width unlike its own walks as a transposed line and re-forms a column on arrival, FormOrder.cs:89-93, Formation.cs:2586-2588); the other shapes only with the setting on; a line never.</summary>
    internal static bool KeepsWidth(ArrayShape shape, bool keepShape) => shape switch
    {
        ArrayShape.Column => true,
        ArrayShape.Circle or ArrayShape.Square or ArrayShape.Skein => keepShape,
        _ => false,
    };

    /// <summary>One company alone goes to the solver only with the setting on, in a shaped arrangement, on a long line. A short line is a click, and vanilla already keeps the width.</summary>
    internal static bool TakesOne(ArrayShape shape, bool keepShape, bool isLineShort) =>
        keepShape && shape != ArrayShape.Line && !isLineShort;

    /// <summary>The company alone can only be taken in a shaped arrangement with the setting on; checked before the solver runs, so a line company costs no solve per preview frame.</summary>
    internal static bool MayTakeOne(ArrayShape shape, bool keepShape) => TakesOne(shape, keepShape, isLineShort: false);

    internal static bool LeavesDragToVanilla(ArrayKind kind, int companies) =>
        kind == ArrayKind.Drag && companies >= 2;

    /// <summary>
    /// Metres added to a kept circle's width. The width goes in as (FlankWidth + Interval) / PI and comes out through PI * width, the clamp and
    /// GetFileCountFromWidth's truncation (CircularFormation.cs:15-18, 215-225; LineFormation.cs:198); in float32 that round trip can land a hair under
    /// a whole file and lose one per drag. 1 cm adds about 3 cm of flank width, far under one file spacing (over 0.4 m), so the count never gains one.
    /// </summary>
    internal const float CircleWidthNudge = 0.01f;

    internal const float WidthMatchTolerance = 0.05f;

    /// <summary>The width to hand the engine for a kept shape: a circle's own width nudged up by <see cref="CircleWidthNudge"/>, any other shape's unchanged.</summary>
    internal static float WidthToSet(ArrayShape shape, float width) => shape == ArrayShape.Circle ? width + CircleWidthNudge : width;

    internal static bool WidthKept(float widthBefore, float widthAsked) =>
        !float.IsNaN(widthBefore) && !float.IsInfinity(widthBefore) && widthBefore > 0f
        && !float.IsNaN(widthAsked) && !float.IsInfinity(widthAsked)
        && System.Math.Abs(widthAsked - widthBefore) <= WidthMatchTolerance;
}
