using System.Diagnostics;
using SandBox.View.Map;

namespace TAOM.Client.Features.MapTour;

/// <summary>
/// Drives a tour from the map screen's frame with a clock of its own, so a frame time is wall time whatever the engine passes as dt.
/// <see cref="MapTourControl"/> adds it when a tour starts and it removes itself when the tour ended, so a session without a tour has no
/// view at all.
/// </summary>
public sealed class MapTourMapView : MapView
{
    private readonly Stopwatch _clock = new();
    private MapTourMachine? _tour;

    internal void Begin(MapTourMachine tour)
    {
        _tour = tour;
        _clock.Restart();
    }

    protected override void OnMapScreenUpdate(float dt)
    {
        base.OnMapScreenUpdate(dt);
        if (_tour == null)
            return;

        var seconds = _clock.Elapsed.TotalSeconds;
        _clock.Restart();
        _tour.Tick(seconds);
        if (_tour.EndReason != null)
            MapScreen.RemoveMapView(this);
    }

    /// <summary>The game must not open its escape menu over a running tour when the window loses the focus.</summary>
    protected override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => _tour is not { EndReason: null };

    protected override void OnDeactivate()
    {
        base.OnDeactivate();
        _tour?.End(MapTourMachine.MapLeft);
    }

    protected override void OnFinalize()
    {
        _tour?.End(MapTourMachine.MapLeft);
        _tour = null;
        base.OnFinalize();
    }
}
