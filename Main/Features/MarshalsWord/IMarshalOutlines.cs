namespace TAOM.Features.MarshalsWord;

/// <summary>The outlines as the session drives them (build-spec 8.2), so a session test fakes them without an <c>Agent</c>.</summary>
internal interface IMarshalOutlines
{
    int PaintedCount { get; }

    /// <summary>One pass at most every quarter second. <paramref name="show"/> is Marshal's Word's own outlines; <paramref name="hover"/> adds the enemy company under the cursor where no other outline sits.</summary>
    void Pass(double now, bool show, bool hover = false);

    void ClearAll();

    void Drop();
}
