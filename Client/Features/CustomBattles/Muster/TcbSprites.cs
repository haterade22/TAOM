using System;
using System.Collections.Generic;
using System.IO;
using TAOM.Features.CustomBattles.Muster;
using TAOM.Features.FactionMap.Widgets;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.TwoDimension;

namespace TAOM.Client.Features.CustomBattles.Muster;

/// <summary>
/// The muster screen's own resources. Its chrome is TAOM's shared front-end art (ec_*, cc_*, fs_*, mm_*), registered
/// and held by FrontEndMovieService for as long as the TaomCustomBattle movie lives, and its fonts are the resident
/// FS_CinzelWide and FS_Garamond. What stays here: the map previews, GUI/CustomBattleMuster/Maps/&lt;scene id&gt;.png,
/// held through <see cref="RuntimeSpriteFactory"/> while the strip or the main preview names it, so at most the strip stays in memory
/// until the screen closes.
/// </summary>
internal static class TcbSprites
{
    /// <summary>A map without a preview shows the encyclopedia's landscape stone, one of the images the movie holds.</summary>
    internal const string NoMap = "ec_stone_landscape";

    private static readonly TcbVisibleMapTracker<Sprite> Visible = new TcbVisibleMapTracker<Sprite>();
    private static string _root = "";

    internal static string MapDirectory => Path.Combine(_root, "GUI", "CustomBattleMuster", "Maps");

    private static string? MapFile(string? sceneId) => sceneId == null ? null : Path.Combine(MapDirectory, sceneId + ".png");

    private static string SpriteName(string sceneId) => "tcb_map_" + sceneId;

    internal static bool HasMapPreview(string? sceneId) => sceneId != null && File.Exists(MapFile(sceneId));

    /// <summary>Holds the preview of every named scene that has a file and registers its sprite.</summary>
    internal static void AcquireVisible(IEnumerable<string> sceneIds)
    {
        var data = UIResourceManager.SpriteData;
        if (data == null) return;
        Visible.AcquireVisible(sceneIds, sceneId =>
        {
            var file = MapFile(sceneId);
            if (file == null || !File.Exists(file)) return null;
            var name = SpriteName(sceneId);
            try
            {
                var sprite = RuntimeSpriteFactory.Acquire(file);
                if (sprite == null) return null;
                data.Sprites[name] = sprite;
                return sprite;
            }
            catch (Exception e) { CustomBattleMuster.Log("map preview " + sceneId + ": " + e.Message); return null; }
        });
    }

    /// <summary>Releases the previews of the scenes that the strip and the main preview no longer name.</summary>
    internal static void ReleaseHidden(IEnumerable<string> sceneIds)
    {
        Visible.ReleaseHidden(sceneIds, ReleaseScene);
    }

    /// <summary>Releases every preview when the muster screen closes.</summary>
    internal static void ReleaseAllVisible()
    {
        Visible.ReleaseAll(ReleaseScene);
    }

    /// <summary>The sprite name of a held map preview, else <see cref="NoMap"/>.</summary>
    internal static string MapSprite(string? sceneId)
    {
        if (string.IsNullOrEmpty(sceneId)) return NoMap;
        var data = UIResourceManager.SpriteData;
        if (data == null) return NoMap;
        if (!Visible.TryGet(sceneId!, out var sprite) || sprite == null) return NoMap;
        var name = SpriteName(sceneId!);
        data.Sprites[name] = sprite;
        return name;
    }

    /// <summary>Records the module root for the map previews. The screen's brush file is not read here: the engine
    /// binds a brush's font and sprites once, when the file is parsed, so FrontEndSpriteService reads it again inside
    /// the movie's acquire, after the resident fonts and the held images are registered (it is the brush
    /// file of the CustomBattle group), and again after an engine resource refresh.</summary>
    internal static void Prepare(string moduleRoot) => _root = moduleRoot;

    /// <summary>The name goes first: nothing finds a sprite whose picture is gone.</summary>
    private static void ReleaseScene(string sceneId)
    {
        UIResourceManager.SpriteData?.Sprites?.Remove(SpriteName(sceneId));
        RuntimeSpriteFactory.Release(MapFile(sceneId));
    }
}

/// <summary>Tracks the scenes currently displayed by the muster Battlefield tab so acquire precedes release.</summary>
internal sealed class TcbVisibleMapTracker<TSprite> where TSprite : class
{
    private readonly Dictionary<string, TSprite> _held = new Dictionary<string, TSprite>(StringComparer.Ordinal);

    internal int Count => _held.Count;

    internal bool TryGet(string sceneId, out TSprite? sprite) => _held.TryGetValue(sceneId, out sprite);

    internal void AcquireVisible(IEnumerable<string> sceneIds, Func<string, TSprite?> acquire)
    {
        foreach (var sceneId in sceneIds)
        {
            if (string.IsNullOrEmpty(sceneId) || _held.ContainsKey(sceneId))
                continue;
            var sprite = acquire(sceneId);
            if (sprite != null)
                _held[sceneId] = sprite;
        }
    }

    internal void ReleaseHidden(IEnumerable<string> sceneIds, Action<string> release)
    {
        var keep = new HashSet<string>(sceneIds, StringComparer.Ordinal);
        List<string>? drop = null;
        foreach (var key in _held.Keys)
        {
            if (!keep.Contains(key))
                (drop ??= new List<string>()).Add(key);
        }
        if (drop == null) return;
        foreach (var key in drop)
        {
            _held.Remove(key);
            release(key);
        }
    }

    internal void ReleaseAll(Action<string> release)
    {
        var keys = new List<string>(_held.Keys);
        _held.Clear();
        foreach (var key in keys)
            release(key);
    }
}
