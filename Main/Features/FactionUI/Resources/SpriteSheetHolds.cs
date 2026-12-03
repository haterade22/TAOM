using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.FactionUI.Resources;

/// <summary>
/// Keeps a sprite sheet in memory only while a screen draws from it (#1712). Each screen holds the sheets it needs;
/// a sheet goes when its last holder lets go. A failure costs the pictures, never the screen.
/// </summary>
public sealed class SpriteSheetHolds
{
    /// <summary>The pictures of vanilla's loading screens.</summary>
    public const string LoadingPictures = "ui_loading";

    /// <summary>TAOM's banner icons: the banner editors, and the career sigil on the battle HUD.</summary>
    public const string BannerIcons = "ui_taom_bannericons";

    /// <summary>Outcome check id for banner-icon sheet changes and failures (#1712).</summary>
    public const string BannerIconsCheckId = "taom.sprite-sheets.banner-icons";

    /// <summary>Outcome check id for loading-picture sheet changes and failures (#1712).</summary>
    public const string LoadingPicturesCheckId = "taom.sprite-sheets.loading-pictures";

    private static readonly int[] None = Array.Empty<int>();

    private readonly ISpriteSheetAdapter _adapter;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;
    private readonly Dictionary<string, Dictionary<object, int[]>> _holders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int[]> _kept = new(StringComparer.Ordinal);
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);

    public SpriteSheetHolds(ISpriteSheetAdapter adapter, IModLogger logger, IOutcomeLog outcomes)
    {
        _adapter = adapter;
        _logger = logger;
        _outcomes = outcomes;
    }

    /// <summary>The holder needs every sheet of the category.</summary>
    public void HoldAll(object holder, string category) =>
        Hold(holder, category, () => Enumerable.Range(1, _adapter.SheetCount(category)).ToArray());

    /// <summary>The holder needs the sheet of this one picture, in place of what it held; none when the category has no such picture.</summary>
    public void HoldSheetOf(object holder, string category, string? spriteName) =>
        Hold(holder, category, () =>
        {
            var sheet = string.IsNullOrEmpty(spriteName) ? 0 : _adapter.SheetOf(category, spriteName!);
            return sheet > 0 ? new[] { sheet } : None;
        });

    public void Release(object holder, string category) => Hold(holder, category, () => None);

    /// <summary>Drops every banner-icon holder and keeps no banner-icon sheet when a game ends without screen finalizers. Its check line
    /// says <c>by=game-end</c>, so that it never counts as a screen that let go.</summary>
    public void OnGameEnd()
    {
        try
        {
            var hadHolders = _holders.TryGetValue(BannerIcons, out var holders) && holders.Count > 0;
            _holders.Remove(BannerIcons);
            var hadKept = _kept.TryGetValue(BannerIcons, out var kept) && kept.Length > 0;
            if (hadHolders || hadKept)
                Keep(BannerIcons, None, " by=game-end");
        }
        catch (Exception ex)
        {
            ReportException(BannerIcons, ex);
        }
    }

    private void Hold(object holder, string category, Func<int[]> needed)
    {
        try
        {
            if (!_holders.TryGetValue(category, out var holders))
                _holders[category] = holders = new Dictionary<object, int[]>();
            var sheets = needed();
            if (sheets.Length == 0)
                holders.Remove(holder);
            else
                holders[holder] = sheets;
            Keep(category, holders.Values.SelectMany(s => s).Distinct().OrderBy(s => s).ToArray());
        }
        catch (Exception ex)
        {
            ReportException(category, ex);
        }
    }

    private void Keep(string category, int[] requested, string reason = "")
    {
        var clock = Stopwatch.StartNew();
        var loaded = Normalize(_adapter.KeepOnly(category, requested));
        var before = _kept.TryGetValue(category, out var kept) ? kept : None;
        var changed = !before.SequenceEqual(loaded);
        if (changed)
        {
            _kept[category] = loaded;
            _logger.LogInfo($"[FactionUI] sprite sheets of {category} in memory: {Names(before)} -> {Names(loaded)}, {clock.ElapsedMilliseconds} ms");
        }

        var missing = requested.Where(s => !loaded.Contains(s)).ToArray();
        var checkId = CheckIdFor(category);
        if (missing.Length > 0)
        {
            WarnOnce(category, $"missing sheets {Names(missing)} (loaded {Names(loaded)})");
            if (checkId != null)
                _outcomes.Fail(checkId, "missing:" + Names(missing), $"reason=missing-sheets wanted={Names(requested)} loaded={Names(loaded)}");
            return;
        }

        if (changed && checkId != null)
            _outcomes.Pass(checkId, $"{Names(before)}->{Names(loaded)}{reason}", $"from={Names(before)} to={Names(loaded)}{reason}");
    }

    private void ReportException(string category, Exception ex)
    {
        WarnOnce(category, $"{ex.GetType().Name}: {ex.Message}");
        if (CheckIdFor(category) is { } checkId)
            _outcomes.Fail(checkId, "error:" + ex.GetType().Name, $"reason={ex.GetType().Name}");
    }

    private void WarnOnce(string category, string detail)
    {
        if (!_reported.Add(category))
            return;
        _logger.LogWarning($"[FactionUI] sprite sheets of {category} failed, its pictures can be missing: {detail}");
    }

    private static string? CheckIdFor(string category) => category switch
    {
        BannerIcons => BannerIconsCheckId,
        LoadingPictures => LoadingPicturesCheckId,
        _ => null,
    };

    private static int[] Normalize(IReadOnlyList<int>? sheets) =>
        sheets == null || sheets.Count == 0 ? None : sheets.Where(s => s > 0).Distinct().OrderBy(s => s).ToArray();

    private static string Names(int[] sheets) => sheets.Length == 0 ? "none" : string.Join("+", sheets);
}
