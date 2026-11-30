using System;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SeatOfSeeing;

namespace TAOM.Client.Features.SeatOfSeeing.CompanyCards;

/// <summary>
/// The Company Cards strip's entry point (docs/features/seat-company-cards.md): while the view is in the Seat of a battle, a row of cards along
/// the bottom shows each of the player's companies. Built by the engine as a <c>[DefaultView]</c> in every mission with a screen, because a view
/// TAOM adds in OnMissionBehaviorInitialize is never registered and never ticks (#970); so every field stays null-safe. All rules are in
/// <see cref="CompanyCardsSession"/>; the engine side is <see cref="CompanyCardsAdapter"/>.
/// </summary>
[DefaultView]
public sealed class CompanyCardsView : MissionView
{
    private CompanyCardsSession? _session;

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        IModLogger? logger = null;
        try
        {
            logger = IoC.Resolve<IModLogger>();
            if (MissionScreen == null || Mission == null)
                return;

            var coop = IoC.Resolve<ICoopSessionProvider>();
            var adapter = new CompanyCardsAdapter(MissionScreen, Mission, logger, () => SeatMissionClassifier.NetworkSessionNow(coop));
            _session = new CompanyCardsSession(adapter, CommandTrialRun.TrialSettings ?? IoC.Resolve<ISeatSettingsProvider>(), logger);
        }
        catch (Exception ex)
        {
            _session = null;
            logger?.LogError($"[SeatOfSeeing][Cards] the company cards could not start for this mission: {ex}");
        }
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        _session?.Tick();
    }

    /// <summary>
    /// Two teardown paths, as the Seat's own view has: the end-mission path and the state's removal of the behaviours. Finishing is terminal.
    /// </summary>
    public override void OnMissionScreenFinalize()
    {
        base.OnMissionScreenFinalize();
        EndSession();
    }

    public override void OnRemoveBehavior()
    {
        base.OnRemoveBehavior();
        EndSession();
    }

    private void EndSession()
    {
        _session?.Finish();
        _session = null;
    }
}
