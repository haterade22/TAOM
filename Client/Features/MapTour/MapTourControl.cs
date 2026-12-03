using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.ScreenSystem;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Client.Features.MapTour;

/// <summary>Starts and stops a tour, for the console command and for the unattended runner. Single player only: a tour stops the shared time.</summary>
internal sealed class MapTourControl
{
    private readonly IModLogger _logger;
    private readonly ICoopSessionProvider _coop;
    private readonly IDedicatedServerProvider _dedicated;
    private MapTourMachine? _tour;

    public MapTourControl(IModLogger logger, ICoopSessionProvider coop, IDedicatedServerProvider dedicated) =>
        (_logger, _coop, _dedicated) = (logger, coop, dedicated);

    /// <summary>Why the last tour ended, or null while one runs and before the first.</summary>
    internal string? EndReason => _tour?.EndReason;

    /// <summary>Starts the tour of this JSON plan, or of the main party's place when it is null. False and the reason when it cannot start.</summary>
    internal bool Start(string? planJson, out string message)
    {
        if (_tour is { EndReason: null })
        {
            message = "a tour runs already";
            return false;
        }

        if (!CoopSessionPolicy.IsSinglePlayerAuthority(_coop, _dedicated))
        {
            message = "a map tour stops the campaign's time, so it runs in single player only";
            return false;
        }

        if (Campaign.Current == null || MapScreen.Instance is not { IsReady: true } screen || ScreenManager.TopScreen != screen)
        {
            message = "the campaign map is not open";
            return false;
        }

        if (!TryPlan(planJson, out var plan, out message))
            return false;

        var host = new MapTourHost(_logger);
        var refusal = plan!.OutsideOf(MapTourHost.Limits)
            ?? (host.Interruption is { } why ? "the map is not free: " + why : null)
            ?? (Campaign.Current.TimeControlModeLock ? "another window holds the campaign's time" : null);
        if (refusal != null)
        {
            message = refusal;
            return false;
        }

        var tour = new MapTourMachine(plan, host);
        ((MapTourMapView)screen.AddMapView<MapTourMapView>()).Begin(tour);
        _tour = tour;
        message = "the tour runs: " + plan.Stops.Count + " stops, " + plan.Heights.Count + " heights; the numbers go to the TAOM log as [MapTour] lines";
        return true;
    }

    /// <summary>Ends the running tour. False when none runs.</summary>
    internal bool Stop()
    {
        if (_tour is not { EndReason: null })
            return false;

        _tour.End(MapTourMachine.Cancelled);
        return true;
    }

    private static bool TryPlan(string? json, out MapTourPlan? plan, out string problem)
    {
        if (json != null)
            return MapTourPlanParser.TryParse(json, out plan, out problem);

        var here = MobileParty.MainParty.Position;
        plan = MapTourPlan.Here(here.X, here.Y);
        problem = "";
        return true;
    }
}
