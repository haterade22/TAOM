using System;
using System.Collections.Generic;

namespace TAOM.Adapters;

/// <summary>No sprite sheets: a dedicated server, or a client where TAOM.Client did not load.</summary>
public sealed class NullSpriteSheetAdapter : ISpriteSheetAdapter
{
    public int SheetCount(string category) => 0;

    public int SheetOf(string category, string spriteName) => 0;

    public IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets) => Array.Empty<int>();
}
