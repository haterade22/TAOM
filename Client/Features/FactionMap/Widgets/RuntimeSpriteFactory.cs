using System;
using System.Collections.Generic;
using System.IO;
using EngineTexture = TaleWorlds.Engine.Texture;
using TwoDimTexture = TaleWorlds.TwoDimension.Texture;

namespace TAOM.Features.FactionMap.Widgets;

/// <summary>
/// The one way a picture file becomes a Gauntlet <see cref="RuntimeSprite"/> for the faction map and the Custom Battle
/// previews. Everyone who shows a file holds it (<see cref="Acquire"/>) and gives it back (<see cref="Release"/>); the
/// last one back frees its video memory. The engine keeps the empty texture object and fills it again at the next load
/// of the same file (docs/features/gui-sprite-system.md). Paths, existence checks and log lines stay with the callers.
/// </summary>
internal static class RuntimeSpriteFactory
{
    private sealed class LeasedTexture
    {
        internal LeasedTexture(RuntimeSprite sprite, EngineTexture texture)
        {
            Sprite = sprite;
            Texture = texture;
        }

        internal RuntimeSprite Sprite { get; }
        internal EngineTexture Texture { get; }
    }

    private static readonly TextureLeaseStore<LeasedTexture> Pool = new TextureLeaseStore<LeasedTexture>();

    private static RuntimeSprite FromEngineTexture(EngineTexture engineTexture)
    {
        var twoDimTexture = new TwoDimTexture(new TaleWorlds.Engine.GauntletUI.EngineTexture(engineTexture));
        return new RuntimeSprite(twoDimTexture, twoDimTexture.Width, twoDimTexture.Height);
    }

    internal static RuntimeSprite? Acquire(string filePath)
    {
        if (string.IsNullOrEmpty(filePath))
            return null;
        var entry = Pool.Acquire(filePath, path =>
        {
            string fileName = Path.GetFileName(path);
            string? folder = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(folder))
                return null;
            EngineTexture? engineTex = EngineTexture.LoadTextureFromPath(fileName, folder);
            if (engineTex == null)
                return null;
            return new LeasedTexture(FromEngineTexture(engineTex), engineTex);
        });
        return entry?.Sprite;
    }

    internal static void Release(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
            return;
        Pool.Release(filePath!, entry =>
        {
            if (!entry.Texture.IsReleased)
                entry.Texture.ReleaseImmediately();
        });
    }
}

/// <summary>Ref-counted texture lease store keyed by canonical file path; releases only when the last lease drops.</summary>
internal sealed class TextureLeaseStore<TEntry> where TEntry : class
{
    private sealed class Slot
    {
        internal Slot(TEntry entry) { Entry = entry; }
        internal TEntry Entry { get; }
        internal int Users;
    }

    private readonly Dictionary<string, Slot> _slots = new Dictionary<string, Slot>(StringComparer.OrdinalIgnoreCase);

    internal int Count => _slots.Count;

    internal TEntry? Acquire(string filePath, Func<string, TEntry?> load)
    {
        var key = Path.GetFullPath(filePath);
        if (!_slots.TryGetValue(key, out var slot))
        {
            var loaded = load(key);
            if (loaded == null)
                return null;
            slot = new Slot(loaded);
            _slots.Add(key, slot);
        }
        slot.Users++;
        return slot.Entry;
    }

    internal void Release(string filePath, Action<TEntry> release)
    {
        var key = Path.GetFullPath(filePath);
        if (!_slots.TryGetValue(key, out var slot))
            return;
        slot.Users--;
        if (slot.Users > 0)
            return;
        _slots.Remove(key);
        release(slot.Entry);
    }
}
