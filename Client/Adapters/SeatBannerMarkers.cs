using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;
using TAOM.Adapters;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// The Seat's company standards (docs/features/seat-of-seeing.md, "Company standards"): one hanging standard over each company with troops, on every
/// team, while the view is in the Seat. The rules are <see cref="SeatBannerRules"/>; this class reads the mission and writes the view models of
/// <c>SeatCompanyStandards.xml</c>. Built by <c>SeatBannersView</c> once per mission and ticked once per real frame on the main thread.
/// </summary>
internal sealed class SeatBannerMarkers
{
    internal const string PrefabName = "SeatCompanyStandards";

    /// <summary>Under the order panel's layer (MissionGauntletSingleplayerOrderUIHandler: ViewOrderPriority = 14) and the Seat's cursor layer (30).</summary>
    internal const int LayerOrder = 13;

    /// <summary>The point vanilla's marker hangs on: the company's median ground position, 3 m up (MissionGauntletFormationMarker._heightOffset).</summary>
    private const float HeightOffset = 3f;

    /// <summary>The sigil source changes only when a captain falls or a company is re-formed, so it is re-read once a second, not every frame.</summary>
    private const float SigilRereadSeconds = 1f;

    private readonly MissionScreen _screen;
    private readonly Mission _mission;
    private readonly Action<string> _logError;
    private readonly Dictionary<Formation, SeatBannerVM> _byFormation = new();
    private readonly Dictionary<string, BannerImageIdentifierVM> _sigils = new(StringComparer.Ordinal);
    private SeatBannersVM? _vm;
    private GauntletLayer? _layer;
    private GauntletMovieIdentifier? _movie;
    private bool _failed;
    private int _stamp;
    private float _sinceSigils;

    internal SeatBannerMarkers(MissionScreen screen, Mission mission, Action<string> logError)
    {
        _screen = screen;
        _mission = mission;
        _logError = logError;
    }

