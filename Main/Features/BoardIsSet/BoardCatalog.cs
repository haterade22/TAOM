using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// The fields and the kingdoms of <c>board_is_set/board.json</c>, read once. The kingdoms are listed there because the main menu asks for one before any game, and so any culture,
/// is loaded. A row that names nothing of its own is left out with one warning; a file that cannot be read gives an empty catalog, which hides the mode.
/// </summary>
internal sealed class BoardCatalog
{
    internal const float DefaultReach = 120f;
    private const float MaxReach = 400f;

    private readonly Lazy<(IReadOnlyList<BoardMap> Maps, IReadOnlyList<BoardChoice> Kingdoms)> _content;

    public BoardCatalog(IPathService paths, IModLogger logger) =>
        _content = new Lazy<(IReadOnlyList<BoardMap>, IReadOnlyList<BoardChoice>)>(() => Load(Path.Combine(paths.ModuleDataPath, "board_is_set", "board.json"), logger));

    public IReadOnlyList<BoardMap> Maps => _content.Value.Maps;

    /// <summary>The cultures a side can be, with their names as raw <c>{=KEY}English</c> text.</summary>
    public IReadOnlyList<BoardChoice> Kingdoms => _content.Value.Kingdoms;

    public bool HasContent => Maps.Count > 0 && Kingdoms.Count > 0;

    public BoardMap? FindMap(string scene) => Maps.FirstOrDefault(m => m.Scene == scene);

    internal static (IReadOnlyList<BoardMap> Maps, IReadOnlyList<BoardChoice> Kingdoms) Parse(string json, Action<string> warn)
    {
        var root = JToken.Parse(json) as JObject;
        var maps = Rows(root, "maps", "scene", warn).Select(r => new BoardMap(r.Id, r.Name, ReachOf(r.Row["reach"], r.Id, warn), TurnedOf(r.Row["turned"], r.Id, warn))).ToList();
        return (maps, Rows(root, "kingdoms", "culture", warn).Select(r => new BoardChoice(r.Id, r.Name)).ToList());
    }

    private static IReadOnlyList<(string Id, string Name, JObject Row)> Rows(JObject? root, string list, string idKey, Action<string> warn)
    {
        var rows = new List<(string Id, string Name, JObject Row)>();
        if (root?[list] is not JArray array)
        {
            warn($"board.json has no list '{list}'");
            return rows;
        }

        foreach (var token in array)
        {
            var row = token as JObject;
            var id = TextOf(row, idKey);
            if (row == null || id == null || rows.Any(r => r.Id == id))
                warn($"a row of '{list}' has no {idKey} of its own and is left out: {token.ToString(Formatting.None)}");
            else
                rows.Add((id, TextOf(row, "name") ?? id, row));
        }

        return rows;
    }

    private static string? TextOf(JObject? row, string key) =>
        row?[key] is { Type: JTokenType.String } token && !string.IsNullOrWhiteSpace((string?)token) ? (string?)token : null;

    private static float ReachOf(JToken? token, string scene, Action<string> warn)
    {
        if (token == null)
            return DefaultReach;
        if (token.Type is JTokenType.Integer or JTokenType.Float)
        {
            var reach = (float)token;
            if (reach >= 0f && reach <= MaxReach)
                return reach;
        }

        warn($"the reach of '{scene}' is not a number from 0 to {MaxReach:F0}; {DefaultReach:F0} is used");
        return DefaultReach;
    }

    private static bool TurnedOf(JToken? token, string scene, Action<string> warn)
    {
        if (token == null)
            return false;
        if (token.Type == JTokenType.Boolean)
            return (bool)token;

        warn($"'turned' of '{scene}' is not true or false; false is used");
        return false;
    }

    private static (IReadOnlyList<BoardMap>, IReadOnlyList<BoardChoice>) Load(string path, IModLogger logger)
    {
        try
        {
            return Parse(File.ReadAllText(path), m => logger.LogWarning("[BoardIsSet] " + m));
        }
        catch (Exception ex)
        {
            logger.LogError($"[BoardIsSet] {path} could not be read ({ex.GetType().Name}: {ex.Message}); the mode is hidden");
            return (Array.Empty<BoardMap>(), Array.Empty<BoardChoice>());
        }
    }
}
