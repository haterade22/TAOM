using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using SandBox.View.Map;
using SandBox.View.Map.Managers;
using SandBox.View.Map.Visuals;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TAOM.Core.Logging;

namespace TAOM.Client.Features.MapTour;

/// <summary>The engine half of the map tour (#1709). Each engine fact is cited in docs/features/map-tour.md "Engine facts" (v1.5.7).</summary>
internal sealed class MapTourHost : IMapTourHost
{
    private static readonly MethodInfo? TargetDistanceSetter = AccessTools.PropertySetter(typeof(MapCameraView), "TargetCameraDistance");
    private static readonly MethodInfo? AdditionalElevationSetter = AccessTools.PropertySetter(typeof(MapCameraView), "AdditionalElevation");

    private readonly IModLogger _logger;
    private readonly List<SettlementVisual> _hiddenModels = new();
    private float? _distanceBefore;
    private bool _timeHeld;

    public MapTourHost(IModLogger logger) => _logger = logger;

    internal static MapTourLimits Limits =>
        new(Campaign.MapMinimumPosition.x, Campaign.MapMinimumPosition.y, Campaign.MapMaximumPosition.x, Campaign.MapMaximumPosition.y, Campaign.MapMaximumHeight);

    private static MapCameraView MapCamera => MapScreen.Instance.MapCameraView;

    public string? Interruption =>
        MapScreen.Instance is not { } screen || Campaign.Current is not { } campaign
            ? MapTourMachine.MapLeft
            : Blocker(screen.IsInMenu, screen.IsEscapeMenuOpened, GameStateManager.Current.ActiveStateDisabledByUser,
                _timeHeld, campaign.TimeControlModeLock, campaign.TimeControlMode == CampaignTimeControlMode.Stop);

    public MapTourCameraPose Camera
    {
        get
        {
            var frame = MapCamera.CameraFrame;
            return new MapTourCameraPose(frame.origin.x, frame.origin.y, frame.origin.z, MapCamera.CameraDistance, TiltOf(frame.rotation));
        }
    }

    public void HoldTime()
    {
        Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
        Campaign.Current.SetTimeControlModeLock(true);
        _timeHeld = true;
    }

    public void ReleaseTime()
    {
        if (_timeHeld)
            Campaign.Current?.SetTimeControlModeLock(false);
        _timeHeld = false;
    }

    public void JumpCamera(float x, float y)
    {
        _distanceBefore ??= MapCamera.CameraDistance;
        MapCamera.ResetCamera(resetDistance: false, teleportToMainParty: false);
        MapCamera.FastMoveCameraToPosition(new CampaignVec2(new Vec2(x, y), true), false);
        MapCamera.OnEscapeMenuToggled(true);
    }

    public void ZoomCamera(float height)
    {
        MapCamera.OnEscapeMenuToggled(false);
        SetZoom(height);
    }

    public void HoldCamera() => MapCamera.OnEscapeMenuToggled(true);

    public void ReleaseCamera()
    {
        if (_distanceBefore is not { } distance || Campaign.Current == null || MapScreen.Instance?.MapCameraView is not { } camera)
            return;

        _distanceBefore = null;
        camera.OnEscapeMenuToggled(MapScreen.Instance.IsEscapeMenuOpened);
        camera.TeleportCameraToMainParty();
        SetZoom(distance);
    }

    public void HideModels()
    {
        foreach (var settlement in Settlement.All)
        {
            if (SettlementVisualManager.Current.GetVisualOfEntity(settlement.Party) is not SettlementVisual visual
                || visual.StrategicEntity == null || !visual.StrategicEntity.GetVisibilityExcludeParents())
                continue;

            _hiddenModels.Add(visual);
            visual.StrategicEntity.SetVisibilityExcludeParents(false);
        }
    }

    public void ShowModels() => DrainEach(_hiddenModels, Show, ex => Log(MapTourLines.Failure("showing a model", ex)));

    public int HiddenModels => _hiddenModels.Count;

    public int HiddenModelsShownAgain() => _hiddenModels.Count(v => v.StrategicEntity != null && v.StrategicEntity.GetVisibilityExcludeParents());

    public int SettlementsInView()
    {
        var width = Screen.RealScreenResolutionWidth * ScreenManager.UsableArea.x;
        var height = Screen.RealScreenResolutionHeight * ScreenManager.UsableArea.y;
        return Settlement.All.Count(s => s.IsVisible && OnScreen(MapCamera.Camera, s.Position.AsVec3(), width, height));
    }

    public MapTourThreadTimes ReadThreadTimes() => ThreadClock.Read();

    public void Log(string line) => _logger.LogInfo(line);

    /// <summary>Why the tour must end, or null. The game has one time lock for every window, so another one can give away the lock the tour holds.</summary>
    internal static string? Blocker(bool inMenu, bool escapeMenu, bool paused, bool timeHeld, bool timeLocked, bool timeStopped) =>
        inMenu ? "menu"
        : escapeMenu ? "escape_menu"
        : paused ? "game_paused"
        : timeHeld && !(timeLocked && timeStopped) ? "time_released"
        : null;

    /// <summary>How steep a camera looks down, in degrees: its up axis points back at it from what it sees.</summary>
    internal static float TiltOf(Mat3 rotation) => (float)(Math.Asin(Math.Max(-1.0, Math.Min(1.0, rotation.u.z))) * 180.0 / Math.PI);

    /// <summary>
    /// Every item gets its turn, also after one that threw, and the list is empty afterwards in every case. The first failure is thrown at
    /// the end, so a tour does not measure a "shown" half with a model that stayed hidden.
    /// </summary>
    internal static void DrainEach<T>(List<T> items, Action<T> each, Action<Exception> failed)
    {
        Exception? first = null;
        try
        {
            foreach (var item in items)
            {
                try
                {
                    each(item);
                }
                catch (Exception ex)
                {
                    first ??= ex;
                    failed(ex);
                }
            }
        }
        finally
        {
            items.Clear();
        }

        if (first != null)
            throw new InvalidOperationException("not every model came back", first);
    }

    private static void Show(SettlementVisual visual)
    {
        if (visual.StrategicEntity != null && visual.MapEntity?.IsVisible == true)
            visual.StrategicEntity.SetVisibilityExcludeParents(true);
    }

    private static bool OnScreen(Camera camera, Vec3 position, float width, float height)
    {
        float x = 0f, y = 0f, w = 0f;
        MBWindowManager.WorldToScreenInsideUsableArea(camera, position, ref x, ref y, ref w);
        return w > 0f && x >= 0f && x <= width && y >= 0f && y <= height;
    }

    private static void SetZoom(float distance)
    {
        if (TargetDistanceSetter == null || AdditionalElevationSetter == null)
            throw new MissingMemberException("MapCameraView.TargetCameraDistance or AdditionalElevation has no setter in this game version");

        TargetDistanceSetter.Invoke(MapCamera, new object[] { distance });
        AdditionalElevationSetter.Invoke(MapCamera, new object[] { 0f });
    }
}