    /// <summary>Shows and places the standards while the view is in the Seat; hides them otherwise.</summary>
    internal void Tick(float dt)
    {
        if (!SeatPresence.IsSeated || _failed || (_layer == null && !Build()))
        {
            Hide();
            return;
        }

        var vm = _vm!;
        var camera = _screen.CombatCamera;
        if (camera == null)
        {
            Hide();
            return;
        }

        _stamp++;
        _sinceSigils = SeatBannerRules.AdvanceSigilClock(_sinceSigils, dt, SigilRereadSeconds, out var reread);

        var width = Screen.RealScreenResolutionWidth * ScreenManager.UsableArea.x;
        var height = Screen.RealScreenResolutionHeight * ScreenManager.UsableArea.y;
        var selected = _mission.PlayerTeam?.PlayerOrderController?.SelectedFormations;
        var teams = _mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var team = teams[t];
            var formations = team.FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                var formation = formations[i];
                if (formation.CountOfUnits <= 0)
                    continue;

                var isNew = !_byFormation.TryGetValue(formation, out var item);
                if (isNew)
                {
                    item = new SeatBannerVM { Formation = formation };
                    _byFormation.Add(formation, item);
                    vm.Items.Add(item);
                }

                item!.Stamp = _stamp;
                if (isNew || reread)
                    item.Sigil = SigilFor(SigilOf(formation));
                item.Count = formation.CountOfUnits;
                item.Glyph = SeatBannerRules.Glyph((int)formation.RepresentativeClass);
                var side = SeatBannerRules.Side(team.IsPlayerTeam, team.IsPlayerAlly);
                item.Band = Color.FromUint(SeatBannerRules.Band(side, selected != null && selected.Contains(formation)));
                Place(item, formation, camera, width, height);
            }
        }

        Sweep(vm);
        vm.IsShown = true;
        SeatBannerPresence.Set(true);
    }

    /// <summary>
    /// Ends the standards for the mission: the flag drops, the standards hide, the view models are finalized. Safe to repeat. The layer stays on
    /// the screen, which finalizes its layers itself at teardown.
    /// </summary>
    internal void Finish()
    {
        _failed = true;
        SeatBannerPresence.Set(false);
        var layer = _layer;
        var movie = _movie;
        var vm = _vm;
        _layer = null;
        _movie = null;
        _vm = null;
        _byFormation.Clear();
        try
        {
            if (vm != null)
            {
                vm.IsShown = false;
                vm.Items.Clear();
            }

            if (layer != null && movie != null && !layer.IsFinalized)
                layer.ReleaseMovie(movie);
        }
        catch (Exception ex)
        {
            _logError($"[SeatOfSeeing][Standards] the company standards could not release their movie: {ex.Message}");
        }

        foreach (var sigil in _sigils.Values)
            sigil.OnFinalize();
        _sigils.Clear();
        vm?.OnFinalize();
    }

    private void Hide()
    {
        SeatBannerPresence.Set(false);
        if (_vm is { IsShown: true } vm)
            vm.IsShown = false;
    }

    private static void Place(SeatBannerVM item, Formation formation, Camera camera, float width, float height)
    {
        var median = formation.CachedMedianPosition;
        if (!median.IsValid)
        {
            item.IsVisible = false;
            return;
        }

        float x = 0f, y = 0f, w = 0f;
        MBWindowManager.WorldToScreenInsideUsableArea(camera, median.GetGroundVec3() + new Vec3(0f, 0f, HeightOffset), ref x, ref y, ref w);
        if (!SeatBannerRules.Place(x, y, w, width, height, out var offsetX, out var offsetY))
        {
            item.IsVisible = false;
            return;
        }

        item.OffsetX = offsetX;
        item.OffsetY = offsetY;
        item.IsVisible = true;
    }

    /// <summary>Drops the standards of companies that emptied or left the mission, from the end so the indices hold.</summary>
    private void Sweep(SeatBannersVM vm)
    {
        for (var i = vm.Items.Count - 1; i >= 0; i--)
        {
            var item = vm.Items[i];
            if (item.Stamp == _stamp)
                continue;
            vm.Items.RemoveAt(i);
            if (item.Formation != null)
                _byFormation.Remove(item.Formation);
        }
    }

    /// <summary>
    /// The captain's, the first soldier's own banner (PartyAgentOrigin.Banner: the party leader's clan banner; CustomBattleAgentOrigin.Banner: the
    /// side's), the team's, the first soldier's culture's. A getter that throws on a half-built agent leaves the sources empty.
    /// </summary>
    private static string? SigilOf(Formation formation)
    {
        var captain = TryRead(() => formation.Captain?.Origin?.Banner?.BannerCode);
        var first = TryRead(() => formation.GetFirstUnit());
        var company = TryRead(() => first?.Origin?.Banner?.BannerCode);
        var team = TryRead(() => formation.Team?.Banner?.BannerCode);
        var culture = TryRead(() => CharacterCulture.Of(first?.Character)?.Banner?.BannerCode);
        return SeatBannerRules.Sigil(captain, company, team, culture);
    }

    internal static T? TryRead<T>(Func<T?> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            /* swallow-ok: a sigil source that throws is treated as empty; the next source or the plain standard stands */
            return null;
        }
    }

    /// <summary>One image view model per banner code for the mission; the texture behind it is the engine's thumbnail cache, keyed by the code.</summary>
    private BannerImageIdentifierVM? SigilFor(string? code)
    {
        if (code == null)
            return null;
        if (!_sigils.TryGetValue(code, out var sigil))
        {
            sigil = new BannerImageIdentifierVM(new Banner(code));
            _sigils.Add(code, sigil);
        }

        return sigil;
    }

    /// <summary>LoadMovie keeps the movie even when the prefab lookup finds nothing (SeatBoxView), so the prefab is checked first.</summary>
    private bool Build()
    {
        SeatBannersVM? vm = null;
        GauntletLayer? layer = null;
        GauntletMovieIdentifier? movie = null;
        try
        {
            if (UIResourceManager.WidgetFactory?.IsCustomType(PrefabName) != true)
            {
                _failed = true;
                _logError("[SeatOfSeeing][Standards] the company standards prefab is missing: vanilla's formation markers stay on in the Seat");
                return false;
            }

            vm = new SeatBannersVM();
            layer = new GauntletLayer(PrefabName, LayerOrder);
            layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Invalid);
            movie = layer.LoadMovie(PrefabName, vm);
            _screen.AddLayer(layer);
            _movie = movie;
            _vm = vm;
            _layer = layer;
            return true;
        }
        catch (Exception ex)
        {
            _failed = true;
            _movie = null;
            if (layer != null && movie != null)
            {
                try
                {
                    layer.ReleaseMovie(movie);
                }
                catch (Exception releaseEx)
                {
                    _logError($"[SeatOfSeeing][Standards] the company standards could not release their movie: {releaseEx.Message}");
                }
            }

            vm?.OnFinalize();
            _logError($"[SeatOfSeeing][Standards] the company standards failed to load: {ex.Message}");
            return false;
        }
    }
}

