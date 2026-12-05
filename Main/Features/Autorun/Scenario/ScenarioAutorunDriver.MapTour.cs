namespace TAOM.Features.Autorun.Scenario;

/// <summary>The map tour a campaign-new run makes after its days (#1709): wait for a free map, start the tour, wait for its end.</summary>
internal sealed partial class ScenarioAutorunDriver
{
    private bool _mapTourStarted;
    private string _mapTourEnd = "-";

    private void DaysRan()
    {
        RunCommands(_plan.AfterCommands);
        if (_plan.MapTour == null)
            Finish(ScenarioAutorunDone.ReasonOk);
        else
            Enter(Phase.MapTour);
    }

    private void MapTour()
    {
        MapChores();
        if (!ScenarioRules.WithinWallLimit(_wall - _startWall, _plan.WallLimitSeconds))
            Finish("wall_limit");
        else if (!_mapTourStarted)
            StartMapTour();
        else if (_host.MapTourEnd is { } end)
        {
            _mapTourEnd = end;
            Finish(end == ScenarioRules.MapTourDone ? ScenarioAutorunDone.ReasonOk : "map_tour_" + end);
        }
    }

    private void StartMapTour()
    {
        if (!ScenarioRules.Waiting(_wall - _phaseStart, ScenarioRules.MapTourWaitSeconds))
        {
            MapTourRefused("the map never was free in " + ScenarioRules.MapTourWaitSeconds + " s screen=" + _host.Screen);
            return;
        }

        if (_host.Screen != AutorunScreen.Map || _host.InquiryActive || _host.SceneNotificationActive || _host.EventWindowOpenOrWaiting || _host.TimeLocked)
            return;

        _mapTourStarted = _host.StartMapTour(_plan.MapTour!, out var message);
        if (_mapTourStarted)
            _logger.LogInfo(Prefix + "map tour: " + message);
        else
            MapTourRefused(message);
    }

    private void MapTourRefused(string why)
    {
        _logger.LogWarning(Prefix + "map_tour_refused: " + why);
        Finish("map_tour_refused");
    }
}
