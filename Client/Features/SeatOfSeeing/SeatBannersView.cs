using System;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Client.Features.SeatOfSeeing;

/// <summary>
/// The company standards' entry point (docs/features/seat-of-seeing.md, "Company standards"): while the view is in the Seat, a hanging standard with
/// the company's sigil floats over each company in place of vanilla's round marker. Built by the engine as a <c>[DefaultView]</c> in every mission
/// with a screen, because a view TAOM adds in OnMissionBehaviorInitialize is never registered and never ticks (#970); so every field stays
/// null-safe, and off the Seat a tick only hides the standards and drops their flag. The work is in <see cref="SeatBannerMarkers"/>. A fault
/// ends the standards for the mission, and the marker patch then gives vanilla's markers back.
/// </summary>
[DefaultView]
public sealed class SeatBannersView : MissionView
{
    private SeatBannerMarkers? _markers;
    private IModLogger? _logger;

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        try
        {
            _logger = IoC.Resolve<IModLogger>();
            if (MissionScreen == null || Mission == null)
                return;
            _markers = new SeatBannerMarkers(MissionScreen, Mission, _logger.LogError);
        }
        catch (Exception ex)
        {
            _markers = null;
            _logger?.LogError($"[SeatOfSeeing][Standards] the company standards could not start for this mission: {ex}");
        }
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        if (_markers == null)
            return;
        try
        {
            _markers.Tick(dt);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[SeatOfSeeing][Standards] the company standards failed and are off for this mission: {ex}");
            EndMarkers();
        }
    }

    /// <summary>Two teardown paths, as the Seat's own view has: the end-mission path and the state's removal of the behaviours.</summary>
    public override void OnMissionScreenFinalize()
    {
        base.OnMissionScreenFinalize();
        EndMarkers();
    }

    public override void OnRemoveBehavior()
    {
        base.OnRemoveBehavior();
        EndMarkers();
    }

    private void EndMarkers()
    {
        var markers = _markers;
        _markers = null;
        if (markers == null)
            return;
        try
        {
            markers.Finish();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[SeatOfSeeing][Standards] the company standards could not finish cleanly: {ex.Message}");
        }
    }
}