/// <summary>The view model of <c>SeatCompanyStandards.xml</c>: every company's standard.</summary>
public sealed class SeatBannersVM : ViewModel
{
    private bool _isShown;

    [DataSourceProperty]
    public MBBindingList<SeatBannerVM> Items { get; } = new();

    [DataSourceProperty]
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value)
                return;
            _isShown = value;
            OnPropertyChangedWithValue(value, nameof(IsShown));
        }
    }
}

/// <summary>One company's standard: where it hangs, its sigil, its border band, its role glyph and its head count.</summary>
public sealed class SeatBannerVM : ViewModel
{
    private bool _isVisible;
    private float _offsetX;
    private float _offsetY;
    private int _count;
    private int _glyph;
    private Color _band;
    private BannerImageIdentifierVM? _sigil;

    /// <summary>The company the standard marks.</summary>
    internal Formation? Formation { get; set; }

    /// <summary>The frame number of the last tick that saw the company.</summary>
    internal int Stamp { get; set; }

    /// <summary>The company's role picture and marks (#1722), counted by <see cref="CompanyMarksCounter"/>.</summary>
    [DataSourceProperty]
    public CompanyMarksVM Marks => CompanyMarksVM.Of(Formation);

    [DataSourceProperty]
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value)
                return;
            _isVisible = value;
            OnPropertyChangedWithValue(value, nameof(IsVisible));
        }
    }

    [DataSourceProperty]
    public float OffsetX
    {
        get => _offsetX;
        set
        {
            if (_offsetX == value)
                return;
            _offsetX = value;
            OnPropertyChangedWithValue(value, nameof(OffsetX));
        }
    }

    [DataSourceProperty]
    public float OffsetY
    {
        get => _offsetY;
        set
        {
            if (_offsetY == value)
                return;
            _offsetY = value;
            OnPropertyChangedWithValue(value, nameof(OffsetY));
        }
    }

    [DataSourceProperty]
    public int Count
    {
        get => _count;
        set
        {
            if (_count == value)
                return;
            _count = value;
            OnPropertyChangedWithValue(value, nameof(Count));
        }
    }

    [DataSourceProperty]
    public int Glyph
    {
        get => _glyph;
        set
        {
            if (_glyph == value)
                return;
            _glyph = value;
            OnPropertyChangedWithValue(value, nameof(Glyph));
        }
    }

    [DataSourceProperty]
    public Color Band
    {
        get => _band;
        set
        {
            if (_band == value)
                return;
            _band = value;
            OnPropertyChangedWithValue(value, nameof(Band));
        }
    }

    [DataSourceProperty]
    public BannerImageIdentifierVM? Sigil
    {
        get => _sigil;
        set
        {
            if (ReferenceEquals(_sigil, value))
                return;
            _sigil = value;
            OnPropertyChangedWithValue(value, nameof(Sigil));
            OnPropertyChangedWithValue(value != null, nameof(HasSigil));
        }
    }

    [DataSourceProperty]
    public bool HasSigil => _sigil != null;
}
