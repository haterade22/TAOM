namespace TAOM.Features.BoardIsSet;

/// <summary>One answer of a question at the main menu. The label is a raw <c>{=KEY}English</c> text.</summary>
internal sealed record BoardChoice(string Id, string Label);
