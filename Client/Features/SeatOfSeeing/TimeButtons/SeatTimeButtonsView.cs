using System;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing;

namespace TAOM.Client.Features.SeatOfSeeing.TimeButtons;

/// <summary>
/// The Seat's time buttons' entry point (docs/features/seat-time-buttons.md): while the view is in the Seat of a battle, three buttons and a level label
/// at the top of the screen slow, pause and quicken time as the time keys do. Built by the engine as a <c>[DefaultView]</c> in every mission with a
/// screen, because a view TAOM adds in OnMissionBehaviorInitialize is never registered and never ticks (#970); so every field stays null-safe. The
/// rules are in <see cref="SeatTimeButtonsSession"/>; the engine side is <see cref="SeatTimeButtonsAdapter"/>.
/// </summary>
[DefaultView]
public sealed class SeatTimeButtonsView : MissionView
{
    private SeatTimeButtonsSession? _session;

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        IModLogger? logger = null;
        try
        {
            logger = IoC.Resolve<IModLogger>();
            if (MissionScreen == null || Mission == null)
                return;

            var adapter = new SeatTimeButtonsAdapter(MissionScreen, Mission, IoC.Resolve<SeatHotKeys>(), logger);
            _session = new SeatTimeButtonsSession(adapter, CommandTrialRun.TrialSettings ?? IoC.Resolve<ISeatSettingsProvider>(), logger,
                IoC.Resolve<IOutcomeLog>());
        }
        catch (Exception ex)
        {
            _session = null;
            logger?.LogError($"[SeatOfSeeing][TimeButtons] the time buttons could not start for this mission: {ex}");
        }
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        _session?.Tick();
    }

    /// <summary>Two teardown paths, as the Seat's own view has: the end-mission path and the state's removal of the behaviours. Finishing is terminal.</summary>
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
