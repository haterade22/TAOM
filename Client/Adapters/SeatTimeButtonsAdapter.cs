using System;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.TwoDimension;
using TAOM.Client.Features.SeatOfSeeing.TimeButtons;
using TAOM.Core.Logging;
using TAOM.Features.LongDefeat.Hooks;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// <see cref="ISeatTimeButtonsAdapter"/> over the live mission, built once per mission by <c>SeatTimeButtonsView</c>. One layer for the mission, built on
/// the first show and then only toggled, as the company cards' is: the screen finalizes its layers at teardown (ScreenBase.cs:60-63), so it is never
/// removed, and its mask names the mouse buttons only while the buttons are clickable.
/// </summary>
internal sealed class SeatTimeButtonsAdapter : ISeatTimeButtonsAdapter
{
    internal const string PrefabName = "SeatTimeButtons";

    /// <summary>Above the company cards' layer (31) and the Seat's cursor layer.</summary>
    internal const int LayerOrder = 32;

    private readonly MissionScreen _screen;
    private readonly Mission _mission;
    private readonly SeatHotKeys _keys;
    private readonly IModLogger _logger;
    private SeatTimeButtonsLayer? _layer;
    private bool _layerFailed;

    internal SeatTimeButtonsAdapter(MissionScreen screen, Mission mission, SeatHotKeys keys, IModLogger logger)
    {
        _screen = screen;
        _mission = mission;
        _keys = keys;
        _logger = logger;
    }

    public TimeButtonFacts ReadFacts(bool settingOn) => new(settingOn, SeatPresence.IsSeated, SeatPresence.TimeAllowed, _mission.Mode == MissionMode.Battle,
        BannerlordConfig.HideBattleUI, SeatScreenAdapter.UiHiddenNow(), SeatPresence.CursorShown, MissionState.Current?.Paused ?? false,
        SeatPresence.TimeIndex, SeatPresence.TimeCeiling, _mission.GetMissionBehavior<LongDefeatMissionLogic>() != null);

    public string LabelText(TimeButtonLabel label) => label.Paused
        ? new TextObject("{=taom_seat_time_button_paused}Paused").ToString()
        : new TextObject("{=taom_seat_time_button_level}{LEVEL}x").SetTextVariable("LEVEL", label.Level).ToString();

    public TimeButtonHints ReadHints() => new(
        Hint("{=taom_seat_time_button_slower}Slower ({KEY})", _keys.SlowTime),
        Hint("{=taom_seat_time_button_pause}Pause or resume ({KEY})", _keys.StayTime),
        Hint("{=taom_seat_time_button_faster}Faster ({KEY})", _keys.QuickenTime));

    private static string Hint(string text, InputKey key) =>
        new TextObject(text).SetTextVariable("KEY", key == InputKey.Invalid ? "-" : key.ToString()).ToString();

    public bool Show(SeatTimeButtonsVM vm, bool shown, bool clickable)
    {
        if (_layer == null)
        {
            if (!shown || _layerFailed)
                return false;
            Build(vm);
            if (_layer == null)
                return false;
        }

        var take = shown && clickable;
        _layer.InputRestrictions.SetInputRestrictions(false, take ? InputUsageMask.MouseButtons : InputUsageMask.Invalid);
        if (!take)
            _layer.Reset();
        return shown;
    }

    private void Build(SeatTimeButtonsVM vm)
    {
        try
        {
            if (UIResourceManager.WidgetFactory?.IsCustomType(PrefabName) != true)
            {
                _layerFailed = true;
                _logger.LogError("[SeatOfSeeing][TimeButtons] the time buttons prefab is missing: the time keys still work");
                return;
            }

            var layer = new SeatTimeButtonsLayer(PrefabName, LayerOrder);
            layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Invalid);
            _screen.AddLayer(layer);
            layer.LoadMovie(PrefabName, vm);
            _layer = layer;
        }
        catch (Exception ex)
        {
            _layerFailed = true;
            _logger.LogError($"[SeatOfSeeing][TimeButtons] the time buttons layer failed to build: {ex.Message}");
        }
    }

    public void Drop() => _layer?.Reset();
}
