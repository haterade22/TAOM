using System;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// The company marks' entry point (#1722, docs/features/battle-hud-look.md "Company marks"): ticks the count. It draws nothing: the engine's markers and
/// cards and the Seat's do. Built by the engine as a <c>[DefaultView]</c>, because a view TAOM adds in OnMissionBehaviorInitialize gets no screen tick and no OnMissionScreenFinalize (#970). A fault ends the count for
/// the mission and leaves the markers and cards as they are.
/// </summary>
[DefaultView]
public sealed class CompanyMarksView : MissionView
{
    private readonly CompanyMarkPictures _pictures = new();
    private CompanyMarksCounter? _counter;
    private IModLogger? _logger;

    public override void OnMissionScreenInitialize()
    {
        base.OnMissionScreenInitialize();
        try
        {
            _logger = IoC.Resolve<IModLogger>();
            if (Mission != null)
                _counter = new CompanyMarksCounter(Mission, IoC.Resolve<TroopMarkBook>());
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[BattleHud][CompanyMarks] the company marks could not start for this mission: {ex}");
        }
    }

    /// <summary>
    /// The mission tick and not the screen's: here the last agent tick has ended (Mission.OnPreTick waits for it) and the next has not begun, while the screen's tick overlaps
    /// the agents' and the teams' ticks on another thread, where a change of the arrangement empties and refills its list of men (LineFormation.ReconstructUnitsFromUnits2D).
    /// </summary>
    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (_counter == null)
            return;
        try
        {
            _counter.Tick(dt);
            if (_counter.HasShown)
                _pictures.HoldNext();
        }
        catch (Exception ex)
        {
            _counter = null;
            _logger?.LogError($"[BattleHud][CompanyMarks] the company marks failed and stay as they are for this mission: {ex}");
        }
    }

    /// <summary>Two teardown paths, as the Seat's views have: the end of the mission and the state's removal of the behaviours.</summary>
    public override void OnMissionScreenFinalize()
    {
        base.OnMissionScreenFinalize();
        End();
    }

    public override void OnRemoveBehavior()
    {
        base.OnRemoveBehavior();
        End();
    }

    private void End()
    {
        _counter = null;
        _pictures.Release();
    }
}
