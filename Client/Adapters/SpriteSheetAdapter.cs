using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using TAOM.Adapters;

namespace TAOM.Client.Adapters;

/// <summary>
/// <see cref="ISpriteSheetAdapter"/> over the engine's own one-sheet loading (v1.5.7 <c>SpriteCategory.PartialLoadAtIndex</c>).
/// A picture's sheet is read from <c>SpriteData.SpriteParts</c>: after an engine resource refresh, a category that was not
/// loaded keeps its old part list.
/// </summary>
internal sealed class SpriteSheetAdapter : ISpriteSheetAdapter
{
    public int SheetCount(string category) => Find(category)?.SpriteSheetCount ?? 0;

    public int SheetOf(string category, string spriteName) => SheetOf(UIResourceManager.SpriteData, category, spriteName);

    public IReadOnlyList<int> KeepOnly(string category, IReadOnlyCollection<int> sheets) =>
        Find(category) is { } found
            ? KeepOnly(found, sheets, UIResourceManager.ResourceContext, UIResourceManager.ResourceDepot)
            : Array.Empty<int>();

    internal static int SheetOf(SpriteData? data, string category, string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
            return 0;
        SpritePart? part = null;
        data?.SpriteParts.TryGetValue(spriteName, out part);
        return part?.Category?.Name == category ? part.SheetID : 0;
    }

    /// <summary>With no sheet to keep, the category goes back to "not loaded", so a full load by other code still works.</summary>
    internal static int[] KeepOnly(SpriteCategory category, IReadOnlyCollection<int> sheets, ITwoDimensionResourceContext context, ResourceDepot depot)
    {
        if (sheets.Count == 0)
        {
            category.ReleasePartialLoad();
            return LoadedSheets(category);
        }

        category.InitializePartialLoad();
        for (var sheet = 1; sheet <= category.SpriteSheetCount; sheet++)
        {
            if (!sheets.Contains(sheet))
                category.PartialUnloadAtIndex(sheet);
        }
        foreach (var sheet in sheets)
            category.PartialLoadAtIndex(context, depot, sheet);
        return LoadedSheets(category);
    }

    private static int[] LoadedSheets(SpriteCategory category)
    {
        var spriteSheets = category.SpriteSheets;
        if (spriteSheets == null || spriteSheets.Count == 0)
            return Array.Empty<int>();

        var loaded = new List<int>(spriteSheets.Count);
        for (var i = 0; i < spriteSheets.Count; i++)
        {
            if (spriteSheets[i] != null)
                loaded.Add(i + 1);
        }
        return loaded.ToArray();
    }

    private static SpriteCategory? Find(string category)
    {
        SpriteCategory? found = null;
        UIResourceManager.SpriteData?.SpriteCategories.TryGetValue(category, out found);
        return found;
    }
}
