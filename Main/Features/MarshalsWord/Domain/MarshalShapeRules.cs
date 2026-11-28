namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>The arrangements the keep-the-shape rule tells apart: a width that means a size (Column, Circle, Square, Skein) or a stretch (Line).</summary>
public enum ArrayShape { Line, Column, Circle, Square, Skein }

/// <summary>
/// Keep the shape (docs/features/marshals-word.md): which companies keep their own width on a dragged line, and when one company alone
/// is laid out by the solver instead of vanilla. Pure rules, no engine types.
/// </summary>
internal static class MarshalShapeRules
{
    /// <summary>A column keeps its width always (a custom width unlike its own transposes it into a line); the other shapes only with the setting on; a line never.</summary>
    internal static bool KeepsWidth(ArrayShape shape, bool keepShape) => shape switch
    {
        ArrayShape.Column => true,
        ArrayShape.Circle or ArrayShape.Square or ArrayShape.Skein => keepShape,
        _ => false,
    };

    /// <summary>One company alone goes to the solver only with the setting on, in a shaped arrangement, on a long line. A short line is a click, and vanilla already keeps the width.</summary>
    internal static bool TakesOne(ArrayShape shape, bool keepShape, bool isLineShort) =>
        keepShape && shape != ArrayShape.Line && !isLineShort;
}
