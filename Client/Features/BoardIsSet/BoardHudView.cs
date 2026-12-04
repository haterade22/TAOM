using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Features.FordsOfWar.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Shows <c>BoardHud.xml</c> over a board match. The layer shows the pointer for the whole mission and takes the mouse only where a button is, so the field gets every other click and the
/// camera the wheel and the right button (<c>FordsCommandView</c> has the reasons). A fault removes the panel and says so once.
/// </summary>
public sealed class BoardHudView : MissionView
{
    // Above the mission's own layers (13 to 17), under the options (49) and the escape menu (50).
    private const int LayerOrder = 20;
    private const float RefreshSeconds = 0.1f;

    private const float PlateHeight = 2.9f;

    private BoardSession? _session;
    private BoardFieldView? _field;
    private GauntletLayer? _layer;
    private GauntletMovieIdentifier? _movie;
    private BoardHudVM? _vm;
    private FordsMissionSpeed? _speed;
    private Func<(float X, float Y, float Z), (float X, float Y)?>? _onScreen;
    private BoardAutorunPlan? _plan;
    private readonly FordsGameSpeed _pace = new();
    private float _since, _time;
    private bool _failed;

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        if (_failed)
            return;

        try
        {
            _session ??= IoC.Resolve<BoardSession>();
            _field ??= Mission.GetMissionBehavior<BoardFieldView>();
            _plan ??= BoardAutorunPlan.ArmedInThisProcess ? IoC.Resolve<BoardAutorunPlan>() : null;
            if (_vm == null && _session is { IsActive: true } && _field?.Selection is { } selection && _plan is not { NoPanel: true })
                Attach(_session, selection);
            if (_vm == null)
            {
                if (_plan is { NoPanel: true } && _session is { IsActive: true })
                {
                    _speed ??= new FordsMissionSpeed(null);
                    _pace.Set(BoardPace.Of(_plan.Speed, false, false));
                    _speed.Apply(Mission, _pace, dt);
                }

                return;
            }

            _pace.Set(BoardPace.Of(_vm.Speed.Current, _vm.IsEnemyTurn, BoardKeys.Down(BoardKeys.Faster, Input)));
            _speed?.Apply(Mission, _pace, dt);
            var now = Mission.CurrentTime;
            var step = now - _time;
            _vm.Place(_onScreen ??= OnScreen, _layer!.UIContext.Scale, step > 0f && FiniteFloatValidator.IsFinite(step) ? step : 0f);
            _time = now;
            if (dt > 0f && FiniteFloatValidator.IsFinite(dt))
                _since += dt;
            if (!(_since >= RefreshSeconds))
                return;

            _since = 0f;
            _vm.Refresh();
        }
        catch (Exception ex)
        {
            _failed = true;
            IoC.Resolve<IModLogger>()?.LogError($"[BoardIsSet] the panel failed and is gone: {ex}");
            Detach();
        }
    }

    public override void OnMissionScreenFinalize()
    {
        Detach();
        base.OnMissionScreenFinalize();
    }

    /// <summary>The pixel of a point over a squad's heads; null when it lies behind the camera.</summary>
    private (float X, float Y)? OnScreen((float X, float Y, float Z) point)
    {
        float x = 0f, y = 0f, w = 0f;
        MBWindowManager.WorldToScreen(MissionScreen.CombatCamera, new Vec3(point.X, point.Y, point.Z + PlateHeight), ref x, ref y, ref w);
        return w > 0f ? (x, y) : null;
    }

    private void Attach(BoardSession session, BoardSelection selection)
    {
        var catalog = IoC.Resolve<BoardCatalog>();
        _vm = new BoardHudVM(session, selection, NameOf(catalog, session.Setup?.WestCulture), NameOf(catalog, session.Setup?.EastCulture),
            () => BoardGameManager.ReturnToMainMenu(IoC.Resolve<IModLogger>()), BoardGameManager.PlayAgain, IoC.Resolve<IModLogger>());
        _vm.SetSpeed(_plan?.Speed ?? 1);
        _speed = new FordsMissionSpeed(null);
        _vm.Refresh();
        _layer = new GauntletLayer("GauntletLayer", LayerOrder, false);
        _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
        _movie = _layer.LoadMovie("BoardHud", _vm);
        MissionScreen.AddLayer(_layer);
    }

    private static string NameOf(BoardCatalog catalog, string? culture)
    {
        foreach (var kingdom in catalog.Kingdoms)
            if (kingdom.Id == culture)
                return new TextObject(kingdom.Label).ToString();
        return culture ?? "";
    }

    private void Detach()
    {
        try
        {
            if (_layer != null)
            {
                if (_movie != null)
                    _layer.ReleaseMovie(_movie);
                _layer.InputRestrictions.ResetInputRestrictions();
                MissionScreen?.RemoveLayer(_layer);
            }

            if (_speed != null && Mission != null)
                FordsMissionSpeed.Stop(Mission);
            _vm?.OnFinalize();
        }
        catch (Exception ex)
        {
            IoC.Resolve<IModLogger>()?.LogError($"[BoardIsSet] removing the panel failed: {ex.Message}");
        }

        _vm = null;
        _layer = null;
        _movie = null;
    }
}
