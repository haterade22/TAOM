using System.Collections.Generic;

namespace TAOM.Adapters;

/// <summary>The engine's sprite sheets, one by one (#1712). Sheets are numbered from 1.</summary>
public interface ISpriteSheetAdapter
{
    /// <summary>How many sheets the category has; 0 when the engine does not know it.</summary>
    int SheetCount(string category);

    /// <summary>The sheet that holds this picture; 0 when the category has no such picture.</summary>
    int SheetOf(string category, string spriteName);

    /// <summary>Loads these sheets of the category, frees all its others, and returns the sheets the engine actually holds.</summary>
    IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets);
}
